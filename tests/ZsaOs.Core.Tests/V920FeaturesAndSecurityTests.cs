using System.Text.Json;
using Xunit;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;

namespace ZsaOs.Core.Tests;

public sealed class V920FeaturesAndSecurityTests : IDisposable
{
    private readonly string _tempDir;

    public V920FeaturesAndSecurityTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "zsa_os_v920_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    private (StateStore Store, EconomyService Economy) CreateEconomy(string name)
    {
        var store = new StateStore(Path.Combine(_tempDir, $"state_{name}.json"));
        return (store, new EconomyService(store));
    }

    [Fact]
    public void VersionInfo_And_OtaUserAgent_AreV920_Build9200()
    {
        Assert.Equal("9.2.0", ZsaVersionInfo.AppVersion);
        Assert.Equal("ZSA OS 9.2.0", ZsaVersionInfo.DisplayVersion);
        Assert.Equal(9200, ZsaVersionInfo.BuildNumber);
        Assert.Equal("ZSA-OS-Updater/9.2.0", OtaUpdateService.UpdaterUserAgent);
    }

    [Fact]
    public void BillingPublicConfig_ExposesAllSixLiveZcordStripeUrls()
    {
        var cfg = new BillingPublicConfig();
        Assert.Equal("https://buy.stripe.com/4gM00j85uer64JKayv4Ja0d", cfg.ZcordPlusMonthlyUrl);
        Assert.Equal("https://buy.stripe.com/aFaaEXdpOdn2dggayv4Ja0e", cfg.ZcordPlusAnnualUrl);
        Assert.Equal("https://buy.stripe.com/5kQcN5etS3Msfoo3634Ja0f", cfg.ZcordProMonthlyUrl);
        Assert.Equal("https://buy.stripe.com/3cI14n5Xm82I0tu7mj4Ja0g", cfg.ZcordProAnnualUrl);
        Assert.Equal("https://buy.stripe.com/eVq28r85uciYgssbCz4Ja0h", cfg.ZcordMaxMonthlyUrl);
        Assert.Equal("https://buy.stripe.com/00w00jadC1Ek1xy3634Ja0i", cfg.ZcordMaxAnnualUrl);
    }

    [Fact]
    public void EconomyConstants_MatchV920RebalancedPricesAndCaps()
    {
        Assert.Equal(2400, EconomyService.PremiumPermanentPrice);
        Assert.Equal(2400, EconomyService.PremiumCoinPrice);
        Assert.Equal(4800, EconomyService.MaxCoinPrice);
        Assert.Equal(7500, EconomyService.UltraCoinPrice);
        Assert.Equal(1200, EconomyService.ZetProCoinPrice);
        Assert.Equal(950, EconomyService.ZcordPlusCoinPrice);
        Assert.Equal(1800, EconomyService.ZcordProCoinPrice);
        Assert.Equal(3000, EconomyService.ZcordMaxCoinPrice);
        Assert.Equal(30, EconomyService.MaxDailyExamCoins);
        Assert.Equal(45, EconomyService.MaxDailyGameCoins);
        Assert.Equal(15, EconomyService.MaxSingleGameRunCoins);

        var (_, economy) = CreateEconomy("default_coins");
        Assert.Equal(15, economy.GetSnapshot().Coins);
    }

