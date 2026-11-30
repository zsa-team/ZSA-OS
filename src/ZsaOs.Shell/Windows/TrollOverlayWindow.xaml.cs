using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class TrollOverlayWindow : Window
{
    private readonly string _trollId;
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

    private bool _finished;
    private bool _allowClose;

    public string TrollId => _trollId;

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
        _durationSeconds = Math.Clamp(durationSeconds, 5, 600);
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
        if (string.Equals(_trollId, "fps_1", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    ShellWin32.SetWindowDisplayAffinity(hwnd, ShellWin32.WDA_EXCLUDEFROMCAPTURE);
                }
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("TrollOverlay", "SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE) nie powiodło się.", ex);
            }
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _safetyTimer.Start();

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

    public void PushFrame(string screenshotDataUrl)
    {
        if (_finished || string.IsNullOrWhiteSpace(screenshotDataUrl)) return;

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
        Close();
        _onCompleted(_trollId);
    }

    public void ForceClose()
    {
        if (_finished) return;
        _finished = true;
        _allowClose = true;
        _safetyTimer.Stop();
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
        try { TrollWebView.Dispose(); } catch { }
    }
}
