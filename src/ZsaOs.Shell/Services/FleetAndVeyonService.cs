using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// ZSA OS 9.4.2 Fleet Heartbeat + HMAC-SHA256 Signed Cloud Sync + Activity History Batcher + Silent Teacher/Veyon Channel + Veyon Approval Watcher.
/// - Auto-enrolls workstation via POST /api/fleet/enroll and signs cloud requests with HMAC-SHA256.
/// - Sends 60-second heartbeat to {BillingServerUrl}/api/fleet/heartbeat and executes returned admin/teacher commands (incl. teacher_exam, download_decision).
/// - Sends boot events, live exam progress, exam results, and security tamper alerts.
/// - Batches activity history (tab/search/download/app) every 20s to POST /api/fleet/history (automatically suppressed in Incognito Desktop mode).
/// </summary>
public sealed partial class FleetAndVeyonService : IDisposable
{
    private static readonly HttpClient DirectHttp = BuildHardenedHttpClient(allowProxy: false);
    private static readonly HttpClient ProxyHttp = BuildHardenedHttpClient(allowProxy: true);

    private static HttpClient BuildHardenedHttpClient(bool allowProxy)
    {
        var handler = new SocketsHttpHandler
        {
            UseProxy = allowProxy,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = TimeSpan.FromSeconds(8)
        };
        return new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
    }

    private static HttpClient GetCloudHttpClient(ZsaStateSnapshot snapshot) =>
        snapshot.Settings.AllowSystemProxyForCloud ? ProxyHttp : DirectHttp;

    private static readonly object VeyonLogLock = new();
    private readonly SemaphoreSlim _enrollLock = new(1, 1);
    private DateTimeOffset _lastEnrollAttemptUtc = DateTimeOffset.MinValue;
    private string _lastRecordedWindowKey = string.Empty;

