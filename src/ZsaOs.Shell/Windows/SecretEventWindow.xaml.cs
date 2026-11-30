using System.Windows;
using System.Windows.Input;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class SecretEventWindow : Window
{
    private readonly DesktopCaptureResult _capture;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly Action<SecretEventOutcomeRecord> _onOutcome;
    private readonly Action<string> _onPlaySound;
    private readonly Action _onEmergencyExit;

    private bool _initSent;
    private bool _allowClose;

    public SecretEventWindow(
        DesktopCaptureResult capture,
        Func<ZsaStateSnapshot> getSnapshot,
        Action<SecretEventOutcomeRecord> onOutcome,
        Action<string> onPlaySound,
        Action onEmergencyExit)
    {
        InitializeComponent();
        _capture = capture;
        _getSnapshot = getSnapshot;
        _onOutcome = onOutcome;
        _onPlaySound = onPlaySound;
        _onEmergencyExit = onEmergencyExit;

        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose);
        Closing += (_, e) =>
        {
            if (!_allowClose) e.Cancel = true;
        };

        PreviewKeyDown += (_, e) =>
        {
            if (WindowLockHelper.IsOwnerEmergencyShortcut(e))
            {
                e.Handled = true;
                _onEmergencyExit();
                ForceClose();
            }
        };

        Loaded += async (_, _) => await InitWebViewAsync();
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "event/index.html",
                HandleMessage,
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    if (!_initSent)
                    {
                        SendEventInit();
                    }
                });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("SecretEventWindow", "Nie udało się uruchomić WebView2 dla Tajnego Eventu.", ex);
            ForceClose();
        }
    }

    private void SendEventInit()
    {
        _initSent = true;
        var snapshot = _getSnapshot();
        string className = snapshot.Librus.IsConnected && !string.IsNullOrWhiteSpace(snapshot.Librus.ClassName)
            ? snapshot.Librus.ClassName
            : string.Empty;

        WebViewHostHelper.PostMessage(WebView, "event_init", new
        {
            screenshotDataUrl = _capture.DataUrl,
            userName = snapshot.UserName,
            className,
            unlockedEndings = snapshot.SecretEvent.UnlockedEndings,
            screenWidth = _capture.Width,
            screenHeight = _capture.Height,
            soundEnabled = snapshot.Settings.SoundEnabled
        });
    }

    public void PushState(ZsaStateSnapshot snapshot)
    {
        WebViewHostHelper.PostMessage(WebView, "state_update", new
        {
            userName = snapshot.UserName,
            className = snapshot.Librus.IsConnected ? snapshot.Librus.ClassName : string.Empty,
            soundEnabled = snapshot.Settings.SoundEnabled,
            unlockedSecretEndings = snapshot.SecretEvent.UnlockedEndings
        });
    }

    private void HandleMessage(BridgeIncomingMessage msg)
    {
        switch (msg.Type)
        {
            case "event_ready":
                SendEventInit();
                break;

            case "play_sound":
                _onPlaySound(WebViewHostHelper.GetString(msg.Payload, "name"));
                break;

            case "secret_event_outcome":
            {
                var outcome = new SecretEventOutcomeRecord(
                    EndingId: WebViewHostHelper.GetString(msg.Payload, "endingId"),
                    EndingTitle: WebViewHostHelper.GetString(msg.Payload, "endingTitle"),
                    ErnestDefeated: WebViewHostHelper.GetBool(msg.Payload, "ernestDefeated"),
                    AgentPDefeated: WebViewHostHelper.GetBool(msg.Payload, "agentPDefeated"),
                    WolodymyrDefeated: WebViewHostHelper.GetBool(msg.Payload, "wolodymyrDefeated"),
                    CoinsReward: WebViewHostHelper.GetInt(msg.Payload, "coinsReward"),
                    PointsReward: WebViewHostHelper.GetInt(msg.Payload, "pointsReward"),
                    PassMinutes: WebViewHostHelper.GetInt(msg.Payload, "passMinutes"),
                    UnlockMatrixTheme: WebViewHostHelper.GetBool(msg.Payload, "unlockMatrixTheme"),
                    NewsHeadline: WebViewHostHelper.GetString(msg.Payload, "newsHeadline"));

                _onOutcome(outcome);
                PushState(_getSnapshot());
                break;
            }

            case "secret_event_close":
            case "close_window":
                ForceClose();
                break;

            case "emergency_exit":
                _onEmergencyExit();
                ForceClose();
                break;

            case "open_app":
                if (string.Equals(WebViewHostHelper.GetString(msg.Payload, "app"), "emergency_exit", StringComparison.OrdinalIgnoreCase))
                {
                    _onEmergencyExit();
                    ForceClose();
                }
                break;
        }
    }
}
