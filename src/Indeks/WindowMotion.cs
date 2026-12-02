using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace ZsaOs.Indeks;

/// <summary>
/// Hardware-accelerated WPF window motion for ZSA OS 9.1.2.
/// Animates the actual window/root content directly (no floating ghost outline windows)
/// and resets transforms on completion so hit-testing and WebView2 stay pixel-exact.
/// </summary>
public sealed class WindowMotion
{
    private static readonly ConditionalWeakTable<Window, WindowMotion> Attached = new();
    private static (Rect Bounds, long Timestamp)? _launch;

    private readonly Window _window;
    private WindowState _previous;
    private long _stateChange;
    private long _animationVersion;
    private FrameworkElement? _animatedRoot;
    private Transform? _savedTransform;
    private bool _transformApplied;
    private bool _closingAnimated;

    public static Func<IntPtr, Rect?>? TaskbarButton { get; set; }
    public static bool Enabled => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;

    public static void Attach(Window window, bool animateOpening = true) =>
        Attached.GetValue(window, target => new WindowMotion(target, animateOpening));

    public static void OpenFromLauncher(Window window)
    {
        if (!window.IsLoaded || !Attached.TryGetValue(window, out var motion)) return;
        _ = TakeLaunchOrigin();
        if (window.WindowState != WindowState.Minimized)
        {
            motion.PlayOpen();
        }
    }

    public static void CloseAnimated(Window window)
    {
        if (!window.IsVisible || window.Dispatcher.HasShutdownStarted)
        {
            window.Close();
            return;
        }

        if (!Enabled || !Attached.TryGetValue(window, out var motion))
        {
            window.Close();
            return;
        }

        motion.PlayCloseAndExit();
    }

    private static Rect? TakeLaunchOrigin()
    {
        var origin = _launch;
        _launch = null;
        return origin.HasValue && Environment.TickCount64 - origin.Value.Timestamp < 1000 ? origin.Value.Bounds : null;
    }