    private delegate bool EnumChildProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumChildProc lpEnumFunc, IntPtr lParam);

    [GeneratedRegex(@"ZSA-ALLOW\s+(\d{1,3})", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex AllowMinutesRegex();

    private readonly EconomyService _economy;
    private readonly Action<string, string> _onAdminTroll;
    private readonly Action<string, string> _onAdminMessage;
    private readonly Action<string> _onAdminOpen;
    private readonly Action _onAdminAd;
    private readonly Action _onAdminOtaUpdate;
    private readonly Action<string, string> _onNotification;
    private readonly Action _onStateChanged;
    private readonly Func<bool>? _isIncognitoActive;
    private readonly Action<string, string, string>? _onDownloadDecision;
    private readonly Action<TeacherExamCommandPayload>? _onTeacherExam;

    private readonly DispatcherTimer _heartbeatTimer;
    private readonly DispatcherTimer _veyonWatcherTimer;
    private readonly DispatcherTimer _historyFlushTimer;
    private readonly ConcurrentQueue<ActivityHistoryItem> _activityQueue = new();
    private readonly HashSet<string> _seenCommandIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _seenVeyonApprovals = new(StringComparer.OrdinalIgnoreCase);

    private bool _heartbeatInFlight;
    private bool _veyonScanInFlight;
    private bool _historyFlushInFlight;
    private bool _disposed;

    private sealed record ActivityHistoryItem(string Kind, string Title, string Detail, string Timestamp);

    public static string VeyonAlertsLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZSA_OS",
        "veyon_alerts.log");

    public FleetAndVeyonService(
        EconomyService economy,
        Action<string, string> onAdminTroll,
        Action<string, string> onAdminMessage,
        Action<string> onAdminOpen,
        Action onAdminAd,
        Action onAdminOtaUpdate,
        Action<string, string> onNotification,
        Action onStateChanged,
        Func<bool>? isIncognitoActive = null,
        Action<string, string, string>? onDownloadDecision = null,
        Action<TeacherExamCommandPayload>? onTeacherExam = null)
    {
        _economy = economy;
        _onAdminTroll = onAdminTroll;
        _onAdminMessage = onAdminMessage;
        _onAdminOpen = onAdminOpen;
        _onAdminAd = onAdminAd;
        _onAdminOtaUpdate = onAdminOtaUpdate;
        _onNotification = onNotification;
        _onStateChanged = onStateChanged;
        _isIncognitoActive = isIncognitoActive;
        _onDownloadDecision = onDownloadDecision;
        _onTeacherExam = onTeacherExam;

        _heartbeatTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(60)
        };
        _heartbeatTimer.Tick += async (_, _) => await SendHeartbeatAsync();

        _veyonWatcherTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _veyonWatcherTimer.Tick += async (_, _) => await ScanVeyonApprovalWindowsAsync();

        _historyFlushTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(20)
        };
        _historyFlushTimer.Tick += async (_, _) => await FlushActivityHistoryAsync();
    }

    public void Start()
    {
        if (_disposed) return;

        if (!_heartbeatTimer.IsEnabled)
        {
            _heartbeatTimer.Start();
            _ = SendHeartbeatAsync();
        }

        if (!_veyonWatcherTimer.IsEnabled)
        {
            _veyonWatcherTimer.Start();
        }

        if (!_historyFlushTimer.IsEnabled)
        {
            _historyFlushTimer.Start();
        }

        ZsaLogger.LogInfo("FleetVeyon", "Uruchomiono Fleet Heartbeat (60s), historię aktywności (20s) oraz obserwator Veyon (3s).");
    }

    public void Stop()
    {
        _heartbeatTimer.Stop();
        _veyonWatcherTimer.Stop();
        _historyFlushTimer.Stop();
    }

    public void RecordWindowActivity(string processName, string title)
    {
        if (_disposed) return;
        if (_isIncognitoActive?.Invoke() == true) return;

        string proc = (processName ?? string.Empty).Trim();
        string cleanTitle = (title ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(proc) && string.IsNullOrWhiteSpace(cleanTitle)) return;

        string dedupKey = $"{proc}|{cleanTitle}";
        if (string.Equals(dedupKey, _lastRecordedWindowKey, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        _lastRecordedWindowKey = dedupKey;

        if (TryExtractSearchQuery(cleanTitle, out string searchQuery, out string engine))
        {
            RecordActivity("search", searchQuery, $"{engine} ({proc})");
        }
        else
        {
            RecordActivity("app", string.IsNullOrWhiteSpace(proc) ? "App" : proc, cleanTitle);
        }
    }

    private static bool TryExtractSearchQuery(string title, out string query, out string engine)
    {
        query = string.Empty;
        engine = string.Empty;
        if (string.IsNullOrWhiteSpace(title)) return false;

        string[] suffixes =
        {
            " - Szukaj w Google",
            " - Google Search",
            " — Google Search",
            " - Bing",
            " - Search",
            " at DuckDuckGo",
            " — DuckDuckGo",
            " - YouTube"
        };

        foreach (var suffix in suffixes)
        {
            int idx = title.IndexOf(suffix, StringComparison.OrdinalIgnoreCase);
            if (idx > 1)
            {
                string raw = title[..idx].Trim();
                // Strip leading notification count like "(2) "
                if (raw.StartsWith('('))
                {
                    int close = raw.IndexOf(')');
                    if (close > 0 && close < 6)
                    {
                        raw = raw[(close + 1)..].Trim();
                    }
                }
                if (raw.Length >= 2 && !string.Equals(raw, "YouTube", StringComparison.OrdinalIgnoreCase))
                {
                    query = raw;
                    engine = suffix.Contains("Google", StringComparison.OrdinalIgnoreCase) ? "Google"
                        : suffix.Contains("Bing", StringComparison.OrdinalIgnoreCase) || suffix.Contains("Search", StringComparison.OrdinalIgnoreCase) ? "Bing"
                        : suffix.Contains("DuckDuckGo", StringComparison.OrdinalIgnoreCase) ? "DuckDuckGo"
                        : "YouTube";
                    return true;
                }
            }
        }

        return false;
    }

    private static HttpRequestMessage CreateSignedCloudRequest(
        HttpMethod method,
        string serverUrl,
        string path,
        string bodyJson,
        string deviceId,
        string deviceToken,
        string deviceSecret)
    {
        string normalizedPath = path.StartsWith('/') ? path : "/" + path;
        string ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        string nonce = Guid.NewGuid().ToString("N");
        string bodyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(bodyJson ?? string.Empty))).ToLowerInvariant();
        string canonical = $"{method.Method.ToUpperInvariant()}\n{normalizedPath}\n{ts}\n{nonce}\n{bodyHash}";

        var req = new HttpRequestMessage(method, $"{serverUrl.TrimEnd('/')}{normalizedPath}")
        {
            Content = new StringContent(bodyJson ?? "{}", Encoding.UTF8, "application/json")
        };

        req.Headers.TryAddWithoutValidation("X-ZSA-Device-Id", deviceId);
        req.Headers.TryAddWithoutValidation("X-ZSA-Timestamp", ts);
        req.Headers.TryAddWithoutValidation("X-ZSA-Nonce", nonce);

        if (!string.IsNullOrWhiteSpace(deviceToken))
        {
            req.Headers.TryAddWithoutValidation("X-ZSA-Device-Token", deviceToken);
        }

        if (!string.IsNullOrWhiteSpace(deviceSecret))
        {
            byte[] keyBytes = Encoding.UTF8.GetBytes(deviceSecret);
            byte[] msgBytes = Encoding.UTF8.GetBytes(canonical);
            string sig = Convert.ToHexString(HMACSHA256.HashData(keyBytes, msgBytes)).ToLowerInvariant();
            req.Headers.TryAddWithoutValidation("X-ZSA-Signature", sig);
        }

        return req;
    }

    private async Task<(string Token, string Secret)> EnsureDeviceEnrolledAsync(ZsaStateSnapshot snapshot, string serverUrl)
    {
        string token = snapshot.Settings.DeviceAuthToken ?? string.Empty;
        string secret = snapshot.Settings.DeviceAuthSecret ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(token) && !string.IsNullOrWhiteSpace(secret))
        {
            return (token, secret);
        }

        if (DateTimeOffset.UtcNow - _lastEnrollAttemptUtc < TimeSpan.FromMinutes(3))
        {
            return (token, secret);
        }

        await _enrollLock.WaitAsync().ConfigureAwait(false);
        try
        {
            var latest = _economy.GetSnapshot();
            if (!string.IsNullOrWhiteSpace(latest.Settings.DeviceAuthToken) &&
                !string.IsNullOrWhiteSpace(latest.Settings.DeviceAuthSecret))
            {
                return (latest.Settings.DeviceAuthToken, latest.Settings.DeviceAuthSecret);
            }

            if (DateTimeOffset.UtcNow - _lastEnrollAttemptUtc < TimeSpan.FromMinutes(3))
            {
                return (latest.Settings.DeviceAuthToken ?? string.Empty, latest.Settings.DeviceAuthSecret ?? string.Empty);
            }

            _lastEnrollAttemptUtc = DateTimeOffset.UtcNow;

            string deviceId = Environment.MachineName;
            string stationDisplayName = !string.IsNullOrWhiteSpace(latest.StationDisplayName)
                ? latest.StationDisplayName
                : Environment.MachineName;

            var enrollPayload = new
            {
                deviceId,
                hostName = stationDisplayName,
                stationDisplayName,
                room = latest.RoomNumber ?? string.Empty,
                version = ZsaVersionInfo.AppVersion
            };

            string json = JsonSerializer.Serialize(enrollPayload, ZsaJsonOptions.Default);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await GetCloudHttpClient(latest).PostAsync($"{serverUrl}/api/fleet/enroll", content).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                ZsaLogger.LogWarn("FleetVeyon", $"Auto-enroll /api/fleet/enroll zwrócił HTTP {(int)resp.StatusCode}.");
                return (string.Empty, string.Empty);
            }

            string respText = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(respText) ? "{}" : respText);
            var root = doc.RootElement;

            string newToken = FirstNonEmpty(GetStringProp(root, "deviceToken"), GetStringProp(root, "token"));
            string newSecret = FirstNonEmpty(GetStringProp(root, "deviceSecret"), GetStringProp(root, "secret"));

            if (!string.IsNullOrWhiteSpace(newToken) && !string.IsNullOrWhiteSpace(newSecret))
            {
                var updatedSettings = latest.Settings;
                updatedSettings.DeviceAuthToken = newToken;
                updatedSettings.DeviceAuthSecret = newSecret;
                _economy.UpdateSettings(updatedSettings);
                ZsaLogger.LogInfo("FleetVeyon", $"Zarejestrowano stanowisko '{deviceId}' w chmurze ZSA OS 9.4 (HMAC-SHA256 aktywny).");
                return (newToken, newSecret);
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FleetVeyon", $"Błąd auto-rejestracji urządzenia /api/fleet/enroll: {ex.Message}");
        }
        finally
        {
            _enrollLock.Release();
        }

        return (token, secret);
    }

    private async Task<HttpResponseMessage?> SendSignedCloudPostAsync(string path, object payload, ZsaStateSnapshot? explicitSnapshot = null)
    {
        var snapshot = explicitSnapshot ?? _economy.GetSnapshot();
        var serverUrl = (snapshot.Settings.BillingServerUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(serverUrl)) return null;

        var (token, secret) = await EnsureDeviceEnrolledAsync(snapshot, serverUrl).ConfigureAwait(false);
        string json = JsonSerializer.Serialize(payload, ZsaJsonOptions.Default);
        using var req = CreateSignedCloudRequest(HttpMethod.Post, serverUrl, path, json, Environment.MachineName, token, secret);
        return await GetCloudHttpClient(snapshot).SendAsync(req).ConfigureAwait(false);
    }

    public async Task SendBootEventAsync()
    {
        if (_disposed) return;
        try
        {
            var snapshot = _economy.GetSnapshot();
            string deviceId = Environment.MachineName;
            string stationDisplayName = !string.IsNullOrWhiteSpace(snapshot.StationDisplayName)
                ? snapshot.StationDisplayName
                : Environment.MachineName;

            var payload = new
            {
                deviceId,
                hostName = stationDisplayName,
                stationDisplayName,
                room = snapshot.RoomNumber ?? string.Empty,
                roomNumber = snapshot.RoomNumber ?? string.Empty,
                studentName = snapshot.UserName ?? string.Empty,
                version = ZsaVersionInfo.AppVersion,
                weakPcMode = snapshot.Settings.WeakPcPerformanceMode,
                timestamp = DateTimeOffset.UtcNow.ToString("O")
            };

            using var resp = await SendSignedCloudPostAsync("/api/fleet/boot-event", payload, snapshot).ConfigureAwait(false);
            if (resp is not null && !resp.IsSuccessStatusCode)
            {
                ZsaLogger.LogWarn("FleetVeyon", $"Wysyłka /api/fleet/boot-event zwróciła HTTP {(int)resp.StatusCode}.");
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FleetVeyon", $"Nie udało się wysłać zdarzenia startu /api/fleet/boot-event: {ex.Message}");
        }
    }

    public async Task SendExamProgressAsync(
        string examId,
        string subject,
        int currentQuestion,
        int totalQuestions,
        int currentScore,
        string status)
    {
        if (_disposed) return;
        try
        {
            var snapshot = _economy.GetSnapshot();
            string stationDisplayName = !string.IsNullOrWhiteSpace(snapshot.StationDisplayName)
                ? snapshot.StationDisplayName
                : Environment.MachineName;

            var payload = new
            {
                deviceId = Environment.MachineName,
                hostName = stationDisplayName,
                stationDisplayName,
                room = snapshot.RoomNumber ?? string.Empty,
                studentName = snapshot.UserName ?? string.Empty,
                examId = examId ?? string.Empty,
                subject = subject ?? "INF.03",
                currentQuestion,
                totalQuestions,
                currentScore,
                status = string.IsNullOrWhiteSpace(status) ? "in_progress" : status,
                timestamp = DateTimeOffset.UtcNow.ToString("O")
            };

            using var resp = await SendSignedCloudPostAsync("/api/exams/progress", payload, snapshot).ConfigureAwait(false);
            if (resp is not null && !resp.IsSuccessStatusCode)
            {
                ZsaLogger.LogWarn("FleetVeyon", $"Wysyłka /api/exams/progress zwróciła HTTP {(int)resp.StatusCode}.");
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FleetVeyon", $"Nie udało się wysłać postępu egzaminu: {ex.Message}");
        }
    }

    public async Task SendExamResultAsync(
        string examId,
        string kind,
        string subject,
        int score,
        int total,
        bool passed,
        int durationSec,
        int attemptNumber)
    {
        if (_disposed) return;
        try
        {
            var snapshot = _economy.GetSnapshot();
            string stationDisplayName = !string.IsNullOrWhiteSpace(snapshot.StationDisplayName)
                ? snapshot.StationDisplayName
                : Environment.MachineName;
            int percent = total > 0 ? (int)Math.Round((score / (double)total) * 100.0) : 0;

            var payload = new
            {
                deviceId = Environment.MachineName,
                hostName = stationDisplayName,
                stationDisplayName,
                room = snapshot.RoomNumber ?? string.Empty,
                studentName = snapshot.UserName ?? string.Empty,
                examId = examId ?? string.Empty,
                kind = string.IsNullOrWhiteSpace(kind) ? "boot_exam" : kind,
                subject = subject ?? "INF.03",
                score,
                total,
                percent,
                passed,
                durationSec = Math.Max(0, durationSec),
                attemptNumber = Math.Max(1, attemptNumber),
                version = ZsaVersionInfo.AppVersion,
                timestamp = DateTimeOffset.UtcNow.ToString("O")
            };

            using var resp = await SendSignedCloudPostAsync("/api/exams/result", payload, snapshot).ConfigureAwait(false);
            if (resp is not null && !resp.IsSuccessStatusCode)
            {
                ZsaLogger.LogWarn("FleetVeyon", $"Wysyłka /api/exams/result zwróciła HTTP {(int)resp.StatusCode}.");
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FleetVeyon", $"Nie udało się wysłać wyniku egzaminu: {ex.Message}");
        }
    }

    public async Task SendSecurityTamperAlertAsync(string reason)
    {
        if (_disposed) return;
        try
        {
            var snapshot = _economy.GetSnapshot();
            string deviceId = Environment.MachineName;
            string stationDisplayName = !string.IsNullOrWhiteSpace(snapshot.StationDisplayName)
                ? snapshot.StationDisplayName
                : Environment.MachineName;
            var nowUtc = DateTimeOffset.UtcNow;
            string cleanReason = string.IsNullOrWhiteSpace(reason) ? "Wykryto manipulację zaszyfrowaną bazą ZSA OS." : reason.Trim();

            AppendSilentVeyonLog(nowUtc, deviceId, stationDisplayName, snapshot.UserName, "SECURITY_TAMPER", cleanReason);

            var payload = new
            {
                deviceId,
                hostName = stationDisplayName,
                stationDisplayName,
                roomNumber = snapshot.RoomNumber ?? string.Empty,
                studentName = snapshot.UserName,
                violationType = "SECURITY_TAMPER",
                targetName = cleanReason,
                isUltra = snapshot.IsUltra,
                isMaxOrUltra = snapshot.IsMaxOrUltra,
                timestamp = nowUtc
            };

            using var resp = await SendSignedCloudPostAsync("/api/teacher/alert", payload, snapshot).ConfigureAwait(false);
            if (resp is not null && !resp.IsSuccessStatusCode)
            {
                ZsaLogger.LogWarn("FleetVeyon", $"Wysyłka SECURITY_TAMPER zwróciła HTTP {(int)resp.StatusCode}.");
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FleetVeyon", $"Nie udało się wysłać alertu SECURITY_TAMPER: {ex.Message}");
        }
    }

    public void RecordActivity(string kind, string title, string detail = "")
    {
        if (_disposed) return;
        if (_isIncognitoActive?.Invoke() == true) return;

        var cleanKind = string.IsNullOrWhiteSpace(kind) ? "event" : kind.Trim().ToLowerInvariant();
        var cleanTitle = (title ?? string.Empty).Trim();
        var cleanDetail = (detail ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanTitle) && string.IsNullOrWhiteSpace(cleanDetail)) return;

        _activityQueue.Enqueue(new ActivityHistoryItem(
            cleanKind,
            cleanTitle.Length > 180 ? cleanTitle[..180] : cleanTitle,
            cleanDetail.Length > 300 ? cleanDetail[..300] : cleanDetail,
            DateTimeOffset.UtcNow.ToString("O")));

        while (_activityQueue.Count > 120 && _activityQueue.TryDequeue(out _)) { }
    }

    public async Task FlushActivityHistoryAsync()
    {
        if (_disposed || _historyFlushInFlight || _activityQueue.IsEmpty) return;
        if (_isIncognitoActive?.Invoke() == true)
        {
            while (_activityQueue.TryDequeue(out _)) { }
            return;
        }

        var snapshot = _economy.GetSnapshot();
        var serverUrl = (snapshot.Settings.BillingServerUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(serverUrl)) return;

        var batch = new List<object>(60);
        while (batch.Count < 60 && _activityQueue.TryDequeue(out var item))
        {
            batch.Add(new
            {
                kind = item.Kind,
                title = item.Title,
                detail = item.Detail,
                timestamp = item.Timestamp
            });
        }

        if (batch.Count == 0) return;

        _historyFlushInFlight = true;
        try
        {
            string stationDisplayName = !string.IsNullOrWhiteSpace(snapshot.StationDisplayName)
                ? snapshot.StationDisplayName
                : Environment.MachineName;

            var payload = new
            {
                deviceId = Environment.MachineName,
                hostName = stationDisplayName,
                room = snapshot.RoomNumber ?? string.Empty,
                studentName = snapshot.UserName ?? string.Empty,
                entries = batch
            };

            using var resp = await SendSignedCloudPostAsync("/api/fleet/history", payload, snapshot).ConfigureAwait(false);
            if (resp is not null && !resp.IsSuccessStatusCode)
            {
                ZsaLogger.LogWarn("FleetVeyon", $"Wysyłka /api/fleet/history zwróciła HTTP {(int)resp.StatusCode}.");
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FleetVeyon", $"Wysyłka historii aktywności nie powiodła się: {ex.Message}");
        }
        finally
        {
            _historyFlushInFlight = false;
        }
    }

    public async Task SendHeartbeatAsync()
    {
        if (_disposed || _heartbeatInFlight) return;

        var snapshot = _economy.GetSnapshot();
        var serverUrl = (snapshot.Settings.BillingServerUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(serverUrl)) return;

        _heartbeatInFlight = true;
        try
        {
            string deviceId = Environment.MachineName;
            string stationDisplayName = !string.IsNullOrWhiteSpace(snapshot.StationDisplayName)
                ? snapshot.StationDisplayName
                : Environment.MachineName;

            string activeApp = await Task.Run(GetForegroundAppSummary).ConfigureAwait(false);

            var payload = new
            {
                deviceId,
                hostName = stationDisplayName,
                stationDisplayName,
                room = snapshot.RoomNumber ?? string.Empty,
                roomNumber = snapshot.RoomNumber ?? string.Empty,
                studentName = snapshot.UserName,
                activeApp,
                activeWindow = activeApp,
                guardianEnabled = snapshot.Settings.GuardianEnabled,
                plan = snapshot.Subscription.PlanId,
                isMax = snapshot.IsMax,
                isMaxOrUltra = snapshot.IsMaxOrUltra,
                isUltra = snapshot.IsUltra,
                points = snapshot.Points,
                strikes = snapshot.ViolationStrikes,
                version = ZsaVersionInfo.AppVersion,
                librusHash = snapshot.LibrusAccountHash ?? string.Empty
            };

            using var resp = await SendSignedCloudPostAsync("/api/fleet/heartbeat", payload, snapshot).ConfigureAwait(false);

            if (resp is null || !resp.IsSuccessStatusCode)
            {
                return;
            }

            var respJson = await resp.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(respJson);

            if (doc.RootElement.TryGetProperty("commands", out var commandsEl) &&
                commandsEl.ValueKind == JsonValueKind.Array)
            {
                var clonedCommands = new List<JsonElement>();
                foreach (var cmd in commandsEl.EnumerateArray())
                {
                    clonedCommands.Add(cmd.Clone());
                }

                if (clonedCommands.Count > 0)
                {
                    DispatchOnUiThread(() => ProcessCommandsOnUiThread(clonedCommands, deviceId));
                }
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FleetVeyon", $"Heartbeat floty nie powiódł się: {ex.Message}");
        }
        finally
        {
            _heartbeatInFlight = false;
        }
    }

    private void ProcessCommandsOnUiThread(List<JsonElement> commands, string currentDeviceId)
    {
        if (_disposed) return;

        var snapshot = _economy.GetSnapshot();

        foreach (var cmd in commands)
        {
            try
            {
                string cmdId = GetStringProp(cmd, "id");
                if (string.IsNullOrWhiteSpace(cmdId))
                {
                    cmdId = GetStringProp(cmd, "commandId");
                }

                if (!string.IsNullOrWhiteSpace(cmdId) && !_seenCommandIds.Add(cmdId))
                {
                    continue;
                }

                string commandType = GetStringProp(cmd, "commandType");
                if (string.IsNullOrWhiteSpace(commandType))
                {
                    commandType = GetStringProp(cmd, "type");
                }

                JsonElement payload = default;
                bool hasPayload = cmd.TryGetProperty("payload", out var payloadProp) &&
                                  payloadProp.ValueKind == JsonValueKind.Object;
                if (hasPayload)
                {
                    payload = payloadProp;
                }

                switch (commandType.Trim().ToLowerInvariant())
                {
                    case "admin_troll":
                    {
                        if (snapshot.IsMaxOrUltra)
                        {
                            ZsaLogger.LogInfo("FleetVeyon", "Pominięto admin_troll — komputer posiada ZSA MAX / ULTRA (immunitet).");
                            break;
                        }

                        string trollType = hasPayload ? GetStringProp(payload, "trollType", "fps_1") : "fps_1";
                        string sender = hasPayload ? GetStringProp(payload, "senderLabel", "ADMIN ZSA") : "ADMIN ZSA";
                        _onAdminTroll(trollType, sender);
                        break;
                    }

                    case "admin_message":
                    case "admin_help":
                    {
                        string text = hasPayload
                            ? FirstNonEmpty(GetStringProp(payload, "message"), GetStringProp(payload, "text"), "Wiadomość od administratora ZSA OS.")
                            : "Wiadomość od administratora ZSA OS.";
                        string title = string.Equals(commandType, "admin_help", StringComparison.OrdinalIgnoreCase)
                            ? "Pomoc Administratora"
                            : "Komunikat Administratora";
                        _onAdminMessage(title, text);
                        break;
                    }

                    case "admin_open":
                    {
                        string target = hasPayload
                            ? FirstNonEmpty(GetStringProp(payload, "target"), GetStringProp(payload, "url"), GetStringProp(payload, "app"))
                            : string.Empty;
                        if (!string.IsNullOrWhiteSpace(target))
                        {
                            _onAdminOpen(target);
                        }
                        break;
                    }

                    case "admin_ad":
                    {
                        if (snapshot.IsMaxOrUltra)
                        {
                            ZsaLogger.LogInfo("FleetVeyon", "Pominięto admin_ad — komputer posiada ZSA MAX / ULTRA.");
                            break;
                        }

                        _onAdminAd();
                        break;
                    }

                    case "teacher_allow":
                    case "teacher_guardian_allow":
                    {
                        int durationMinutes = hasPayload ? GetIntProp(payload, "durationMinutes", 40) : 40;
                        string reason = hasPayload ? GetStringProp(payload, "reason") : string.Empty;
                        string scope = hasPayload ? GetStringProp(payload, "scope") : string.Empty;
                        bool isGuardianUnlock =
                            string.Equals(commandType, "teacher_guardian_allow", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(scope, "guardian", StringComparison.OrdinalIgnoreCase) ||
                            reason.Contains("guardian", StringComparison.OrdinalIgnoreCase);

                        if (isGuardianUnlock)
                        {
                            int unlockMinutes = Math.Clamp(durationMinutes > 0 ? durationMinutes : 40, 1, 40);
                            _economy.GrantTeacherGuardianUnlock(unlockMinutes);
                            string gMsg = string.IsNullOrWhiteSpace(reason)
                                ? $"Nauczyciel odblokował ZSA Guardian na {unlockMinutes} min."
                                : $"Nauczyciel odblokował ZSA Guardian ({unlockMinutes} min): {reason}";
                            _onNotification("NAUCZYCIEL / GUARDIAN", gMsg);
                        }
                        else
                        {
                            durationMinutes = Math.Clamp(durationMinutes, 1, 240);
                            _economy.GrantTeacherExemption(durationMinutes, "veyon");
                            string msg = string.IsNullOrWhiteSpace(reason)
                                ? $"Nauczyciel zezwolił (Veyon) — wszystko OK przez {durationMinutes} min."
                                : $"Nauczyciel zezwolił ({durationMinutes} min): {reason}";
                            _onNotification("NAUCZYCIEL / VEYON", msg);
                        }
                        _onStateChanged();
                        break;
                    }

                    case "download_decision":
                    {
                        string decision = hasPayload ? GetStringProp(payload, "decision", "deny").Trim().ToLowerInvariant() : "deny";
                        string fileName = hasPayload ? GetStringProp(payload, "fileName") : string.Empty;
                        string sha256 = hasPayload ? GetStringProp(payload, "sha256") : string.Empty;

                        _onDownloadDecision?.Invoke(decision, fileName, sha256);

                        string label = string.IsNullOrWhiteSpace(fileName) ? "pobrany plik" : $"„{fileName}”";
                        string msg = decision == "allow"
                            ? $"Nauczyciel / Admin zatwierdził pobranie: {label}."
                            : $"Nauczyciel / Admin odrzucił pobranie: {label}.";
                        _onNotification("DECYZJA POBIERANIA", msg);
                        _onStateChanged();
                        break;
                    }

                    case "teacher_exam":
                    {
                        string examId = hasPayload ? GetStringProp(payload, "examId") : string.Empty;
                        if (string.IsNullOrWhiteSpace(examId))
                        {
                            examId = !string.IsNullOrWhiteSpace(cmdId) ? cmdId : $"teach-{Guid.NewGuid():N}"[..14];
                        }
                        string subject = hasPayload ? GetStringProp(payload, "subject") : string.Empty;
                        string title = hasPayload ? GetStringProp(payload, "title") : string.Empty;
                        int qCount = Math.Clamp(hasPayload ? GetIntProp(payload, "questionCount", 5) : 5, 1, 30);
                        int timerSec = Math.Clamp(hasPayload ? GetIntProp(payload, "timerSecondsPerQuestion", 0) : 0, 0, 300);
                        bool timerEnabled = (hasPayload && GetBoolProp(payload, "timerEnabled", timerSec > 0)) || timerSec > 0;
                        string issuedBy = hasPayload ? GetStringProp(payload, "issuedBy", "Nauczyciel") : "Nauczyciel";

                        var examCmd = new TeacherExamCommandPayload
                        {
                            ExamId = examId,
                            Title = string.IsNullOrWhiteSpace(title) ? $"Sprawdzian Nauczyciela • {(string.IsNullOrWhiteSpace(subject) ? "Losowy" : subject)}" : title,
                            Subject = subject,
                            QuestionCount = qCount,
                            TimerEnabled = timerEnabled,
                            TimerSecondsPerQuestion = timerEnabled ? Math.Max(10, timerSec) : 0,
                            IssuedBy = issuedBy
                        };

                        _onTeacherExam?.Invoke(examCmd);
                        _onNotification("SPRAWDZIAN NAUCZYCIELA", $"Uruchomiono test: {examCmd.Title} ({examCmd.QuestionCount} pytań).");
                        break;
                    }

                    case "admin_ota_update":
                    {
                        _onAdminOtaUpdate();
                        break;
                    }

                    case "admin_signed_grant":
                    {
                        var grant = ParseSignedGrant(cmd, hasPayload ? payload : default);
                        if (grant is null)
                        {
                            ZsaLogger.LogWarn("FleetVeyon", "Otrzymano admin_signed_grant bez poprawnego obiektu grant.");
                            break;
                        }

                        var res = _economy.ApplySignedAdminGrant(grant, currentDeviceId);
                        if (res.Success)
                        {
                            ZsaLogger.LogInfo("FleetVeyon", $"Zastosowano podpisany grant ECDSA '{grant.GrantId}': {res.Message}");
                            _onNotification("ADMIN GRANT (ECDSA)", res.Message);
                            _onStateChanged();
                        }
                        else
                        {
                            ZsaLogger.LogWarn("FleetVeyon", $"Odrzucono admin_signed_grant '{grant.GrantId}': {res.Message}");
                        }
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("FleetVeyon", "Błąd przetwarzania polecenia z kolejki floty.", ex);
            }
        }
    }

    /// <summary>
    /// Reports a Guardian violation silently to the teacher channel (/api/teacher/alert, optional webhook, local log).
    /// NEVER opens any popup or Veyon window on the student's screen, and does nothing on ZSA ULTRA!
    /// </summary>
    public async Task ReportViolationSilentlyAsync(string violationType, string targetName)
    {
        if (_disposed) return;

        var snapshot = _economy.GetSnapshot();
        if (snapshot.IsMaxOrUltra || !snapshot.Settings.VeyonSilentTeacherEnabled)
        {
            return;
        }

        string deviceId = Environment.MachineName;
        string stationDisplayName = !string.IsNullOrWhiteSpace(snapshot.StationDisplayName)
            ? snapshot.StationDisplayName
            : Environment.MachineName;

        var nowUtc = DateTimeOffset.UtcNow;
        var alertPayload = new
        {
            deviceId,
            hostName = stationDisplayName,
            stationDisplayName,
            roomNumber = snapshot.RoomNumber ?? string.Empty,
            studentName = snapshot.UserName,
            violationType = violationType ?? "UNKNOWN",
            targetName = targetName ?? string.Empty,
            isUltra = false,
            isMaxOrUltra = false,
            timestamp = nowUtc
        };

        AppendSilentVeyonLog(nowUtc, deviceId, stationDisplayName, snapshot.UserName, violationType ?? "UNKNOWN", targetName ?? string.Empty);

        var json = JsonSerializer.Serialize(alertPayload, ZsaJsonOptions.Default);

        // 1. Cloudflare Worker Silent Teacher Dashboard (/api/teacher/alert)
        var serverUrl = (snapshot.Settings.BillingServerUrl ?? string.Empty).Trim().TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(serverUrl))
        {
            try
            {
                using var resp = await SendSignedCloudPostAsync("/api/teacher/alert", alertPayload, snapshot).ConfigureAwait(false);
                if (resp is not null && !resp.IsSuccessStatusCode)
                {
                    ZsaLogger.LogWarn("FleetVeyon", $"Cichy raport /api/teacher/alert zwrócił HTTP {(int)resp.StatusCode}.");
                }
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("FleetVeyon", $"Nie udało się wysłać cichego raportu do /api/teacher/alert: {ex.Message}");
            }
        }

        // 2. Optional TeacherWebhookUrl (e.g., Discord/Teams/school webhook)
        var webhookUrl = (snapshot.Settings.TeacherWebhookUrl ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(webhookUrl) &&
            Uri.TryCreate(webhookUrl, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            try
            {
                var webhookPayload = new
                {
                    content = $"[ZSA OS 9.4.2] {stationDisplayName} ({snapshot.UserName}): {violationType} — {targetName}",
                    deviceId,
                    hostName = stationDisplayName,
                    stationDisplayName,
                    roomNumber = snapshot.RoomNumber ?? string.Empty,
                    studentName = snapshot.UserName,
                    violationType,
                    targetName,
                    timestamp = nowUtc
                };
                var whJson = JsonSerializer.Serialize(webhookPayload, ZsaJsonOptions.Default);
                using var whContent = new StringContent(whJson, Encoding.UTF8, "application/json");
                using var _ = await GetCloudHttpClient(snapshot).PostAsync(uri, whContent).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("FleetVeyon", $"Cichy webhook nauczyciela nie powiódł się: {ex.Message}");
            }
        }
    }

    private static void AppendSilentVeyonLog(DateTimeOffset utcNow, string deviceId, string hostDisplayName, string studentName, string violationType, string targetName)
    {
        try
        {
            var dir = Path.GetDirectoryName(VeyonAlertsLogPath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var line = $"[{utcNow:yyyy-MM-dd HH:mm:ss}Z] device={deviceId} host=\"{hostDisplayName}\" student=\"{studentName}\" type={violationType} target=\"{targetName}\"{Environment.NewLine}";
            lock (VeyonLogLock)
            {
                File.AppendAllText(VeyonAlertsLogPath, line, Encoding.UTF8);
            }
        }
        catch
        {
            // Never disrupt user or Guardian if log write fails
        }
    }

    private async Task ScanVeyonApprovalWindowsAsync()
    {
        if (_disposed || _veyonScanInFlight) return;

        var snapshot = _economy.GetSnapshot();
        string keyword = string.IsNullOrWhiteSpace(snapshot.Settings.VeyonApprovalKeyword)
            ? "ZSA-OK"
            : snapshot.Settings.VeyonApprovalKeyword.Trim();

        _veyonScanInFlight = true;
        try
        {
            var detected = await Task.Run(() => FindVeyonApprovalInVisibleWindows(keyword)).ConfigureAwait(false);
            if (detected is null || _disposed) return;

            var (dedupKey, minutes) = detected.Value;
            if (!_seenVeyonApprovals.Add(dedupKey))
            {
                return;
            }

            DispatchOnUiThread(() =>
            {
                if (_disposed) return;
                _economy.GrantTeacherExemption(minutes, "veyon");
                ZsaLogger.LogInfo("FleetVeyon", $"Wykryto zatwierdzenie Veyon ({keyword}) — przyznano zwolnienie nauczyciela na {minutes} min.");
                _onNotification("VEYON — ZEZWOLENIE", $"Nauczyciel zezwolił (Veyon) — wszystko OK ({minutes} min).");
                _onStateChanged();
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("FleetVeyon", $"Błąd podczas skanowania okien Veyon: {ex.Message}");
        }
        finally
        {
            _veyonScanInFlight = false;
        }
    }

    private static (string DedupKey, int Minutes)? FindVeyonApprovalInVisibleWindows(string keyword)
    {
        (string DedupKey, int Minutes)? found = null;

        Win32Native.EnumWindows((hwnd, _) =>
        {
            if (found.HasValue || hwnd == IntPtr.Zero || !Win32Native.IsWindowVisible(hwnd))
            {
                return !found.HasValue;
            }

            try
            {
                Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == 0 || pid == (uint)Environment.ProcessId) return true;

                string procName;
                try
                {
                    using var p = Process.GetProcessById((int)pid);
                    procName = p.ProcessName;
                }
                catch
                {
                    return true;
                }

                string title = Win32Native.SafeGetWindowTitle(hwnd, 35) ?? string.Empty;
                bool isVeyonWindow =
                    procName.Contains("veyon", StringComparison.OrdinalIgnoreCase) ||
                    title.Contains("veyon", StringComparison.OrdinalIgnoreCase);

                if (!isVeyonWindow) return true;

                var sb = new StringBuilder(title);
                EnumChildWindows(hwnd, (childHwnd, _) =>
                {
                    var childText = Win32Native.SafeGetWindowTitle(childHwnd, 25);
                    if (!string.IsNullOrWhiteSpace(childText))
                    {
                        sb.Append(' ').Append(childText);
                    }
                    return sb.Length < 4096;
                }, IntPtr.Zero);

                string fullText = sb.ToString();
                if (string.IsNullOrWhiteSpace(fullText)) return true;

                int? minutes = null;
                var allowMatch = AllowMinutesRegex().Match(fullText);
                if (allowMatch.Success && int.TryParse(allowMatch.Groups[1].Value, out int parsedMinutes))
                {
                    minutes = Math.Clamp(parsedMinutes, 1, 240);
                }
                else if (fullText.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    minutes = 15;
                }

                if (minutes.HasValue)
                {
                    string key = $"{hwnd.ToInt64()}:{fullText.Trim().GetHashCode(StringComparison.OrdinalIgnoreCase)}";
                    found = (key, minutes.Value);
                    return false;
                }
            }
            catch
            {
                // Ignore inaccessible windows
            }

            return true;
        }, IntPtr.Zero);

        return found;
    }

    private static string GetForegroundAppSummary()
    {
        try
        {
            var hwnd = Win32Native.GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return "ZSA OS 9.4.2";

            Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
            string procName = "ZSA_OS";
            if (pid != 0)
            {
                try
                {
                    using var proc = Process.GetProcessById((int)pid);
                    procName = proc.ProcessName;
                }
                catch
                {
                    // Fallback
                }
            }

            var title = Win32Native.SafeGetWindowTitle(hwnd, 30) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(title))
            {
                return procName;
            }

            if (title.Length > 44)
            {
                title = title[..44] + "...";
            }

            return $"{procName} — {title}";
        }
        catch
        {
            return "ZSA OS 9.4.2";
        }
    }

    private static AdminSignedGrant? ParseSignedGrant(JsonElement cmd, JsonElement payload)
    {
        JsonElement source = payload.ValueKind == JsonValueKind.Object ? payload : cmd;
        if (source.ValueKind == JsonValueKind.Object &&
            source.TryGetProperty("grant", out var nestedGrant) &&
            nestedGrant.ValueKind == JsonValueKind.Object)
        {
            source = nestedGrant;
        }

        if (source.ValueKind != JsonValueKind.Object) return null;

        try
        {
            var grant = JsonSerializer.Deserialize<AdminSignedGrant>(source.GetRawText(), ZsaJsonOptions.Default);
            if (grant is not null && !string.IsNullOrWhiteSpace(grant.GrantId) && !string.IsNullOrWhiteSpace(grant.Signature))
            {
                return grant;
            }
        }
        catch
        {
            // Fall back to manual extraction below
        }

        string grantId = GetStringProp(source, "grantId");
        string sig = GetStringProp(source, "signature");
        if (string.IsNullOrWhiteSpace(grantId) || string.IsNullOrWhiteSpace(sig))
        {
            return null;
        }

        var expiresStr = GetStringProp(source, "expiresAtUtc");
        var issuedStr = GetStringProp(source, "issuedAtUtc");
        DateTimeOffset expiresAt = DateTimeOffset.TryParse(expiresStr, out var exp) ? exp : DateTimeOffset.UtcNow.AddHours(1);
        DateTimeOffset issuedAt = DateTimeOffset.TryParse(issuedStr, out var iss) ? iss : DateTimeOffset.UtcNow;

        return new AdminSignedGrant
        {
            GrantId = grantId,
            TargetDeviceId = GetStringProp(source, "targetDeviceId"),
            GrantType = GetStringProp(source, "grantType"),
            Amount = GetIntProp(source, "amount", 0),
            DurationMinutes = GetIntProp(source, "durationMinutes", 0),
            IssuedAtUtc = issuedAt,
            ExpiresAtUtc = expiresAt,
            Reason = GetStringProp(source, "reason"),
            Signature = sig
        };
    }

    private static string GetStringProp(JsonElement el, string name, string fallback = "")
    {
        if (el.ValueKind == JsonValueKind.Object &&
            el.TryGetProperty(name, out var prop) &&
            prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString() ?? fallback;
        }
        return fallback;
    }

    private static int GetIntProp(JsonElement el, string name, int fallback = 0)
    {
        if (el.ValueKind == JsonValueKind.Object &&
            el.TryGetProperty(name, out var prop) &&
            prop.ValueKind == JsonValueKind.Number &&
            prop.TryGetInt32(out int val))
        {
            return val;
        }
        return fallback;
    }

    private static bool GetBoolProp(JsonElement el, string name, bool fallback = false)
    {
        if (el.ValueKind == JsonValueKind.Object &&
            el.TryGetProperty(name, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.True) return true;
            if (prop.ValueKind == JsonValueKind.False) return false;
        }
        return fallback;
    }

    private static string FirstNonEmpty(params string[] values)
    {
        foreach (var v in values)
        {
            if (!string.IsNullOrWhiteSpace(v)) return v;
        }
        return string.Empty;
    }

    private static void DispatchOnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted) return;
        dispatcher.BeginInvoke(action);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
