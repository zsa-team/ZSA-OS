using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ZsaOs.Core.Models;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class AdPopupWindow : Window
{
    private const double NormalSpeedPxPerSec = 148.0;
    private const double ChaosSpeedPxPerSec = 255.0;
    private const double MaxDeltaSeconds = 0.05;
    private const double MinFrameIntervalSeconds = 0.032; // ~30 FPS throttle
    private const double GlitchBurstDurationSeconds = 0.380;
    private const int HoverPauseMarginPx = 18;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_ASYNCWINDOWPOS = 0x4000;

    private readonly AdCopy _adCopy;
    private readonly int _skipSeconds;
    private readonly bool _chaosMode;
    private readonly bool _nonSkippable;
    private readonly bool _isLongExamAd;
    private readonly Action<string, int> _onSkipped;
    private readonly Action<string, int> _onEarlyCloseAttempt;
    private readonly Action<string> _onOpenApp;
    private readonly Action<string> _onPlaySound;
    private readonly Action? _onEmergencyExit;
    private readonly DateTimeOffset _spawnedAt;
    private readonly Stopwatch _stopwatch = new();
    private readonly DispatcherTimer _nativeCountdownTimer;

    private IntPtr _hwnd = IntPtr.Zero;
    private double _pxX;
    private double _pxY;
    private double _vxPxPerSec;
    private double _vyPxPerSec;
    private double _dpiScaleX = 1.0;
    private double _dpiScaleY = 1.0;
    private int _lastAppliedPxX = int.MinValue;
    private int _lastAppliedPxY = int.MinValue;
    private double _lastFrameSeconds;
    private double _lastAppliedFrameSec = -1.0;
    private double _glitchUntilSeconds = -1.0;
    private double _nextGlitchJitterSeconds;
    private int _glitchOffsetX;
    private int _glitchOffsetY;

    private bool _renderingHooked;
    private bool _isHoverPaused;
    private bool _allowClose;
    private bool _alreadyReportedSkip;

    internal double PixelX => _pxX;
    internal double PixelY => _pxY;
    internal double PixelWidth => Math.Max(1.0, (ActualWidth > 10 ? ActualWidth : Width) * _dpiScaleX);
    internal double PixelHeight => Math.Max(1.0, (ActualHeight > 10 ? ActualHeight : Height) * _dpiScaleY);
    internal double VelocityX { get => _vxPxPerSec; set => _vxPxPerSec = value; }
    internal double VelocityY { get => _vyPxPerSec; set => _vyPxPerSec = value; }
    internal bool IsHoverPaused => _isHoverPaused;
    internal Action<AdPopupWindow, double, double>? ResolveCollisionsCallback { get; set; }

    internal Rect GetDipBounds()
    {
        double w = ActualWidth > 10 ? ActualWidth : Width;
        double h = ActualHeight > 10 ? ActualHeight : Height;
        if (_hwnd != IntPtr.Zero && _dpiScaleX > 0.1 && _dpiScaleY > 0.1)
        {
            return new Rect(_pxX / _dpiScaleX, _pxY / _dpiScaleY, w, h);
        }
        return new Rect(Left, Top, w, h);
    }

    internal void SetPixelPositionClamped(double x, double y, double maxX, double maxY)
    {
        _pxX = Math.Clamp(x, 0.0, Math.Max(0.0, maxX));
        _pxY = Math.Clamp(y, 0.0, Math.Max(0.0, maxY));
    }

    public AdPopupWindow(
        AdCopy adCopy,
        int skipSeconds,
        bool chaosMode,
        Action<string, int> onSkipped,
        Action<string, int> onEarlyCloseAttempt,
        Action<string> onOpenApp,
        Action<string> onPlaySound,
        Window? ownerWindow = null,
        bool nonSkippable = false,
        bool isLongExamAd = false,
        Action? onEmergencyExit = null)
    {
        InitializeComponent();
        _adCopy = adCopy;
        _skipSeconds = Math.Max(5, skipSeconds);
        _chaosMode = chaosMode;
        _nonSkippable = nonSkippable;
        _isLongExamAd = isLongExamAd;
        _onSkipped = onSkipped;
        _onEarlyCloseAttempt = onEarlyCloseAttempt;
        _onOpenApp = onOpenApp;
        _onPlaySound = onPlaySound;
        _onEmergencyExit = onEmergencyExit;
        _spawnedAt = DateTimeOffset.Now;

        // Size to fit 100% of ad content (640x470 target) and allow roaming over the ENTIRE screen including taskbar
        double fullW = SystemParameters.PrimaryScreenWidth;
        double fullH = SystemParameters.PrimaryScreenHeight;
        Width = Math.Min(640.0, Math.Max(420.0, fullW * 0.88));
        Height = Math.Min(470.0, Math.Max(440.0, Math.Min(470.0, fullH * 0.88)));

        double maxDipX = Math.Max(10, fullW - Width - 10);
        double maxDipY = Math.Max(10, fullH - Height - 10);
        Left = Random.Shared.Next(10, Math.Max(11, (int)maxDipX));
        Top = Random.Shared.Next(10, Math.Max(11, (int)maxDipY));

        if (ownerWindow is not null && ownerWindow.IsVisible && ownerWindow.IsLoaded)
        {
            try
            {
                Owner = ownerWindow;
            }
            catch
            {
                // Ignore invalid owner state
            }
        }

        double speed = chaosMode ? ChaosSpeedPxPerSec : NormalSpeedPxPerSec;
        double angle = (Random.Shared.NextDouble() * 0.65 + 0.35) * (Math.PI / 2.0);
        double dirX = Random.Shared.Next(2) == 0 ? 1.0 : -1.0;
        double dirY = Random.Shared.Next(2) == 0 ? 1.0 : -1.0;
        _vxPxPerSec = dirX * Math.Cos(angle) * speed;
        _vyPxPerSec = dirY * Math.Sin(angle) * speed;

        _nativeCountdownTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _nativeCountdownTimer.Tick += (_, _) => CheckNonSkippableAutoFinish();

        WindowLockHelper.AttachAltF4Blocker(
            this,
            allowCloseCheck: () => _allowClose || (!_nonSkippable && RemainingSeconds() <= 0),
            onAltF4Blocked: OnAltF4Blocked);

        SourceInitialized += OnSourceInitialized;
        Loaded += async (_, _) => await InitWebViewAsync();
        Closing += OnWindowClosing;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;

        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            var m = source.CompositionTarget.TransformToDevice;
            _dpiScaleX = m.M11 > 0.1 ? m.M11 : 1.0;
            _dpiScaleY = m.M22 > 0.1 ? m.M22 : 1.0;
        }

        _pxX = Left * _dpiScaleX;
        _pxY = Top * _dpiScaleY;
        _lastAppliedPxX = (int)Math.Round(_pxX);
        _lastAppliedPxY = (int)Math.Round(_pxY);

        // Set HWND_TOPMOST ONCE here so multiple ads never fight for Z-order on every frame
        if (_hwnd != IntPtr.Zero)
        {
            ShellWin32.SetWindowPos(
                _hwnd,
                HWND_TOPMOST,
                0,
                0,
                0,
                0,
                ShellWin32.SWP_NOMOVE | ShellWin32.SWP_NOSIZE | ShellWin32.SWP_NOACTIVATE);
        }

        _stopwatch.Restart();
        _lastFrameSeconds = 0;
        _lastAppliedFrameSec = -1.0;

        if (!_renderingHooked)
        {
            _renderingHooked = true;
            CompositionTarget.Rendering += OnCompositionRendering;
        }

        _nativeCountdownTimer.Start();
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "ads/index.html",
                HandleMessage,
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    WebViewHostHelper.PostMessage(WebView, "ad_init", new
                    {
                        id = _adCopy.Id,
                        topic = _adCopy.Topic,
                        heading = _adCopy.Heading,
                        body = _adCopy.Body,
                        badge = _adCopy.Badge,
                        accent = _adCopy.Accent,
                        template = _adCopy.Template ?? string.Empty,
                        skipSeconds = _skipSeconds,
                        chaosMode = _chaosMode,
                        nonSkippable = _nonSkippable,
                        isLongExamAd = _isLongExamAd,
                        promoCode = "ZSA2026"
                    });
                });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AdPopup", "WebView2 nie załadowało reklamy — aktywny natywny pasek pomijania.", ex);
        }
    }

    private void CheckNonSkippableAutoFinish()
    {
        if (_nonSkippable && ElapsedSeconds() >= _skipSeconds + 2)
        {
            ReportSkippedAndClose();
        }
    }

    private void ReportSkippedAndClose()
    {
        if (!_alreadyReportedSkip)
        {
            _alreadyReportedSkip = true;
            _onSkipped(_adCopy.Id, Math.Max(_skipSeconds, ElapsedSeconds()));
        }
        ForceClose();
    }

    private bool IsCursorNearWindow()
    {
        if (_hwnd == IntPtr.Zero) return false;
        if (!Win32Native.GetCursorPos(out var pt)) return false;
        if (!Win32Native.GetWindowRect(_hwnd, out var rect)) return false;

        return pt.X >= rect.Left - HoverPauseMarginPx &&
               pt.X <= rect.Right + HoverPauseMarginPx &&
               pt.Y >= rect.Top - HoverPauseMarginPx &&
               pt.Y <= rect.Bottom + HoverPauseMarginPx;
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        if (!_renderingHooked || _hwnd == IntPtr.Zero || !IsVisible) return;

        double nowSec = _stopwatch.Elapsed.TotalSeconds;
        if (_lastAppliedFrameSec >= 0.0 && (nowSec - _lastAppliedFrameSec) < MinFrameIntervalSeconds)
        {
            return;
        }

        double dt = _lastFrameSeconds > 0.0
            ? Math.Min(MaxDeltaSeconds, Math.Max(0.0, nowSec - _lastFrameSeconds))
            : MinFrameIntervalSeconds;
        _lastFrameSeconds = nowSec;
        _lastAppliedFrameSec = nowSec;
        if (dt <= 0.0) return;

        int screenW = ShellWin32.GetSystemMetrics(ShellWin32.SM_CXSCREEN);
        int screenH = ShellWin32.GetSystemMetrics(ShellWin32.SM_CYSCREEN);
        if (screenW <= 0) screenW = (int)Math.Round(SystemParameters.PrimaryScreenWidth * _dpiScaleX);
        if (screenH <= 0) screenH = (int)Math.Round(SystemParameters.PrimaryScreenHeight * _dpiScaleY);

        double winW = Math.Max(1.0, (ActualWidth > 10 ? ActualWidth : Width) * _dpiScaleX);
        double winH = Math.Max(1.0, (ActualHeight > 10 ? ActualHeight : Height) * _dpiScaleY);

        // Allow roaming across the ENTIRE screen including OVER the taskbar
        double maxX = Math.Max(0.0, screenW - winW);
        double maxY = Math.Max(0.0, screenH - winH);

        int targetPxX;
        int targetPxY;

        if (nowSec < _glitchUntilSeconds)
        {
            _isHoverPaused = false;
            if (nowSec >= _nextGlitchJitterSeconds)
            {
                _nextGlitchJitterSeconds = nowSec + 0.045;
                _glitchOffsetX = Random.Shared.Next(-8, 9);
                _glitchOffsetY = Random.Shared.Next(-6, 7);
            }

            targetPxX = (int)Math.Round(Math.Clamp(_pxX + _glitchOffsetX, 0.0, maxX));
            targetPxY = (int)Math.Round(Math.Clamp(_pxY + _glitchOffsetY, 0.0, maxY));
        }
        else
        {
            // Reliable Win32 hover pause (works over WebView2 HWND airspace with +18px margin!)
            if (IsCursorNearWindow())
            {
                _isHoverPaused = true;
                return;
            }
            _isHoverPaused = false;

            double nextX = _pxX + _vxPxPerSec * dt;
            double nextY = _pxY + _vyPxPerSec * dt;

            if (nextX <= 0.0)
            {
                nextX = 0.0;
                _vxPxPerSec = Math.Abs(_vxPxPerSec);
            }
            else if (nextX >= maxX)
            {
                nextX = maxX;
                _vxPxPerSec = -Math.Abs(_vxPxPerSec);
            }

            if (nextY <= 0.0)
            {
                nextY = 0.0;
                _vyPxPerSec = Math.Abs(_vyPxPerSec);
            }
            else if (nextY >= maxY)
            {
                nextY = maxY;
                _vyPxPerSec = -Math.Abs(_vyPxPerSec);
            }

            _pxX = nextX;
            _pxY = nextY;

            ResolveCollisionsCallback?.Invoke(this, maxX, maxY);

            targetPxX = (int)Math.Round(_pxX);
            targetPxY = (int)Math.Round(_pxY);
        }

        if (targetPxX != _lastAppliedPxX || targetPxY != _lastAppliedPxY)
        {
            _lastAppliedPxX = targetPxX;
            _lastAppliedPxY = targetPxY;
            ShellWin32.SetWindowPos(
                _hwnd,
                IntPtr.Zero,
                targetPxX,
                targetPxY,
                0,
                0,
                ShellWin32.SWP_NOZORDER | ShellWin32.SWP_NOSIZE | ShellWin32.SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
        }
    }

    private void TriggerGlitchBurst()
    {
        if (!_stopwatch.IsRunning)
        {
            _stopwatch.Start();
        }
        double nowSec = _stopwatch.Elapsed.TotalSeconds;
        _glitchUntilSeconds = nowSec + GlitchBurstDurationSeconds;
        _nextGlitchJitterSeconds = nowSec;
    }

    private void OnAltF4Blocked()
    {
        int remaining = Math.Max(1, RemainingSeconds());
        Dispatcher.BeginInvoke(() =>
        {
            WebViewHostHelper.PostMessage(WebView, "ad_shake", new { remainingSeconds = remaining });
            _onEarlyCloseAttempt(_adCopy.Id, remaining);
        });
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (WindowLockHelper.IsOwnerEmergencyShortcut(e))
        {
            e.Handled = true;
            _onEmergencyExit?.Invoke();
            ForceClose();
        }
    }

    private void DetachRendering()
    {
        if (_renderingHooked)
        {
            _renderingHooked = false;
            CompositionTarget.Rendering -= OnCompositionRendering;
        }
        _nativeCountdownTimer.Stop();
        _stopwatch.Stop();
    }

    protected override void OnClosed(EventArgs e)
    {
        DetachRendering();
        try { WebView.Dispose(); } catch { }
        base.OnClosed(e);
    }

    public void ForceClose()
    {
        _allowClose = true;
        DetachRendering();
        Close();
    }

    private int ElapsedSeconds()
    {
        return Math.Max(0, (int)(DateTimeOffset.Now - _spawnedAt).TotalSeconds);
    }

    private int RemainingSeconds()
    {
        return Math.Max(0, _skipSeconds - ElapsedSeconds());
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose) return;

        int remaining = RemainingSeconds();
        if (_nonSkippable || remaining > 0)
        {
            e.Cancel = true;
            OnAltF4Blocked();
        }
    }

    private void HandleMessage(BridgeIncomingMessage msg)
    {
        switch (msg.Type)
        {
            case "play_sound":
                _onPlaySound(WebViewHostHelper.GetString(msg.Payload, "name"));
                break;

            case "ad_glitch_burst":
                TriggerGlitchBurst();
                break;

            case "ad_skipped":
                if (!_alreadyReportedSkip)
                {
                    _alreadyReportedSkip = true;
                    var id = WebViewHostHelper.GetString(msg.Payload, "id", _adCopy.Id);
                    var watched = WebViewHostHelper.GetInt(msg.Payload, "watchedSeconds", _skipSeconds);
                    _onSkipped(id, watched);
                }
                ForceClose();
                break;

            case "ad_early_close":
                var rem = WebViewHostHelper.GetInt(msg.Payload, "remainingSeconds", RemainingSeconds());
                _onEarlyCloseAttempt(_adCopy.Id, Math.Max(1, rem));
                break;

            case "open_app":
                var app = WebViewHostHelper.GetString(msg.Payload, "app");
                if (!string.IsNullOrWhiteSpace(app))
                {
                    _onOpenApp(app);
                }
                break;

            case "close_window":
                if ((!_nonSkippable && RemainingSeconds() <= 0) || _alreadyReportedSkip)
                {
                    ForceClose();
                }
                break;
        }
    }
}
