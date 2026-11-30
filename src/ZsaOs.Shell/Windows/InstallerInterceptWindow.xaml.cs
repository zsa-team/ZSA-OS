using System.Windows;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class InstallerInterceptWindow : Window
{
    private readonly string _targetName;
    private readonly string _processName;
    private readonly int _penaltyPoints;
    private readonly int _strikes;
    private readonly int _maxStrikes;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly Action<string> _onOpenApp;
    private readonly Action<string> _onPlaySound;

    public InstallerInterceptWindow(
        string targetName,
        string processName,
        int penaltyPoints,
        int strikes,
        int maxStrikes,
        Func<ZsaStateSnapshot> getSnapshot,
        Action<string> onOpenApp,
        Action<string> onPlaySound)
    {
        InitializeComponent();
        _targetName = targetName;
        _processName = processName;
        _penaltyPoints = penaltyPoints;
        _strikes = strikes;
        _maxStrikes = maxStrikes;
        _getSnapshot = getSnapshot;
        _onOpenApp = onOpenApp;
        _onPlaySound = onPlaySound;

        Loaded += async (_, _) => await InitWebViewAsync();
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "intercept/index.html",
                HandleMessage,
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    PushInterceptInit();
                    WebViewHostHelper.ForceBringToFront(this);
                });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("InstallerInterceptWindow", "Błąd inicjalizacji WebView2 dla okna przechwycenia instalatora.", ex);
            Close();
        }
    }

    private void PushInterceptInit()
    {
        var snapshot = _getSnapshot();
        WebViewHostHelper.PostMessage(WebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot));
        WebViewHostHelper.PostMessage(WebView, "intercept_init", new
        {
            targetName = _targetName,
            processName = _processName,
            penaltyPoints = _penaltyPoints,
            strikes = _strikes,
            maxStrikes = _maxStrikes
        });
    }

    private void HandleMessage(BridgeIncomingMessage msg)
    {
        switch (msg.Type)
        {
            case "get_state":
                PushInterceptInit();
                break;

            case "play_sound":
                _onPlaySound(WebViewHostHelper.GetString(msg.Payload, "name"));
                break;

            case "open_app":
                var app = WebViewHostHelper.GetString(msg.Payload, "app");
                if (!string.IsNullOrWhiteSpace(app))
                {
                    _onOpenApp(app);
                }
                Close();
                break;

            case "intercept_dismiss":
            case "close_window":
                Close();
                break;
        }
    }
}
