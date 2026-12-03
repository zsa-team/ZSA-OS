using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ZsaOs.Core.Models;

namespace ZsaOs.Zcord.Services;

public sealed record ZcordBillingUrls(
    string ZcordPlusMonthlyUrl,
    string ZcordPlusAnnualUrl,
    string ZcordProMonthlyUrl,
    string ZcordProAnnualUrl,
    string ZcordMaxMonthlyUrl,
    string ZcordMaxAnnualUrl,
    string UltraMonthlyUrl,
    string UltraAnnualUrl,
    string ZSendProMonthlyUrl,
    string ZSendProAnnualUrl,
    string CustomerPortalUrl,
    string PromoCode);

public sealed record ZcordSubscriptionInfo(
    string PlanId,
    string BillingCycle,
    string? ExpiresAtIso,
    bool IncludesAllStoreAppsPro);

public sealed record ZcordLibrusInfo(
    bool IsConnected,
    string ClassName,
    string SchoolName);

public sealed record ZcordInitState(
    string Version,
    string LibrusAccountHash,
    string UserName,
    string ProfileAvatarDataUrl,
    string DeviceId,
    string StationName,
    bool IsUltra,
    string ZcordTier,
    string? ZcordExpiresAtIso,
    ZcordSubscriptionInfo Subscription,
    string BillingServerUrl,
    bool SoundEnabled,
    ZcordLibrusInfo Librus,
    ZcordBillingUrls BillingUrls,
    bool IsDemoPresentation = false);

public sealed partial class ZcordStateService
{
    public const string DefaultZcordPlusMonthlyUrl = "https://buy.stripe.com/4gM00j85uer64JKayv4Ja0d";
    public const string DefaultZcordPlusAnnualUrl = "https://buy.stripe.com/aFaaEXdpOdn2dggayv4Ja0e";
    public const string DefaultZcordProMonthlyUrl = "https://buy.stripe.com/5kQcN5etS3Msfoo3634Ja0f";
    public const string DefaultZcordProAnnualUrl = "https://buy.stripe.com/3cI14n5Xm82I0tu7mj4Ja0g";
    public const string DefaultZcordMaxMonthlyUrl = "https://buy.stripe.com/eVq28r85uciYgssbCz4Ja0h";
    public const string DefaultZcordMaxAnnualUrl = "https://buy.stripe.com/00w00jadC1Ek1xy3634Ja0i";

    private const int MaxAvatarChars = 140_000;

    private readonly string _zsaOsDirectory;
    private readonly string _stateFilePath;
    private readonly string _zcordDirectory;
    private readonly string _deviceIdFilePath;

