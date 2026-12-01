using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;

namespace ZsaOs.Zet.Services;

public sealed record SubscriptionStatusSnapshot(
    bool HasPro,
    bool IsUltra,
    bool IsZSendPro,
    string PlanId,
    string PlanLabel,
    string PlanSubtitle,
    string? ExpiresAtIso,
    string StationName,
    string UserName,
    string ServerUrl,
    string DownloadFolder,
    string ZSendProMonthlyUrl,
    string ZSendProAnnualUrl,
    string UltraMonthlyUrl,
    string UltraAnnualUrl);

public sealed class TransferHistoryItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Direction { get; set; } = "send"; // "send" | "receive" | "lan"
    public string Code { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public bool Encrypted { get; set; }
    public bool IsProTransfer { get; set; }
    public string ShareUrl { get; set; } = string.Empty;
    public string SavedPath { get; set; } = string.Empty;
    public List<string> SourcePaths { get; set; } = new();
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ExpiresAtUtc { get; set; }
}

internal sealed class ZSendLocalData
{
    public string? LocalProPlanId { get; set; }
    public DateTimeOffset? LocalProExpiresAt { get; set; }
    public string? LocalLicenseMasked { get; set; }
    public string? CustomDownloadFolder { get; set; }
    public List<TransferHistoryItem> History { get; set; } = new();
}

public sealed record LicenseActivationResult(bool Ok, string Message, SubscriptionStatusSnapshot Status);

public sealed class ZSendSubscriptionService
{
    private readonly object _sync = new();
    private readonly string _dataDir;
    private readonly string _stateFilePath;
    private readonly string _localFilePath;

