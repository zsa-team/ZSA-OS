using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

public partial class ZsaBrowserWindow : Window
{
    public const string StartPageUrl = "https://zsa.local/browser/start.html";

    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly Action<string> _onOpenApp;
    private readonly Action<GuardianMatch, string> _onGuardianBlocked;
    private readonly Action? _onEmergencyExit;

    private readonly DispatcherTimer _toastTimer;
    private bool _webViewReady;
    private bool _allowClose;
    private string? _pendingUrl;

    public ZsaBrowserWindow(
        Func<ZsaStateSnapshot> getSnapshot,
        Action<string> onOpenApp,
        Action<GuardianMatch, string> onGuardianBlocked,
        Action? onEmergencyExit = null)
    {
        InitializeComponent();
        ZsaOs.Indeks.WindowMotion.Attach(this);

        _getSnapshot = getSnapshot;
        _onOpenApp = onOpenApp;
        _onGuardianBlocked = onGuardianBlocked;
        _onEmergencyExit = onEmergencyExit;

        _toastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3.2)
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBanner.Visibility = Visibility.Collapsed;
        };

        // Block ALT+F4 on Free plan; X button always sets _allowClose = true and closes normally
        WindowLockHelper.AttachAltF4Blocker(
            this,
            allowCloseCheck: () => _allowClose || _getSnapshot().IsPremium,
            onAltF4Blocked: () => ShowToast(WindowLockHelper.DefaultBlockedToastMessage));

        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;

        PreviewKeyDown += OnPreviewKeyDown;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplySnapshotChrome(_getSnapshot());

        try
        {
            var env = await WebViewHostHelper.GetSharedEnvironmentAsync();
            await BrowserWebView.EnsureCoreWebView2Async(env);

            var core = BrowserWebView.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;

            Directory.CreateDirectory(WebViewHostHelper.WwwRootFolder);
            Directory.CreateDirectory(WebViewHostHelper.AssetsFolder);

            core.SetVirtualHostNameToFolderMapping(
                WebViewHostHelper.LocalHost,
                WebViewHostHelper.WwwRootFolder,
                CoreWebView2HostResourceAccessKind.Allow);

            core.SetVirtualHostNameToFolderMapping(
                WebViewHostHelper.AssetsHost,
                WebViewHostHelper.AssetsFolder,
                CoreWebView2HostResourceAccessKind.Allow);

            core.NavigationStarting += Core_NavigationStarting;
            core.NewWindowRequested += Core_NewWindowRequested;
            core.SourceChanged += Core_SourceChanged;
            core.NavigationCompleted += Core_NavigationCompleted;
            core.WebMessageReceived += Core_WebMessageReceived;

            _webViewReady = true;
            var initialTarget = string.IsNullOrWhiteSpace(_pendingUrl) ? StartPageUrl : _pendingUrl;
            _pendingUrl = null;
            NavigateToUrl(initialTarget);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("ZsaBrowser", "Nie udało się zainicjalizować przeglądarki ZSA Net 9.1.0.", ex);
            ShowToast("Błąd inicjalizacji silnika WebView2 w ZSA Net 9.1.0.");
        }
    }

    private void Core_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        var uri = e.Uri ?? string.Empty;
        if (string.IsNullOrWhiteSpace(uri)) return;

        // Allow internal ZSA start portal & assets unconditionally
        if (uri.StartsWith($"https://{WebViewHostHelper.LocalHost}/", StringComparison.OrdinalIgnoreCase) ||
            uri.StartsWith($"https://{WebViewHostHelper.AssetsHost}/", StringComparison.OrdinalIgnoreCase) ||
            uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var snapshot = _getSnapshot();
        bool hasAiPass = snapshot.AiPassRemainingSec > 0;
        bool hasGamesPass = snapshot.GamesPassRemainingSec > 0;

        var match = GuardianRules.IsUrlOrTextBlocked(
            uri,
            snapshot.Settings,
            snapshot.IsPremium,
            hasAiPass,
            hasGamesPass,
            snapshot.IsUltra,
            snapshot.IsMax);

        if (match is not null)
        {
            e.Cancel = true;
            string reasonPl = match.ViolationType switch
            {
                "TORRENT" => "ZSA Guardian zablokował stronę Torrent (zwolnienie w ZSA MAX / ULTRA)!",
                "AI" => $"ZSA Guardian zablokował serwis AI ({match.TargetName})!",
                "GAME_SITE" or "GAME" => $"ZSA Guardian zablokował stronę z grami ({match.TargetName})!",
                _ => $"ZSA Guardian zablokował stronę ({match.TargetName})!"
            };

            Dispatcher.BeginInvoke(() =>
            {
                ShowToast(reasonPl);
                _onGuardianBlocked(match, uri);
            });
        }
    }

    private void Core_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        // Keep popups inside ZSA Net so Guardian NavigationStarting inspects every link
        e.Handled = true;
        if (!string.IsNullOrWhiteSpace(e.Uri))
        {
            Dispatcher.BeginInvoke(() => NavigateToUrl(e.Uri));
        }
    }

    private void Core_SourceChanged(object? sender, CoreWebView2SourceChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            var current = BrowserWebView.CoreWebView2?.Source ?? string.Empty;
            AddressBox.Text = string.Equals(current, StartPageUrl, StringComparison.OrdinalIgnoreCase)
                ? "zsa://start"
                : current;
            UpdateNavButtons();
        });
    }

    private void Core_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            UpdateNavButtons();
            var current = BrowserWebView.CoreWebView2?.Source ?? string.Empty;
            if (current.StartsWith($"https://{WebViewHostHelper.LocalHost}/browser/", StringComparison.OrdinalIgnoreCase))
            {
                PushStartPagePayload(_getSnapshot());
            }
        });
    }

    private void Core_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var parsed = WebViewHostHelper.ParseBridgeMessage(e.WebMessageAsJson);
        if (parsed is null) return;

        Dispatcher.BeginInvoke(() =>
        {
            switch (parsed.Type)
            {
                case "open_app":
                    var app = WebViewHostHelper.GetString(parsed.Payload, "app", "market");
                    _onOpenApp(app);
                    break;

                case "browser_navigate":
                    var url = WebViewHostHelper.GetString(parsed.Payload, "url", string.Empty);
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        AddressBox.Text = url;
                    }
                    break;
            }
        });
    }

    public void PushState(ZsaStateSnapshot snapshot)
    {
        Dispatcher.BeginInvoke(() =>
        {
            ApplySnapshotChrome(snapshot);
            if (_webViewReady && BrowserWebView.CoreWebView2 is not null)
            {
                var current = BrowserWebView.CoreWebView2.Source ?? string.Empty;
                if (current.StartsWith($"https://{WebViewHostHelper.LocalHost}/browser/", StringComparison.OrdinalIgnoreCase))
                {
                    PushStartPagePayload(snapshot);
                }
            }
        });
    }

    private void ApplySnapshotChrome(ZsaStateSnapshot snapshot)
    {
        bool isPremium = snapshot.IsPremium;
        bool isMax = snapshot.IsMax;
        bool isUltra = snapshot.IsUltra;

        FreeAdBanner.Visibility = isPremium ? Visibility.Collapsed : Visibility.Visible;

        if (isUltra)
        {
            TierBadgeText.Text = "ZSA ULTRA • ALL-IN-ONE • ZERO REKLAM";
            TierBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(253, 224, 71));
            TierBadge.Background = new SolidColorBrush(Color.FromArgb(46, 250, 204, 21));
            TierBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(234, 179, 8));
        }
        else if (isMax)
        {
            TierBadgeText.Text = "ZSA MAX • IMMUNITET • ZERO REKLAM";
            TierBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(253, 224, 71));
            TierBadge.Background = new SolidColorBrush(Color.FromArgb(46, 250, 204, 21));
            TierBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(234, 179, 8));
        }
        else if (isPremium)
        {
            TierBadgeText.Text = "VIP TURBO • ZERO REKLAM";
            TierBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(134, 239, 172));
            TierBadge.Background = new SolidColorBrush(Color.FromArgb(46, 34, 197, 94));
            TierBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(34, 197, 94));
        }
        else
        {
            TierBadgeText.Text = "PLAN FREE • OCHRONA GUARDIAN";
            TierBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(253, 186, 116));
            TierBadge.Background = new SolidColorBrush(Color.FromArgb(46, 250, 119, 29));
            TierBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(250, 119, 29));
        }
    }

    private void PushStartPagePayload(ZsaStateSnapshot snapshot)
    {
        var ad1 = CatalogData.GetRandomAd();
        var ad2 = CatalogData.GetRandomAd();

        WebViewHostHelper.PostMessage(BrowserWebView, "browser_init", new
        {
            isPremium = snapshot.IsPremium,
            isMax = snapshot.IsMax,
            isMaxOrUltra = snapshot.IsMaxOrUltra,
            isUltra = snapshot.IsUltra,
            planId = snapshot.Subscription?.PlanId ?? "free",
            slots = new object[]
            {
                new
                {
                    badge = ad1.Badge,
                    heading = ad1.Heading,
                    body = ad1.Body,
                    promoCode = "ZSA2026",
                    ctaText = "Sprawdź w ZSA Market",
                    ctaTarget = "market"
                },
                new
                {
                    badge = ad2.Badge,
                    heading = ad2.Heading,
                    body = ad2.Body,
                    promoCode = "ZSA2026",
                    ctaText = "Otwórz Centrum Trollingu",
                    ctaTarget = "trolling"
                }
            }
        });

        WebViewHostHelper.PostMessage(BrowserWebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot));
    }

    public void NavigateToUrl(string rawInput)
    {
        var normalized = NormalizeUserUrl(rawInput);
        if (!_webViewReady || BrowserWebView.CoreWebView2 is null)
        {
            _pendingUrl = normalized;
            return;
        }

        try
        {
            BrowserWebView.CoreWebView2.Navigate(normalized);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("ZsaBrowser", $"Nie udało się przejść pod adres '{normalized}'.", ex);
            ShowToast("Nieprawidłowy adres URL.");
        }
    }

    private static string NormalizeUserUrl(string raw)
    {
        var trimmed = (raw ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed) ||
            string.Equals(trimmed, "zsa://start", StringComparison.OrdinalIgnoreCase))
        {
            return StartPageUrl;
        }

        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        if (!trimmed.Contains(' ') && trimmed.Contains('.'))
        {
            return "https://" + trimmed;
        }

        return $"https://duckduckgo.com/?q={Uri.EscapeDataString(trimmed)}";
    }

    private void UpdateNavButtons()
    {
        var core = BrowserWebView.CoreWebView2;
        BtnBack.IsEnabled = core?.CanGoBack == true;
        BtnForward.IsEnabled = core?.CanGoForward == true;
    }

    private void ShowToast(string message)
    {
        Dispatcher.BeginInvoke(() =>
        {
            ToastBannerText.Text = message;
            ToastBanner.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        });
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (BrowserWebView.CoreWebView2?.CanGoBack == true)
        {
            BrowserWebView.CoreWebView2.GoBack();
        }
    }

    private void ForwardButton_Click(object sender, RoutedEventArgs e)
    {
        if (BrowserWebView.CoreWebView2?.CanGoForward == true)
        {
            BrowserWebView.CoreWebView2.GoForward();
        }
    }

    private void ReloadButton_Click(object sender, RoutedEventArgs e)
    {
        BrowserWebView.CoreWebView2?.Reload();
    }

    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        NavigateToUrl(StartPageUrl);
    }

    private void GoButton_Click(object sender, RoutedEventArgs e)
    {
        NavigateToUrl(AddressBox.Text);
    }

    private void AddressBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            NavigateToUrl(AddressBox.Text);
        }
    }

    private void Bookmark_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string url && !string.IsNullOrWhiteSpace(url))
        {
            NavigateToUrl(url);
        }
    }

    private void UpgradeBanner_Click(object sender, RoutedEventArgs e)
    {
        _onOpenApp("market");
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _allowClose = true;
        Close();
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
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose && !_getSnapshot().IsPremium)
        {
            e.Cancel = true;
            ShowToast(WindowLockHelper.DefaultBlockedToastMessage);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _toastTimer.Stop();
        try { BrowserWebView.Dispose(); } catch { }
    }
}
