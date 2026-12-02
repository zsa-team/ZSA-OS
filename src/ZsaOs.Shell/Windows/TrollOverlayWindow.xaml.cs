using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class TrollOverlayWindow : Window
{
    private const long WS_EX_LAYERED = 0x00080000L;

    private readonly string _trollId;
    private readonly bool _isDesktopVisualTroll;
    private readonly int _durationSeconds;
    private readonly string _senderLabel;
    private readonly string? _screenshotDataUrl;
    private readonly string? _memeUrl;
    private readonly string? _memeTitle;
    private readonly string? _memeCaption;
    private readonly int _targetScore;
    private readonly Action<string> _onCompleted;
    private readonly Action<string, string>? _onHellScheduleSubmit;
    private readonly Action<string> _onOpenApp;
    private readonly Action<string> _onPlaySound;
    private readonly Action? _onEmergencyExit;

    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _safetyTimer;
    private DispatcherTimer? _desktopCaptureTimer;
    private DispatcherTimer? _desktopDurationTimer;
    private int _remainingDesktopSeconds;
    private int _captureInFlight;

    private bool _finished;
    private bool _allowClose;

    public string TrollId => _trollId;

    public static bool IsDesktopVisualTroll(string? trollId)
    {
        return string.Equals(trollId, "fps_1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trollId, "upside_down", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trollId, "black_mono", StringComparison.OrdinalIgnoreCase);
    }

    public TrollOverlayWindow(
        string trollId,
        int durationSeconds,
        string senderLabel,
        string? screenshotDataUrl,
        string? memeUrl,
        string? memeTitle,
        string? memeCaption,
        int targetScore,
        Action<string> onCompleted,
        Action<string, string>? onHellScheduleSubmit,
        Action<string> onOpenApp,
        Action<string> onPlaySound,
        Action? onEmergencyExit = null)
    {
        InitializeComponent();

        _trollId = string.IsNullOrWhiteSpace(trollId) ? "fps_1" : trollId.Trim();
        _isDesktopVisualTroll = IsDesktopVisualTroll(_trollId);
        _durationSeconds = Math.Clamp(durationSeconds, 5, 600);
        _remainingDesktopSeconds = _durationSeconds;
        _senderLabel = string.IsNullOrWhiteSpace(senderLabel) ? "ZSA TROLLING ENGINE" : senderLabel.Trim();
        _screenshotDataUrl = screenshotDataUrl;
        _memeUrl = memeUrl;
        _memeTitle = memeTitle;
        _memeCaption = memeCaption;
        _targetScore = Math.Clamp(targetScore, 3, 25);
        _onCompleted = onCompleted;
        _onHellScheduleSubmit = onHellScheduleSubmit;
        _onOpenApp = onOpenApp;
        _onPlaySound = onPlaySound;
        _onEmergencyExit = onEmergencyExit;

        if (_isDesktopVisualTroll)
        {
            ShowActivated = false;
            IsHitTestVisible = false;
            Background = Brushes.Black;
            TrollWebView.Visibility = Visibility.Collapsed;
            DesktopEffectImage.Visibility = Visibility.Visible;
            DesktopEffectHud.Visibility = Visibility.Visible;

            if (string.Equals(_trollId, "upside_down", StringComparison.OrdinalIgnoreCase))
            {
                DesktopEffectImage.RenderTransform = new ScaleTransform(-1.0, -1.0);
                DesktopEffectTitle.Text = "EKRAN DO GÓRY NOGAMI 180°";
            }
            else if (string.Equals(_trollId, "black_mono", StringComparison.OrdinalIgnoreCase))
            {
                DesktopEffectTitle.Text = "TRYB CZARNO-BIAŁY NOIR";
            }
            else
            {
                DesktopEffectTitle.Text = "TRYB 1 FPS";
            }

            DesktopEffectSubtitle.Text = $"{_senderLabel} • Pozostało: {_remainingDesktopSeconds}s";
        }

        _toastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2.6)
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            AltF4Toast.Visibility = Visibility.Collapsed;
        };

        // Generous safety cap so even a stalled WebView2 can never lock the screen indefinitely
        int safetySec = _trollId == "hell_schedule"
            ? Math.Max(_durationSeconds + 360, 480)
            : _durationSeconds + 45;
        _safetyTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(safetySec)
        };
        _safetyTimer.Tick += (_, _) =>
        {
            _safetyTimer.Stop();
            FinishOverlay();
        };

        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose, ShowAltF4BlockedToast);

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        if (!_isDesktopVisualTroll) return;

        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                // Make desktop visual trolls 100% click-through & non-activating so the user can use their PC normally
                long exStyle = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE);
                exStyle |= ShellWin32.WS_EX_TRANSPARENT | WS_EX_LAYERED | ShellWin32.WS_EX_NOACTIVATE | ShellWin32.WS_EX_TOOLWINDOW;
                ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE, exStyle);

                // Exclude this overlay from BitBlt screen capture on ALL 3 visual desktop modes
                ShellWin32.SetWindowDisplayAffinity(hwnd, ShellWin32.WDA_EXCLUDEFROMCAPTURE);
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("TrollOverlay", $"Konfiguracja click-through / WDA_EXCLUDEFROMCAPTURE dla {_trollId} nie powiodła się.", ex);
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _safetyTimer.Start();

        if (_isDesktopVisualTroll)
        {
            StartNativeDesktopEffect();
            return;
        }

        try
        {
            await WebViewHostHelper.InitializeAsync(
                TrollWebView,
                "troll/index.html",
                OnBridgeMessage,
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    WebViewHostHelper.PostMessage(TrollWebView, "troll_init", new
                    {
                        trollId = _trollId,
                        durationSeconds = _durationSeconds,
                        senderLabel = _senderLabel,
                        screenshotDataUrl = _screenshotDataUrl ?? string.Empty,
                        memeUrl = _memeUrl ?? string.Empty,
                        memeTitle = _memeTitle ?? string.Empty,
                        memeCaption = _memeCaption ?? string.Empty,
                        targetScore = _targetScore
                    });
                });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("TrollOverlay", $"Nie udało się załadować nakładki trollującej ({_trollId}).", ex);
            FinishOverlay();
        }
    }

    private void StartNativeDesktopEffect()
    {
        bool isFps1 = string.Equals(_trollId, "fps_1", StringComparison.OrdinalIgnoreCase);
        bool isGrayscale = string.Equals(_trollId, "black_mono", StringComparison.OrdinalIgnoreCase);

        // Capture first frame immediately so there is zero blank flash
        TriggerAsyncDesktopCapture(isGrayscale);

        _desktopCaptureTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(isFps1 ? 1000 : 80)
        };
        _desktopCaptureTimer.Tick += (_, _) =>
        {
            if (_finished)
            {
                StopDesktopEffectTimers();
                return;
            }
            TriggerAsyncDesktopCapture(isGrayscale);
        };
        _desktopCaptureTimer.Start();

        _desktopDurationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _desktopDurationTimer.Tick += (_, _) =>
        {
            if (_finished)
            {
                StopDesktopEffectTimers();
                return;
            }

            _remainingDesktopSeconds = Math.Max(0, _remainingDesktopSeconds - 1);
            DesktopEffectSubtitle.Text = $"{_senderLabel} • Pozostało: {_remainingDesktopSeconds}s";

            if (_remainingDesktopSeconds <= 0)
            {
                FinishOverlay();
            }
        };
        _desktopDurationTimer.Start();
    }

    private void TriggerAsyncDesktopCapture(bool grayscale)
    {
        if (_finished) return;
        if (Interlocked.CompareExchange(ref _captureInFlight, 1, 0) != 0) return;

        _ = Task.Run(() =>
        {
            try
            {
                var frame = CaptureDesktopBitmapSource(grayscale);
                if (frame is not null && !_finished)
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (!_finished)
                        {
                            DesktopEffectImage.Source = frame;
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("TrollOverlay", $"Błąd przechwytywania klatki dla {_trollId}.", ex);
            }
            finally
            {
                Interlocked.Exchange(ref _captureInFlight, 0);
            }
        });
    }

    private static BitmapSource? CaptureDesktopBitmapSource(bool grayscale)
    {
        int width = ShellWin32.GetSystemMetrics(ShellWin32.SM_CXSCREEN);
        int height = ShellWin32.GetSystemMetrics(ShellWin32.SM_CYSCREEN);
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        IntPtr screenDc = IntPtr.Zero;
        IntPtr memDc = IntPtr.Zero;
        IntPtr hBitmap = IntPtr.Zero;
        IntPtr oldObj = IntPtr.Zero;

        try
        {
            screenDc = ShellWin32.GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero) return null;

            memDc = ShellWin32.CreateCompatibleDC(screenDc);
            if (memDc == IntPtr.Zero) return null;

            hBitmap = ShellWin32.CreateCompatibleBitmap(screenDc, width, height);
            if (hBitmap == IntPtr.Zero) return null;

            oldObj = ShellWin32.SelectObject(memDc, hBitmap);
            if (!ShellWin32.BitBlt(memDc, 0, 0, width, height, screenDc, 0, 0, ShellWin32.SRCCOPY))
            {
                return null;
            }

            BitmapSource raw = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());

            if (grayscale)
            {
                var gray = new FormatConvertedBitmap(raw, PixelFormats.Gray8, null, 0);
                gray.Freeze();
                return gray;
            }

            raw.Freeze();
            return raw;
        }
        finally
        {
            if (oldObj != IntPtr.Zero && memDc != IntPtr.Zero)
            {
                ShellWin32.SelectObject(memDc, oldObj);
            }
            if (hBitmap != IntPtr.Zero)
            {
                ShellWin32.DeleteObject(hBitmap);
            }
            if (memDc != IntPtr.Zero)
            {
                ShellWin32.DeleteDC(memDc);
            }
            if (screenDc != IntPtr.Zero)
            {
                ShellWin32.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }

    private void StopDesktopEffectTimers()
    {
        if (_desktopCaptureTimer is not null)
        {
            _desktopCaptureTimer.Stop();
            _desktopCaptureTimer = null;
        }
        if (_desktopDurationTimer is not null)
        {
            _desktopDurationTimer.Stop();
            _desktopDurationTimer = null;
        }
    }

    public void PushFrame(string screenshotDataUrl)
    {
        if (_finished || _isDesktopVisualTroll || string.IsNullOrWhiteSpace(screenshotDataUrl)) return;

        Dispatcher.BeginInvoke(() =>
        {
            if (_finished) return;
            WebViewHostHelper.PostMessage(TrollWebView, "troll_frame", new
            {
                screenshotDataUrl
            });
        });
    }

    private void OnBridgeMessage(BridgeIncomingMessage msg)
    {
        Dispatcher.Invoke(() =>
        {
            switch (msg.Type)
            {
                case "troll_hell_schedule_submit":
                    var subject = WebViewHostHelper.GetString(msg.Payload, "subject", "Matematyka");
                    var reason = WebViewHostHelper.GetString(msg.Payload, "reason", "");
                    _onHellScheduleSubmit?.Invoke(subject, reason);
                    break;

                case "troll_completed":
                    FinishOverlay();
                    break;

                case "open_app":
                    var app = WebViewHostHelper.GetString(msg.Payload, "app", "market");
                    _onOpenApp(app);
                    break;

                case "play_sound":
                    var sound = WebViewHostHelper.GetString(msg.Payload, "sound", "bell");
                    _onPlaySound(sound);
                    break;
            }
        });
    }

    private void FinishOverlay()
    {
        if (_finished) return;
        _finished = true;
        _allowClose = true;
        _safetyTimer.Stop();
        StopDesktopEffectTimers();
        Close();
        _onCompleted(_trollId);
    }

    public void ForceClose()
    {
        if (_finished) return;
        _finished = true;
        _allowClose = true;
        _safetyTimer.Stop();
        StopDesktopEffectTimers();
        Close();
    }

    private void ShowAltF4BlockedToast()
    {
        Dispatcher.BeginInvoke(() =>
        {
            AltF4ToastText.Text = WindowLockHelper.DefaultBlockedToastMessage;
            AltF4Toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        });
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (WindowLockHelper.IsOwnerEmergencyShortcut(e))
        {
            e.Handled = true;
            _finished = true;
            _allowClose = true;
            _safetyTimer.Stop();
            StopDesktopEffectTimers();
            _onEmergencyExit?.Invoke();
            Close();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            ShowAltF4BlockedToast();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _safetyTimer.Stop();
        _toastTimer.Stop();
        StopDesktopEffectTimers();
        DesktopEffectImage.Source = null;
        try { TrollWebView.Dispose(); } catch { }
    }
}
