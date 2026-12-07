using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using ZsaOs.Core.Models;
using ZsaOs.Zas.Services;

namespace ZsaOs.Zas;

public partial class MainWindow : Window
{
    private const string VirtualHostName = "zas.local";
    private const string StudyRequestFileName = "zas_study_request.json";

    private readonly ZasStateReader _stateReader = new();
    private readonly SystemStatsService _statsService = new();
    private readonly ZasOfflineEngine _offlineEngine;
    private readonly ZasAiProxyClient _aiClient = new();
    private readonly string _zsaDataDir;
    private readonly string _studyRequestPath;
    private readonly object _studyLock = new();
    private readonly SemaphoreSlim _studyReadGate = new(1, 1);

    private FileSystemWatcher? _studyWatcher;
    private System.Threading.Timer? _studyDebounceTimer;
    private StudyPrepRequest? _pendingStudyPrepRequest;
    private string _lastConsumedSignature = string.Empty;
    private DateTimeOffset _lastConsumedAt = DateTimeOffset.MinValue;
    private CancellationTokenSource? _activeRequestCts;
    private bool _webViewReady;
    private bool _initStatePushed;
    private bool _isClosing;

    public MainWindow()
    {
        InitializeComponent();
        _offlineEngine = new ZasOfflineEngine(_statsService);
        _zsaDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZSA_OS");
        _studyRequestPath = Path.Combine(_zsaDataDir, StudyRequestFileName);

        ZsaOs.Indeks.WindowMotion.Attach(this);
        StartStudyRequestWatcher();

        Loaded += async (_, _) =>
        {
            _ = CheckStartupStudyRequestAsync();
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
                    lock (_studyLock)
                    {
                        _initStatePushed = true;
                    }
                    FlushPendingStudyPrepRequest();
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
                    await PushInitStateAsync();
                    if (_webViewReady)
                    {
                        lock (_studyLock)
                        {
                            _initStatePushed = true;
                        }
                        FlushPendingStudyPrepRequest();
                    }
                    break;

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
            PushToWeb("chat_reply", new
            {
                requestId = GetString(payload, "requestId"),
                ok = false,
                reply = $"Wystąpił błąd wewnętrzny: {ex.Message}",
                source = "system",
                notConfigured = false,
                fallbackFromAi = false
            });
        }
    }

