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
        ["market"] = "Market",
        ["store"] = "ZSA Store",
        ["trolling"] = "Centrum Trollingu",
        ["explorer"] = "Pliki",
        ["taskmgr"] = "ZSA Menedżer Zadań",
        ["games"] = "Gry ZSA",
        ["legitymacja"] = "mZSA Legitymacja Ucznia",
        ["plan"] = "Plan lekcji",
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
        ["profil"] = "Profil",
        ["ustawienia"] = "Ustawienia"
    };

    private readonly Action<BridgeIncomingMessage> _onBridgeMessage;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private string _pendingTab = "market";
    private string? _pendingStoreAppId;
    private bool _ready;
    private bool _initializing;
    private bool _allowClose;
    private bool _closed;

    public HubWindow(Action<BridgeIncomingMessage> onBridgeMessage, Func<ZsaStateSnapshot> getSnapshot)
    {
        InitializeComponent();
        if (ZsaEdition.IsDemoPresentation)
        {
            TxtHubBrandDemo.Visibility = Visibility.Visible;
        }
        ZsaOs.Indeks.WindowMotion.Attach(this);
        _onBridgeMessage = onBridgeMessage;
        _getSnapshot = getSnapshot;

        // Block ALT+F4 on Free plan; X button sets _allowClose = true and closes normally!
        WindowLockHelper.AttachAltF4Blocker(
            this,
            allowCloseCheck: () => _allowClose || _getSnapshot().IsPremium,
            onAltF4Blocked: () => PushToast(WindowLockHelper.DefaultBlockedToastMessage, "lock"));

        Closing += OnWindowClosing;
        Closed += (_, _) =>
        {
            _closed = true;
            _ready = false;
            WebView.Dispose();
        };
        StateChanged += (_, _) => SyncMaximizeVisuals();
        Loaded += async (_, _) => await InitWebViewAsync();
    }

    private async Task InitWebViewAsync()
    {
        if (_initializing || _ready || _closed) return;
        _initializing = true;

        LoadingOverlay.Visibility = Visibility.Visible;
        ErrorOverlay.Visibility = Visibility.Collapsed;
        TxtLoadingStatus.Text = "Otwieranie…";

        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "hub/index.html",
                msg =>
                {
                    if (_closed) return;
                    if (string.Equals(msg.Type, "close_window", StringComparison.OrdinalIgnoreCase))
                    {
                        ForceClose();
                        return;
                    }
                    if (msg.Type == "hub_tab_selected" && msg.Payload.ValueKind == System.Text.Json.JsonValueKind.Object &&
                        msg.Payload.TryGetProperty("tab", out var selected) &&
                        selected.ValueKind == System.Text.Json.JsonValueKind.String &&
                        selected.GetString() is string tab && TabTitles.ContainsKey(tab))
                    {
                        UpdateTitleForTab(tab);
                        return;
                    }
                    _onBridgeMessage(msg);
                },
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    if (_closed) return;
                    _ready = true;
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    ErrorOverlay.Visibility = Visibility.Collapsed;

                    var snapshot = _getSnapshot();
                    ApplyThemeChrome(snapshot);
                    PushState(snapshot);
                    WebViewHostHelper.PostMessage(WebView, "hub_open_tab", new { tab = _pendingTab });
                    if (!string.IsNullOrWhiteSpace(_pendingStoreAppId))
                    {
                        var appId = _pendingStoreAppId;
                        _pendingStoreAppId = null;
                        WebViewHostHelper.PostMessage(WebView, "store_open_app", new { appId });
                    }
                    ZsaLogger.LogInfo("HubWindow", $"Załadowano HubWindow (aktywna zakładka: {_pendingTab}).");
                });
        }
        catch (Exception ex)
        {
            if (_closed) return;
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

        ZsaOs.Indeks.WindowMotion.OpenFromLauncher(this);
        WebViewHostHelper.ForceBringToFront(this);
    }

    public void OpenStoreApp(string appId)
    {
        _pendingTab = "store";
        UpdateTitleForTab("store");

        if (_ready)
        {
            WebViewHostHelper.PostMessage(WebView, "hub_open_tab", new { tab = "store" });
            if (!string.IsNullOrWhiteSpace(appId))
            {
                WebViewHostHelper.PostMessage(WebView, "store_open_app", new { appId });
            }
        }
        else
        {
            _pendingStoreAppId = appId;
        }

        ZsaOs.Indeks.WindowMotion.OpenFromLauncher(this);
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
        var resolvedUri = otpAuthUri ?? string.Empty;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "profile_2fa_setup_result", new
            {
                success,
                otpAuthUri = resolvedUri,
                otpauthUrl = resolvedUri,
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

    public void PushStoreCatalogData(object payload)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "store_catalog_data", payload));
    }

    public void PushStoreInstallResult(bool success, string appId, string message)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "store_install_result", new { success, appId, message }));
    }

    public void PushStoreReviewsData(object payload)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "store_reviews_data", payload));
    }

    public void PushStoreReviewResult(bool success, string appId, string message)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "store_review_result", new { success, ok = success, appId, message }));
    }

    public void PushBlockReportResult(bool success, string message, string? reportId = null)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "block_report_result", new { success, ok = success, message, reportId = reportId ?? string.Empty }));
    }

    public void PushToast(string message, string icon = "info")
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "toast", new { message, icon }));
    }

    public void PushBridgeEvent(string type, object? payload = null)
    {
        if (!_ready || string.IsNullOrWhiteSpace(type)) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, type, payload ?? new { }));
    }

    private static string NormalizeTab(string? tab)
    {
        if (string.IsNullOrWhiteSpace(tab)) return "market";
        var key = tab.Trim().ToLowerInvariant();
        if (ZsaEdition.IsDemoPresentation && key == "trolling") return "store";
        return TabTitles.ContainsKey(key) ? key : "market";
    }

    private void UpdateTitleForTab(string tab)
    {
        var label = TabTitles.TryGetValue(tab, out var friendly) ? friendly : "Centrum Aplikacji";
        TxtWindowTitle.Text = label;
        Title = ZsaEdition.IsDemoPresentation
            ? $"{label} — ZSA OS 9.4.2 Demo"
            : $"{label} — ZSA OS";
    }

    private void ApplyThemeChrome(ZsaStateSnapshot snapshot)
    {
        ZsaOs.Indeks.IndeksPalette.Apply(this, snapshot.ActiveTheme, snapshot.IsPremium);
    }

    private void SyncMaximizeVisuals()
    {
        if (WindowState == WindowState.Maximized)
        {
            OuterFrame.Padding = new Thickness(7);

        }
        else
        {
            OuterFrame.Padding = new Thickness(0);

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
