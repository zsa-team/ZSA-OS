using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using ZsaOs.Core.Models;
using ZsaOs.Zas.Services;

namespace ZsaOs.Zas;

public partial class MainWindow : Window
{
    private const string VirtualHostName = "zas.local";

    private readonly ZasStateReader _stateReader = new();
    private readonly SystemStatsService _statsService = new();
    private readonly ZasOfflineEngine _offlineEngine;
    private readonly ZasAiProxyClient _aiClient = new();
    private CancellationTokenSource? _activeRequestCts;
    private bool _webViewReady;

    public MainWindow()
    {
        InitializeComponent();
        _offlineEngine = new ZasOfflineEngine(_statsService);
        ZsaOs.Indeks.WindowMotion.Attach(this);
        Loaded += async (_, _) => await InitWebViewAsync();
        Closing += OnWindowClosing;
    }

    private async Task InitWebViewAsync()
    {
        try
        {
            var userDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZAS",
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
            WebView.CoreWebView2.NewWindowRequested += (_, window) => window.Handled = true;
            WebView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
            WebView.CoreWebView2.NavigationCompleted += async (_, args) =>
            {
                if (args.IsSuccess)
                {
                    _webViewReady = true;
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    ErrorOverlay.Visibility = Visibility.Collapsed;
                    await PushInitStateAsync();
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
            _ = HandleWebMessageAsync(type, payload);
        }
        catch
        {
            // Ignore malformed bridge messages
        }
    }

    private async Task HandleWebMessageAsync(string type, JsonElement payload)
    {
        try
        {
            switch (type)
            {
                case "get_init_state":
                case "refresh_context":
                    await PushInitStateAsync();
                    break;

                case "send_message":
                    await HandleSendMessageAsync(payload);
                    break;

                case "quick_action":
                    await HandleQuickActionAsync(payload);
                    break;

                case "copy_text":
                    var text = GetString(payload, "text");
                    if (!string.IsNullOrEmpty(text))
                    {
                        Dispatcher.Invoke(() => Clipboard.SetText(text));
                    }
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer request
        }
        catch (Exception ex)
        {
            PushToWeb("chat_reply", new ZasReply(false, $"Wystąpił błąd wewnętrzny: {ex.Message}", "system"));
        }
    }

    private async Task PushInitStateAsync()
    {
        var ctx = _stateReader.ReadContext();
        var stats = await _statsService.CaptureAsync();

        PushToWeb("init_state", new
        {
            version = "9.1.0",
            studentName = ctx.StudentName,
            activeClass = ctx.ActiveClass,
            stationName = ctx.StationName,
            schoolName = ctx.SchoolName,
            librusConnected = ctx.LibrusConnected,
            currentLesson = ctx.CurrentLessonSummary,
            nextLesson = ctx.NextLessonSummary,
            pcStats = stats
        });
    }

    private async Task HandleSendMessageAsync(JsonElement payload)
    {
        var mode = GetString(payload, "mode").Trim().ToLowerInvariant();
        var message = GetString(payload, "message").Trim();
        var requestId = GetString(payload, "requestId");
        var history = GetHistory(payload);

        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        _activeRequestCts?.Cancel();
        _activeRequestCts = new CancellationTokenSource();
        var ct = _activeRequestCts.Token;

        var ctx = _stateReader.ReadContext();
        ZasReply reply;

        if (mode == "ai")
        {
            reply = await _aiClient.SendAsync(
                ctx.BillingServerUrl,
                message,
                history,
                ctx.StudentName,
                ctx.ActiveClass,
                ct);
        }
        else
        {
            reply = await _offlineEngine.AnswerAsync(message, ctx, ExecuteSystemAction, ct);
        }

        PushToWeb("chat_reply", new
        {
            requestId,
            ok = reply.Ok,
            reply = reply.Reply,
            source = reply.Source,
            notConfigured = reply.NotConfigured,
            actionExecuted = reply.ActionExecuted
        });
    }

    private async Task HandleQuickActionAsync(JsonElement payload)
    {
        var action = GetString(payload, "action").Trim().ToLowerInvariant();
        var requestId = GetString(payload, "requestId");

        var prompt = action switch
        {
            "lesson" => "Jaka lekcja?",
            "schedule" => "Plan lekcji",
            "pc_stats" => "Stan PC",
            "notepad" => "Otwórz Notatnik",
            "screenshot" => "Zrzut ekranu",
            _ => string.Empty
        };

        if (string.IsNullOrEmpty(prompt))
        {
            return;
        }

        var ctx = _stateReader.ReadContext();
        var reply = await _offlineEngine.AnswerAsync(prompt, ctx, ExecuteSystemAction);

        PushToWeb("chat_reply", new
        {
            requestId,
            ok = reply.Ok,
            reply = reply.Reply,
            source = reply.Source,
            notConfigured = false,
            actionExecuted = reply.ActionExecuted
        });

        // Also refresh top status strip
        await PushInitStateAsync();
    }

    private static string? ExecuteSystemAction(string actionId)
    {
        try
        {
            switch (actionId)
            {
                case "open_notepad":
                    Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true });
                    return null;

                case "screenshot":
                    try
                    {
                        Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true });
                    }
                    catch
                    {
                        Process.Start(new ProcessStartInfo("SnippingTool.exe") { UseShellExecute = true });
                    }
                    return null;

                default:
                    return "Nieznana akcja systemowa.";
            }
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    private void PushToWeb(string type, object payload)
    {
        if (!_webViewReady)
        {
            return;
        }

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

    private static List<ChatHistoryEntry> GetHistory(JsonElement el)
    {
        var list = new List<ChatHistoryEntry>();
        if (el.ValueKind == JsonValueKind.Object &&
            el.TryGetProperty("history", out var arr) &&
            arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                var role = GetString(item, "role");
                var content = GetString(item, "content");
                if (!string.IsNullOrWhiteSpace(role) && !string.IsNullOrWhiteSpace(content))
                {
                    list.Add(new ChatHistoryEntry(role, content));
                }
            }
        }
        return list;
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        _activeRequestCts?.Cancel();
        _aiClient.Dispose();
    }
}