    private async Task PushInitStateAsync()
    {
        var ctx = _stateReader.ReadContext();
        var stats = await _statsService.CaptureAsync();

        PushToWeb("init_state", new
        {
            version = "9.4.3",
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
        var studyPrep = TryParseStudyPrepPayload(payload);
        var studyAction = GetString(payload, "studyAction").Trim().ToLowerInvariant();
        var studyRound = GetInt(payload, "studyRound", 1);

        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        _activeRequestCts?.Cancel();
        _activeRequestCts = new CancellationTokenSource();
        var ct = _activeRequestCts.Token;

        var ctx = _stateReader.ReadContext();
        ZasReply reply;
        bool fallbackFromAi = false;

        if (mode == "ai")
        {
            reply = await _aiClient.SendAsync(
                ctx.BillingServerUrl,
                message,
                history,
                ctx.StudentName,
                ctx.ActiveClass,
                ct);

            if (!reply.Ok && studyPrep is not null)
            {
                fallbackFromAi = true;
                reply = _offlineEngine.BuildStudyPrepReply(
                    studyPrep,
                    ctx,
                    string.IsNullOrWhiteSpace(studyAction) ? "followup" : studyAction,
                    studyRound,
                    message,
                    aiFailureReason: reply.Reply);
            }
        }
        else if (studyPrep is not null && (studyAction == "initial" || studyAction == "new_questions"))
        {
            reply = _offlineEngine.BuildStudyPrepReply(
                studyPrep,
                ctx,
                studyAction,
                studyRound,
                message,
                aiFailureReason: null);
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
            actionExecuted = reply.ActionExecuted,
            fallbackFromAi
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

    private void StartStudyRequestWatcher()
    {
        try
        {
            Directory.CreateDirectory(_zsaDataDir);

            var watcher = new FileSystemWatcher(_zsaDataDir, "zas_study_request*")
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.Size,
                IncludeSubdirectories = false
            };

            watcher.Created += OnStudyRequestFileEvent;
            watcher.Changed += OnStudyRequestFileEvent;
            watcher.Renamed += OnStudyRequestFileRenamed;
            watcher.EnableRaisingEvents = true;

            _studyWatcher = watcher;
        }
        catch
        {
            // Non-fatal if watcher cannot be initialized
        }
    }

    private void OnStudyRequestFileEvent(object sender, FileSystemEventArgs e)
    {
        if (!string.Equals(Path.GetFileName(e.FullPath), StudyRequestFileName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ScheduleStudyRequestRead(250);
    }

    private void OnStudyRequestFileRenamed(object sender, RenamedEventArgs e)
    {
        if (!string.Equals(Path.GetFileName(e.FullPath), StudyRequestFileName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ScheduleStudyRequestRead(250);
    }

    private void ScheduleStudyRequestRead(int delayMs)
    {
        lock (_studyLock)
        {
            if (_isClosing) return;
            _studyDebounceTimer?.Dispose();
            _studyDebounceTimer = new System.Threading.Timer(
                _ => _ = TryConsumeStudyRequestAsync(fromCliFlag: false, initialStartupCheck: false),
                null,
                delayMs,
                Timeout.Infinite);
        }
    }

    private async Task CheckStartupStudyRequestAsync()
    {
        var hasCliFlag = App.StartedWithStudyPrep ||
            Environment.GetCommandLineArgs().Any(arg =>
                string.Equals(arg, "--study-prep", StringComparison.OrdinalIgnoreCase) ||
                arg.StartsWith("--study-prep=", StringComparison.OrdinalIgnoreCase));

        if (!hasCliFlag && !File.Exists(_studyRequestPath))
        {
            return;
        }

        // Small wait if Shell just spawned ZAS with --study-prep while flushing the JSON file
        if (hasCliFlag && !File.Exists(_studyRequestPath))
        {
            for (int i = 0; i < 6 && !File.Exists(_studyRequestPath) && !_isClosing; i++)
            {
                await Task.Delay(75);
            }
        }

        await TryConsumeStudyRequestAsync(fromCliFlag: hasCliFlag, initialStartupCheck: true);
    }

    private async Task TryConsumeStudyRequestAsync(bool fromCliFlag, bool initialStartupCheck)
    {
        if (_isClosing) return;

        bool entered = false;
        try
        {
            await _studyReadGate.WaitAsync();
            entered = true;
            if (_isClosing || !File.Exists(_studyRequestPath))
            {
                return;
            }

            // On plain startup (without --study-prep), discard very old leftover files instead of re-triggering
            if (initialStartupCheck && !fromCliFlag)
            {
                try
                {
                    var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(_studyRequestPath);
                    if (age > TimeSpan.FromMinutes(10))
                    {
                        TryDeleteFileWithRetry(_studyRequestPath);
                        return;
                    }
                }
                catch
                {
                    // Proceed with read attempt
                }
            }

            string? rawJson = null;
            for (int attempt = 0; attempt < 5 && !_isClosing; attempt++)
            {
                try
                {
                    using var stream = new FileStream(_studyRequestPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    rawJson = await reader.ReadToEndAsync();
                    break;
                }
                catch (IOException)
                {
                    await Task.Delay(60);
                }
                catch (UnauthorizedAccessException)
                {
                    await Task.Delay(60);
                }
            }

            // Always consume/delete the request file so it cannot re-trigger on restart
            TryDeleteFileWithRetry(_studyRequestPath);

            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return;
            }

            var req = ParseStudyPrepJson(rawJson);
            if (req is null)
            {
                return;
            }

            var signature = $"{req.RequestedAtUtc}|{req.Subject}|{req.Type}|{req.Topic}|{req.DateIso}";
            var now = DateTimeOffset.UtcNow;
            lock (_studyLock)
            {
                if (string.Equals(_lastConsumedSignature, signature, StringComparison.Ordinal) &&
                    (now - _lastConsumedAt) < TimeSpan.FromSeconds(2))
                {
                    return;
                }

                _lastConsumedSignature = signature;
                _lastConsumedAt = now;
            }

            if (string.IsNullOrWhiteSpace(req.ClassName))
            {
                var ctx = _stateReader.ReadContext();
                if (!string.IsNullOrWhiteSpace(ctx.ActiveClass))
                {
                    req = req with { ClassName = ctx.ActiveClass };
                }
            }

            DeliverStudyPrepRequest(req);
        }
        catch (ObjectDisposedException)
        {
            // Window closing
        }
        catch
        {
            // Ignore malformed or transient study request file errors
        }
        finally
        {
            if (entered)
            {
                try { _studyReadGate.Release(); } catch { }
            }
        }
    }

    private static StudyPrepRequest? ParseStudyPrepJson(string rawJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var subject = GetStringIgnoreCase(root, "subject").Trim();
            var type = GetStringIgnoreCase(root, "type").Trim();
            var topic = GetStringIgnoreCase(root, "topic").Trim();
            var dateIso = GetStringIgnoreCase(root, "dateIso").Trim();
            var room = GetStringIgnoreCase(root, "room").Trim();
            var className = GetStringIgnoreCase(root, "className").Trim();
            var requestedAtUtc = GetStringIgnoreCase(root, "requestedAtUtc").Trim();

            if (string.IsNullOrWhiteSpace(subject) && string.IsNullOrWhiteSpace(topic))
            {
                return null;
            }

            return new StudyPrepRequest(
                Subject: string.IsNullOrWhiteSpace(subject) ? "Przedmiot" : subject,
                Type: string.IsNullOrWhiteSpace(type) ? "Sprawdzian" : type,
                Topic: topic,
                DateIso: dateIso,
                Room: room,
                ClassName: className,
                RequestedAtUtc: requestedAtUtc);
        }
        catch
        {
            return null;
        }
    }

    private void DeliverStudyPrepRequest(StudyPrepRequest req)
    {
        bool canPushNow;
        lock (_studyLock)
        {
            if (_isClosing) return;

            if (_webViewReady && _initStatePushed)
            {
                canPushNow = true;
            }
            else
            {
                _pendingStudyPrepRequest = req;
                canPushNow = false;
            }
        }

        BringWindowToFront();

        if (canPushNow)
        {
            PushStudyPrepToWeb(req);
        }
    }

    private void FlushPendingStudyPrepRequest()
    {
        StudyPrepRequest? pending;
        lock (_studyLock)
        {
            if (_isClosing || !_webViewReady || !_initStatePushed || _pendingStudyPrepRequest is null)
            {
                return;
            }

            pending = _pendingStudyPrepRequest;
            _pendingStudyPrepRequest = null;
        }

        PushStudyPrepToWeb(pending);
    }

    private void PushStudyPrepToWeb(StudyPrepRequest req)
    {
        PushToWeb("study_prep_request", new
        {
            subject = req.Subject,
            type = req.Type,
            topic = req.Topic,
            dateIso = req.DateIso,
            room = req.Room,
            className = req.ClassName,
            requestedAtUtc = req.RequestedAtUtc
        });
    }

    private void BringWindowToFront()
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (_isClosing) return;
            try
            {
                if (WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                }

                if (!IsVisible)
                {
                    Show();
                }

                var wasTopmost = Topmost;
                Topmost = true;
                Activate();
                Topmost = wasTopmost;
                Focus();
            }
            catch
            {
                // Ignore if window cannot be focused
            }
        });
    }

    private static void TryDeleteFileWithRetry(string path)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                return;
            }
            catch
            {
                Thread.Sleep(50);
            }
        }
    }