    public ZcordStateService()
        : this(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
    {
    }

    public ZcordStateService(string localAppData)
    {
        _zsaOsDirectory = Path.Combine(localAppData, "ZSA_OS");
        _stateFilePath = Path.Combine(_zsaOsDirectory, "state.json");
        _zcordDirectory = Path.Combine(localAppData, "ZCORD");
        _deviceIdFilePath = Path.Combine(_zcordDirectory, "device_id.txt");
    }

    public string StateDirectoryPath => _zsaOsDirectory;
    public string StateFilePath => _stateFilePath;

    public ZcordInitState ReadState()
    {
        var now = DateTimeOffset.UtcNow;

        var librusAccountHash = string.Empty;
        var userName = Environment.UserName;
        var avatarDataUrl = string.Empty;
        var stationName = Environment.MachineName;
        var billingServerUrl = BillingEndpoint.DefaultUrl;
        var soundEnabled = true;

        var isUltra = false;
        var subPlanId = "free";
        var subBillingCycle = "none";
        DateTimeOffset? subExpiresAt = null;
        var includesAllStoreAppsPro = false;

        var zcordTier = "free";
        DateTimeOffset? zcordExpiresAt = null;

        var librusConnected = false;
        var librusClassName = string.Empty;
        var librusSchoolName = "Akademickie Technikum MANS w Łomży";
        var deviceId = string.Empty;

        if (File.Exists(_stateFilePath))
        {
            try
            {
                var raw = ReadAllTextShared(_stateFilePath);
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;

                if (TryGetString(root, "librusAccountHash", out var hash))
                {
                    librusAccountHash = hash.Trim();
                }

                // Respect custom bound nickname in userName first
                var rootUserName = TryGetString(root, "userName", out var u) ? u.Trim() : string.Empty;
                if (!string.IsNullOrWhiteSpace(rootUserName))
                {
                    userName = rootUserName;
                }

                if (TryGetString(root, "profileAvatarDataUrl", out var rootAvatar))
                {
                    avatarDataUrl = SanitizeAvatarDataUrl(rootAvatar);
                }

                if (root.TryGetProperty("legitymacjaProfile", out var leg) && leg.ValueKind == JsonValueKind.Object)
                {
                    if ((string.IsNullOrWhiteSpace(rootUserName) || rootUserName == "Uczeń ZSA") &&
                        TryGetString(leg, "fullName", out var full) && !string.IsNullOrWhiteSpace(full))
                    {
                        userName = full.Trim();
                    }

                    if (TryGetString(leg, "className", out var legClass) && !string.IsNullOrWhiteSpace(legClass))
                    {
                        librusClassName = legClass.Trim();
                    }

                    if (TryGetString(leg, "schoolName", out var legSchool) && !string.IsNullOrWhiteSpace(legSchool))
                    {
                        librusSchoolName = legSchool.Trim();
                    }

                    if (string.IsNullOrEmpty(avatarDataUrl) && TryGetString(leg, "avatarBase64", out var legAvatar))
                    {
                        avatarDataUrl = SanitizeAvatarDataUrl(legAvatar);
                    }
                }

                if (root.TryGetProperty("settings", out var settings) && settings.ValueKind == JsonValueKind.Object)
                {
                    if (TryGetString(settings, "billingServerUrl", out var url) && !string.IsNullOrWhiteSpace(url))
                    {
                        billingServerUrl = BillingEndpoint.Normalize(url);
                    }

                    if (settings.TryGetProperty("soundEnabled", out var snd) &&
                        (snd.ValueKind == JsonValueKind.True || snd.ValueKind == JsonValueKind.False))
                    {
                        soundEnabled = snd.GetBoolean();
                    }

                    if (TryGetString(settings, "stationDisplayName", out var st) && !string.IsNullOrWhiteSpace(st))
                    {
                        stationName = st.Trim();
                    }
                    else if (TryGetString(settings, "roomNumber", out var room) && !string.IsNullOrWhiteSpace(room))
                    {
                        TryGetString(settings, "computerNumberOrName", out var pc);
                        stationName = StationIdentityHelper.FormatStationName(room, pc);
                    }
                }

                if (root.TryGetProperty("librus", out var librus) && librus.ValueKind == JsonValueKind.Object)
                {
                    if (librus.TryGetProperty("isConnected", out var conn) && conn.ValueKind == JsonValueKind.True)
                    {
                        librusConnected = true;
                    }

                    if (TryGetString(librus, "className", out var cls) && !string.IsNullOrWhiteSpace(cls))
                    {
                        librusClassName = cls.Trim();
                    }

                    if (TryGetString(librus, "schoolName", out var sch) && !string.IsNullOrWhiteSpace(sch))
                    {
                        librusSchoolName = sch.Trim();
                    }

                    if ((string.IsNullOrWhiteSpace(userName) || userName == Environment.UserName || userName == "Uczeń ZSA") &&
                        TryGetString(librus, "studentDisplayName", out var disp) && !string.IsNullOrWhiteSpace(disp))
                    {
                        userName = disp.Trim();
                    }
                }

                if (root.TryGetProperty("boundDevices", out var devices) && devices.ValueKind == JsonValueKind.Array)
                {
                    foreach (var d in devices.EnumerateArray())
                    {
                        if (d.ValueKind == JsonValueKind.Object &&
                            d.TryGetProperty("isCurrentDevice", out var cur) &&
                            cur.ValueKind == JsonValueKind.True &&
                            TryGetString(d, "deviceId", out var did) &&
                            !string.IsNullOrWhiteSpace(did))
                        {
                            deviceId = did.Trim();
                            break;
                        }
                    }
                }

                // Subscription & ULTRA evaluation
                if (root.TryGetProperty("isUltra", out var rootUltra) && rootUltra.ValueKind == JsonValueKind.True)
                {
                    isUltra = true;
                }

                if (root.TryGetProperty("subscription", out var sub) && sub.ValueKind == JsonValueKind.Object)
                {
                    if (TryGetString(sub, "planId", out var pid) && !string.IsNullOrWhiteSpace(pid))
                    {
                        subPlanId = pid.Trim().ToLowerInvariant();
                    }

                    if (TryGetString(sub, "billingCycle", out var bc) && !string.IsNullOrWhiteSpace(bc))
                    {
                        subBillingCycle = bc.Trim().ToLowerInvariant();
                    }

                    var hasSubExp = TryGetDateTimeOffset(sub, "expiresAt", out var parsedSubExp);
                    if (hasSubExp)
                    {
                        subExpiresAt = parsedSubExp;
                    }

                    var subNotExpired = !hasSubExp || parsedSubExp > now;

                    if (sub.TryGetProperty("includesAllStoreAppsPro", out var incProp) && incProp.ValueKind == JsonValueKind.True)
                    {
                        includesAllStoreAppsPro = subNotExpired;
                    }

                    if (subNotExpired && (subPlanId.StartsWith("ultra", StringComparison.Ordinal) || includesAllStoreAppsPro))
                    {
                        isUltra = true;
                    }

                    if (subNotExpired && TryGetString(sub, "zcordTier", out var subZcordTier))
                    {
                        zcordTier = ElevateTier(zcordTier, subZcordTier);
                    }
                }

                // Direct ZCord tier fields on root state (added in ZSA OS 9.2.0)
                if (TryGetString(root, "zcordTier", out var rootZcordTier))
                {
                    var hasZcordExp = TryGetDateTimeOffset(root, "zcordExpiresAt", out var parsedZcordExp);
                    var zcordNotExpired = !hasZcordExp || parsedZcordExp > now;
                    if (zcordNotExpired)
                    {
                        zcordTier = ElevateTier(zcordTier, rootZcordTier);
                        if (hasZcordExp)
                        {
                            zcordExpiresAt = parsedZcordExp;
                        }
                    }
                }
            }
            catch
            {
                // Resilient to concurrent writes or malformed state.json
            }
        }

        if (isUltra)
        {
            zcordTier = "max";
            if (zcordExpiresAt is null && subExpiresAt is not null)
            {
                zcordExpiresAt = subExpiresAt;
            }
        }

        if (string.IsNullOrWhiteSpace(deviceId))
        {
            deviceId = GetOrCreatePersistentDeviceId();
        }

        var billingUrls = ReadBillingUrls();

        return new ZcordInitState(
            Version: "9.3.0",
            LibrusAccountHash: librusAccountHash,
            UserName: string.IsNullOrWhiteSpace(userName) ? "Uczeń ZSA" : userName,
            ProfileAvatarDataUrl: avatarDataUrl,
            DeviceId: deviceId,
            StationName: stationName,
            IsUltra: isUltra,
            ZcordTier: zcordTier,
            ZcordExpiresAtIso: zcordExpiresAt?.ToString("O"),
            Subscription: new ZcordSubscriptionInfo(
                PlanId: subPlanId,
                BillingCycle: subBillingCycle,
                ExpiresAtIso: subExpiresAt?.ToString("O"),
                IncludesAllStoreAppsPro: includesAllStoreAppsPro),
            BillingServerUrl: billingServerUrl,
            SoundEnabled: soundEnabled,
            Librus: new ZcordLibrusInfo(
                IsConnected: librusConnected,
                ClassName: librusClassName,
                SchoolName: librusSchoolName),
            BillingUrls: billingUrls,
            IsDemoPresentation: ZsaEdition.IsDemoPresentation);
    }

    public static string BuildStripeCheckoutUrlWithReference(string rawUrl, string? librusAccountHash)
    {
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return rawUrl;
        }

        if (!string.Equals(uri.Host, "buy.stripe.com", StringComparison.OrdinalIgnoreCase))
        {
            return uri.AbsoluteUri;
        }

        var hash = (librusAccountHash ?? string.Empty).Trim();
        if (!HexHashRegex().IsMatch(hash))
        {
            return uri.AbsoluteUri;
        }

        if (uri.Query.Contains("client_reference_id=", StringComparison.OrdinalIgnoreCase))
        {
            return uri.AbsoluteUri;
        }

        var separator = string.IsNullOrEmpty(uri.Query) ? "?" : "&";
        return $"{uri.AbsoluteUri}{separator}client_reference_id={Uri.EscapeDataString(hash.ToLowerInvariant())}";
    }

