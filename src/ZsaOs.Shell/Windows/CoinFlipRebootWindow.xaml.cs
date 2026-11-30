using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class CoinFlipRebootWindow : Window
{
    private readonly bool _doubleFlip;
    private readonly bool? _forceOutcome;
    private readonly Action<bool> _onResult;
    private readonly Action<string> _onOpenApp;
    private readonly Action<string> _onPlaySound;
    private readonly Action? _onEmergencyExit;

    private readonly DispatcherTimer _safetyTimer;
    private readonly DispatcherTimer _toastTimer;

    private bool _finished;
    private bool _allowClose;

    public CoinFlipRebootWindow(
        bool doubleFlip,
        bool? forceOutcome,
        Action<bool> onResult,
        Action<string> onOpenApp,
        Action<string> onPlaySound,
        Action? onEmergencyExit = null)
    {
        InitializeComponent();

        _doubleFlip = doubleFlip;
        _forceOutcome = forceOutcome;
        _onResult = onResult;
        _onOpenApp = onOpenApp;
        _onPlaySound = onPlaySound;
        _onEmergencyExit = onEmergencyExit;

        _safetyTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(doubleFlip ? 18 : 12)
        };
        _safetyTimer.Tick += (_, _) =>
        {
            _safetyTimer.Stop();
            CompleteWithResult(false);
        };

        _toastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2.6)
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            AltF4Toast.Visibility = Visibility.Collapsed;
        };

        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose, ShowAltF4BlockedToast);

        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _safetyTimer.Start();

        try
        {
            await WebViewHostHelper.InitializeAsync(
                CoinFlipWebView,
                "coinflip/index.html",
                OnBridgeMessage,
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    WebViewHostHelper.PostMessage(CoinFlipWebView, "coinflip_init", new
                    {
                        doubleFlip = _doubleFlip,
                        forceOutcome = _forceOutcome
                    });
                });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("CoinFlip", "Nie udało się uruchomić okna losowania restartu.", ex);
            CompleteWithResult(false);
        }
    }

    private void OnBridgeMessage(BridgeIncomingMessage msg)
    {
        Dispatcher.Invoke(() =>
        {
            switch (msg.Type)
            {
                case "coinflip_result":
                    bool willReboot = WebViewHostHelper.GetBool(msg.Payload, "willReboot", false);
                    CompleteWithResult(willReboot);
                    break;

                case "open_app":
                    var app = WebViewHostHelper.GetString(msg.Payload, "app", "market");
                    _onOpenApp(app);
                    break;

                case "play_sound":
                    var sound = WebViewHostHelper.GetString(msg.Payload, "name");
                    if (string.IsNullOrWhiteSpace(sound))
                    {
                        sound = WebViewHostHelper.GetString(msg.Payload, "sound", "bell");
                    }
                    _onPlaySound(sound);
                    break;
            }
        });
    }

    private void CompleteWithResult(bool willReboot)
    {
        if (_finished) return;
        _finished = true;
        _allowClose = true;
        _safetyTimer.Stop();
        Close();
        _onResult(willReboot);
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

    public void ForceClose()
    {
        _finished = true;
        _allowClose = true;
        _safetyTimer.Stop();
        Close();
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
        try { CoinFlipWebView.Dispose(); } catch { }
    }
}