    public ZSendSubscriptionService() : this(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)) { }

    public ZSendSubscriptionService(string localAppData)
    {
        var osDirectory = Path.Combine(localAppData, "ZSA_OS");
        _stateFilePath = Path.Combine(osDirectory, "state.json");
        _dataDir = Path.Combine(localAppData, "ZET");
        _localFilePath = Path.Combine(_dataDir, "zsend_local.json");

        // Existing ZSend profiles are imported once. Standalone transfers then survive an OS uninstall.
        var legacyProfile = Path.Combine(osDirectory, "zsend_local.json");
        if (!File.Exists(_localFilePath) && File.Exists(legacyProfile))
        {
            var pending = Path.Combine(_dataDir, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                Directory.CreateDirectory(_dataDir);
                File.Copy(legacyProfile, pending);
                File.Move(pending, _localFilePath, overwrite: false);
            }
            catch (IOException) { /* Another instance can finish the import first. */ }
            catch (UnauthorizedAccessException) { /* Keep the original and retry at next startup. */ }
            finally
            {
                try { File.Delete(pending); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    public SubscriptionStatusSnapshot GetStatus()
    {
        lock (_sync)
        {
            var now = DateTimeOffset.UtcNow;
            var local = LoadLocalInternal();

            var isUltra = false;
            var isZSendPro = false;
            var planId = "free";
            DateTimeOffset? expiresAt = null;
            var userName = Environment.UserName;
            var stationName = Environment.MachineName;
            var serverUrl = BillingEndpoint.DefaultUrl;
            var billing = new BillingPublicConfig();

            // Read %LOCALAPPDATA%\ZSA_OS\state.json directly (safe against schema evolution)
            if (File.Exists(_stateFilePath))
            {
                try
                {
                    var raw = File.ReadAllText(_stateFilePath);
                    using var doc = JsonDocument.Parse(raw);
                    var root = doc.RootElement;

                    if (TryGetString(root, "userName", out var u) && !string.IsNullOrWhiteSpace(u))
                    {
                        userName = u;
                    }

                    if (root.TryGetProperty("settings", out var settings) && settings.ValueKind == JsonValueKind.Object)
                    {
                        if (TryGetString(settings, "billingServerUrl", out var url) && !string.IsNullOrWhiteSpace(url))
                        {
                            serverUrl = BillingEndpoint.Normalize(url);
                        }

                        if (TryGetString(settings, "stationDisplayName", out var st) && !string.IsNullOrWhiteSpace(st))
                        {
                            stationName = st;
                        }
                        else if (TryGetString(settings, "roomNumber", out var room) && !string.IsNullOrWhiteSpace(room))
                        {
                            TryGetString(settings, "computerNumberOrName", out var pc);
                            stationName = StationIdentityHelper.FormatStationName(room, pc);
                        }
                    }

                    // Check standalone zSendProExpiresAt on root state
                    if (TryGetDateTimeOffset(root, "zSendProExpiresAt", out var zsendExp) && zsendExp > now)
                    {
                        isZSendPro = true;
                        planId = "zsend_pro";
                        expiresAt = zsendExp;
                    }

                    // Check subscription object
                    if (root.TryGetProperty("subscription", out var sub) && sub.ValueKind == JsonValueKind.Object)
                    {
                        TryGetString(sub, "planId", out var subPlan);
                        var subPlanLower = (subPlan ?? string.Empty).Trim().ToLowerInvariant();
                        var hasExpiry = TryGetDateTimeOffset(sub, "expiresAt", out var subExp);
                        var notExpired = !hasExpiry || subExp > now;

                        if (notExpired && subPlanLower.StartsWith("ultra", StringComparison.Ordinal))
                        {
                            isUltra = true;
                            isZSendPro = true;
                            planId = subPlanLower;
                            expiresAt = hasExpiry ? subExp : null;
                        }
                        else if (notExpired && subPlanLower.StartsWith("zsend", StringComparison.Ordinal))
                        {
                            isZSendPro = true;
                            planId = subPlanLower;
                            expiresAt = hasExpiry ? subExp : null;
                        }
                        else if (notExpired && !TryGetDateTimeOffset(root, "zSendProExpiresAt", out _) &&
                                 sub.TryGetProperty("hasZSendAnywherePro", out var hasProp) &&
                                 hasProp.ValueKind == JsonValueKind.True)
                        {
                            isZSendPro = true;
                            if (planId == "free")
                            {
                                planId = string.IsNullOrWhiteSpace(subPlanLower) ? "zsend_pro" : subPlanLower;
                            }
                            if (hasExpiry)
                            {
                                expiresAt = subExp;
                            }
                        }
                    }
                }
                catch
                {
                    // Ignore malformed state.json; fall back to local data
                }
            }

            // Also check local ZET activation (e.g. if user activated a key directly in ZET)
            if (!isUltra && !string.IsNullOrWhiteSpace(local.LocalProPlanId))
            {
                var localNotExpired = local.LocalProExpiresAt is null || local.LocalProExpiresAt > now;
                if (localNotExpired)
                {
                    var lp = local.LocalProPlanId.Trim().ToLowerInvariant();
                    if (lp.StartsWith("ultra", StringComparison.Ordinal))
                    {
                        isUltra = true;
                        isZSendPro = true;
                        planId = lp;
                        expiresAt = local.LocalProExpiresAt;
                    }
                    else if (!isZSendPro && lp.StartsWith("zsend", StringComparison.Ordinal))
                    {
                        isZSendPro = true;
                        planId = lp;
                        expiresAt = local.LocalProExpiresAt;
                    }
                }
            }

            var hasPro = isUltra || isZSendPro;
            var planLabel = isUltra
                ? "ZSA ULTRA All-in-One"
                : isZSendPro
                    ? "ZET PRO"
                    : "Plan darmowy";
            var planSubtitle = isUltra
                ? "Wszystkie aplikacje ZSA PRO odblokowane • Bez reklam • Pełna prędkość"
                : isZSendPro
                    ? "Wiele plików ZIP • AES-256 • Ważność 24h • LAN Turbo • Bez reklam"
                    : "Transfer do 150 KB/s";

            var dlFolder = !string.IsNullOrWhiteSpace(local.CustomDownloadFolder) && Directory.Exists(local.CustomDownloadFolder)
                ? local.CustomDownloadFolder
                : GetDefaultDownloadsFolder();

            return new SubscriptionStatusSnapshot(
                HasPro: hasPro,
                IsUltra: isUltra,
                IsZSendPro: isZSendPro,
                PlanId: planId,
                PlanLabel: planLabel,
                PlanSubtitle: planSubtitle,
                ExpiresAtIso: expiresAt?.ToString("O"),
                StationName: stationName,
                UserName: userName,
                ServerUrl: serverUrl,
                DownloadFolder: dlFolder,
                ZSendProMonthlyUrl: billing.ZSendProMonthlyUrl,
                ZSendProAnnualUrl: billing.ZSendProAnnualUrl,
                UltraMonthlyUrl: billing.UltraMonthlyUrl,
                UltraAnnualUrl: billing.UltraAnnualUrl);
        }
    }

    public LicenseActivationResult ActivateKey(string? rawKey)
    {
        var trimmed = (rawKey ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return new LicenseActivationResult(false, "Wprowadź klucz licencyjny lub kod demonstracyjny.", GetStatus());
        }

        var upper = trimmed.ToUpperInvariant();
        var now = DateTimeOffset.UtcNow;

        string? activatedPlan = null;
        DateTimeOffset? expiresAt = null;
        string? successMessage = null;

        // Built-in ZET & ZSA ULTRA demo keys
        if (upper == "ZSA9-DEMO-ZSEND-M")
        {
            activatedPlan = "zsend_pro_monthly";
            expiresAt = now.AddDays(30);
            successMessage = "Aktywowano ZET PRO Miesięczny (30 dni • klucz demo).";
        }
        else if (upper == "ZSA9-DEMO-ZSEND-Y")
        {
            activatedPlan = "zsend_pro_annual";
            expiresAt = now.AddDays(365);
            successMessage = "Aktywowano ZET PRO Roczny -40% (365 dni • klucz demo).";
        }
        else if (upper is "ZSA9-DEMO-ULTRA-M" or "ZSA8-DEMO-ULTRA-M")
        {
            activatedPlan = "ultra_monthly";
            expiresAt = now.AddDays(30);
            successMessage = "Aktywowano ZSA ULTRA All-in-One Miesięczny (30 dni • klucz demo).";
        }
        else if (upper is "ZSA9-DEMO-ULTRA-Y" or "ZSA8-DEMO-ULTRA-Y" or "ZSA8-DEMO-ULTRA")
        {
            activatedPlan = "ultra_annual";
            expiresAt = now.AddDays(365);
            successMessage = "Aktywowano ZSA ULTRA All-in-One Roczny -40% (365 dni • klucz demo).";
        }
        else
        {
            // Verify offline ECDSA P-256 key via ZsaOs.Core.Services.LicenseService
            var verification = LicenseService.VerifyKey(trimmed, now: now);
            if (!verification.IsValid)
            {
                return new LicenseActivationResult(false, verification.Message, GetStatus());
            }

            var vPlan = (verification.PlanId ?? string.Empty).Trim().ToLowerInvariant();
            if (!vPlan.StartsWith("ultra", StringComparison.Ordinal) &&
                !vPlan.StartsWith("zsend", StringComparison.Ordinal))
            {
                return new LicenseActivationResult(
                    false,
                    "Ten klucz aktywuje inny plan ZSA OS. Do ZET wymagany jest plan ZET PRO lub ZSA ULTRA All-in-One.",
                    GetStatus());
            }

            activatedPlan = vPlan;
            expiresAt = verification.ExpiresAt;
            successMessage = verification.Message;
        }

        lock (_sync)
        {
            var local = LoadLocalInternal();
            local.LocalProPlanId = activatedPlan;
            local.LocalProExpiresAt = expiresAt;
            local.LocalLicenseMasked = LicenseService.MaskKey(upper);
            SaveLocalInternal(local);

            TryPersistToZsaState(activatedPlan!, expiresAt, local.LocalLicenseMasked);
        }

        return new LicenseActivationResult(true, successMessage!, GetStatus());
    }

    public void SetDownloadFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return;
        }

        lock (_sync)
        {
            var local = LoadLocalInternal();
            local.CustomDownloadFolder = folderPath;
            SaveLocalInternal(local);
        }
    }

    public List<TransferHistoryItem> GetHistory()
    {
        lock (_sync)
        {
            return LoadLocalInternal().History
                .OrderByDescending(h => h.CreatedAtUtc)
                .Take(40)
                .ToList();
        }
    }

    public void AddHistory(TransferHistoryItem item)
    {
        lock (_sync)
        {
            var local = LoadLocalInternal();
            local.History.Insert(0, item);
            if (local.History.Count > 40)
            {
                local.History = local.History.Take(40).ToList();
            }
            SaveLocalInternal(local);
        }
    }

    public void DeleteHistoryItem(string id)
    {
        lock (_sync)
        {
            var local = LoadLocalInternal();
            local.History.RemoveAll(h => string.Equals(h.Id, id, StringComparison.OrdinalIgnoreCase));
            SaveLocalInternal(local);
        }
    }

    public void ClearHistory()
    {
        lock (_sync)
        {
            var local = LoadLocalInternal();
            local.History.Clear();
            SaveLocalInternal(local);
        }
    }

    private void TryPersistToZsaState(string planId, DateTimeOffset? expiresAt, string maskedKey)
    {
        try
        {
            if (!File.Exists(_stateFilePath))
            {
                return;
            }

            var raw = File.ReadAllText(_stateFilePath);
            var rootNode = JsonNode.Parse(raw) as JsonObject;
            if (rootNode is null)
            {
                return;
            }

            if (planId.StartsWith("zsend", StringComparison.OrdinalIgnoreCase))
            {
                rootNode["zSendProExpiresAt"] = expiresAt?.ToString("O");
                if (rootNode["subscription"] is JsonObject subObj)
                {
                    subObj["hasZSendAnywherePro"] = true;
                }
            }
            else if (planId.StartsWith("ultra", StringComparison.OrdinalIgnoreCase))
            {
                rootNode["isPremium"] = true;
                rootNode["premiumExpiresAt"] = expiresAt?.ToString("O");
                rootNode["zSendProExpiresAt"] = expiresAt?.ToString("O");

                var subObj = rootNode["subscription"] as JsonObject ?? new JsonObject();
                subObj["planId"] = planId;
                subObj["billingCycle"] = planId.Contains("annual", StringComparison.OrdinalIgnoreCase) ? "annual" : "monthly";
                subObj["activatedVia"] = "zsend_app";
                subObj["startedAt"] = DateTimeOffset.UtcNow.ToString("O");
                subObj["expiresAt"] = expiresAt?.ToString("O");
                subObj["licenseKeyMasked"] = maskedKey;
                subObj["hasZSendAnywherePro"] = true;
                rootNode["subscription"] = subObj;
            }

            var tmp = _stateFilePath + ".zsend.tmp";
            File.WriteAllText(tmp, rootNode.ToJsonString(ZsaJsonOptions.Default));
            File.Move(tmp, _stateFilePath, overwrite: true);
        }
        catch
        {
            // Non-fatal: local zsend_local.json already stores activation
        }
    }

    private ZSendLocalData LoadLocalInternal()
    {
        try
        {
            if (!File.Exists(_localFilePath))
            {
                return new ZSendLocalData();
            }

            var json = File.ReadAllText(_localFilePath);
            return JsonSerializer.Deserialize<ZSendLocalData>(json, ZsaJsonOptions.Default) ?? new ZSendLocalData();
        }
        catch
        {
            return new ZSendLocalData();
        }
    }

    private void SaveLocalInternal(ZSendLocalData data)
    {
        try
        {
            Directory.CreateDirectory(_dataDir);
            var tmp = _localFilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(data, ZsaJsonOptions.Default));
            File.Move(tmp, _localFilePath, overwrite: true);
        }
        catch
        {
            // Ignore IO errors
        }
    }

    private static string GetDefaultDownloadsFolder()
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var downloads = Path.Combine(userProfile, "Downloads");
        if (Directory.Exists(downloads))
        {
            return downloads;
        }
        return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    }

    private static bool TryGetString(JsonElement element, string propertyName, out string value)
    {
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            value = prop.GetString() ?? string.Empty;
            return true;
        }
        value = string.Empty;
        return false;
    }

    private static bool TryGetDateTimeOffset(JsonElement element, string propertyName, out DateTimeOffset value)
    {
        if (element.TryGetProperty(propertyName, out var prop) &&
            prop.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(prop.GetString(), out var parsed))
        {
            value = parsed;
            return true;
        }
        value = default;
        return false;
    }
}
