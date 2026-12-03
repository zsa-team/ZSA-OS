using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using ZsaOs.Core.Models;
using ZsaOs.Zcord.Services;

namespace ZsaOs.Zcord;

public partial class MainWindow : Window
{
    private const string VirtualHostName = "zcord.local";

    private readonly ZcordStateService _stateService = new();
    private readonly ZcordAudioService _audioService = new();
    private FileSystemWatcher? _stateWatcher;
    private CancellationTokenSource? _stateDebounceCts;
    private bool _webViewReady;
    private bool _soundEnabled = true;
    private string _cachedLibrusHash = string.Empty;

    public MainWindow()
    {
        InitializeComponent();
        ZsaOs.Indeks.WindowMotion.Attach(this);
        Loaded += async (_, _) =>
        {
            StartStateWatcher();
            await InitWebViewAsync();
        };
        Closing += OnWindowClosing;
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            var userDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZCORD",
                "WebView2");
            Directory.CreateDirectory(userDataDir);

            var env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
            await WebView.EnsureCoreWebView2Async(env);

            var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            if (!Directory.Exists(wwwroot))
            {
                throw new DirectoryNotFoundException($"Brak katalogu interfejsu: {wwwroot}");
            }

            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                VirtualHostName,
                wwwroot,
                CoreWebView2HostResourceAccessKind.Deny);

            WebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            WebView.CoreWebView2.Settings.IsZoomControlEnabled = false;

            WebView.CoreWebView2.NavigationStarting += (_, navigation) =>
                navigation.Cancel = !IsAppPage(navigation.Uri);
            WebView.CoreWebView2.NewWindowRequested += (_, args) => args.Handled = true;
            WebView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
            WebView.CoreWebView2.NavigationCompleted += (_, args) =>
            {
                if (args.IsSuccess)
                {
                    _webViewReady = true;
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    ErrorOverlay.Visibility = Visibility.Collapsed;
                    PushInitState();
                }
            };

            WebView.CoreWebView2.Navigate($"https://{VirtualHostName}/index.html");
        }
        catch (Exception ex)
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            ErrorOverlay.Visibility = Visibility.Visible;
            TxtErrorDetails.Text = $"Zainstaluj Microsoft Edge WebView2 Runtime.\nSzczegóły: {ex.Message}";
        }
    }

    private static bool IsAppPage(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" &&
        uri.Host == VirtualHostName &&
        uri.IsDefaultPort &&
        uri.AbsolutePath == "/index.html";

    private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            if (!IsAppPage(e.Source)) return;
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp) || typeProp.ValueKind != JsonValueKind.String)
            {
                return;
            }

            var type = typeProp.GetString() ?? string.Empty;
            var payload = root.TryGetProperty("payload", out var p) ? p.Clone() : default;

            HandleWebMessage(type, payload);
        }
        catch
        {
            // Ignore malformed bridge messages
        }
    }

    private void HandleWebMessage(string type, JsonElement payload)
    {
        switch (type)
        {
            case "get_init_state":
                PushInitState();
                break;

            case "open_stripe_checkout":
            {
                var url = GetString(payload, "url");
                if (IsAllowedStripeUri(url, out var stripeUri))
                {
                    var enriched = ZcordStateService.BuildStripeCheckoutUrlWithReference(
                        stripeUri.AbsoluteUri,
                        _cachedLibrusHash);
                    OpenStripeCheckoutWindow(enriched);
                }
                break;
            }

            case "copy_text":
            {
                var text = GetString(payload, "text");
                if (!string.IsNullOrEmpty(text))
                {
                    Dispatcher.Invoke(() => Clipboard.SetText(text));
                }
                break;
            }

            case "play_sound":
            {
                var sound = GetString(payload, "sound");
                var force = payload.ValueKind == JsonValueKind.Object &&
                            payload.TryGetProperty("enabled", out var en) &&
                            en.ValueKind == JsonValueKind.False
                    ? false
                    : _soundEnabled;
                _audioService.Play(sound, force);
                break;
            }

            case "open_external_safe":
            {
                var rawUrl = GetString(payload, "url");
                HandleOpenExternalSafe(rawUrl);
                break;
            }

            case "minimize":
                Dispatcher.Invoke(() => WindowState = WindowState.Minimized);
                break;

            case "maximize":
                Dispatcher.Invoke(() =>
                    WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
                break;

            case "close":
                Dispatcher.Invoke(Close);
                break;
        }
    }

    private void PushInitState()
    {
        var state = _stateService.ReadState();
        _soundEnabled = state.SoundEnabled;
        _cachedLibrusHash = state.LibrusAccountHash;
        PushToWeb("init_state", state);
    }

    private void OpenStripeCheckoutWindow(string checkoutUrl)
    {
        Dispatcher.InvokeAsync(() =>
        {
            var checkoutWindow = new StripeCheckoutWindow(checkoutUrl)
            {
                Owner = this
            };
            checkoutWindow.ShowDialog();
            PushInitState();
            PushToWeb("checkout_closed", new { refreshedAtUtc = DateTimeOffset.UtcNow.ToString("O") });
        });
    }

    private void HandleOpenExternalSafe(string rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl)) return;
        if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri)) return;

        // Strictly allow HTTPS only (never file:, javascript:, data:, http:, custom protocols)
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return;
        if (uri.IsLoopback || string.IsNullOrWhiteSpace(uri.Host)) return;

        // Stripe checkout / billing portal ALWAYS stays inside ZCord's modal StripeCheckoutWindow
        if (IsAllowedStripeUri(uri.AbsoluteUri, out var stripeUri))
        {
            var enriched = ZcordStateService.BuildStripeCheckoutUrlWithReference(
                stripeUri.AbsoluteUri,
                _cachedLibrusHash);
            OpenStripeCheckoutWindow(enriched);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell launch errors
        }
    }

    private static bool IsAllowedStripeUri(string? rawUrl, out Uri parsed)
    {
        parsed = null!;
        if (string.IsNullOrWhiteSpace(rawUrl)) return false;
        if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri)) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;

        if (string.Equals(uri.Host, "buy.stripe.com", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(uri.Host, "billing.stripe.com", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(uri.Host, "checkout.stripe.com", StringComparison.OrdinalIgnoreCase))
        {
            parsed = uri;
            return true;
        }

        return false;
    }

    private void StartStateWatcher()
    {
        try
        {
            var dir = _stateService.StateDirectoryPath;
            if (!Directory.Exists(dir)) return;

            _stateWatcher = new FileSystemWatcher(dir, "state.json")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.FileName,
                EnableRaisingEvents = true
            };
            _stateWatcher.Changed += OnStateFileChanged;
            _stateWatcher.Created += OnStateFileChanged;
            _stateWatcher.Renamed += OnStateFileChanged;
        }
        catch
        {
            // Watching state.json is best-effort
        }
    }

    private void OnStateFileChanged(object sender, FileSystemEventArgs e)
    {
        try
        {
            _stateDebounceCts?.Cancel();
            _stateDebounceCts?.Dispose();
            var cts = new CancellationTokenSource();
            _stateDebounceCts = cts;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(450, cts.Token);
                    if (!cts.Token.IsCancellationRequested && _webViewReady)
                    {
                        PushInitState();
                    }
                }
                catch (OperationCanceledException)
                {
                }
            });
        }
        catch
        {
            // Ignore watcher races
        }
    }

    private void PushToWeb(string type, object payload)
    {
        if (!_webViewReady) return;

        var json = JsonSerializer.Serialize(new { type, payload }, ZsaJsonOptions.Default);
        Dispatcher.InvokeAsync(() =>
        {
            try
            {
                WebView.CoreWebView2?.PostWebMessageAsJson(json);
            }
            catch
            {
                // Ignore if window is closing
            }
        });
    }

    private static string GetString(JsonElement el, string prop)
    {
        if (el.ValueKind == JsonValueKind.Object &&
            el.TryGetProperty(prop, out var v) &&
            v.ValueKind == JsonValueKind.String)
        {
            return v.GetString() ?? string.Empty;
        }

        return string.Empty;
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        _stateDebounceCts?.Cancel();
        _stateDebounceCts?.Dispose();
        if (_stateWatcher is not null)
        {
            _stateWatcher.EnableRaisingEvents = false;
            _stateWatcher.Dispose();
            _stateWatcher = null;
        }
    }
}
