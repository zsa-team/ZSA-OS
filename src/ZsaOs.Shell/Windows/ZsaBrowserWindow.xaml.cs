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
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public partial class ZsaBrowserWindow : Window
{
    public const string StartPageUrl = "https://zsa.local/browser/start.html";

    private sealed class BrowserTabEntry
    {
        public string Id { get; } = Guid.NewGuid().ToString("N")[..8];
        public string Title { get; set; } = "ZSA Net";
        public string Url { get; set; } = StartPageUrl;
    }

    private sealed class DownloadItemView
    {
        public string Id { get; } = Guid.NewGuid().ToString("N")[..8];
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string SourceUrl { get; set; } = string.Empty;
        public string Sha256 { get; set; } = string.Empty;
        public string StatusText { get; set; } = "Pobieranie...";
        public string Stage1Text { get; set; } = "SHA-256: ...";
        public string Stage2Text { get; set; } = "Guard: ...";
        public string Stage3Text { get; set; } = "Defender: ...";
        public bool IsBlocked { get; set; }
        public bool IsClean { get; set; }
        public string BlockReason { get; set; } = string.Empty;
        public string Engine { get; set; } = string.Empty;
        public bool AppealSubmitted { get; set; }
        public string AppealStatusMessage { get; set; } = string.Empty;
    }

    private static readonly SolidColorBrush DangerBrush = new(Color.FromRgb(0xB9, 0x1C, 0x1C));
    private static readonly SolidColorBrush DangerBgBrush = new(Color.FromRgb(0xFE, 0xE2, 0xE2));
    private static readonly SolidColorBrush OkBrush = new(Color.FromRgb(0x15, 0x80, 0x3D));
    private static readonly SolidColorBrush OkBgBrush = new(Color.FromRgb(0xDC, 0xFC, 0xE7));

    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly Action<string> _onOpenApp;
    private readonly Action<GuardianMatch, string> _onGuardianBlocked;
    private readonly Action? _onEmergencyExit;
    private readonly DownloadScannerService? _downloadScanner;
    private readonly Action<string, string, string>? _onActivityRecorded;
    private readonly bool _isIncognito;
    private readonly string? _incognitoProfilePath;
    private readonly string? _incognitoDownloadsPath;
    private readonly string? _billingBaseUrl;
    private readonly string? _room;
    private readonly string? _accountEmail;
    private readonly Action<bool>? _onHtml5FullscreenChanged;

    public bool IsIncognito => _isIncognito;

    private readonly List<BrowserTabEntry> _tabs = new();
    private readonly List<DownloadItemView> _downloads = new();
    private string _activeTabId = string.Empty;

    private readonly DispatcherTimer _toastTimer;
    private bool _webViewReady;
    private bool _isHtml5Fullscreen;
    private bool _allowClose;
    private string? _pendingUrl;

    public ZsaBrowserWindow(
        Func<ZsaStateSnapshot> getSnapshot,
        Action<string> onOpenApp,
        Action<GuardianMatch, string> onGuardianBlocked,
        Action? onEmergencyExit = null,
        DownloadScannerService? downloadScanner = null,
        Action<string, string, string>? onActivityRecorded = null,
        bool isIncognito = false,
        string? incognitoProfilePath = null,
        string? billingBaseUrl = null,
        string? room = null,
        string? accountEmail = null,
        string? incognitoDownloadsPath = null,
        Action<bool>? onHtml5FullscreenChanged = null)
    {
        InitializeComponent();
        ZsaOs.Indeks.WindowMotion.Attach(this);

        _getSnapshot = getSnapshot;
        _onOpenApp = onOpenApp;
        _onGuardianBlocked = onGuardianBlocked;
        _onEmergencyExit = onEmergencyExit;
        _downloadScanner = downloadScanner;
        _onActivityRecorded = onActivityRecorded;
        _isIncognito = isIncognito;
        _incognitoProfilePath = incognitoProfilePath;
        _incognitoDownloadsPath = incognitoDownloadsPath;
        _billingBaseUrl = billingBaseUrl;
        _room = room;
        _accountEmail = accountEmail;
        _onHtml5FullscreenChanged = onHtml5FullscreenChanged;

        if (_isIncognito)
        {
            IncognitoBadge.Visibility = Visibility.Visible;
        }

        var initialTab = new BrowserTabEntry { Title = "Portal Startowy", Url = StartPageUrl };
        _tabs.Add(initialTab);
        _activeTabId = initialTab.Id;
        RenderTabStrip();

        _toastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3.4)
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBanner.Visibility = Visibility.Collapsed;
        };

        // Block ALT+F4 on Free plan (always allowed in Premium or clean Demo presentation mode)
        WindowLockHelper.AttachAltF4Blocker(
            this,
            allowCloseCheck: () => _allowClose || _getSnapshot().IsPremium || ZsaEdition.IsDemoPresentation,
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
            CoreWebView2Environment env;
            if (_isIncognito && !string.IsNullOrWhiteSpace(_incognitoProfilePath))
            {
                Directory.CreateDirectory(_incognitoProfilePath);
                var incOptions = new CoreWebView2EnvironmentOptions(WebViewHostHelper.SharedBrowserArgs);
                env = await CoreWebView2Environment.CreateAsync(
                    browserExecutableFolder: null,
                    userDataFolder: _incognitoProfilePath,
                    options: incOptions);
            }
            else
            {
                env = await WebViewHostHelper.GetSharedEnvironmentAsync();
            }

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
            core.DocumentTitleChanged += Core_DocumentTitleChanged;
            core.NavigationCompleted += Core_NavigationCompleted;
            core.WebMessageReceived += Core_WebMessageReceived;
            core.DownloadStarting += Core_DownloadStarting;
            core.ContainsFullScreenElementChanged += Core_ContainsFullScreenElementChanged;

            _webViewReady = true;
            var initialTarget = string.IsNullOrWhiteSpace(_pendingUrl) ? StartPageUrl : _pendingUrl;
            _pendingUrl = null;
            NavigateToUrl(initialTarget);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("ZsaBrowser", "Nie udało się zainicjalizować przeglądarki ZSA Net 9.4.0.", ex);
            ShowToast("Błąd inicjalizacji silnika WebView2 w ZSA Net 9.4.0.");
        }
    }

    private void Core_ContainsFullScreenElementChanged(object? sender, object e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            bool isFs = BrowserWebView.CoreWebView2?.ContainsFullScreenElement == true;
            if (_isHtml5Fullscreen == isFs) return;
            _isHtml5Fullscreen = isFs;
            _onHtml5FullscreenChanged?.Invoke(isFs);
        });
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
        // Keep popups inside ZSA Net as a new tab so Guardian NavigationStarting inspects every link
        e.Handled = true;
        if (!string.IsNullOrWhiteSpace(e.Uri))
        {
            Dispatcher.BeginInvoke(() => OpenNewTab(e.Uri));
        }
    }

    private void Core_SourceChanged(object? sender, CoreWebView2SourceChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            var current = BrowserWebView.CoreWebView2?.Source ?? string.Empty;
            bool isStart = string.Equals(current, StartPageUrl, StringComparison.OrdinalIgnoreCase);
            AddressBox.Text = isStart ? "zsa://start" : current;

            UpdateHttpsIndicator(current, isStart);

            var activeTab = _tabs.FirstOrDefault(t => t.Id == _activeTabId);
            if (activeTab is not null)
            {
                activeTab.Url = current;
                if (isStart) activeTab.Title = "Portal Startowy";
                RenderTabStrip();
            }

            UpdateNavButtons();
        });
    }

    private void Core_DocumentTitleChanged(object? sender, object e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            var title = (BrowserWebView.CoreWebView2?.DocumentTitle ?? string.Empty).Trim();
            var current = BrowserWebView.CoreWebView2?.Source ?? string.Empty;
            var activeTab = _tabs.FirstOrDefault(t => t.Id == _activeTabId);
            if (activeTab is not null && !string.IsNullOrWhiteSpace(title))
            {
                activeTab.Title = title.Length > 26 ? title[..26] + "…" : title;
                RenderTabStrip();
            }

            if (!string.IsNullOrWhiteSpace(current) &&
                !current.StartsWith($"https://{WebViewHostHelper.LocalHost}/", StringComparison.OrdinalIgnoreCase))
            {
                EmitActivity("tab", string.IsNullOrWhiteSpace(title) ? current : title, current);
            }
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

    private void Core_DownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        var op = e.DownloadOperation;
        string sourceUrl = op.Uri ?? string.Empty;
        string resultPath = e.ResultFilePath ?? string.Empty;
        string fileName = Path.GetFileName(resultPath);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "pobrany_plik";
        }

        // In Incognito Desktop, redirect downloads into the ephemeral zero-trace sandbox so nothing touches real Downloads
        if (_isIncognito && !string.IsNullOrWhiteSpace(_incognitoDownloadsPath))
        {
            try
            {
                Directory.CreateDirectory(_incognitoDownloadsPath);
                string sandboxPath = Path.Combine(_incognitoDownloadsPath, fileName);
                e.ResultFilePath = sandboxPath;
                resultPath = sandboxPath;
            }
            catch
            {
                // Fallback to original path if redirection fails (Incognito FileSystemWatcher still tracks real Downloads)
            }
        }

        // Suppress built-in Edge download popup so our Indeks Downloads Drawer handles UX & 3-stage scan
        e.Handled = true;

        var dlItem = new DownloadItemView
        {
            FileName = fileName,
            FilePath = resultPath,
            SourceUrl = sourceUrl,
            StatusText = "Pobieranie pliku...",
            Stage1Text = "1. SHA-256: oczekuje",
            Stage2Text = "2. Guard: oczekuje",
            Stage3Text = "3. Defender: oczekuje"
        };

        Dispatcher.BeginInvoke(() =>
        {
            _downloads.Insert(0, dlItem);
            if (_downloads.Count > 20) _downloads.RemoveAt(_downloads.Count - 1);
            DownloadsDrawer.Visibility = Visibility.Visible;
            RenderDownloadsList();
            ShowToast($"Pobieranie: {fileName} (skanowanie 3-etapowe ZSA)");
        });

        op.BytesReceivedChanged += (_, _) =>
        {
            long received = op.BytesReceived;
            long total = op.TotalBytesToReceive.HasValue ? (long)op.TotalBytesToReceive.Value : 0L;
            string progress = total > 0
                ? $"Pobieranie: {Math.Clamp((int)Math.Round(received * 100.0 / total), 0, 100)}%"
                : $"Pobieranie: {received / 1024} KB";

            Dispatcher.BeginInvoke(() =>
            {
                dlItem.StatusText = progress;
                RenderDownloadsList();
            });
        };

        op.StateChanged += (_, _) =>
        {
            if (op.State == CoreWebView2DownloadState.Interrupted)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    dlItem.StatusText = "Pobieranie przerwane";
                    RenderDownloadsList();
                });
                return;
            }

            if (op.State == CoreWebView2DownloadState.Completed)
            {
                EmitActivity("download", dlItem.FileName, dlItem.SourceUrl);
                _ = RunThreeStageDownloadScanAsync(dlItem);
            }
        };
    }

    private async Task RunThreeStageDownloadScanAsync(DownloadItemView item)
    {
        await Dispatcher.InvokeAsync(() =>
        {
            item.StatusText = "Weryfikacja 3-etapowa (SHA-256 / Guard / Defender)...";
            item.Stage1Text = "1. SHA-256: sprawdzanie...";
            item.Stage2Text = "2. Guard: sprawdzanie...";
            item.Stage3Text = "3. Defender: sprawdzanie...";
            RenderDownloadsList();
        });

        if (_downloadScanner is null)
        {
            string hash = await DownloadScannerService.ComputeSha256Async(item.FilePath).ConfigureAwait(false);
            await Dispatcher.InvokeAsync(() =>
            {
                item.Sha256 = hash;
                item.IsClean = true;
                item.StatusText = "Pobrano (brak aktywnego skanera)";
                item.Stage1Text = "1. SHA-256: obliczony";
                item.Stage2Text = "2. Guard: OK";
                item.Stage3Text = "3. Defender: OK";
                RenderDownloadsList();
            });
            return;
        }

        string billingBaseUrl = (!string.IsNullOrWhiteSpace(_billingBaseUrl)
            ? _billingBaseUrl
            : (_getSnapshot().Settings.BillingServerUrl ?? string.Empty)).Trim().TrimEnd('/');
        var res = await _downloadScanner.ScanDownloadedFileAsync(item.FilePath, item.SourceUrl, billingBaseUrl).ConfigureAwait(false);

        await Dispatcher.InvokeAsync(() =>
        {
            item.Sha256 = res.Sha256;
            item.Stage1Text = $"1. Chmura: {res.Stage1CloudStatus}";
            item.Stage2Text = $"2. Guard: {res.Stage2GuardStatus}";
            item.Stage3Text = $"3. Defender: {res.Stage3DefenderStatus}";
            item.Engine = res.Engine;

            if (res.IsThreat)
            {
                item.IsBlocked = true;
                item.IsClean = false;
                item.BlockReason = res.Reason;
                item.StatusText = res.WasQuarantined
                    ? "ZABLOKOWANO • Przeniesiono do Kwarantanny ZSA"
                    : "ZABLOKOWANO • Wykryto zagrożenie";
                DownloadsDrawer.Visibility = Visibility.Visible;
                ShowToast($"Zablokowano pobrany plik: {item.FileName}");
            }
            else
            {
                item.IsBlocked = false;
                item.IsClean = true;
                item.StatusText = res.IsApprovedByWhitelist
                    ? "ZATWIERDZONY (Biała lista SHA-256 + Defender OK)"
                    : "BEZPIECZNY (3/3 etapy zaliczone)";
                ShowToast($"Plik bezpieczny: {item.FileName}");
            }

            RenderDownloadsList();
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
                    var query = WebViewHostHelper.GetString(parsed.Payload, "query", string.Empty);
                    if (!string.IsNullOrWhiteSpace(query))
                    {
                        EmitActivity("search", query, url);
                    }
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
        ZsaOs.Indeks.IndeksPalette.Apply(this, snapshot.ActiveTheme, snapshot.IsPremium);
        bool isPremium = snapshot.IsPremium;
        bool isMax = snapshot.IsMax;
        bool isUltra = snapshot.IsUltra;

        bool isDemo = ZsaEdition.IsDemoPresentation;
        FreeAdBanner.Visibility = (isPremium || isDemo) ? Visibility.Collapsed : Visibility.Visible;
        TxtGuardShieldLabel.Text = snapshot.Settings.GuardianEnabled ? "GUARD AKTYWNY" : "GUARD OFF";

        var blueBrush = (Brush)FindResource("IndeksBlue");
        var tintBrush = (Brush)FindResource("IndeksTint");
        var inkBrush = (Brush)FindResource("IndeksInk");

        if (isDemo)
        {
            TierBadgeText.Text = "ZSA OS 9.4.0 DEMO";
            TierBadgeText.Foreground = blueBrush;
            TierBadge.Background = tintBrush;
            TierBadge.BorderBrush = blueBrush;
        }
        else if (isUltra)
        {
            TierBadgeText.Text = "ZSA ULTRA • ZERO REKLAM";
            TierBadgeText.Foreground = blueBrush;
            TierBadge.Background = tintBrush;
            TierBadge.BorderBrush = blueBrush;
        }
        else if (isMax)
        {
            TierBadgeText.Text = "ZSA MAX • ZERO REKLAM";
            TierBadgeText.Foreground = blueBrush;
            TierBadge.Background = tintBrush;
            TierBadge.BorderBrush = blueBrush;
        }
        else if (isPremium)
        {
            TierBadgeText.Text = "VIP TURBO • ZERO REKLAM";
            TierBadgeText.Foreground = blueBrush;
            TierBadge.Background = tintBrush;
            TierBadge.BorderBrush = blueBrush;
        }
        else
        {
            TierBadgeText.Text = "PLAN FREE • GUARDIAN";
            TierBadgeText.Foreground = inkBrush;
            TierBadge.Background = tintBrush;
            TierBadge.BorderBrush = blueBrush;
        }
    }

    private void UpdateHttpsIndicator(string url, bool isStart)
    {
        var blueBrush = (Brush)FindResource("IndeksBlue");
        var mutedBrush = (Brush)FindResource("IndeksMuted");

        if (isStart)
        {
            TxtHttpsStatus.Text = "ZSA";
            TxtHttpsStatus.Foreground = blueBrush;
            HttpsLockIcon.Data = (Geometry)FindResource("IconShield");
            HttpsLockIcon.Stroke = blueBrush;
            HttpsIndicatorBadge.ToolTip = "Wewnętrzny portal ZSA Net";
        }
        else if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            TxtHttpsStatus.Text = "HTTPS";
            TxtHttpsStatus.Foreground = blueBrush;
            HttpsLockIcon.Data = (Geometry)FindResource("IconLock");
            HttpsLockIcon.Stroke = blueBrush;
            HttpsIndicatorBadge.ToolTip = "Połączenie szyfrowane HTTPS";
        }
        else
        {
            TxtHttpsStatus.Text = "HTTP";
            TxtHttpsStatus.Foreground = mutedBrush;
            HttpsLockIcon.Data = (Geometry)FindResource("IconUnlock");
            HttpsLockIcon.Stroke = mutedBrush;
            HttpsIndicatorBadge.ToolTip = "Połączenie nieszyfrowane HTTP";
        }
    }

    private void RenderTabStrip()
    {
        TabStripPanel.Children.Clear();
        var paper = (Brush)FindResource("IndeksPaper");
        var sheet = (Brush)FindResource("IndeksSheet");
        var blue = (Brush)FindResource("IndeksBlue");
        var rule = (Brush)FindResource("IndeksRule");
        var ink = (Brush)FindResource("IndeksInk");
        var muted = (Brush)FindResource("IndeksMuted");

        foreach (var tab in _tabs)
        {
            bool isActive = tab.Id == _activeTabId;
            var tabBorder = new Border
            {
                Background = isActive ? sheet : paper,
                BorderBrush = isActive ? blue : rule,
                BorderThickness = isActive ? new Thickness(1, 2, 1, 0) : new Thickness(1, 1, 1, 0),
                CornerRadius = new CornerRadius(0),
                Height = 28,
                MaxWidth = 175,
                Margin = new Thickness(0, 0, 3, 0),
                Padding = new Thickness(8, 0, 4, 0),
                Cursor = Cursors.Hand
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock
            {
                Text = tab.Title,
                Foreground = isActive ? ink : muted,
                FontSize = 11,
                FontWeight = isActive ? FontWeights.Bold : FontWeights.Medium,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            Grid.SetColumn(label, 0);
            grid.Children.Add(label);

            if (_tabs.Count > 1)
            {
                var closeBtn = new Button
                {
                    Content = "×",
                    Width = 18,
                    Height = 18,
                    Background = Brushes.Transparent,
                    Foreground = muted,
                    BorderThickness = new Thickness(0),
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Cursor = Cursors.Hand,
                    VerticalAlignment = VerticalAlignment.Center,
                    Tag = tab.Id
                };
                closeBtn.Click += (s, args) =>
                {
                    args.Handled = true;
                    CloseTab(tab.Id);
                };
                Grid.SetColumn(closeBtn, 1);
                grid.Children.Add(closeBtn);
            }

            tabBorder.MouseLeftButtonDown += (_, _) => SwitchToTab(tab.Id);
            tabBorder.Child = grid;
            TabStripPanel.Children.Add(tabBorder);
        }
    }

    private void OpenNewTab(string? url = null)
    {
        var target = string.IsNullOrWhiteSpace(url) ? StartPageUrl : NormalizeUserUrl(url);
        var tab = new BrowserTabEntry { Title = target == StartPageUrl ? "Portal Startowy" : "Nowa karta", Url = target };
        _tabs.Add(tab);
        _activeTabId = tab.Id;
        RenderTabStrip();
        NavigateToUrl(target);
    }

    private void SwitchToTab(string tabId)
    {
        var tab = _tabs.FirstOrDefault(t => t.Id == tabId);
        if (tab is null || tab.Id == _activeTabId) return;
        _activeTabId = tab.Id;
        RenderTabStrip();
        NavigateToUrl(tab.Url);
    }

    private void CloseTab(string tabId)
    {
        if (_tabs.Count <= 1) return;
        int idx = _tabs.FindIndex(t => t.Id == tabId);
        if (idx < 0) return;

        bool closingActive = _tabs[idx].Id == _activeTabId;
        _tabs.RemoveAt(idx);

        if (closingActive)
        {
            var next = _tabs[Math.Clamp(idx - 1, 0, _tabs.Count - 1)];
            _activeTabId = next.Id;
            NavigateToUrl(next.Url);
        }

        RenderTabStrip();
    }

    private void RenderDownloadsList()
    {
        DownloadsListPanel.Children.Clear();
        DownloadsCountBadge.Visibility = _downloads.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        TxtDownloadsCount.Text = _downloads.Count.ToString();

        var paper = (Brush)FindResource("IndeksPaper");
        var rule = (Brush)FindResource("IndeksRule");
        var ink = (Brush)FindResource("IndeksInk");
        var muted = (Brush)FindResource("IndeksMuted");
        var blue = (Brush)FindResource("IndeksBlue");
        var tint = (Brush)FindResource("IndeksTint");

        if (_downloads.Count == 0)
        {
            DownloadsListPanel.Children.Add(TxtNoDownloads);
            return;
        }

        foreach (var item in _downloads)
        {
            var card = new Border
            {
                Background = paper,
                BorderBrush = item.IsBlocked ? DangerBrush : (item.IsClean ? OkBrush : rule),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var stack = new StackPanel();

            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var nameBlock = new TextBlock
            {
                Text = item.FileName,
                Foreground = ink,
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(nameBlock, 0);

            var statusBlock = new TextBlock
            {
                Text = item.StatusText,
                Foreground = item.IsBlocked ? DangerBrush : (item.IsClean ? OkBrush : blue),
                FontSize = 10.2,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(statusBlock, 1);

            topGrid.Children.Add(nameBlock);
            topGrid.Children.Add(statusBlock);
            stack.Children.Add(topGrid);

            // 3-stage scan badges
            var badgesPanel = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
            badgesPanel.Children.Add(BuildStageBadge(item.Stage1Text, item.IsBlocked ? DangerBgBrush : tint, item.IsBlocked ? DangerBrush : blue));
            badgesPanel.Children.Add(BuildStageBadge(item.Stage2Text, item.IsBlocked ? DangerBgBrush : tint, item.IsBlocked ? DangerBrush : blue));
            badgesPanel.Children.Add(BuildStageBadge(item.Stage3Text, item.IsClean ? OkBgBrush : tint, item.IsClean ? OkBrush : blue));
            stack.Children.Add(badgesPanel);

            // Blocked Download Card + Inline Appeal Form
            if (item.IsBlocked)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = $"Powód blokady: {item.BlockReason}" + (string.IsNullOrWhiteSpace(item.Sha256) ? "" : $"  •  SHA-256: {item.Sha256[..Math.Min(16, item.Sha256.Length)]}…"),
                    Foreground = DangerBrush,
                    FontSize = 10.2,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 5, 0, 0)
                });

                if (item.AppealSubmitted)
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = item.AppealStatusMessage,
                        Foreground = blue,
                        FontSize = 10.5,
                        FontWeight = FontWeights.SemiBold,
                        Margin = new Thickness(0, 5, 0, 0)
                    });
                }
                else
                {
                    var appealGrid = new Grid { Margin = new Thickness(0, 6, 0, 0) };
                    appealGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    appealGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var inputBox = new TextBox
                    {
                        Height = 26,
                        Padding = new Thickness(7, 3, 7, 3),
                        FontSize = 11,
                        Background = (Brush)FindResource("IndeksSheet"),
                        Foreground = ink,
                        BorderBrush = rule,
                        BorderThickness = new Thickness(1),
                        VerticalContentAlignment = VerticalAlignment.Center,
                        Text = "Plik potrzebny na lekcję — proszę o odblokowanie."
                    };
                    Grid.SetColumn(inputBox, 0);

                    var submitBtn = new Button
                    {
                        Content = "Złóż apelację",
                        Style = (Style)FindResource("DrawerActionBtn"),
                        Margin = new Thickness(6, 0, 0, 0)
                    };
                    submitBtn.Click += async (_, _) =>
                    {
                        submitBtn.IsEnabled = false;
                        await SubmitAppealAsync(item, inputBox.Text);
                    };
                    Grid.SetColumn(submitBtn, 1);

                    appealGrid.Children.Add(inputBox);
                    appealGrid.Children.Add(submitBtn);
                    stack.Children.Add(appealGrid);
                }
            }

            card.Child = stack;
            DownloadsListPanel.Children.Add(card);
        }
    }

    private static Border BuildStageBadge(string text, Brush bg, Brush fg)
    {
        return new Border
        {
            Background = bg,
            BorderBrush = fg,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(6, 1.5, 6, 1.5),
            Margin = new Thickness(0, 0, 6, 3),
            Child = new TextBlock
            {
                Text = text,
                Foreground = fg,
                FontSize = 9.4,
                FontWeight = FontWeights.Bold
            }
        };
    }

    private async Task SubmitAppealAsync(DownloadItemView item, string message)
    {
        if (_downloadScanner is null)
        {
            item.AppealSubmitted = true;
            item.AppealStatusMessage = "Skaner niedostępny — skontaktuj się z nauczycielem.";
            RenderDownloadsList();
            return;
        }

        string billingBaseUrl = (!string.IsNullOrWhiteSpace(_billingBaseUrl)
            ? _billingBaseUrl
            : (_getSnapshot().Settings.BillingServerUrl ?? string.Empty)).Trim().TrimEnd('/');
        var (ok, respMsg) = await _downloadScanner.ReportBlockedOrAppealAsync(
            billingBaseUrl,
            item.FileName,
            item.Sha256,
            item.SourceUrl,
            item.BlockReason,
            item.Engine,
            appealMessage: message,
            isAppeal: true);

        await Dispatcher.InvokeAsync(() =>
        {
            item.AppealSubmitted = ok;
            item.AppealStatusMessage = respMsg;
            ShowToast(respMsg);
            RenderDownloadsList();
        });
    }

    private void EmitActivity(string kind, string title, string detail)
    {
        if (_isIncognito) return;
        _onActivityRecorded?.Invoke(kind, title, detail);
    }

    private void PushStartPagePayload(ZsaStateSnapshot snapshot)
    {
        bool isDemo = ZsaEdition.IsDemoPresentation;
        var ad1 = CatalogData.GetRandomAd();
        var ad2 = CatalogData.GetRandomAd();

        object[] slots = isDemo
            ? Array.Empty<object>()
            : new object[]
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
            };

        WebViewHostHelper.PostMessage(BrowserWebView, "browser_init", new
        {
            isPremium = snapshot.IsPremium,
            isMax = snapshot.IsMax,
            isMaxOrUltra = snapshot.IsMaxOrUltra,
            isUltra = snapshot.IsUltra,
            isDemoPresentation = isDemo,
            isIncognito = _isIncognito,
            room = _room ?? snapshot.RoomNumber ?? string.Empty,
            accountEmail = _accountEmail ?? string.Empty,
            planId = snapshot.Subscription?.PlanId ?? "free",
            slots
        });

        WebViewHostHelper.PostMessage(BrowserWebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot));
    }

    public void NavigateToUrl(string rawInput)
    {
        var trimmed = (rawInput ?? string.Empty).Trim();
        var normalized = NormalizeUserUrl(trimmed);

        if (!string.IsNullOrWhiteSpace(trimmed) &&
            !trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(trimmed, "zsa://start", StringComparison.OrdinalIgnoreCase) &&
            (trimmed.Contains(' ') || !trimmed.Contains('.')))
        {
            EmitActivity("search", trimmed, normalized);
        }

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

    private void NewTabButton_Click(object sender, RoutedEventArgs e) => OpenNewTab(StartPageUrl);

    private void ToggleDownloadsDrawer_Click(object sender, RoutedEventArgs e)
    {
        DownloadsDrawer.Visibility = DownloadsDrawer.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
        if (DownloadsDrawer.Visibility == Visibility.Visible)
        {
            RenderDownloadsList();
        }
    }

    private void CloseDownloadsDrawer_Click(object sender, RoutedEventArgs e)
    {
        DownloadsDrawer.Visibility = Visibility.Collapsed;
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
        if (!_allowClose && !_getSnapshot().IsPremium && !ZsaEdition.IsDemoPresentation)
        {
            e.Cancel = true;
            ShowToast(WindowLockHelper.DefaultBlockedToastMessage);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_isHtml5Fullscreen)
        {
            _isHtml5Fullscreen = false;
            _onHtml5FullscreenChanged?.Invoke(false);
        }
        _toastTimer.Stop();
        try { BrowserWebView.Dispose(); } catch { }
    }
}