    private static ZcordBillingUrls ReadBillingUrls()
    {
        var config = new BillingPublicConfig();

        static string PickUrl(string? candidate, string fallback) =>
            !string.IsNullOrWhiteSpace(candidate) && candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? candidate.Trim()
                : fallback;

        return new ZcordBillingUrls(
            ZcordPlusMonthlyUrl: PickUrl(config.ZcordPlusMonthlyUrl, DefaultZcordPlusMonthlyUrl),
            ZcordPlusAnnualUrl: PickUrl(config.ZcordPlusAnnualUrl, DefaultZcordPlusAnnualUrl),
            ZcordProMonthlyUrl: PickUrl(config.ZcordProMonthlyUrl, DefaultZcordProMonthlyUrl),
            ZcordProAnnualUrl: PickUrl(config.ZcordProAnnualUrl, DefaultZcordProAnnualUrl),
            ZcordMaxMonthlyUrl: PickUrl(config.ZcordMaxMonthlyUrl, DefaultZcordMaxMonthlyUrl),
            ZcordMaxAnnualUrl: PickUrl(config.ZcordMaxAnnualUrl, DefaultZcordMaxAnnualUrl),
            UltraMonthlyUrl: config.UltraMonthlyUrl,
            UltraAnnualUrl: config.UltraAnnualUrl,
            ZSendProMonthlyUrl: config.ZSendProMonthlyUrl,
            ZSendProAnnualUrl: config.ZSendProAnnualUrl,
            CustomerPortalUrl: config.CustomerPortalUrl,
            PromoCode: string.IsNullOrWhiteSpace(config.PromoCode) ? "ZSA2026" : config.PromoCode);
    }

