using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public sealed record BsodLaunchOptions(
    string Mode = "orange",
    string Version = ZsaVersionInfo.AppVersion,
    bool RealWindowsReboot = false,
    string ChangelogTitle = "",
    string StopCode = "ZSA_CRITICAL_BRAK_KAWY_I_NAUKI",
    string FaultModule = "inf03_wiedza_praktyczna.sys");

public partial class BsodWindow : Window
{
    private readonly BsodLaunchOptions _options;
    private readonly Action<string> _onPlaySound;
    private readonly Action<bool>? _onRebootReady;
    private readonly Action? _onEmergencyExit;
    private readonly bool _isUpdateRebootMode;

    private bool _allowClose;
    private bool _rebootHandled;

    public BsodWindow(
        Action<string> onPlaySound,
        BsodLaunchOptions? options = null,
        Action<bool>? onRebootReady = null,
        Action? onEmergencyExit = null)
    {
        InitializeComponent();
        _options = options ?? new BsodLaunchOptions();
        _onPlaySound = onPlaySound;
        _onRebootReady = onRebootReady;
        _onEmergencyExit = onEmergencyExit;
        _isUpdateRebootMode = string.Equals(_options.Mode, "update_reboot", StringComparison.OrdinalIgnoreCase);

        if (_isUpdateRebootMode)
        {
            Background = new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD7));
        }

        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose);

        PreviewKeyDown += (_, e) =>
        {
            var actualKey = e.Key == Key.System ? e.SystemKey : e.Key;
            if (actualKey == Key.W &&
                (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt)) ==
                (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt))
            {
                e.Handled = true;
                _onEmergencyExit?.Invoke();
                ForceClose();
                return;
            }

            if (!_isUpdateRebootMode && actualKey == Key.Escape)
            {
                ForceClose();
            }
        };

        Closing += OnWindowClosing;
        Loaded += async (_, _) => await InitWebViewAsync();
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "bsod/index.html",
                HandleMessage,
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    WebViewHostHelper.PostMessage(WebView, "bsod_init", new
                    {
                        mode = _options.Mode,
                        version = _options.Version,
                        realWindowsReboot = _options.RealWindowsReboot,
                        changelogTitle = _options.ChangelogTitle,
                        stopCode = _options.StopCode,
                        faultModule = _options.FaultModule
                    });
                });
        }
        catch
        {
            ForceClose();
        }
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_isUpdateRebootMode && !_allowClose)
        {
            e.Cancel = true;
        }
    }

    private void HandleMessage(BridgeIncomingMessage msg)
    {
        switch (msg.Type)
        {
            case "play_sound":
                _onPlaySound(WebViewHostHelper.GetString(msg.Payload, "name"));
                break;

            case "bsod_reboot_ready":
                if (!_rebootHandled)
                {
                    _rebootHandled = true;
                    bool realReboot = WebViewHostHelper.GetBool(msg.Payload, "realReboot", _options.RealWindowsReboot);
                    _onRebootReady?.Invoke(realReboot);
                }
                ForceClose();
                break;

            case "open_app":
                if (string.Equals(WebViewHostHelper.GetString(msg.Payload, "app"), "emergency_exit", StringComparison.OrdinalIgnoreCase))
                {
                    _onEmergencyExit?.Invoke();
                    ForceClose();
                }
                break;

            case "bsod_dismiss":
            case "close_window":
                if (!_isUpdateRebootMode || _allowClose)
                {
                    ForceClose();
                }
                break;
        }
    }
}