    private static StudyPrepRequest? TryParseStudyPrepPayload(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object ||
            !payload.TryGetProperty("studyPrep", out var sp) ||
            sp.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var subject = GetStringIgnoreCase(sp, "subject").Trim();
        var type = GetStringIgnoreCase(sp, "type").Trim();
        var topic = GetStringIgnoreCase(sp, "topic").Trim();
        var dateIso = GetStringIgnoreCase(sp, "dateIso").Trim();
        var room = GetStringIgnoreCase(sp, "room").Trim();
        var className = GetStringIgnoreCase(sp, "className").Trim();
        var requestedAtUtc = GetStringIgnoreCase(sp, "requestedAtUtc").Trim();

        if (string.IsNullOrWhiteSpace(subject) && string.IsNullOrWhiteSpace(topic))
        {
            return null;
        }

        return new StudyPrepRequest(
            Subject: string.IsNullOrWhiteSpace(subject) ? "Przedmiot" : subject,
            Type: string.IsNullOrWhiteSpace(type) ? "Sprawdzian" : type,
            Topic: topic,
            DateIso: dateIso,
            Room: room,
            ClassName: className,
            RequestedAtUtc: requestedAtUtc);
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

    private static string GetStringIgnoreCase(JsonElement el, string prop)
    {
        if (el.ValueKind != JsonValueKind.Object)
        {
            return string.Empty;
        }

        if (el.TryGetProperty(prop, out var exact) && exact.ValueKind == JsonValueKind.String)
        {
            return exact.GetString() ?? string.Empty;
        }

        foreach (var property in el.EnumerateObject())
        {
            if (string.Equals(property.Name, prop, StringComparison.OrdinalIgnoreCase) &&
                property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString() ?? string.Empty;
            }
        }

        return string.Empty;
    }

    private static int GetInt(JsonElement el, string prop, int fallback)
    {
        if (el.ValueKind == JsonValueKind.Object &&
            el.TryGetProperty(prop, out var v) &&
            v.ValueKind == JsonValueKind.Number &&
            v.TryGetInt32(out var num))
        {
            return num;
        }
        return fallback;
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
        lock (_studyLock)
        {
            _isClosing = true;
            _studyDebounceTimer?.Dispose();
            _studyDebounceTimer = null;
        }

        if (_studyWatcher is not null)
        {
            try
            {
                _studyWatcher.EnableRaisingEvents = false;
                _studyWatcher.Dispose();
            }
            catch
            {
                // Ignore watcher cleanup errors
            }
            _studyWatcher = null;
        }

        _activeRequestCts?.Cancel();
        _aiClient.Dispose();
    }
}
