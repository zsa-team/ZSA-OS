using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

/// <summary>
/// ZSA OS 9.4.1 Admin Panel (2FA + Full Fleet Control + ECDSA Grants + Vault/Optimizer + Test Launcher + Emergency Panel).
/// Hosts wwwroot/admin/index.html inside WebView2.
/// Admin Bearer token is strictly RAM-only (managed via delegates to ShellCoordinator),
/// never written to disk, and automatically wiped on logout, 15-min timeout, screen lock, or shutdown.
/// </summary>
public partial class AdminPanelWindow : Window
{
    private static readonly HttpClient SharedHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(12)
    };

    private readonly EconomyService _economy;
    private readonly Func<ZsaStateSnapshot> _getSnapshot;
    private readonly Func<string?> _getAdminToken;
    private readonly Action<string?> _setAdminToken;
    private readonly Action _onStateChanged;
    private readonly Action _onExitWindows;
    private readonly Action _onLaunchUninstaller;
    private readonly Action _onCheckOta;
    private readonly Action<string> _onOpenExternalUrl;
    private readonly Action<JsonElement> _onSaveAdminSettings;
    private readonly Action _onCloseAllAds;
    private readonly Action _onUnlockStuck;
    private readonly Action _onRestartShell;
    private readonly Action _onOpenBackupFolder;
    private readonly Action _onOpenLogs;
    private readonly Action<string> _onTriggerDemo;
    private readonly Action<TeacherExamCommandPayload>? _onStartAdminTest;
    private readonly Func<string>? _onInspectVault;
    private readonly Func<string>? _onOptimizePcNow;

    private bool _ready;
    private bool _initializing;

    public AdminPanelWindow(
        EconomyService economy,
        Func<ZsaStateSnapshot> getSnapshot,
        Func<string?> getAdminToken,
        Action<string?> setAdminToken,
        Action onStateChanged,
        Action onExitWindows,
        Action onLaunchUninstaller,
        Action onCheckOta,
        Action<string> onOpenExternalUrl,
        Action<JsonElement> onSaveAdminSettings,
        Action onCloseAllAds,
        Action onUnlockStuck,
        Action onRestartShell,
        Action onOpenBackupFolder,
        Action onOpenLogs,
        Action<string> onTriggerDemo,
        Action<TeacherExamCommandPayload>? onStartAdminTest = null,
        Func<string>? onInspectVault = null,
        Func<string>? onOptimizePcNow = null)
    {
        InitializeComponent();
        ZsaOs.Indeks.WindowMotion.Attach(this);

        _economy = economy;
        _getSnapshot = getSnapshot;
        _getAdminToken = getAdminToken;
        _setAdminToken = setAdminToken;
        _onStateChanged = onStateChanged;
        _onExitWindows = onExitWindows;
        _onLaunchUninstaller = onLaunchUninstaller;
        _onCheckOta = onCheckOta;
        _onOpenExternalUrl = onOpenExternalUrl;
        _onSaveAdminSettings = onSaveAdminSettings;
        _onCloseAllAds = onCloseAllAds;
        _onUnlockStuck = onUnlockStuck;
        _onRestartShell = onRestartShell;
        _onOpenBackupFolder = onOpenBackupFolder;
        _onOpenLogs = onOpenLogs;
        _onTriggerDemo = onTriggerDemo;
        _onStartAdminTest = onStartAdminTest;
        _onInspectVault = onInspectVault;
        _onOptimizePcNow = onOptimizePcNow;

        // Allowed to close normally via close button or Esc
        WindowLockHelper.AttachAltF4Blocker(this, allowCloseCheck: () => true);

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        };

        Loaded += async (_, _) => await InitWebViewAsync();
    }

    private async Task InitWebViewAsync()
    {
        if (_initializing || _ready) return;
        _initializing = true;

        try
        {
            await WebViewHostHelper.InitializeAsync(
                WebView,
                "admin/index.html",
                msg => _ = HandleAdminBridgeMessageAsync(msg),
                transparentBackground: false,
                onNavigationCompleted: () =>
                {
                    _ready = true;
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    PushState(_getSnapshot());
                    if (_economy.IsAdminSessionActive && !string.IsNullOrWhiteSpace(_getAdminToken()))
                    {
                        _ = RefreshDevicesAsync();
                        _ = RefreshBlockReportsAsync();
                    }
                });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("AdminPanel", "Błąd inicjalizacji WebView2 dla AdminPanelWindow.", ex);
            LoadingOverlay.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _initializing = false;
        }
    }

    public void PushState(ZsaStateSnapshot snapshot)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "state_update", WebViewHostHelper.BuildFrontendStatePayload(snapshot)));
    }

    public void PushToast(string message, bool isError = false)
    {
        if (!_ready) return;
        Dispatcher.BeginInvoke(() =>
            WebViewHostHelper.PostMessage(WebView, "toast", new { message, isError }));
    }

    private string GetBillingBaseUrl()
    {
        var url = _getSnapshot().Settings.BillingServerUrl;
        return string.IsNullOrWhiteSpace(url)
            ? "https://zsa-os-billing-v8.zsa-os.workers.dev"
            : url.Trim().TrimEnd('/');
    }

    private async Task HandleAdminBridgeMessageAsync(BridgeIncomingMessage msg)
    {
        try
        {
            switch (msg.Type.Trim().ToLowerInvariant())
            {
                case "get_state":
                    PushState(_getSnapshot());
                    break;

                case "close_window":
                    _ = Dispatcher.BeginInvoke(Close);
                    break;

                case "admin_login":
                {
                    string code = WebViewHostHelper.GetString(msg.Payload, "code").Trim();
                    await HandleAdminLoginAsync(code);
                    break;
                }

                case "admin_logout":
                    await HandleAdminLogoutAsync();
                    break;

                case "admin_refresh_devices":
                    await RefreshDevicesAsync();
                    break;

                case "admin_send_command":
                    await HandleAdminSendCommandAsync(msg.Payload);
                    break;

                case "admin_grant":
                    await HandleAdminGrantAsync(msg.Payload);
                    break;

                case "admin_exit_windows":
                    if (EnsureAdminAuthorized("Wyjście do Windowsa"))
                    {
                        _ = Dispatcher.BeginInvoke(_onExitWindows);
                    }
                    break;

                case "admin_launch_uninstaller":
                    if (EnsureAdminAuthorized("Uruchomienie deinstalatora"))
                    {
                        _ = Dispatcher.BeginInvoke(_onLaunchUninstaller);
                    }
                    break;

                case "admin_check_ota":
                    if (EnsureAdminAuthorized("Sprawdzanie aktualizacji OTA"))
                    {
                        _ = Dispatcher.BeginInvoke(_onCheckOta);
                    }
                    break;

                case "admin_save_settings":
                    if (EnsureAdminAuthorized("Zapis ustawień administratora"))
                    {
                        _ = Dispatcher.BeginInvoke(() =>
                        {
                            _onSaveAdminSettings(msg.Payload);
                            PushState(_getSnapshot());
                        });
                    }
                    break;

                case "admin_close_all_ads":
                    if (EnsureAdminAuthorized("Zamykanie wszystkich reklam"))
                    {
                        _ = Dispatcher.BeginInvoke(() =>
                        {
                            _onCloseAllAds();
                            PushToast("Zamknięto wszystkie aktywne okna reklam.");
                        });
                    }
                    break;

                case "admin_unlock_stuck":
                    if (EnsureAdminAuthorized("Odblokowanie zawieszonych okien"))
                    {
                        _ = Dispatcher.BeginInvoke(() =>
                        {
                            _onUnlockStuck();
                            PushToast("Odblokowano wszystkie aktywne nakładki (Kontrakt / Egzamin / Alarm / BSOD / Troll).");
                        });
                    }
                    break;

                case "admin_restart_shell":
                    if (EnsureAdminAuthorized("Restart powłoki ZSA OS"))
                    {
                        _ = Dispatcher.BeginInvoke(_onRestartShell);
                    }
                    break;

                case "admin_open_backup_folder":
                    if (EnsureAdminAuthorized("Otwarcie folderu kopii zapasowej"))
                    {
                        _ = Dispatcher.BeginInvoke(() =>
                        {
                            _onOpenBackupFolder();
                            PushToast("Otwarto folder kopii zapasowej Windows.");
                        });
                    }
                    break;

                case "admin_open_logs":
                    if (EnsureAdminAuthorized("Otwarcie logów diagnostycznych"))
                    {
                        _ = Dispatcher.BeginInvoke(() =>
                        {
                            _onOpenLogs();
                            PushToast("Otwarto folder logów diagnostycznych ZSA OS.");
                        });
                    }
                    break;

                case "admin_get_block_reports":
                    if (EnsureAdminAuthorized("Pobranie zgłoszeń blokad"))
                    {
                        await RefreshBlockReportsAsync();
                    }
                    break;

                case "admin_trigger_demo":
                {
                    if (EnsureAdminAuthorized("Uruchomienie testu demonstracyjnego"))
                    {
                        string action = WebViewHostHelper.GetString(msg.Payload, "action");
                        if (!string.IsNullOrWhiteSpace(action))
                        {
                            _ = Dispatcher.BeginInvoke(() =>
                            {
                                _onTriggerDemo(action);
                                PushToast($"Uruchomiono akcję testową: {action}");
                            });
                        }
                    }
                    break;
                }

                case "admin_start_test":
                {
                    if (EnsureAdminAuthorized("Uruchomienie testu kwalifikacyjnego"))
                    {
                        string rawSubject = WebViewHostHelper.GetString(msg.Payload, "subject", "").Trim();
                        string subject = string.Equals(rawSubject, "Losowy", StringComparison.OrdinalIgnoreCase) ? string.Empty : rawSubject;
                        int qCount = Math.Clamp(WebViewHostHelper.GetInt(msg.Payload, "questionCount", 5), 3, 30);
                        int timerSec = Math.Clamp(WebViewHostHelper.GetInt(msg.Payload, "timerSecondsPerQuestion", 0), 0, 300);
                        bool timerEnabled = timerSec > 0;

                        var cmd = new TeacherExamCommandPayload
                        {
                            ExamId = $"admin-{Guid.NewGuid():N}"[..14],
                            Title = string.IsNullOrWhiteSpace(subject)
                                ? "Test Administratora ZSA OS 9.4"
                                : $"Test Administratora ZSA OS 9.4 • {subject}",
                            Subject = subject,
                            QuestionCount = qCount,
                            TimerEnabled = timerEnabled,
                            TimerSecondsPerQuestion = timerSec,
                            IssuedBy = "Administrator 2FA"
                        };

                        _ = Dispatcher.BeginInvoke(() =>
                        {
                            if (_onStartAdminTest is not null)
                            {
                                _onStartAdminTest(cmd);
                                PushToast($"Uruchomiono test: {(string.IsNullOrWhiteSpace(subject) ? "Losowy" : subject)} ({qCount} pytań{(timerEnabled ? $", {timerSec}s/pyt." : "")}).");
                            }
                            else
                            {
                                _onTriggerDemo("periodic_exam");
                                PushToast("Uruchomiono test kwalifikacyjny.");
                            }
                        });
                    }
                    break;
                }

                case "admin_inspect_vault":
                {
                    if (EnsureAdminAuthorized("Inspekcja zaszyfrowanej bazy (2FA)"))
                    {
                        _ = Dispatcher.BeginInvoke(() =>
                        {
                            string summary;
                            if (_onInspectVault is not null)
                            {
                                summary = _onInspectVault();
                            }
                            else
                            {
                                var v = _getSnapshot().VaultIntegrity;
                                summary = $"Algorytm: {v.Algorithm}\nZaszyfrowana: {(v.IsEncrypted ? "TAK" : "NIE")}\nEpoch (Anti-Rollback): {v.Epoch}\nACL Utwardzone: {(v.AclHardened ? "TAK" : "NIE")}\nWykryto manipulację: {(v.TamperDetected ? $"TAK ({v.LastTamperReason})" : "NIE")}\nŚcieżka: {v.VaultPath}";
                            }
                            WebViewHostHelper.PostMessage(WebView, "admin_vault_inspect_result", new { summary });
                        });
                    }
                    break;
                }

                case "admin_optimize_pc":
                {
                    if (EnsureAdminAuthorized("Optymalizacja komputera"))
                    {
                        string result = await Task.Run(() =>
                            _onOptimizePcNow is not null
                                ? _onOptimizePcNow()
                                : "Optymalizator PC zakończył działanie.");

                        _ = Dispatcher.BeginInvoke(() =>
                        {
                            WebViewHostHelper.PostMessage(WebView, "admin_optimize_pc_result", new { summary = result });
                            PushToast(result);
                        });
                    }
                    break;
                }

                case "open_external_url":
                {
                    string url = WebViewHostHelper.GetString(msg.Payload, "url");
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        _ = Dispatcher.BeginInvoke(() => _onOpenExternalUrl(url));
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AdminPanel", $"Błąd obsługi wiadomości bridge '{msg.Type}'.", ex);
            PushToast($"Błąd operacji administratora: {ex.Message}", isError: true);
        }
    }

    private bool EnsureAdminAuthorized(string actionLabel)
    {
        if (_economy.IsAdminSessionActive && !string.IsNullOrWhiteSpace(_getAdminToken()))
        {
            return true;
        }

        PushToast($"{actionLabel} wymaga aktywnej sesji 2FA administratora.", isError: true);
        return false;
    }

    private async Task HandleAdminLoginAsync(string code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length != 6)
        {
            PostAuthResult(false, null, "Wpisz 6-cyfrowy kod z Google Authenticator.");
            return;
        }

        try
        {
            var baseUrl = GetBillingBaseUrl();
            var reqJson = JsonSerializer.Serialize(new { code }, ZsaJsonOptions.Default);
            using var content = new StringContent(reqJson, Encoding.UTF8, "application/json");
            using var resp = await SharedHttp.PostAsync($"{baseUrl}/api/admin/login", content).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            JsonDocument? doc;
            try
            {
                doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            }
            catch (JsonException)
            {
                PostAuthResult(false, null, $"Serwer 2FA zwrócił nieprawidłową odpowiedź (HTTP {(int)resp.StatusCode}).");
                return;
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    PostAuthResult(false, null, $"Nieprawidłowy format odpowiedzi serwera 2FA (HTTP {(int)resp.StatusCode}).");
                    return;
                }

                bool ok = resp.IsSuccessStatusCode &&
                          root.TryGetProperty("ok", out var okProp) &&
                          okProp.ValueKind == JsonValueKind.True;

                if (!ok)
                {
                    string errMsg = root.TryGetProperty("error", out var errProp) && errProp.ValueKind == JsonValueKind.String
                        ? errProp.GetString() ?? "Nieprawidłowy kod 2FA."
                        : $"Błąd logowania 2FA (HTTP {(int)resp.StatusCode}).";
                    PostAuthResult(false, null, errMsg);
                    return;
                }

                string token = root.TryGetProperty("token", out var tokProp) && tokProp.ValueKind == JsonValueKind.String
                    ? tokProp.GetString() ?? string.Empty
                    : string.Empty;

                if (string.IsNullOrWhiteSpace(token))
                {
                    PostAuthResult(false, null, "Serwer nie zwrócił tokena sesji administratora.");
                    return;
                }

                DateTimeOffset expiresAt = DateTimeOffset.UtcNow.AddMinutes(15);
                if (root.TryGetProperty("expiresAtUtc", out var expProp) &&
                    expProp.ValueKind == JsonValueKind.String &&
                    DateTimeOffset.TryParse(expProp.GetString(), out var parsedExp))
                {
                    // Enforce strict maximum 15-minute admin session ceiling
                    var maxCeiling = DateTimeOffset.UtcNow.AddMinutes(15);
                    expiresAt = parsedExp < maxCeiling ? parsedExp : maxCeiling;
                }

                _setAdminToken(token);
                _economy.ActivateAdminSession(expiresAt);

                ZsaLogger.LogInfo("AdminPanel", $"Zalogowano administratora 2FA (sesja RAM wygasa {expiresAt:HH:mm:ss}Z).");

                _ = Dispatcher.BeginInvoke(() =>
                {
                    _onStateChanged();
                    PostAuthResult(true, expiresAt, "Zalogowano jako Administrator (Tryb ULTRA 15 min).");
                });
            }

            await RefreshDevicesAsync().ConfigureAwait(false);
            await RefreshBlockReportsAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AdminPanel", "Błąd logowania 2FA administratora.", ex);
            PostAuthResult(false, null, $"Błąd połączenia z serwerem 2FA: {ex.Message}");
        }
    }

    private async Task HandleAdminLogoutAsync()
    {
        var token = _getAdminToken();
        _setAdminToken(null);
        _economy.RevokeAdminSession();

        // Best-effort remote token revocation
        if (!string.IsNullOrWhiteSpace(token))
        {
            try
            {
                var baseUrl = GetBillingBaseUrl();
                using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/admin/logout");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var _ = await SharedHttp.SendAsync(req).ConfigureAwait(false);
            }
            catch
            {
                // Best effort only; local RAM session is already revoked
            }
        }

        ZsaLogger.LogInfo("AdminPanel", "Wylogowano administratora i wyczyszczono token RAM.");

        _ = Dispatcher.BeginInvoke(() =>
        {
            _onStateChanged();
            Close();
        });
    }

    private async Task RefreshDevicesAsync()
    {
        var token = _getAdminToken();
        if (string.IsNullOrWhiteSpace(token) || !_economy.IsAdminSessionActive)
        {
            return;
        }

        try
        {
            var baseUrl = GetBillingBaseUrl();
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/api/admin/devices");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var resp = await SharedHttp.SendAsync(req).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                _setAdminToken(null);
                _economy.RevokeAdminSession();
                _ = Dispatcher.BeginInvoke(() =>
                {
                    _onStateChanged();
                    PostAuthResult(false, null, "Sesja administratora wygasła. Zaloguj się ponownie.");
                });
                return;
            }

            if (!resp.IsSuccessStatusCode)
            {
                PushToast($"Nie udało się pobrać listy stanowisk (HTTP {(int)resp.StatusCode}).", isError: true);
                return;
            }

            JsonElement clonedRoot;
            try
            {
                using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                clonedRoot = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                PushToast($"Serwer zwrócił nieprawidłową odpowiedź dla listy stanowisk (HTTP {(int)resp.StatusCode}).", isError: true);
                return;
            }

            _ = Dispatcher.BeginInvoke(() =>
            {
                if (!_ready) return;
                // Push both event names for maximum compatibility with admin.js
                WebViewHostHelper.PostMessage(WebView, "admin_devices_data", clonedRoot);
                WebViewHostHelper.PostMessage(WebView, "admin_devices_update", clonedRoot);
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AdminPanel", "Błąd pobierania listy urządzeń floty.", ex);
            PushToast($"Błąd sieci przy pobieraniu floty: {ex.Message}", isError: true);
        }
    }

    private async Task RefreshBlockReportsAsync()
    {
        var token = _getAdminToken();
        if (string.IsNullOrWhiteSpace(token) || !_economy.IsAdminSessionActive)
        {
            return;
        }

        try
        {
            var baseUrl = GetBillingBaseUrl();
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/api/admin/block-reports");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var resp = await SharedHttp.SendAsync(req).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                _setAdminToken(null);
                _economy.RevokeAdminSession();
                _ = Dispatcher.BeginInvoke(() =>
                {
                    _onStateChanged();
                    PostAuthResult(false, null, "Sesja administratora wygasła. Zaloguj się ponownie.");
                });
                return;
            }

            if (!resp.IsSuccessStatusCode)
            {
                PushToast($"Nie udało się pobrać zgłoszeń blokad (HTTP {(int)resp.StatusCode}).", isError: true);
                return;
            }

            JsonElement clonedRoot;
            try
            {
                using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                clonedRoot = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                PushToast($"Serwer zwrócił nieprawidłową odpowiedź dla zgłoszeń blokad (HTTP {(int)resp.StatusCode}).", isError: true);
                return;
            }

            _ = Dispatcher.BeginInvoke(() =>
            {
                if (!_ready) return;
                WebViewHostHelper.PostMessage(WebView, "admin_block_reports_data", clonedRoot);
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AdminPanel", "Błąd pobierania zgłoszeń blokad.", ex);
            PushToast($"Błąd sieci przy pobieraniu zgłoszeń: {ex.Message}", isError: true);
        }
    }

    private async Task HandleAdminSendCommandAsync(JsonElement payload)
    {
        var token = _getAdminToken();
        if (string.IsNullOrWhiteSpace(token) || !_economy.IsAdminSessionActive)
        {
            PostCommandResult(false, "Brak aktywnej sesji administratora 2FA.");
            return;
        }

        try
        {
            string targetDeviceId = WebViewHostHelper.GetString(payload, "targetDeviceId", "ALL");
            string commandType = WebViewHostHelper.GetString(payload, "commandType");
            object cmdPayload = payload.TryGetProperty("payload", out var nested) ? nested.Clone() : new { };

            var baseUrl = GetBillingBaseUrl();
            var bodyJson = JsonSerializer.Serialize(new
            {
                targetDeviceId,
                commandType,
                payload = cmdPayload
            }, ZsaJsonOptions.Default);

            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/admin/command");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");

            using var resp = await SharedHttp.SendAsync(req).ConfigureAwait(false);
            var respText = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (resp.IsSuccessStatusCode)
            {
                PostCommandResult(true, $"Komenda '{commandType}' wysłana do {targetDeviceId}.");
            }
            else
            {
                PostCommandResult(false, $"Serwer odrzucił komendę (HTTP {(int)resp.StatusCode}): {ExtractError(respText)}");
            }
        }
        catch (Exception ex)
        {
            PostCommandResult(false, $"Błąd wysyłania komendy: {ex.Message}");
        }
    }

    private async Task HandleAdminGrantAsync(JsonElement payload)
    {
        var token = _getAdminToken();
        if (string.IsNullOrWhiteSpace(token) || !_economy.IsAdminSessionActive)
        {
            PostGrantResult(false, "Brak aktywnej sesji administratora 2FA.");
            return;
        }

        try
        {
            string targetDeviceId = WebViewHostHelper.GetString(payload, "targetDeviceId", "ALL");
            string grantType = WebViewHostHelper.GetString(payload, "grantType", "monthly");
            int amount = Math.Max(1, WebViewHostHelper.GetInt(payload, "amount", 1));
            int durationMinutes = Math.Max(1, WebViewHostHelper.GetInt(payload, "durationMinutes", 43200));
            string reason = WebViewHostHelper.GetString(payload, "reason", "Pakiet administracyjny ZSA OS");

            var baseUrl = GetBillingBaseUrl();
            var bodyJson = JsonSerializer.Serialize(new
            {
                targetDeviceId,
                grantType,
                amount,
                durationMinutes,
                reason
            }, ZsaJsonOptions.Default);

            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/admin/grant");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");

            using var resp = await SharedHttp.SendAsync(req).ConfigureAwait(false);
            var respText = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (resp.IsSuccessStatusCode)
            {
                PostGrantResult(true, $"Podpisany pakiet ECDSA '{grantType}' (x{amount}) wysłany do {targetDeviceId}.");
            }
            else
            {
                PostGrantResult(false, $"Serwer odrzucił grant (HTTP {(int)resp.StatusCode}): {ExtractError(respText)}");
            }
        }
        catch (Exception ex)
        {
            PostGrantResult(false, $"Błąd wydawania grantu ECDSA: {ex.Message}");
        }
    }

    private void PostAuthResult(bool ok, DateTimeOffset? expiresAtUtc, string message)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (!_ready) return;
            var iso = expiresAtUtc?.ToUniversalTime().ToString("O");
            WebViewHostHelper.PostMessage(WebView, "admin_auth_result", new
            {
                ok,
                success = ok,
                expiresAtUtc = iso,
                expiresAt = iso,
                message
            });
        });
    }

    private void PostCommandResult(bool success, string message)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (!_ready) return;
            WebViewHostHelper.PostMessage(WebView, "admin_command_result", new { success, ok = success, message });
        });
    }

    private void PostGrantResult(bool success, string message)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (!_ready) return;
            WebViewHostHelper.PostMessage(WebView, "admin_grant_result", new { success, ok = success, message });
        });
    }

    private static string ExtractError(string rawJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
            {
                return err.GetString() ?? rawJson;
            }
        }
        catch
        {
            // Ignore parse error
        }
        return rawJson.Length > 120 ? rawJson[..120] : rawJson;
    }

    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnMinimizeClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
