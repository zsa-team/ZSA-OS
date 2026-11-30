using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class ContractLockoutWindow : Window
{
    private readonly bool _isPreviewMode;
    private readonly bool _isSecurityContract;
    private readonly string _serialNumber;
    private readonly string _reason;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly Action<string, string?, string, bool> _onContractSigned;
    private readonly Action<string> _onPlaySound;
    private readonly Action? _onEmergencyExit;

    private bool _allowClose;
    private bool _signed;

    public bool IsSecurityContract => _isSecurityContract;

    public ContractLockoutWindow(
        bool isPreviewMode,
        string reason,
        Func<ZsaStateSnapshot> getSnapshot,
        Action<string, string?, string, bool> onContractSigned,
        Action<string> onPlaySound,
        Action? onEmergencyExit = null,
        bool isSecurityContract = false)
    {
        InitializeComponent();
        _isPreviewMode = isPreviewMode;
        _isSecurityContract = isSecurityContract;
        _reason = reason;
        _getSnapshot = getSnapshot;
        _onContractSigned = onContractSigned;
        _onPlaySound = onPlaySound;
        _onEmergencyExit = onEmergencyExit;
        _serialNumber = isSecurityContract
            ? $"ZSA-SEC-{DateTime.Now.Year}-{Random.Shared.Next(10000, 99999)}"
            : $"ZSA-{DateTime.Now.Year}-{Random.Shared.Next(10000, 99999)}";

        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose || _isPreviewMode || _signed);

        Loaded += async (_, _) => await InitWebViewAsync();
        Closing += OnWindowClosing;
        PreviewKeyDown += OnKeyDownHandler;
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "contract/index.html",
                HandleMessage,
                transparentBackground: false,
                onNavigationCompleted: PushContractInit);
        }
        catch
        {
            ForceClose();
        }
    }

    private void PushContractInit()
    {
        var snapshot = _getSnapshot();
        var recentViolations = snapshot.RemarksLog
            .Where(r => r.DeltaPoints < 0)
            .Take(3)
            .Select(r => r.Title)
            .ToList();

        var violationsSummary = recentViolations.Count > 0
            ? string.Join(" • ", recentViolations)
            : _reason;

        var polishCulture = CultureInfo.GetCultureInfo("pl-PL");
        WebViewHostHelper.PostMessage(WebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot));
        WebViewHostHelper.PostMessage(WebView, "contract_init", new
        {
            serialNumber = _serialNumber,
            userName = snapshot.UserName,
            date = DateTime.Now.ToString("d MMMM yyyy 'r.'", polishCulture),
            points = snapshot.Points,
            strikes = snapshot.ViolationStrikes,
            recentViolations = violationsSummary,
            yearlyCount = snapshot.YearlyContractStats.TotalSigned,
            isSecurityContract = _isSecurityContract
        });
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void OnKeyDownHandler(object sender, KeyEventArgs e)
    {
        if (WindowLockHelper.IsOwnerEmergencyShortcut(e))
        {
            e.Handled = true;
            _onEmergencyExit?.Invoke();
            return;
        }

        var actualKey = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_isPreviewMode && actualKey == Key.Escape)
        {
            ForceClose();
        }
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose && !_isPreviewMode && !_signed)
        {
            e.Cancel = true;
        }
    }

    private void HandleMessage(BridgeIncomingMessage msg)
    {
        switch (msg.Type)
        {
            case "get_state":
                PushContractInit();
                break;

            case "play_sound":
                _onPlaySound(WebViewHostHelper.GetString(msg.Payload, "name"));
                break;

            case "contract_signed":
                if (!_signed)
                {
                    _signed = true;
                    var serial = WebViewHostHelper.GetString(msg.Payload, "serialNumber", _serialNumber);
                    var sigBase64 = WebViewHostHelper.GetString(msg.Payload, "signaturePngBase64");
                    _onContractSigned(serial, sigBase64, _reason, _isSecurityContract);
                }
                break;

            case "open_app":
                if (string.Equals(WebViewHostHelper.GetString(msg.Payload, "app"), "emergency_exit", StringComparison.OrdinalIgnoreCase))
                {
                    _onEmergencyExit?.Invoke();
                }
                break;

            case "close_window":
                if (_signed || _isPreviewMode)
                {
                    ForceClose();
                }
                break;
        }
    }
}
