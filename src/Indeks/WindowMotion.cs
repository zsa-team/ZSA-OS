using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace ZsaOs.Indeks;

/// <summary>Moves a paper outline in screen coordinates. The real HWND keeps native focus, sizing and input.</summary>
public sealed class WindowMotion
{
    private static readonly ConditionalWeakTable<Window, WindowMotion> Attached = new();
    private readonly Window _window;
    private Rect _lastBounds = Rect.Empty;
    private WindowState _previous;
    private Window? _outline;
    private long _stateChange;
    private static (Rect Bounds, long Timestamp)? _launch;
    public static Func<IntPtr, Rect?>? TaskbarButton { get; set; }
    public static bool Enabled => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;

    public static void Attach(Window window, bool animateOpening = true) =>
        Attached.GetValue(window, target => new WindowMotion(target, animateOpening));

    public static void OpenFromLauncher(Window window)
    {
        if (!window.IsLoaded || !Attached.TryGetValue(window, out var motion) || _launch == null) return;
        var origin = TakeLaunchOrigin();
        if (origin.HasValue && window.WindowState != WindowState.Minimized)
        {
            motion.RememberBounds();
            motion.Play(origin.Value, motion._lastBounds, 220);
        }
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
        return new Rect(element.PointToScreen(new Point()), element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight)));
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
        window.LocationChanged += (_, _) => RememberBounds();
        window.SizeChanged += (_, _) => RememberBounds();
        window.Loaded += (_, _) =>
        {
            window.Closing -= OnClosing;
            window.Closing += OnClosing;
            RememberBounds();
            var origin = TakeLaunchOrigin();
            if (animateOpening && !_lastBounds.IsEmpty && _lastBounds.Width > 0)
            {
                var from = origin ?? new Rect(_lastBounds.TopLeft, new Size(28, 4));
                Play(from, _lastBounds, 220);
            }
        };
        window.StateChanged += OnStateChanged;
    }

    private void OnClosing(object? sender, CancelEventArgs args)
    {
        if (args.Cancel) return;
        if (_previous == WindowState.Minimized || _lastBounds.IsEmpty) { Stop(); return; }
        try
        {
            // Create the outline while the interactive window still belongs to the application.
            Play(_lastBounds, new Rect(_lastBounds.Right - 22, _lastBounds.Top + 4, 16, 4), 140);
            var departing = _outline;
            _window.Dispatcher.BeginInvoke(() => { if (_window.IsVisible && _outline == departing) Stop(); });
        }
        catch (InvalidOperationException)
        {
            // WPF can already be shutting down when Windows closes the whole session.
            Stop();
        }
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

    private void RememberBounds()
    {
        if (_window.WindowState == WindowState.Minimized || !_window.IsVisible) return;
        var hwnd = new WindowInteropHelper(_window).Handle;
        if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var r) && r.Right > r.Left && r.Left > -30000)
            _lastBounds = new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
    }

    private Rect Dock()
    {
        var hwnd = new WindowInteropHelper(_window).Handle;
        var item = TaskbarButton?.Invoke(hwnd);
        if (item.HasValue && !item.Value.IsEmpty && item.Value.Width > 0) return item.Value;
        // Before the shell starts, the native taskbar owns the task button. Use the work-area edge of this monitor.
        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref monitor))
        {
            var work = monitor.Work;
            var screen = monitor.Screen;
            double x = Math.Clamp(_lastBounds.Left + _lastBounds.Width / 2, work.Left, Math.Max(work.Left, work.Right - 30));
            double y = work.Bottom - 3;
            if (work.Top > screen.Top) y = work.Top;
            else if (work.Left > screen.Left || work.Right < screen.Right)
            {
                x = work.Left > screen.Left ? work.Left : work.Right - 30;
                y = Math.Clamp(_lastBounds.Top + _lastBounds.Height / 2, work.Top, Math.Max(work.Top, work.Bottom - 4));
            }
            return new Rect(x, y, 30, 3);
        }
        return new Rect(_lastBounds.Left, _lastBounds.Bottom - 3, 30, 3);
    }

    private void OnStateChanged(object? sender, EventArgs args)
    {
        var transition = ++_stateChange;
        var previous = _previous;
        _previous = _window.WindowState;
        if (_previous == WindowState.Minimized && _lastBounds.Width > 0) Play(_lastBounds, Dock(), 180);
        else if (previous == WindowState.Minimized)
        {
            _window.Dispatcher.BeginInvoke(() =>
            {
                if (_stateChange != transition || !_window.IsVisible || _window.WindowState == WindowState.Minimized) return;
                RememberBounds();
                Play(Dock(), _lastBounds, 180);
            }, DispatcherPriority.Loaded);
        }
        else RememberBounds();
    }

    private void Stop()
    {
        var outline = _outline;
        _outline = null;
        if (outline?.IsVisible == true) outline.Close();
    }

    private void Play(Rect from, Rect to, int milliseconds)
    {
        Stop();
        if (!Enabled || from.IsEmpty || to.IsEmpty || _window.Dispatcher.HasShutdownStarted) return;
        var bounds = Rect.Union(from, to);
        if (bounds.Width < 2 || bounds.Height < 2) return;
        var stroke = new Border { BorderBrush = (_window.TryFindResource("IndeksBlue") as Brush) ?? Brushes.RoyalBlue, BorderThickness = new Thickness(1.5) };
        var canvas = new Canvas { IsHitTestVisible = false, Background = null };
        canvas.Children.Add(stroke);
        var outline = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false,
            IsHitTestVisible = false, Focusable = false, Topmost = true,
            Left = 0, Top = 0, Width = 1, Height = 1, Content = canvas
        };
        _outline = outline;
        void PreferenceChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (Enabled) return;
            outline.Dispatcher.BeginInvoke(() => { if (_outline == outline) Stop(); });
        }
        SystemParameters.StaticPropertyChanged += PreferenceChanged;
        outline.Closed += (_, _) => SystemParameters.StaticPropertyChanged -= PreferenceChanged;
        var hwnd = new WindowInteropHelper(outline).EnsureHandle();
        // Only this short-lived decorative HWND is transparent to input.
        SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x08000000 | 0x20 | 0x80);
        outline.Show();
        SetWindowPos(hwnd, new IntPtr(-1), (int)Math.Floor(bounds.X), (int)Math.Floor(bounds.Y),
            (int)Math.Ceiling(bounds.Width + 2), (int)Math.Ceiling(bounds.Height + 2), 0x0010);
        var dpi = VisualTreeHelper.GetDpi(outline);
        DoubleAnimation Travel(double a, double b) => new(a, b, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var x = Travel((from.Left - bounds.Left) / dpi.DpiScaleX, (to.Left - bounds.Left) / dpi.DpiScaleX);
        x.Completed += (_, _) => { if (_outline == outline) Stop(); };
        stroke.BeginAnimation(Canvas.LeftProperty, x);
        stroke.BeginAnimation(Canvas.TopProperty, Travel((from.Top - bounds.Top) / dpi.DpiScaleY, (to.Top - bounds.Top) / dpi.DpiScaleY));
        stroke.BeginAnimation(FrameworkElement.WidthProperty, Travel(from.Width / dpi.DpiScaleX, to.Width / dpi.DpiScaleX));
        stroke.BeginAnimation(FrameworkElement.HeightProperty, Travel(from.Height / dpi.DpiScaleY, to.Height / dpi.DpiScaleY));
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public NativeRect Screen, Work; public int Flags; }
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll", EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint="SetWindowLongW")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
}
