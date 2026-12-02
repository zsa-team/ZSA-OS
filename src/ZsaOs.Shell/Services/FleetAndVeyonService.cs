using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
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
/// ZSA OS 9.1.0 Fleet Heartbeat + Silent Teacher/Veyon Channel + Veyon Approval Watcher.
/// - Sends 15-second heartbeat to {BillingServerUrl}/api/fleet/heartbeat and executes returned admin/teacher commands.
/// - Reports violations silently to /api/teacher/alert (+ optional TeacherWebhookUrl + veyon_alerts.log) with ZERO student popup,
///   and stays 100% silent on ZSA ULTRA.
/// - Watches visible Veyon worker message windows for teacher approval keywords (ZSA-OK / ZSA-ALLOW &lt;minutes&gt;).
/// </summary>
public sealed partial class FleetAndVeyonService : IDisposable
{
    private static readonly HttpClient SharedHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private static readonly object VeyonLogLock = new();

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

    private readonly DispatcherTimer _heartbeatTimer;
    private readonly DispatcherTimer _veyonWatcherTimer;
    private readonly HashSet<string> _seenCommandIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _seenVeyonApprovals = new(StringComparer.OrdinalIgnoreCase);

    private bool _heartbeatInFlight;
    private bool _veyonScanInFlight;
    private bool _disposed;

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
        Action onStateChanged)
    {
        _economy = economy;
        _onAdminTroll = onAdminTroll;
        _onAdminMessage = onAdminMessage;
        _onAdminOpen = onAdminOpen;
        _onAdminAd = onAdminAd;
        _onAdminOtaUpdate = onAdminOtaUpdate;
        _onNotification = onNotification;
        _onStateChanged = onStateChanged;

        _heartbeatTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _heartbeatTimer.Tick += async (_, _) => await SendHeartbeatAsync();

        _veyonWatcherTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _veyonWatcherTimer.Tick += async (_, _) => await ScanVeyonApprovalWindowsAsync();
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

        ZsaLogger.LogInfo("FleetVeyon", "Uruchomiono Fleet Heartbeat (15s) oraz obserwator Veyon (3s).");
    }

    public void Stop()
    {
        _heartbeatTimer.Stop();
        _veyonWatcherTimer.Stop();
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
                roomNumber = snapshot.RoomNumber ?? string.Empty,
                studentName = snapshot.UserName,
                activeApp,
                plan = snapshot.Subscription.PlanId,
                isMax = snapshot.IsMax,
                isMaxOrUltra = snapshot.IsMaxOrUltra,
                isUltra = snapshot.IsUltra,
                points = snapshot.Points,
                strikes = snapshot.ViolationStrikes,
                version = ZsaVersionInfo.AppVersion,
                librusHash = snapshot.LibrusAccountHash ?? string.Empty
            };

            var json = JsonSerializer.Serialize(payload, ZsaJsonOptions.Default);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await SharedHttp.PostAsync($"{serverUrl}/api/fleet/heartbeat", content).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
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
                    {
                        int durationMinutes = hasPayload ? GetIntProp(payload, "durationMinutes", 15) : 15;
                        durationMinutes = Math.Clamp(durationMinutes, 1, 240);
                        string reason = hasPayload ? GetStringProp(payload, "reason") : string.Empty;

                        _economy.GrantTeacherExemption(durationMinutes, "veyon");
                        string msg = string.IsNullOrWhiteSpace(reason)
                            ? $"Nauczyciel zezwolił (Veyon) — wszystko OK przez {durationMinutes} min."
                            : $"Nauczyciel zezwolił ({durationMinutes} min): {reason}";
                        _onNotification("NAUCZYCIEL / VEYON", msg);
                        _onStateChanged();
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
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var resp = await SharedHttp.PostAsync($"{serverUrl}/api/teacher/alert", content).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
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
                    content = $"[ZSA OS 9.1.0] {stationDisplayName} ({snapshot.UserName}): {violationType} — {targetName}",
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
                using var _ = await SharedHttp.PostAsync(uri, whContent).ConfigureAwait(false);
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
            if (hwnd == IntPtr.Zero) return "ZSA OS 9.1.0";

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
            return "ZSA OS 9.1.0";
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
