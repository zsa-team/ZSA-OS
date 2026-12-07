using System.Windows;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public partial class UsbShareWindow : Window
{
    private readonly string _driveLetter;
    private readonly string _volumeLabel;
    private readonly double _freeSpaceGb;
    private readonly UsbShareService _usbShareService;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly Action<string> _onShareCompleted;
    private readonly Action<string> _onPlaySound;

    private CancellationTokenSource? _copyCts;
    private bool _isCopying;

    public UsbShareWindow(
        string driveLetter,
        string volumeLabel,
        double freeSpaceGb,
        UsbShareService usbShareService,
        Func<ZsaStateSnapshot> getSnapshot,
        Action<string> onShareCompleted,
        Action<string> onPlaySound)
    {
        InitializeComponent();
        _driveLetter = driveLetter;
        _volumeLabel = volumeLabel;
        _freeSpaceGb = freeSpaceGb;
        _usbShareService = usbShareService;
        _getSnapshot = getSnapshot;
        _onShareCompleted = onShareCompleted;
        _onPlaySound = onPlaySound;

        Loaded += async (_, _) => await InitWebViewAsync();
        Closed += (_, _) =>
        {
            _copyCts?.Cancel();
            _copyCts?.Dispose();
            _copyCts = null;
        };
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "usb/index.html",
                HandleMessage,
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    PushUsbInit();
                    WebViewHostHelper.ForceBringToFront(this);
                });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("UsbShareWindow", "Błąd inicjalizacji WebView2 dla okna udostępniania USB.", ex);
            Close();
        }
    }

    private void PushUsbInit()
    {
        var snapshot = _getSnapshot();
        WebViewHostHelper.PostMessage(WebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot));
        WebViewHostHelper.PostMessage(WebView, "usb_init", new
        {
            driveLetter = _driveLetter,
            volumeLabel = _volumeLabel,
            freeSpaceGb = _freeSpaceGb
        });
    }

    private void HandleMessage(BridgeIncomingMessage msg)
    {
        switch (msg.Type)
        {
            case "get_state":
                PushUsbInit();
                break;

            case "play_sound":
                _onPlaySound(WebViewHostHelper.GetString(msg.Payload, "name"));
                break;

            case "usb_share_confirm":
            {
                var requestedDrive = WebViewHostHelper.GetString(msg.Payload, "driveLetter", _driveLetter);
                _ = ExecuteConfirmedCopyAsync(string.IsNullOrWhiteSpace(requestedDrive) ? _driveLetter : requestedDrive);
                break;
            }

            case "usb_share_decline":
                ZsaLogger.LogInfo("UsbShareWindow", $"Użytkownik zrezygnował z kopiowania ZSA OS 9.4.2 na nośnik {_driveLetter}.");
                Close();
                break;

            case "close_window":
                Close();
                break;
        }
    }

    private async Task ExecuteConfirmedCopyAsync(string targetDrive)
    {
        if (_isCopying) return;
        _isCopying = true;
        _copyCts = new CancellationTokenSource();

        try
        {
            var progress = new Progress<(int percent, string status)>(update =>
            {
                WebViewHostHelper.PostMessage(WebView, "usb_share_progress", new
                {
                    percent = update.percent,
                    status = update.status
                });
            });

            var result = await _usbShareService.CreateInstallerOnUsbAsync(targetDrive, progress, _copyCts.Token);

            WebViewHostHelper.PostMessage(WebView, "usb_share_done", new
            {
                success = result.Success,
                message = result.Message,
                targetFolder = result.TargetFolder
            });

            if (result.Success)
            {
                _onShareCompleted(targetDrive);
            }
            else
            {
                _onPlaySound("fail");
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("UsbShareWindow", "Nieoczekiwany błąd podczas kopiowania na USB.", ex);
            WebViewHostHelper.PostMessage(WebView, "usb_share_done", new
            {
                success = false,
                message = $"Błąd zapisu na USB: {ex.Message}",
                targetFolder = string.Empty
            });
            _onPlaySound("fail");
        }
        finally
        {
            _isCopying = false;
        }
    }
}