    private string GetOrCreatePersistentDeviceId()
    {
        try
        {
            if (File.Exists(_deviceIdFilePath))
            {
                var existing = File.ReadAllText(_deviceIdFilePath).Trim();
                if (existing.Length is >= 8 and <= 64)
                {
                    return existing;
                }
            }

            Directory.CreateDirectory(_zcordDirectory);
            var created = "zcord-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
            File.WriteAllText(_deviceIdFilePath, created);
            return created;
        }
        catch
        {
            return "zcord-" + Environment.MachineName.ToLowerInvariant();
        }
    }

    private static string ElevateTier(string current, string candidate)
    {
        var cNorm = NormalizeTier(current);
        var nNorm = NormalizeTier(candidate);
        return TierRank(nNorm) > TierRank(cNorm) ? nNorm : cNorm;
    }

    private static string NormalizeTier(string? tier) =>
        (tier ?? "free").Trim().ToLowerInvariant() switch
        {
            "ultra" or "ultra_monthly" or "ultra_annual" => "max",
            "max" or "zcord_max" or "zcord_max_monthly" or "zcord_max_annual" => "max",
            "pro" or "zcord_pro" or "zcord_pro_monthly" or "zcord_pro_annual" => "pro",
            "plus" or "zcord_plus" or "zcord_plus_monthly" or "zcord_plus_annual" => "plus",
            _ => "free"
        };

    private static int TierRank(string tier) => tier switch
    {
        "max" => 3,
        "pro" => 2,
        "plus" => 1,
        _ => 0
    };

    private static string SanitizeAvatarDataUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var trimmed = raw.Trim();
        if (trimmed.Length > MaxAvatarChars) return string.Empty;

        // Allow only safe raster base64 data URLs (strictly reject svg+xml or arbitrary schemes)
        if (!SafeRasterDataUrlRegex().IsMatch(trimmed))
        {
            return string.Empty;
        }

        return trimmed;
    }

    private static string ReadAllTextShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var sr = new StreamReader(fs);
        return sr.ReadToEnd();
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

    [GeneratedRegex(@"^data:image/(png|jpeg|jpg|webp);base64,[A-Za-z0-9+/=]+$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeRasterDataUrlRegex();

    [GeneratedRegex(@"^[a-f0-9]{16,64}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HexHashRegex();
}
