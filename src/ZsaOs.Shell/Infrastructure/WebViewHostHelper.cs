using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;

namespace ZsaOs.Shell.Infrastructure;

public sealed record BridgeIncomingMessage(string Type, JsonElement Payload);

public static class WebViewHostHelper
{
    public const string LocalHost = "zsa.local";
    public const string AssetsHost = "zsa.assets";
    public const string SharedBrowserArgs =
        "--autoplay-policy=no-user-gesture-required --js-flags=--max-old-space-size=256 --disable-features=msWebOOUI,msPdfOOUI,Translate";

    private static readonly SemaphoreSlim EnvLock = new(1, 1);
    private static CoreWebView2Environment? _sharedEnvironment;

    public static string UserDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZSA_OS",
        "WebView2Data");

    public static string SessionFallbackUserDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZSA_OS",
        $"WebView2Data_{Environment.ProcessId}");

    public static string SignaturesFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZSA_OS",
        "signatures");

    public static string WwwRootFolder => Path.Combine(AppContext.BaseDirectory, "wwwroot");
    public static string AssetsFolder => Path.Combine(AppContext.BaseDirectory, "assets");

    public static async Task<CoreWebView2Environment> GetSharedEnvironmentAsync()
    {
        if (_sharedEnvironment is not null)
        {
            return _sharedEnvironment;
        }

        await EnvLock.WaitAsync().ConfigureAwait(true);
        try
        {
            if (_sharedEnvironment is null)
            {
                var options = new CoreWebView2EnvironmentOptions(SharedBrowserArgs);
                try
                {
                    Directory.CreateDirectory(UserDataFolder);
                    _sharedEnvironment = await CoreWebView2Environment.CreateAsync(
                        browserExecutableFolder: null,
                        userDataFolder: UserDataFolder,
                        options: options);
                    ZsaLogger.LogInfo("WebView2", $"Utworzono współdzielone środowisko WebView2 ZSA OS 9.4.3 ({UserDataFolder}).");
                }
                catch (Exception firstEx)
                {
                    ZsaLogger.LogError(
                        "WebView2",
                        $"Nie udało się utworzyć środowiska WebView2 w '{UserDataFolder}'. Ponawiam w osobnym folderze sesji '{SessionFallbackUserDataFolder}'.",
                        firstEx);

                    Directory.CreateDirectory(SessionFallbackUserDataFolder);
                    var retryOptions = new CoreWebView2EnvironmentOptions(SharedBrowserArgs);
                    _sharedEnvironment = await CoreWebView2Environment.CreateAsync(
                        browserExecutableFolder: null,
                        userDataFolder: SessionFallbackUserDataFolder,
                        options: retryOptions);
                    ZsaLogger.LogInfo("WebView2", $"Środowisko WebView2 utworzone po ponowieniu ({SessionFallbackUserDataFolder}).");
                }
            }

            return _sharedEnvironment;
        }
        finally
        {
            EnvLock.Release();
        }
    }

    /// <summary>
    /// Reliably restores and raises a WPF window to the foreground above other apps.
    /// </summary>
    public static void ForceBringToFront(Window? window)
    {
        if (window is null) return;

        try
        {
            if (window.WindowState == WindowState.Minimized)
            {
                window.WindowState = WindowState.Normal;
            }

            if (!window.IsVisible)
            {
                window.Show();
            }

            bool wasTopmost = window.Topmost;
            if (!wasTopmost)
            {
                window.Topmost = true;
                window.Topmost = false;
            }

            window.Activate();
            window.Focus();

            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd != IntPtr.Zero)
            {
                Win32Native.AllowSetForegroundWindow(Win32Native.ASFW_ANY);
                Win32Native.BringWindowToTop(hwnd);
                Win32Native.SetForegroundWindow(hwnd);
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WebView2", $"ForceBringToFront napotkało problem dla okna '{window.Title}'.", ex);
        }
    }

    public static async Task InitializeAsync(
        WebView2 webView,
        string relativePageUrl,
        Action<BridgeIncomingMessage> onMessage,
        bool transparentBackground = false,
        Action? onNavigationCompleted = null)
    {
        if (transparentBackground)
        {
            webView.DefaultBackgroundColor = Color.Transparent;
        }
        else
        {
            webView.DefaultBackgroundColor = Color.FromArgb(255, 245, 242, 232);
        }

        var env = await GetSharedEnvironmentAsync();
        await webView.EnsureCoreWebView2Async(env);

        var core = webView.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;

        Directory.CreateDirectory(WwwRootFolder);
        Directory.CreateDirectory(AssetsFolder);
        Directory.CreateDirectory(SignaturesFolder);

        core.SetVirtualHostNameToFolderMapping(
            LocalHost,
            WwwRootFolder,
            CoreWebView2HostResourceAccessKind.Allow);

        core.SetVirtualHostNameToFolderMapping(
            AssetsHost,
            AssetsFolder,
            CoreWebView2HostResourceAccessKind.Allow);

        // Serve contract signatures directly from %LOCALAPPDATA%\ZSA_OS\signatures\
        core.AddWebResourceRequestedFilter(
            $"https://{AssetsHost}/signatures/*",
            CoreWebView2WebResourceContext.All);

        core.WebResourceRequested += (_, e) =>
        {
            try
            {
                var uri = new Uri(e.Request.Uri);
                var fileName = Path.GetFileName(Uri.UnescapeDataString(uri.AbsolutePath));
                if (string.IsNullOrWhiteSpace(fileName)) return;

                var localPath = Path.Combine(SignaturesFolder, fileName);
                if (!File.Exists(localPath))
                {
                    var fallbackPath = Path.Combine(AssetsFolder, "signatures", fileName);
                    if (File.Exists(fallbackPath))
                    {
                        localPath = fallbackPath;
                    }
                    else
                    {
                        return;
                    }
                }

                var bytes = File.ReadAllBytes(localPath);
                var stream = new MemoryStream(bytes);
                e.Response = core.Environment.CreateWebResourceResponse(
                    stream,
                    200,
                    "OK",
                    "Content-Type: image/png\r\nCache-Control: no-cache\r\nAccess-Control-Allow-Origin: *");
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("WebView2", $"Błąd podczas odczytu zasobu podpisu '{e.Request.Uri}'.", ex);
            }
        };

        core.WebMessageReceived += (_, e) =>
        {
            try
            {
                var parsed = ParseBridgeMessage(e.WebMessageAsJson);
                if (parsed is not null)
                {
                    onMessage(parsed);
                }
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("WebView2", $"Niepoprawny komunikat bridge dla '{relativePageUrl}'.", ex);
            }
        };

        core.NavigationCompleted += (_, e) =>
        {
            if (!e.IsSuccess)
            {
                ZsaLogger.LogWarn("WebView2", $"NavigationCompleted dla '{relativePageUrl}' zakończone błędem: {e.WebErrorStatus}.");
            }
            onNavigationCompleted?.Invoke();
        };

        var normalized = relativePageUrl.TrimStart('/');
        var targetUri = new Uri($"https://{LocalHost}/{normalized}");
        ZsaLogger.LogInfo("WebView2", $"Nawigacja WebView2 do {targetUri}");
        webView.Source = targetUri;
    }

    public static void PostMessage(WebView2? webView, string type, object? payload)
    {
        if (webView?.CoreWebView2 is null) return;

        try
        {
            var envelope = new
            {
                type,
                payload = payload ?? new { }
            };
            var json = JsonSerializer.Serialize(envelope, ZsaJsonOptions.Default);
            webView.CoreWebView2.PostWebMessageAsJson(json);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WebView2", $"PostMessage('{type}') nie powiodło się.", ex);
        }
    }

    public static BridgeIncomingMessage? ParseBridgeMessage(string rawWebMessageAsJson)
    {
        if (string.IsNullOrWhiteSpace(rawWebMessageAsJson))
        {
            return null;
        }

        using var outerDoc = JsonDocument.Parse(rawWebMessageAsJson);
        var root = outerDoc.RootElement;

        // ZsaBridge.send calls postMessage(JSON.stringify(...)), so WebMessageAsJson can be a JSON string containing JSON
        if (root.ValueKind == JsonValueKind.String)
        {
            var inner = root.GetString();
            if (string.IsNullOrWhiteSpace(inner)) return null;

            using var innerDoc = JsonDocument.Parse(inner);
            return ExtractMessage(innerDoc.RootElement);
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            return ExtractMessage(root);
        }

        return null;
    }

    private static BridgeIncomingMessage? ExtractMessage(JsonElement obj)
    {
        if (obj.ValueKind != JsonValueKind.Object) return null;
        if (!obj.TryGetProperty("type", out var typeProp) || typeProp.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var type = typeProp.GetString();
        if (string.IsNullOrWhiteSpace(type)) return null;

        JsonElement payload;
        if (obj.TryGetProperty("payload", out var payloadProp))
        {
            payload = payloadProp.Clone();
        }
        else
        {
            using var emptyDoc = JsonDocument.Parse("{}");
            payload = emptyDoc.RootElement.Clone();
        }

        return new BridgeIncomingMessage(type, payload);
    }

    /// <summary>
    /// Enriches ZsaStateSnapshot JSON with frontend compatibility aliases (desc, isFree),
    /// preserves v4.1 catalog.achievements, guardianStats, examSkipTokens, and wheelCooldownRemainingSec,
    /// and formats dates cleanly for Polish UI.
    /// </summary>
    public static JsonNode BuildFrontendStatePayload(ZsaStateSnapshot snapshot)
    {
        var node = JsonSerializer.SerializeToNode(snapshot, ZsaJsonOptions.Default) as JsonObject
                   ?? new JsonObject();

        // Ensure v4.1 & v9.4.3 state fields are always present
        node["appVersion"] = ZsaVersionInfo.AppVersion;
        node["buildNumber"] = ZsaVersionInfo.BuildNumber;
        node["isDemoPresentation"] = ZsaEdition.IsDemoPresentation;
        node["effectiveVersion"] = ZsaEdition.EffectiveVersion;
        node["effectiveDisplayName"] = ZsaEdition.EffectiveDisplayName;
        node["examSkipTokens"] ??= snapshot.ExamSkipTokens;
        node["wheelCooldownRemainingSec"] ??= snapshot.WheelCooldownRemainingSec;
        node["guardianStats"] ??= JsonSerializer.SerializeToNode(snapshot.GuardianStats ?? new GuardianStats(), ZsaJsonOptions.Default);

        if (ZsaEdition.IsDemoPresentation && node["settings"] is JsonObject demoSettings)
        {
            demoSettings["adsEnabled"] = false;
            demoSettings["coinFlipRebootEnabled"] = false;
            demoSettings["multiplayerTrollingOptIn"] = false;
        }

        // Explicit v9.4.3 Subscription Gating, ZCord Tiers, Economy Caps/Prices, Exam Suppression, Station Identity & Admin RAM Session fields
        node["canAccessThemeSettings"] = snapshot.CanAccessThemeSettings;
        node["canAccessSecuritySettings"] = snapshot.CanAccessSecuritySettings;
        node["shouldSuppressAutoExams"] = snapshot.ShouldSuppressAutoExams;
        node["isMax"] = snapshot.IsMax;
        node["isMaxOrUltra"] = snapshot.IsMaxOrUltra;
        node["hasMaxPrivileges"] = snapshot.HasMaxPrivileges;
        node["hasZSendAnywherePro"] = snapshot.HasZSendAnywherePro;
        node["zSendProExpiresAt"] = snapshot.ZSendProExpiresAt?.ToUniversalTime().ToString("O");
        node["zcordTier"] = string.IsNullOrWhiteSpace(snapshot.ZcordTier) ? "free" : snapshot.ZcordTier;
        node["zcordExpiresAt"] = snapshot.ZcordExpiresAt?.ToUniversalTime().ToString("O");
        node["dailyExamCoinsEarned"] = snapshot.DailyExamCoinsEarned;
        node["dailyGameCoinsEarned"] = snapshot.DailyGameCoinsEarned;
        node["maxDailyExamCoins"] = snapshot.MaxDailyExamCoins;
        node["maxDailyGameCoins"] = snapshot.MaxDailyGameCoins;
        node["coinPrices"] = JsonSerializer.SerializeToNode(new
        {
            premium = EconomyService.PremiumCoinPrice,
            max = EconomyService.MaxCoinPrice,
            ultra = EconomyService.UltraCoinPrice,
            zet_pro = EconomyService.ZetProCoinPrice,
            zcord_plus = EconomyService.ZcordPlusCoinPrice,
            zcord_pro = EconomyService.ZcordProCoinPrice,
            zcord_max = EconomyService.ZcordMaxCoinPrice
        }, ZsaJsonOptions.Default);
        node["includesAllStoreAppsPro"] = snapshot.IncludesAllStoreAppsPro;
        node["roomNumber"] = snapshot.RoomNumber ?? string.Empty;
        node["computerNumberOrName"] = snapshot.ComputerNumberOrName ?? string.Empty;
        node["stationDisplayName"] = snapshot.StationDisplayName ?? string.Empty;
        node["profileAvatarDataUrl"] = snapshot.ProfileAvatarDataUrl ?? string.Empty;
        node["accountTwoFactorEnabled"] = snapshot.AccountTwoFactorEnabled;
        node["accountSessionExpiresAt"] = snapshot.AccountSessionExpiresAt?.ToUniversalTime().ToString("O");
        node["purchaseHistory"] = JsonSerializer.SerializeToNode(snapshot.PurchaseHistory ?? new List<string>(), ZsaJsonOptions.Default);
        node["isAdminSessionActive"] = snapshot.IsAdminSessionActive;
        node["adminSessionExpiresAt"] = snapshot.AdminSessionExpiresAt?.ToUniversalTime().ToString("O");
        node["teacherExemptionExpiresAt"] = snapshot.TeacherExemptionExpiresAt?.ToUniversalTime().ToString("O");

        if (node["billingConfig"] is JsonObject billingObj && snapshot.BillingConfig is not null)
        {
            billingObj["maxMonthlyUrl"] = snapshot.BillingConfig.MaxMonthlyUrl ?? string.Empty;
            billingObj["maxAnnualUrl"] = snapshot.BillingConfig.MaxAnnualUrl ?? string.Empty;
            billingObj["ultraMonthlyUrl"] = snapshot.BillingConfig.UltraMonthlyUrl ?? string.Empty;
            billingObj["ultraAnnualUrl"] = snapshot.BillingConfig.UltraAnnualUrl ?? string.Empty;
            billingObj["zSendProMonthlyUrl"] = snapshot.BillingConfig.ZSendProMonthlyUrl ?? string.Empty;
            billingObj["zSendProAnnualUrl"] = snapshot.BillingConfig.ZSendProAnnualUrl ?? string.Empty;
            billingObj["zcordPlusMonthlyUrl"] = snapshot.BillingConfig.ZcordPlusMonthlyUrl ?? string.Empty;
            billingObj["zcordPlusAnnualUrl"] = snapshot.BillingConfig.ZcordPlusAnnualUrl ?? string.Empty;
            billingObj["zcordProMonthlyUrl"] = snapshot.BillingConfig.ZcordProMonthlyUrl ?? string.Empty;
            billingObj["zcordProAnnualUrl"] = snapshot.BillingConfig.ZcordProAnnualUrl ?? string.Empty;
            billingObj["zcordMaxMonthlyUrl"] = snapshot.BillingConfig.ZcordMaxMonthlyUrl ?? string.Empty;
            billingObj["zcordMaxAnnualUrl"] = snapshot.BillingConfig.ZcordMaxAnnualUrl ?? string.Empty;
        }

        if (node["catalog"] is JsonObject catalog)
        {
            if (catalog["merch"] is JsonArray merchArr)
            {
                foreach (var item in merchArr.OfType<JsonObject>())
                {
                    if (item["description"] is not null && item["desc"] is null)
                    {
                        item["desc"] = item["description"]!.DeepClone();
                    }
                }
            }

            if (catalog["games"] is JsonArray gamesArr)
            {
                foreach (var item in gamesArr.OfType<JsonObject>())
                {
                    if (item["description"] is not null && item["desc"] is null)
                    {
                        item["desc"] = item["description"]!.DeepClone();
                    }

                    if (item["free"] is not null && item["isFree"] is null)
                    {
                        item["isFree"] = item["free"]!.DeepClone();
                    }
                }
            }

            if (catalog["achievements"] is null)
            {
                catalog["achievements"] = JsonSerializer.SerializeToNode(
                    snapshot.Catalog?.Achievements ?? new List<AchievementDefinition>(),
                    ZsaJsonOptions.Default);
            }
        }

        if (node["remarksLog"] is JsonArray remarks)
        {
            for (int i = 0; i < remarks.Count && i < snapshot.RemarksLog.Count; i++)
            {
                if (remarks[i] is JsonObject remarkObj)
                {
                    remarkObj["timestamp"] = snapshot.RemarksLog[i].Timestamp.ToLocalTime().ToString("dd.MM HH:mm");
                }
            }
        }

        if (node["signedContracts"] is JsonArray contracts)
        {
            for (int i = 0; i < contracts.Count && i < snapshot.SignedContracts.Count; i++)
            {
                if (contracts[i] is JsonObject cObj)
                {
                    cObj["signedAt"] = snapshot.SignedContracts[i].SignedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
                }
            }
        }

        return node;
    }

    public static void TrySyncSignatureToAssets(string signatureFileName)
    {
        if (string.IsNullOrWhiteSpace(signatureFileName)) return;

        try
        {
            var source = Path.Combine(SignaturesFolder, signatureFileName);
            if (!File.Exists(source)) return;

            var destDir = Path.Combine(AssetsFolder, "signatures");
            Directory.CreateDirectory(destDir);
            File.Copy(source, Path.Combine(destDir, signatureFileName), overwrite: true);
        }
        catch
        {
            // Non-fatal: WebResourceRequested still serves from %LOCALAPPDATA%\ZSA_OS\signatures\
        }
    }

    public static string GetString(JsonElement payload, string propertyName, string fallback = "")
    {
        if (payload.ValueKind == JsonValueKind.Object &&
            payload.TryGetProperty(propertyName, out var prop) &&
            prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString() ?? fallback;
        }
        return fallback;
    }

    public static int GetInt(JsonElement payload, string propertyName, int fallback = 0)
    {
        if (payload.ValueKind == JsonValueKind.Object &&
            payload.TryGetProperty(propertyName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var val))
            {
                return val;
            }
        }
        return fallback;
    }

    public static bool GetBool(JsonElement payload, string propertyName, bool fallback = false)
    {
        if (payload.ValueKind == JsonValueKind.Object &&
            payload.TryGetProperty(propertyName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.True) return true;
            if (prop.ValueKind == JsonValueKind.False) return false;
        }
        return fallback;
    }
}
