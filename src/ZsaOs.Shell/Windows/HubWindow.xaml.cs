using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class HubWindow : Window
{
    private static readonly Dictionary<string, string> TabTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["market"] = "ZSA Market & Premium 8.0",
        ["trolling"] = "Centrum Trollingu 8.0",
        ["explorer"] = "ZSA Eksplorator Plików",
        ["taskmgr"] = "ZSA Menedżer Zadań",
        ["games"] = "Gry ZSA",
        ["legitymacja"] = "mZSA Legitymacja Ucznia",
        ["plan"] = "Plan Lekcji i Librus",
        ["terminarz"] = "Terminarz Sprawdzianów i Kartkówek",
        ["dziennik"] = "Dziennik ZSA",
        ["quest"] = "Kwest Odblokowania AI/Gry",
        ["wymowki"] = "Generator Wymówek ZSA",
        ["fiszki"] = "INF.03 Fiszkownik 3D",
        ["kalkulator"] = "Kalkulator ZSA",
        ["codepad"] = "ZSA CodePad (Notatnik INF.03)",
        ["ruletka"] = "Koło Fortuny ZSA",
        ["radio"] = "ZSA Radio i Soundboard",
        ["terminal"] = "ZSA Terminal (zsa-sh)",
        ["profil"] = "Profil (Konto ZSA OS)",
        ["ustawienia"] = "Ustawienia ZSA OS 9.0"
    };

    private readonly Action<BridgeIncomingMessage> _onBridgeMessage;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private string _pendingTab = "market";
    private bool _ready;
    private bool _initializing;
    private bool _allowClose;

    public HubWindow(Action<BridgeIncomingMessage> onBridgeMessage, Func<ZsaStateSnapshot> getSnapshot)
    {
        InitializeComponent();
        _onBridgeMessage = onBridgeMessage;
        _getSnapshot = getSnapshot;

        // Block ALT+F4 on Free plan; X button sets _allowClose = true and closes normally!
        WindowLockHelper.AttachAltF4Blocker(
            this,
            allowCloseCheck: () => _allowClose || _getSnapshot().IsPremium,
            onAltF4Blocked: () => PushToast(WindowLockHelper.DefaultBlockedToastMessage, "lock"));

        Closing += OnWindowClosing;
        StateChanged += (_, _) => SyncMaximizeVisuals();
        Loaded += async (_, _) => await InitWebViewAsync();
    }

    private async Task InitWebViewAsync()
    {
        if (_initializing || _ready) return;
        _initializing = true;

        LoadingOverlay.Visibility = Visibility.Visible;
        ErrorOverlay.Visibility = Visibility.Collapsed;
        TxtLoadingStatus.Text = "Ładowanie aplikacji ZSA OS 8.0...";

        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "hub/index.html",
                msg =>
                {
                    if (string.Equals(msg.Type, "close_window", StringComparison.OrdinalIgnoreCase))
                    {
                        ForceClose();
                        return;
                    }
                    _onBridgeMessage(msg);
                },
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    _ready = true;
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    ErrorOverlay.Visibility = Visibility.Collapsed;

                    var snapshot = _getSnapshot();
                    ApplyThemeChrome(snapshot);
                    PushState(snapshot);
                    WebViewHostHelper.PostMessage(WebView, "hub_open_tab", new { tab = _pendingTab });
                    ZsaLogger.LogInfo("HubWindow", $"Załadowano HubWindow (aktywna zakładka: {_pendingTab}).");
                });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("HubWindow", "Błąd inicjalizacji WebView2 w HubWindow.", ex);
            LoadingOverlay.Visibility = Visibility.Collapsed;
            ErrorOverlay.Visibility = Visibility.Visible;
            TxtErrorDetails.Text = $"Nie udało się uruchomić środowiska WebView2: {ex.Message}\nSprawdź instalację Microsoft Edge WebView2 Runtime lub kliknij „Spróbuj ponownie”.";
        }
        finally
        {
            _initializing = false;
        }
    }

    public void OpenTab(string tab)
    {
        string normalized = NormalizeTab(tab);
        _pendingTab = normalized;
        UpdateTitleForTab(normalized);

        if (_ready)
        {
            WebViewHostHelper.PostMessage(WebView, "hub_open_tab", new { tab = _pendingTab });
        }

        WebViewHostHelper.ForceBringToFront(this);
    }

    public void PushState(ZsaStateSnapshot snapshot)
    {
        ApplyThemeChrome(snapshot);
        if (!_ready) return;
        WebViewHostHelper.PostMessage(WebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot));
    }

    public void PushWheelResult(FortuneWheelResult result)
    {
        if (!_ready) return;
        WebViewHostHelper.PostMessage(WebView, "wheel_result", result);
    }

    public void PushExplorerDirData(object payload)
    {
        if (!_ready) return;
        WebViewHostHelper.PostMessage(WebView, "explorer_dir_data", payload);
    }

    public void PushTaskMgrStats(object payload)
    {
        if (!_ready) return;
        WebViewHostHelper.PostMessage(WebView, "taskmgr_stats", payload);
    }

    public void PushSubscriptionResult(bool success, string message)
    {
        if (!_ready) return;
        WebViewHostHelper.PostMessage(WebView, "subscription_result", new { success, message });
    }

    public void PushLicenseResult(bool success, string message)
    {
        if (!_ready) return;
        WebViewHostHelper.PostMessage(WebView, "license_result", new { success, message });
    }

    public void PushTrollResult(bool success, string message)
    {
        if (!_ready) return;
        WebViewHostHelper.PostMessage(WebView, "troll_result", new { success, message });
    }

    public void PushProfile2FaSetupResult(bool success, string? otpAuthUri, string? secret, List<string>? recoveryCodes, string message)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "profile_2fa_setup_result", new
            {
                success,
                otpAuthUri = otpAuthUri ?? string.Empty,
                secret = secret ?? string.Empty,
                recoveryCodes = recoveryCodes ?? new List<string>(),
                message
            }));
    }

    public void PushProfile2FaResult(bool success, bool enabled, string message)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "profile_2fa_result", new { success, enabled, message }));
    }

    public void PushProfileSyncResult(bool success, string message)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "profile_sync_result", new { success, message }));
    }

    public void PushToast(string message, string icon = "info")
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "toast", new { message, icon }));
    }

    private static string NormalizeTab(string? tab)
    {
        if (string.IsNullOrWhiteSpace(tab)) return "market";
        var key = tab.Trim().ToLowerInvariant();
        return TabTitles.ContainsKey(key) ? key : "market";
    }

    private void UpdateTitleForTab(string tab)
    {
        var label = TabTitles.TryGetValue(tab, out var friendly) ? friendly : "Centrum Aplikacji";
        TxtWindowTitle.Text = $"Centrum Aplikacji \u2022 {label}";
        Title = $"ZSA OS 8.0 \u2014 {label}";
    }

    private void ApplyThemeChrome(ZsaStateSnapshot snapshot)
    {
        if (string.Equals(snapshot.ActiveTheme, "gold", StringComparison.OrdinalIgnoreCase) && snapshot.IsPremium)
        {
            OuterFrame.BorderBrush = new SolidColorBrush(Color.FromRgb(0x6B, 0x53, 0x1A));
            TitleBarBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x4A, 0x3C, 0x1A));
        }
        else if (string.Equals(snapshot.ActiveTheme, "matrix", StringComparison.OrdinalIgnoreCase))
        {
            OuterFrame.BorderBrush = new SolidColorBrush(Color.FromRgb(0x16, 0x4E, 0x2B));
            TitleBarBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x14, 0x3D, 0x23));
        }
        else
        {
            OuterFrame.BorderBrush = new SolidColorBrush(Color.FromRgb(0x23, 0x2D, 0x42));
            TitleBarBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x23, 0x2D, 0x42));
        }
    }

    private void SyncMaximizeVisuals()
    {
        if (WindowState == WindowState.Maximized)
        {
            OuterFrame.Padding = new Thickness(7);
            MaximizeIconPath.Data = (Geometry)FindResource("IconRestore");
            BtnMaximize.ToolTip = "Przywróć rozmiar";
        }
        else
        {
            OuterFrame.Padding = new Thickness(0);
            MaximizeIconPath.Data = (Geometry)FindResource("IconMaximize");
            BtnMaximize.ToolTip = "Maksymalizuj";
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        ForceClose();
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose && !_getSnapshot().IsPremium)
        {
            e.Cancel = true;
            PushToast(WindowLockHelper.DefaultBlockedToastMessage, "lock");
        }
    }

    private async void OnRetryClick(object sender, RoutedEventArgs e)
    {
        _ready = false;
        await InitWebViewAsync();
    }

    private void OnOpenLogClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ZsaLogger.LogsDirectory);
            if (!File.Exists(ZsaLogger.LogFilePath))
            {
                ZsaLogger.LogInfo("HubWindow", "Użytkownik otworzył plik dziennika z poziomu HubWindow.");
            }

            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{ZsaLogger.LogFilePath}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("HubWindow", "Nie udało się otworzyć pliku logu.", ex);
        }
    }
}
