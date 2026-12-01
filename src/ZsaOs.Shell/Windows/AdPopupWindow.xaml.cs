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
    private const double GlitchBurstDurationSeconds = 0.380;
    private const int HoverPauseMarginPx = 18;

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
    private double _glitchUntilSeconds = -1.0;
    private double _nextGlitchJitterSeconds;
    private int _glitchOffsetX;
    private int _glitchOffsetY;
    private DateTime _altF4NoticeUntilUtc = DateTime.MinValue;

    private bool _renderingHooked;
    private bool _allowClose;
    private bool _alreadyReportedSkip;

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

        // Clamp dimensions to 85% of screen work area (target 540x385)
        var workArea = SystemParameters.WorkArea;
        Width = Math.Min(540.0, Math.Max(360.0, workArea.Width * 0.85));
        Height = Math.Min(385.0, Math.Max(280.0, workArea.Height * 0.85));

        double maxDipX = Math.Max(workArea.Left + 20, workArea.Right - Width - 20);
        double maxDipY = Math.Max(workArea.Top + 20, workArea.Bottom - Height - 20);
        Left = Random.Shared.Next((int)workArea.Left + 10, Math.Max((int)workArea.Left + 11, (int)maxDipX));
        Top = Random.Shared.Next((int)workArea.Top + 10, Math.Max((int)workArea.Top + 11, (int)maxDipY));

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

        if (_nonSkippable)
        {
            NativeSkipButton.Visibility = Visibility.Collapsed;
            NativeTopStatus.Text = "REKLAMA OBOWIĄZKOWA (BEZ POMIJANIA) • ZSA OS 9.0.1";
        }
        else if (_isLongExamAd)
        {
            NativeTopStatus.Text = "REKLAMA EGZAMINACYJNA (POMINIĘCIE PYTANIA) • ZSA OS 9.0.1";
        }

        double speed = chaosMode ? ChaosSpeedPxPerSec : NormalSpeedPxPerSec;
        double angle = (Random.Shared.NextDouble() * 0.65 + 0.35) * (Math.PI / 2.0);
        double dirX = Random.Shared.Next(2) == 0 ? 1.0 : -1.0;
        double dirY = Random.Shared.Next(2) == 0 ? 1.0 : -1.0;
        _vxPxPerSec = dirX * Math.Cos(angle) * speed;
        _vyPxPerSec = dirY * Math.Sin(angle) * speed;

        _nativeCountdownTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _nativeCountdownTimer.Tick += (_, _) => UpdateNativeTopBar();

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

        _stopwatch.Restart();
        _lastFrameSeconds = 0;

        if (!_renderingHooked)
        {
            _renderingHooked = true;
            CompositionTarget.Rendering += OnCompositionRendering;
        }

        UpdateNativeTopBar();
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

    private void UpdateNativeTopBar()
    {
        int rem = RemainingSeconds();

        if (DateTime.UtcNow > _altF4NoticeUntilUtc)
        {
            NativeTopStatus.Text = _nonSkippable
                ? "REKLAMA OBOWIĄZKOWA (BEZ POMIJANIA) • ZSA OS 9.0.1"
                : (_isLongExamAd
                    ? "REKLAMA EGZAMINACYJNA (POMINIĘCIE PYTANIA) • ZSA OS 9.0.1"
                    : "ZSA ADS 9.0.1 • KURSOR ZATRZYMUJE OKNO");
        }

        if (_nonSkippable)
        {
            NativeTimerLabel.Text = rem > 0 ? $"POZOSTAŁO {rem}s" : "KOŃCZENIE...";
            NativeSkipButton.Visibility = Visibility.Collapsed;

            // Fallback auto-finish 2 seconds after timer hits 0 if WebView2 lags
            if (ElapsedSeconds() >= _skipSeconds + 2)
            {
                ReportSkippedAndClose();
            }
            return;
        }

        NativeSkipButton.Visibility = Visibility.Visible;
        if (rem > 0)
        {
            NativeTimerLabel.Text = $"{rem}s";
            NativeSkipButton.IsEnabled = false;
            NativeSkipButton.Content = $"Pomiń ({rem}s)";
        }
        else
        {
            NativeTimerLabel.Text = "GOTOWE";
            NativeSkipButton.IsEnabled = true;
            NativeSkipButton.Content = "Pomiń reklamę";
        }
    }

    private void NativeSkipButton_Click(object sender, RoutedEventArgs e)
    {
        if (_nonSkippable || RemainingSeconds() > 0)
        {
            OnAltF4Blocked();
            return;
        }

        ReportSkippedAndClose();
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
        double dt = Math.Min(MaxDeltaSeconds, Math.Max(0.0, nowSec - _lastFrameSeconds));
        _lastFrameSeconds = nowSec;
        if (dt <= 0.0) return;

        int screenW = ShellWin32.GetSystemMetrics(ShellWin32.SM_CXSCREEN);
        int screenH = ShellWin32.GetSystemMetrics(ShellWin32.SM_CYSCREEN);
        if (screenW <= 0) screenW = (int)Math.Round(SystemParameters.PrimaryScreenWidth * _dpiScaleX);
        if (screenH <= 0) screenH = (int)Math.Round(SystemParameters.PrimaryScreenHeight * _dpiScaleY);

        double winW = Math.Max(1.0, (ActualWidth > 10 ? ActualWidth : Width) * _dpiScaleX);
        double winH = Math.Max(1.0, (ActualHeight > 10 ? ActualHeight : Height) * _dpiScaleY);
        double taskbarReservePx = 54.0 * _dpiScaleY;

        double maxX = Math.Max(0.0, screenW - winW);
        double maxY = Math.Max(0.0, screenH - winH - taskbarReservePx);

        int targetPxX;
        int targetPxY;

        if (nowSec < _glitchUntilSeconds)
        {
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
                return;
            }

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
                ShellWin32.SWP_NOSIZE | ShellWin32.SWP_NOZORDER | ShellWin32.SWP_NOACTIVATE);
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
            NativeTopStatus.Text = WindowLockHelper.DefaultBlockedToastMessage;
            _altF4NoticeUntilUtc = DateTime.UtcNow.AddSeconds(2.5);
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
