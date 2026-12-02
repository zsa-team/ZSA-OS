using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class AlarmWindow : Window
{
    private readonly string _violationType;
    private readonly string _targetName;
    private readonly int _penaltyPoints;
    private readonly int _strikes;
    private readonly int _maxStrikes;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly Action<string> _onOpenApp;
    private readonly Action<string> _onPlaySound;
    private readonly string? _officialUninstallCommand;
    private readonly Action? _onEmergencyExit;
    private readonly string _caseNumber;
    private readonly string _timestampText;

    private bool _allowClose;

    public AlarmWindow(
        string violationType,
        string targetName,
        int penaltyPoints,
        int strikes,
        int maxStrikes,
        Func<ZsaStateSnapshot> getSnapshot,
        Action<string> onOpenApp,
        Action<string> onPlaySound,
        string? officialUninstallCommand = null,
        Action? onEmergencyExit = null)
    {
        InitializeComponent();
        _violationType = violationType;
        _targetName = targetName;
        _penaltyPoints = penaltyPoints;
        _strikes = strikes;
        _maxStrikes = maxStrikes;
        _getSnapshot = getSnapshot;
        _onOpenApp = onOpenApp;
        _onPlaySound = onPlaySound;
        _officialUninstallCommand = officialUninstallCommand;
        _onEmergencyExit = onEmergencyExit;

        var now = DateTime.Now;
        _caseNumber = $"ZSA/603/{now:yyyy}/{Math.Abs(now.Ticks % 9000) + 1000}";
        _timestampText = now.ToString("dd.MM.yyyy HH:mm");

        if (!string.IsNullOrWhiteSpace(_officialUninstallCommand))
        {
            UninstallInfoText.Text = $"Wykryto niedozwoloną aplikację Torrent ({_targetName}). Możesz uruchomić oficjalny deinstalator Windows:";
            UninstallActionBar.Visibility = Visibility.Visible;
        }

        // Fit comfortably inside the monitor work area without clipping (920x700 clamped to WorkArea * 0.92)
        var workArea = SystemParameters.WorkArea;
        if (workArea.Width > 200 && workArea.Height > 200)
        {
            double maxW = Math.Max(MinWidth, workArea.Width * 0.92);
            double maxH = Math.Max(MinHeight, workArea.Height * 0.92);
            Width = Math.Min(920, maxW);
            Height = Math.Min(700, maxH);
        }

        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose);

        Loaded += async (_, _) => await InitWebViewAsync();
        Closing += OnWindowClosing;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "alarm/index.html",
                HandleMessage,
                transparentBackground: false,
                onNavigationCompleted: PushAlarmInit);
        }
        catch
        {
            ForceClose();
        }
    }

    private void PushAlarmInit()
    {
        var snapshot = _getSnapshot();
        string className = string.IsNullOrWhiteSpace(snapshot.Librus.ClassName)
            ? "Nieprzypisana"
            : snapshot.Librus.ClassName;

        var recentSins = snapshot.RemarksLog
            .Where(r => r.DeltaPoints < 0 ||
                        string.Equals(r.Type, "uwaga", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(r.Type, "kontrakt", StringComparison.OrdinalIgnoreCase))
            .Take(6)
            .Select(r => new
            {
                timestamp = r.Timestamp.ToLocalTime().ToString("dd.MM HH:mm"),
                title = r.Title,
                deltaPoints = r.DeltaPoints,
                type = r.Type
            })
            .ToList();

        WebViewHostHelper.PostMessage(WebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot));
        WebViewHostHelper.PostMessage(WebView, "alarm_init", new
        {
            violationType = _violationType,
            targetName = _targetName,
            penaltyPoints = _penaltyPoints,
            strikes = _strikes,
            maxStrikes = _maxStrikes,
            redemptionQuest = snapshot.RedemptionQuest,
            userName = snapshot.UserName,
            className,
            caseNumber = _caseNumber,
            timestamp = _timestampText,
            recentSins,
            hasOfficialUninstall = !string.IsNullOrWhiteSpace(_officialUninstallCommand)
        });
    }

    private void OfficialUninstall_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_officialUninstallCommand)) return;

        try
        {
            var (exe, args) = SplitCommandLine(_officialUninstallCommand);
            if (!string.IsNullOrWhiteSpace(exe))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = args,
                    UseShellExecute = true
                });
                ZsaLogger.LogInfo("AlarmWindow", $"Uruchomiono oficjalny deinstalator Windows dla '{_targetName}'.");
                BtnOfficialUninstall.IsEnabled = false;
                BtnOfficialUninstall.Content = "Uruchomiono deinstalator Windows";
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AlarmWindow", $"Nie udało się uruchomić oficjalnego deinstalatora '{_officialUninstallCommand}'.", ex);
        }
    }

    private static (string Exe, string Args) SplitCommandLine(string cmdLine)
    {
        var trimmed = cmdLine.Trim();
        if (trimmed.StartsWith('"'))
        {
            int endQuote = trimmed.IndexOf('"', 1);
            if (endQuote > 1)
            {
                return (trimmed[1..endQuote], trimmed[(endQuote + 1)..].Trim());
            }
        }

        int firstSpace = trimmed.IndexOf(' ');
        if (firstSpace > 0)
        {
            return (trimmed[..firstSpace], trimmed[(firstSpace + 1)..].Trim());
        }

        return (trimmed, string.Empty);
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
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

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
        }
    }

    private void HandleMessage(BridgeIncomingMessage msg)
    {
        switch (msg.Type)
        {
            case "get_state":
                PushAlarmInit();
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
                ForceClose();
                break;

            case "alarm_dismiss":
            case "close_window":
                ForceClose();
                break;
        }
    }
}