    [Theory]
    [InlineData("premium", 2400)]
    [InlineData("max", 4800)]
    [InlineData("ultra", 7500)]
    [InlineData("zet_pro", 1200)]
    [InlineData("zcord_plus", 950)]
    [InlineData("zcord_pro", 1800)]
    [InlineData("zcord_max", 3000)]
    public void BuySubscriptionWithCoins_EnforcesExactPrice_Grants30Days_AndRecordsHistory(string tierId, int expectedPrice)
    {
        var (store, economy) = CreateEconomy($"sub_{tierId}");

        // Starting with 15 coins -> must fail
        var tooPoor = economy.BuySubscriptionWithCoins(tierId);
        Assert.False(tooPoor.Success);
        Assert.Equal(15, tooPoor.RemainingCoins);

        // Give exact remaining coins needed
        economy.AddCoinsAndPoints(expectedPrice - 15, 0);
        var purchase = economy.BuySubscriptionWithCoins(tierId);
        Assert.True(purchase.Success, purchase.Message);
        Assert.Equal(0, purchase.RemainingCoins);

        // Reload from disk to verify persistence
        var reloaded = new EconomyService(store).GetSnapshot();
        Assert.Equal(0, reloaded.Coins);
        Assert.NotEmpty(reloaded.PurchaseHistory);

        switch (tierId)
        {
            case "premium":
                Assert.True(reloaded.IsPremium);
                Assert.False(reloaded.IsMax);
                Assert.False(reloaded.IsUltra);
                Assert.NotNull(reloaded.PremiumExpiresAt);
                Assert.InRange((reloaded.PremiumExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);
                break;
            case "max":
                Assert.True(reloaded.IsPremium);
                Assert.True(reloaded.IsMax);
                Assert.False(reloaded.IsUltra);
                Assert.NotNull(reloaded.PremiumExpiresAt);
                Assert.InRange((reloaded.PremiumExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);
                break;
            case "ultra":
                Assert.True(reloaded.IsPremium);
                Assert.True(reloaded.IsMax);
                Assert.True(reloaded.IsUltra);
                Assert.True(reloaded.HasZSendAnywherePro);
                Assert.Equal("max", reloaded.ZcordTier);
                Assert.NotNull(reloaded.PremiumExpiresAt);
                Assert.InRange((reloaded.PremiumExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);
                break;
            case "zet_pro":
                Assert.True(reloaded.HasZSendAnywherePro);
                Assert.NotNull(reloaded.ZSendProExpiresAt);
                Assert.InRange((reloaded.ZSendProExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);
                break;
            case "zcord_plus":
                Assert.Equal("plus", reloaded.ZcordTier);
                Assert.NotNull(reloaded.ZcordExpiresAt);
                Assert.InRange((reloaded.ZcordExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);
                break;
            case "zcord_pro":
                Assert.Equal("pro", reloaded.ZcordTier);
                Assert.NotNull(reloaded.ZcordExpiresAt);
                Assert.InRange((reloaded.ZcordExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);
                break;
            case "zcord_max":
                Assert.Equal("max", reloaded.ZcordTier);
                Assert.NotNull(reloaded.ZcordExpiresAt);
                Assert.InRange((reloaded.ZcordExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);
                break;
        }
    }

    [Fact]
    public void BuySubscriptionWithCoins_RejectsUnknownTier_AndBuyPremiumDeducts2400For30Days()
    {
        var (_, economy) = CreateEconomy("buy_prem");
        Assert.False(economy.BuySubscriptionWithCoins("nonexistent_tier").Success);

        economy.AddCoinsAndPoints(2384, 0); // 15 + 2384 = 2399 < 2400
        Assert.False(economy.BuyPremium(isTrial: false).Success);

        economy.AddCoinsAndPoints(1, 0); // 2400
        var res = economy.BuyPremium(isTrial: false);
        Assert.True(res.Success, res.Message);
        Assert.Equal(0, res.RemainingCoins);

        var snap = economy.GetSnapshot();
        Assert.True(snap.IsPremium);
        Assert.False(snap.IsTrialActive);
        Assert.NotNull(snap.PremiumExpiresAt);
        Assert.InRange((snap.PremiumExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);
    }

    [Fact]
    public void RecordExamResult_UsesScoreTiers_AndEnforces30CoinDailyCapWithRollover()
    {
        var (store, economy) = CreateEconomy("exam_cap");

        // 100% (5/5) -> 8 coins (total 8)
        var r1 = economy.RecordExamResult("INF.03", 5, 5, passed: true);
        Assert.Equal(8, r1.CoinsDelta);
        Assert.Equal(50, r1.PointsDelta);

        // 80% (4/5) -> 5 coins (total 13)
        var r2 = economy.RecordExamResult("INF.03", 4, 5, passed: true);
        Assert.Equal(5, r2.CoinsDelta);

        // 60% (3/5) -> 3 coins (total 16)
        var r3 = economy.RecordExamResult("INF.03", 3, 5, passed: true);
        Assert.Equal(3, r3.CoinsDelta);

        // 100% (3/3) -> 8 coins (total 24)
        var r4 = economy.RecordExamResult("INF.04", 3, 3, passed: true);
        Assert.Equal(8, r4.CoinsDelta);

        // 100% (3/3) -> clamped to remaining 6 coins (total 30 = MaxDailyExamCoins)
        var r5 = economy.RecordExamResult("INF.04", 3, 3, passed: true);
        Assert.Equal(6, r5.CoinsDelta);

        // Exceeding daily cap -> 0 coins, points still granted
        int coinsAtCap = economy.GetSnapshot().Coins;
        var r6 = economy.RecordExamResult("INF.04", 3, 3, passed: true);
        Assert.Equal(0, r6.CoinsDelta);
        Assert.True(r6.PointsDelta > 0);
        Assert.Equal(coinsAtCap, economy.GetSnapshot().Coins);
        Assert.Equal(30, economy.GetSnapshot().DailyExamCoinsEarned);

        // Simulate next calendar day rollover in persisted state
        var persisted = store.Load();
        persisted.DailyCoinsDateIso = DateTimeOffset.Now.AddDays(-1).ToString("yyyy-MM-dd");
        store.Save(persisted);

        var nextDayEconomy = new EconomyService(store);
        var rNextDay = nextDayEconomy.RecordExamResult("INF.03", 5, 5, passed: true);
        Assert.Equal(8, rNextDay.CoinsDelta);
        Assert.Equal(8, nextDayEconomy.GetSnapshot().DailyExamCoinsEarned);
    }

    [Fact]
    public void GrantGameReward_ClampsSingleRunTo15_AndEnforces45CoinDailyCapWithRollover()
    {
        var (store, economy) = CreateEconomy("game_cap");

        Assert.Equal(0, economy.GrantGameReward("runner", 100, -10));
        Assert.Equal(0, economy.GrantGameReward("runner", 100, 0));

        // 250 requested -> clamped to 15 per run
        Assert.Equal(15, economy.GrantGameReward("runner", 900, 250));
        Assert.Equal(15, economy.GrantGameReward("bugblaster", 900, 50));
        Assert.Equal(10, economy.GrantGameReward("snake", 500, 10));
        // Remaining daily cap is 5 (45 - 40 = 5)
        Assert.Equal(5, economy.GrantGameReward("flappy", 800, 15));
        // Daily cap hit -> 0
        int coinsAtCap = economy.GetSnapshot().Coins;
        Assert.Equal(0, economy.GrantGameReward("clicker", 1000, 15));
        Assert.Equal(coinsAtCap, economy.GetSnapshot().Coins);
        Assert.Equal(45, economy.GetSnapshot().DailyGameCoinsEarned);

        // Simulate next calendar day rollover
        var persisted = store.Load();
        persisted.DailyCoinsDateIso = DateTimeOffset.Now.AddDays(-1).ToString("yyyy-MM-dd");
        store.Save(persisted);

        var nextDayEconomy = new EconomyService(store);
        Assert.Equal(15, nextDayEconomy.GrantGameReward("runner", 900, 99));
        Assert.Equal(15, nextDayEconomy.GetSnapshot().DailyGameCoinsEarned);
    }

    [Fact]
    public void RebalancedActivityRewards_AdNewsRandomEventFlashcards_GrantExpectedCoins()
    {
        var (_, economy) = CreateEconomy("rebalanced_misc");

        int c0 = economy.GetSnapshot().Coins;
        economy.RecordAdSkipped("ad_01", 15);
        Assert.Equal(c0 + 1, economy.GetSnapshot().Coins);

        economy.RecordNewsViewed("News");
        Assert.Equal(c0 + 2, economy.GetSnapshot().Coins);

        economy.RecordRandomEventReward(isMajor: false);
        Assert.Equal(c0 + 4, economy.GetSnapshot().Coins);

        economy.RecordRandomEventReward(isMajor: true);
        Assert.Equal(c0 + 8, economy.GetSnapshot().Coins);

        economy.RecordFlashcardMastered();
        Assert.Equal(c0 + 9, economy.GetSnapshot().Coins);
    }

    [Fact]
    public void ZcordTier_ElevatesToMaxOnUltraAndAdmin_AndSyncsFromCloud()
    {
        var (store, economy) = CreateEconomy("zcord_tier");
        Assert.Equal("free", economy.GetSnapshot().ZcordTier);
        Assert.Equal("free", economy.GetEffectiveZcordTier());

        // Cloud sync sets ZCord Pro with future expiry
        var futureExp = DateTimeOffset.Now.AddDays(30);
        economy.ApplyCloudAccountSync(zcordTier: "pro", zcordExpiresAt: futureExp);
        Assert.Equal("pro", economy.GetSnapshot().ZcordTier);
        Assert.Equal(futureExp, economy.GetSnapshot().ZcordExpiresAt);

        // Persisted across reload
        var reloaded = new EconomyService(store);
        Assert.Equal("pro", reloaded.GetSnapshot().ZcordTier);

        // Activating ULTRA elevates effective ZcordTier to "max"
        Assert.True(reloaded.ActivateSubscription("ultra_monthly", "stripe").Success);
        Assert.Equal("max", reloaded.GetSnapshot().ZcordTier);
        Assert.Equal("max", reloaded.GetEffectiveZcordTier());

        // Dropping back to free restores stored non-expired ZCord tier ("pro")
        Assert.True(reloaded.ActivateSubscription("free", "none").Success);
        Assert.Equal("pro", reloaded.GetSnapshot().ZcordTier);

        // RAM-only Admin session also elevates effective ZcordTier to "max"
        reloaded.ActivateAdminSession(DateTimeOffset.Now.AddMinutes(30));
        Assert.Equal("max", reloaded.GetSnapshot().ZcordTier);
        reloaded.RevokeAdminSession();
        Assert.Equal("pro", reloaded.GetSnapshot().ZcordTier);

        // Expired ZcordExpiresAt reverts ZcordTier to "free"
        var persisted = store.Load();
        persisted.ZcordExpiresAt = DateTimeOffset.Now.AddMinutes(-5);
        store.Save(persisted);
        var expiredReload = new EconomyService(store);
        Assert.Equal("free", expiredReload.GetSnapshot().ZcordTier);
    }

    [Theory]
    [InlineData("zcord", "ZCord — Szkolny Komunikator")]
    [InlineData("ZCord.exe", "ZCord — #inf03-pomoc (ChatGPT / Steam)")]
    [InlineData("zsaos.zcord", "ZCord")]
    [InlineData("ZsaOs.Zcord.exe", "ZCord — Czat Klasowy")]
    public void GuardianRules_WhitelistsZcordAndZsaOsZcord(string processName, string windowTitle)
    {
        var settings = new ZsaSettings();
        var match = GuardianRules.EvaluateWindow(
            processName,
            windowTitle,
            settings,
            isPremium: false,
            hasAiPass: false,
            hasGamesPass: false);

        Assert.Null(match);
    }

    [Fact]
    public void WindowsCustomizationService_MapsCompleteIndeksIconSet_AndSnapshotBackupRoundTripsNewFields()
    {
        // Desktop CLSIDs
        Assert.Equal("drive.ico", WindowsCustomizationService.DesktopClsidMap["{20D04FE0-3AEA-1069-A2D8-08002B30309D}"].IconFile);
        Assert.Equal("user_folder.ico", WindowsCustomizationService.DesktopClsidMap["{59031A47-3F72-44A7-89C5-5595FE6B30EE}"].IconFile);
        Assert.Equal("network.ico", WindowsCustomizationService.DesktopClsidMap["{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}"].IconFile);

        // Recycle Bin empty & full
        Assert.Equal("recycle_empty.ico", WindowsCustomizationService.RecycleBinIconMap[WindowsCustomizationService.RecycleBinDefaultValueKey]);
        Assert.Equal("recycle_empty.ico", WindowsCustomizationService.RecycleBinIconMap["empty"]);
        Assert.Equal("recycle_full.ico", WindowsCustomizationService.RecycleBinIconMap["full"]);

        // Explorer Shell Icons
        Assert.Equal("folder_empty.ico", WindowsCustomizationService.ShellIconMap["3"]);
        Assert.Equal("folder_full.ico", WindowsCustomizationService.ShellIconMap["4"]);
        Assert.Equal("file.ico", WindowsCustomizationService.ShellIconMap["0"]);

        // Extensions & dllfile ProgID
        Assert.Equal("dll.ico", WindowsCustomizationService.ExtensionIconMap[".dll"]);
        Assert.Equal("dll.ico", WindowsCustomizationService.ExtensionIconMap[".sys"]);
        Assert.Equal("dll.ico", WindowsCustomizationService.ExtensionIconMap[".ocx"]);
        Assert.Equal("dll.ico", WindowsCustomizationService.ExtensionIconMap[".drv"]);
        Assert.Equal("dll.ico", WindowsCustomizationService.ProgIdIconMap["dllfile"]);

        Assert.Equal("document.ico", WindowsCustomizationService.ExtensionIconMap[".log"]);
        Assert.Equal("document.ico", WindowsCustomizationService.ExtensionIconMap[".rtf"]);
        Assert.Equal("document.ico", WindowsCustomizationService.ExtensionIconMap[".csv"]);

        foreach (var ext in new[] { ".css", ".ts", ".tsx", ".jsx", ".xml", ".yaml", ".yml", ".cpp", ".h", ".java", ".kt" })
        {
            Assert.Equal("coding.ico", WindowsCustomizationService.ExtensionIconMap[ext]);
        }

        foreach (var ext in new[] { ".webp", ".gif", ".bmp", ".svg", ".ico" })
        {
            Assert.Equal("image.ico", WindowsCustomizationService.ExtensionIconMap[ext]);
        }

        foreach (var ext in new[] { ".flac", ".ogg", ".m4a" })
        {
            Assert.Equal("music.ico", WindowsCustomizationService.ExtensionIconMap[ext]);
        }

        foreach (var ext in new[] { ".webm", ".mov", ".avi" })
        {
            Assert.Equal("video.ico", WindowsCustomizationService.ExtensionIconMap[ext]);
        }

        Assert.Equal("browser.ico", WindowsCustomizationService.ExtensionIconMap[".htm"]);
        Assert.Equal("browser.ico", WindowsCustomizationService.ExtensionIconMap[".url"]);
        Assert.Equal("terminal.ico", WindowsCustomizationService.ExtensionIconMap[".cmd"]);
        Assert.Equal("terminal.ico", WindowsCustomizationService.ExtensionIconMap[".sh"]);
        Assert.Equal("settings.ico", WindowsCustomizationService.ExtensionIconMap[".cfg"]);
        Assert.Equal("settings.ico", WindowsCustomizationService.ExtensionIconMap[".conf"]);
        Assert.Equal("settings.ico", WindowsCustomizationService.ExtensionIconMap[".reg"]);

        // Clean Indeks paper background RGB
        Assert.Equal("245 242 232", WindowsCustomizationService.IndeksPaperBackgroundRgb);

        // SnapshotBackup JSON round-trip preserves ShellIcons, RecycleBinIcons, and OriginalDesktopBgColor
        var backup = new SnapshotBackup
        {
            OriginalWallpaperPath = @"C:\Windows\Web\Wallpaper\Windows\img0.jpg",
            OriginalDesktopBgColor = "0 120 215",
            ShellIcons = new Dictionary<string, string?> { ["3"] = null, ["4"] = @"C:\old\open.ico", ["0"] = null },
            RecycleBinIcons = new Dictionary<string, string?>
            {
                ["(Default)"] = @"%SystemRoot%\System32\imageres.dll,-55",
                ["empty"] = @"%SystemRoot%\System32\imageres.dll,-55",
                ["full"] = @"%SystemRoot%\System32\imageres.dll,-54"
            },
            FileExtensionIcons = new Dictionary<string, string?> { [".dll"] = null, ["dllfile"] = @"%1" }
        };

        var json = JsonSerializer.Serialize(backup, ZsaJsonOptions.Default);
        var restored = JsonSerializer.Deserialize<SnapshotBackup>(json, ZsaJsonOptions.Default);
        Assert.NotNull(restored);
        Assert.Equal("0 120 215", restored!.OriginalDesktopBgColor);
        Assert.Equal(@"C:\old\open.ico", restored.ShellIcons["4"]);
        Assert.Equal(@"%SystemRoot%\System32\imageres.dll,-54", restored.RecycleBinIcons["full"]);
        Assert.Equal("%1", restored.FileExtensionIcons["dllfile"]);
    }

    [Fact]
    public void CoreSourceAudit_HasZeroLeftoverV912References()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? repoRoot = null;
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ZsaOs.sln")))
            {
                repoRoot = dir.FullName;
                break;
            }
            dir = dir.Parent;
        }

        Assert.NotNull(repoRoot);
        var coreDir = Path.Combine(repoRoot!, "src", "ZsaOs.Core");
        var hits = new List<string>();

        foreach (var file in Directory.EnumerateFiles(coreDir, "*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var ext = Path.GetExtension(file);
            if (ext is not (".cs" or ".csproj")) continue;

            var content = File.ReadAllText(file);
            if (content.Contains("9.1.2", StringComparison.Ordinal) || content.Contains("9120", StringComparison.Ordinal))
            {
                hits.Add(Path.GetRelativePath(repoRoot!, file));
            }
        }

        Assert.Empty(hits);
    }
}