    public static Rect ScreenBounds(FrameworkElement element)
    {
        if (PresentationSource.FromVisual(element) == null || element.ActualWidth <= 0) return Rect.Empty;
        return new Rect(
            element.PointToScreen(new Point()),
            element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight)));
    }

    public static void RememberLauncher(FrameworkElement element)
    {
        var rect = ScreenBounds(element);
        _launch = rect.IsEmpty ? null : (rect, Environment.TickCount64);
    }

    private WindowMotion(Window window, bool animateOpening)
    {
        _window = window;
        _previous = window.WindowState;

        window.SourceInitialized += (_, _) =>
        {
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            {
                const int cornerPreference = 33; // DWMWA_WINDOW_CORNER_PREFERENCE
                int square = 1; // DWMWCP_DONOTROUND
                DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, cornerPreference, ref square, sizeof(int));
            }
            FitToWorkArea();
        };

        window.DpiChanged += (_, _) => window.Dispatcher.BeginInvoke(FitToWorkArea, DispatcherPriority.Loaded);

        window.Loaded += (_, _) =>
        {
            window.Closing -= OnClosing;
            window.Closing += OnClosing;
            _ = TakeLaunchOrigin();
            if (animateOpening && window.WindowState != WindowState.Minimized)
            {
                PlayOpen();
            }
        };

        window.StateChanged += OnStateChanged;
        window.Closed += (_, _) => ResetAnimation();
    }

    private void OnClosing(object? sender, CancelEventArgs args)
    {
        if (args.Cancel) return;
        if (_closingAnimated) return;

        // Never block or cancel closing — reset any active open/restore transform and run a non-blocking quick fade.
        ResetAnimation();
        if (!Enabled || _previous == WindowState.Minimized || _window.Dispatcher.HasShutdownStarted) return;

        var target = GetOpacityTarget();
        if (target is null) return;

        var fadeOut = new DoubleAnimation(target.Opacity, 0.0, TimeSpan.FromMilliseconds(110))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        target.BeginAnimation(UIElement.OpacityProperty, fadeOut);
    }

    private void PlayCloseAndExit()
    {
        if (_closingAnimated) return;
        _closingAnimated = true;
        ResetAnimation();

        var target = GetOpacityTarget();
        if (target is null)
        {
            _window.Close();
            return;
        }

        var fadeOut = new DoubleAnimation(target.Opacity, 0.0, TimeSpan.FromMilliseconds(120))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        fadeOut.Completed += (_, _) =>
        {
            if (_window.IsVisible)
            {
                _window.Close();
            }
        };
        target.BeginAnimation(UIElement.OpacityProperty, fadeOut);
    }

    private void OnStateChanged(object? sender, EventArgs args)
    {
        var transition = ++_stateChange;
        var previous = _previous;
        _previous = _window.WindowState;

        if (previous == WindowState.Minimized && _window.WindowState != WindowState.Minimized)
        {
            _window.Dispatcher.BeginInvoke(() =>
            {
                if (_stateChange != transition || !_window.IsVisible || _window.WindowState == WindowState.Minimized) return;
                PlayRestore();
            }, DispatcherPriority.Loaded);
        }
    }

    private void PlayOpen()
    {
        if (!Enabled || _window.Dispatcher.HasShutdownStarted) return;

        ResetAnimation();
        var version = ++_animationVersion;
        var duration = TimeSpan.FromMilliseconds(200);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var opacityTarget = GetOpacityTarget();
        var root = _window.Content as FrameworkElement;

        if (opacityTarget is not null)
        {
            opacityTarget.Opacity = 0.0;
            var fadeIn = new DoubleAnimation(0.0, 1.0, duration) { EasingFunction = ease };
            fadeIn.Completed += (_, _) =>
            {
                if (_animationVersion != version) return;
                opacityTarget.BeginAnimation(UIElement.OpacityProperty, null);
                opacityTarget.Opacity = 1.0;
            };
            opacityTarget.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        }

        if (root is not null)
        {
            _animatedRoot = root;
            _savedTransform = root.RenderTransform;
            _transformApplied = true;

            var translate = new TranslateTransform(0, 14);
            root.RenderTransform = translate;

            var slideUp = new DoubleAnimation(14.0, 0.0, duration) { EasingFunction = ease };
            slideUp.Completed += (_, _) =>
            {
                if (_animationVersion != version) return;
                RestoreRootTransform();
            };
            translate.BeginAnimation(TranslateTransform.YProperty, slideUp);
        }
    }

    private void PlayRestore()
    {
        if (!Enabled || _window.Dispatcher.HasShutdownStarted) return;

        ResetAnimation();
        var version = ++_animationVersion;
        var opacityTarget = GetOpacityTarget();
        if (opacityTarget is null) return;

        opacityTarget.Opacity = 0.3;
        var fadeIn = new DoubleAnimation(0.3, 1.0, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        fadeIn.Completed += (_, _) =>
        {
            if (_animationVersion != version) return;
            opacityTarget.BeginAnimation(UIElement.OpacityProperty, null);
            opacityTarget.Opacity = 1.0;
        };
        opacityTarget.BeginAnimation(UIElement.OpacityProperty, fadeIn);
    }

    private UIElement? GetOpacityTarget() =>
        _window.AllowsTransparency ? _window : _window.Content as UIElement;

    private void ResetAnimation()
    {
        _animationVersion++;

        var opacityTarget = GetOpacityTarget();
        if (opacityTarget is not null)
        {
            opacityTarget.BeginAnimation(UIElement.OpacityProperty, null);
            opacityTarget.Opacity = 1.0;
        }

        RestoreRootTransform();
    }

    private void RestoreRootTransform()
    {
        if (!_transformApplied) return;
        if (_animatedRoot is not null)
        {
            _animatedRoot.RenderTransform = _savedTransform;
        }
        _animatedRoot = null;
        _savedTransform = null;
        _transformApplied = false;
    }

    private void FitToWorkArea()
    {
        if (_window.WindowState != WindowState.Normal) return;
        var hwnd = new WindowInteropHelper(_window).Handle;
        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (hwnd == IntPtr.Zero || !GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref monitor)) return;
        var dpi = VisualTreeHelper.GetDpi(_window);
        var work = monitor.Work;
        var width = (work.Right - work.Left) / dpi.DpiScaleX;
        var height = (work.Bottom - work.Top) / dpi.DpiScaleY;
        if (_window.Width > width) _window.Width = Math.Max(_window.MinWidth, width);
        if (_window.Height > height) _window.Height = Math.Max(_window.MinHeight, height);
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public NativeRect Screen, Work; public int Flags; }
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
