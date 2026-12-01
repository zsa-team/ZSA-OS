using System.Text.Json;
using System.Security.Cryptography;
using Xunit;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;

namespace ZsaOs.Core.Tests;

public sealed class V8BillingAndSecurityTests : IDisposable
{
    private readonly string _tempDir;
    private readonly StateStore _store;
    private readonly EconomyService _economy;

    public V8BillingAndSecurityTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "zsa_os_v8_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _store = new StateStore(Path.Combine(_tempDir, "state.json"));
        _economy = new EconomyService(_store);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    [Theory]
    [InlineData(" 603 ", " Bunkier ", "Sala 603 — Bunkier")]
    [InlineData("600", "3", "Sala 600 — PC #3")]
    public void StationIdentityIsSharedWithTheInstaller(string room, string computer, string expected)
    {
        _economy.SetStationIdentity(room, computer);
        Assert.Equal(expected, _economy.GetSnapshot().StationDisplayName);
        Assert.Equal(expected, _store.Load().Settings.StationDisplayName);
    }

    [Theory]
    [InlineData("https://zsa-os-billing-v8.danyulya2009.workers.dev/", BillingEndpoint.DefaultUrl)]
    [InlineData(" ", BillingEndpoint.DefaultUrl)]
    [InlineData("https://school.example/api/danyulya2009.workers.dev", "https://school.example/api/danyulya2009.workers.dev")]
    public void BillingAddressMigrationPersistsAndPreservesCustomServers(string address, string expected)
    {
        var state = _store.Load();
        state.Settings.BillingServerUrl = address;
        File.WriteAllText(_store.StateFilePath, JsonSerializer.Serialize(state, ZsaJsonOptions.Default));
        Assert.Equal(expected, _store.Load().Settings.BillingServerUrl);
        using var persisted = JsonDocument.Parse(File.ReadAllText(_store.StateFilePath));
        Assert.Equal(expected, persisted.RootElement.GetProperty("settings").GetProperty("billingServerUrl").GetString());
    }

    [Fact]
    public void MaxHasFiveDevicesAndZetCanBeAddedIndependently()
    {
        Assert.True(_economy.ActivateLicenseKey("ZSA9-DEMO-MAX-M").Success);
        Assert.True(_economy.GetSnapshot().IsMax);
        Assert.Equal(5, _economy.GetSnapshot().Subscription.MaxDevices);
        Assert.False(_economy.GetSnapshot().HasZSendAnywherePro);
        Assert.True(_economy.ActivateLicenseKey("ZSA9-DEMO-ZSEND-M").Success);
        var snapshot = _economy.GetSnapshot();
        Assert.True(snapshot.HasZSendAnywherePro);
        Assert.Equal("max_monthly", snapshot.Subscription.PlanId);
    }

    [Fact]
    public void Win32Native_ExposesPointGetCursorPosAndSafeGetWindowTitle()
    {
        var pt = new POINT { X = 10, Y = 20 };
        Assert.Equal(10, pt.X);
        Assert.Equal(20, pt.Y);
        _ = Win32Native.GetCursorPos(out _);
        Assert.Equal(string.Empty, Win32Native.SafeGetWindowTitle(IntPtr.Zero, 80));
    }

    [Fact]
    public void NewsBank_V8_HasZeroHardcoded3B_DynamicClassResolution_AndMisterEStories()
    {
        // Zero hardcoded "3B" anywhere inside SatiricalBroadcasts / SatiricalHeadlines
        foreach (var entry in NewsBank.SatiricalBroadcasts)
        {
            var combined = $"{entry.Category} {entry.Title} {entry.LocationTag} {entry.InterviewQuote} {entry.InterviewSpeaker}";
            Assert.DoesNotContain("3B AT", combined, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("3B", combined, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Agent R.", combined, StringComparison.OrdinalIgnoreCase);
        }

        // Dynamic resolution never leaks {CLASS} and samples from real ZSA classes
        var rng = new Random(2026);
        var seenClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < 80; i++)
        {
            seenClasses.Add(NewsBank.GetRandomClassCode(rng));
            var news = NewsBank.GetRandomSatiricalNews(rng);
            Assert.DoesNotContain("{CLASS}", news.Category, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("{CLASS}", news.Title, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("{CLASS}", news.LocationTag, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("{CLASS}", news.InterviewQuote, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("{CLASS}", news.InterviewSpeaker, StringComparison.OrdinalIgnoreCase);
        }
        Assert.True(seenClasses.Count >= 10, $"Expected dynamic sampling across 20 classes, saw {seenClasses.Count}.");

        // All v8 topics present
        string allText = string.Join(" ", NewsBank.SatiricalBroadcasts.Select(b => b.Category + " " + b.Title));
        Assert.Contains("Mister E.", allText);
        Assert.Contains("ZSA Pay", allText);
        Assert.Contains("BLIK", allText);
        Assert.Contains("ZSA ULTRA", allText);
        Assert.Contains("ZSA2026", allText);
        Assert.Contains($"ZSA Net {ZsaVersionInfo.AppVersion}", allText);
        Assert.Contains("SpeedThrottle", allText);
        Assert.Contains("Centrum Trollingu", allText);
        Assert.Contains("Kwarantanna ZSA", allText);
        Assert.Contains("CoinFlip", allText);
        Assert.True(NewsBank.SatiricalBroadcasts.Count >= 330, $"Expected >= 330 broadcasts in v8, got {NewsBank.SatiricalBroadcasts.Count}.");
    }

    [Fact]
    public void CatalogData_V8_Has58PlusAdsWithZsa2026And20MemesAndZeroSecretKeys()
    {
        Assert.True(CatalogData.Ads.Count >= 58, $"Expected >= 58 ads, got {CatalogData.Ads.Count}.");
        Assert.Equal(20, CatalogData.MemeCatalog.Count);

        var allAdText = string.Join(" ", CatalogData.Ads.Select(a => a.Topic + " " + a.Heading + " " + a.Body + " " + a.Badge));
        Assert.Contains("ZSA2026", allAdText);
        Assert.Contains("500 ZSA Coins", allAdText);
        Assert.Contains("1 500 ZSA Coins", allAdText);
        Assert.Contains("5 000 ZSA Coins", allAdText);
        Assert.Contains("9,99 zł", allAdText);
        Assert.Contains("39,99 zł", allAdText);
        Assert.Contains("-40%", allAdText);
        Assert.Contains("23,99 zł", allAdText);
        Assert.Contains("287,88 zł/rok", allAdText);
        Assert.Contains("431,88 zł/rok", allAdText);
        Assert.Contains("ZET PRO", allAdText);
        Assert.DoesNotContain("sk_test_", allAdText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sk_live_", allAdText, StringComparison.OrdinalIgnoreCase);

        for (int i = 1; i <= 20; i++)
        {
            var expectedId = $"meme_{i:00}";
            var expectedFile = $"meme_{i:00}.png";
            var meme = CatalogData.MemeCatalog.Single(m => m.Id == expectedId);
            Assert.Equal(expectedFile, meme.FileName);
            Assert.False(string.IsNullOrWhiteSpace(meme.Title));
            Assert.False(string.IsNullOrWhiteSpace(meme.Caption));
        }

        var snapshot = CatalogData.CreateCatalogSnapshot();
        Assert.Equal(20, snapshot.Memes.Count);
    }

    [Theory]
    [InlineData("utorrent", "")]
    [InlineData("qbittorrent.exe", "")]
    [InlineData("transmission-qt", "")]
    [InlineData("mediaget", "")]
    [InlineData("zona", "")]
    [InlineData("chrome", "ThePirateBay - Torrents - Google Chrome")]
    [InlineData("msedge", "1337x Free Downloads - Microsoft Edge")]
    [InlineData("firefox", "RuTracker.org - Mozilla Firefox")]
    public void GuardianRules_BlocksTorrentsOnFreeMonthlyAnnual_AndExemptsOnlyUltra(string proc, string title)
    {
        var settings = new ZsaSettings();

        // Free -> blocked
        var freeMatch = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: false, hasAiPass: false, hasGamesPass: false, isUltra: false);
        Assert.NotNull(freeMatch);
        Assert.Equal("TORRENT", freeMatch!.ViolationType);

        // Monthly / Annual Premium (isPremium = true, isUltra = false) -> STILL blocked!
        var premiumMatch = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: true, hasAiPass: true, hasGamesPass: true, isUltra: false);
        Assert.NotNull(premiumMatch);
        Assert.Equal("TORRENT", premiumMatch!.ViolationType);

        // ULTRA -> exempted!
        var ultraMatch = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: true, hasAiPass: true, hasGamesPass: true, isUltra: true);
        Assert.Null(ultraMatch);
    }

    [Fact]
    public void GuardianRules_DetectsEmptyTitleGamesAndInstallers_AndAvoidsZonaFalsePositive()
    {
        var settings = new ZsaSettings();

        // Empty-title game processes (e.g. elevated / UIPI-protected launchers)
        var steamEmpty = GuardianRules.EvaluateWindow("steam", "", settings, false, false, false);
        Assert.NotNull(steamEmpty);
        Assert.Equal("GAME", steamEmpty!.ViolationType);

        var cs2Empty = GuardianRules.EvaluateWindow("cs2.exe", "", settings, false, false, false);
        Assert.NotNull(cs2Empty);
        Assert.Equal("GAME", cs2Empty!.ViolationType);

        // Empty-title installer
        var installerEmpty = GuardianRules.EvaluateWindow("SteamSetup.exe", "", settings, false, false, false);
        Assert.NotNull(installerEmpty);
        Assert.Equal("INSTALLER", installerEmpty!.ViolationType);

        // Polish word containing "zona" ("Złożona") must NOT trigger false positive
        Assert.Null(GuardianRules.EvaluateWindow("notepad", "Złożona konfiguracja sieci.txt - Notatnik", settings, false, false, false));

        // IsUrlOrTextBlocked blocks torrents unless ULTRA
        var urlBlock = GuardianRules.IsUrlOrTextBlocked("otwórz https://thepiratebay.org", settings, isPremium: true, hasAiPass: true, hasGamesPass: true, isUltra: false);
        Assert.NotNull(urlBlock);
        Assert.Equal("TORRENT", urlBlock!.ViolationType);
        Assert.Null(GuardianRules.IsUrlOrTextBlocked("otwórz https://thepiratebay.org", settings, isPremium: true, hasAiPass: true, hasGamesPass: true, isUltra: true));
    }

    [Fact]
    public void LicenseService_VerifiesBuiltInPublicPem_DemoKeys_AndEcdsaP256SignedKeys()
    {
        // Embedded default public PEM loads cleanly into ECDsa
        using (var check = ECDsa.Create())
        {
            check.ImportFromPem(LicenseService.DefaultPublicKeyPem);
            Assert.Equal(256, check.KeySize);
        }

        // Demo keys -> blik_demo
        var demoM = LicenseService.VerifyKey("ZSA8-DEMO-MONTHLY");
        Assert.True(demoM.IsValid);
        Assert.Equal("monthly", demoM.PlanId);
        Assert.Equal("blik_demo", demoM.ActivatedVia);

        var demoA = LicenseService.VerifyKey("ZSA8-DEMO-ANNUAL");
        Assert.True(demoA.IsValid);
        Assert.Equal("annual", demoA.PlanId);
        Assert.Equal("blik_demo", demoA.ActivatedVia);

        var demoUm = LicenseService.VerifyKey("ZSA8-DEMO-ULTRA-M");
        Assert.True(demoUm.IsValid);
        Assert.Equal("ultra_monthly", demoUm.PlanId);
        Assert.Equal("monthly", demoUm.BillingCycle);
        Assert.Equal("blik_demo", demoUm.ActivatedVia);
        Assert.NotNull(demoUm.ExpiresAt);

        var demoUy = LicenseService.VerifyKey("ZSA8-DEMO-ULTRA-Y");
        Assert.True(demoUy.IsValid);
        Assert.Equal("ultra_annual", demoUy.PlanId);
        Assert.Equal("annual", demoUy.BillingCycle);
        Assert.Equal("blik_demo", demoUy.ActivatedVia);
        Assert.NotNull(demoUy.ExpiresAt);

        var demoU = LicenseService.VerifyKey("ZSA8-DEMO-ULTRA");
        Assert.True(demoU.IsValid);
        Assert.Equal("ultra_annual", demoU.PlanId);
        Assert.Equal("annual", demoU.BillingCycle);
        Assert.Equal("blik_demo", demoU.ActivatedVia);
        Assert.NotNull(demoU.ExpiresAt);

        // Real ECDSA P-256 round-trip using ephemeral test keypair
        using var testKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string pubPem = testKey.ExportSubjectPublicKeyInfoPem();

        string ultraKey = LicenseService.SignKeyWithEcdsa("ULTRA", "LIFE", "ABCD1234", testKey);
        var ultraRes = LicenseService.VerifyKey(ultraKey, pubPem);
        Assert.True(ultraRes.IsValid);
        Assert.Equal("ultra", ultraRes.PlanId);
        Assert.Equal("lifetime", ultraRes.BillingCycle);
        Assert.Equal("license_key", ultraRes.ActivatedVia);
        Assert.Null(ultraRes.ExpiresAt);

        string annualKey = LicenseService.SignKeyWithEcdsa("ANNUAL", "20291231", "XYZ98765", testKey);
        var annualRes = LicenseService.VerifyKey(annualKey, pubPem, now: new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
        Assert.True(annualRes.IsValid);
        Assert.Equal("annual", annualRes.PlanId);
        Assert.NotNull(annualRes.ExpiresAt);

        // Tampered plan fails verification
        string tampered = annualKey.Replace("ANNUAL", "ULTRA");
        Assert.False(LicenseService.VerifyKey(tampered, pubPem).IsValid);

        // Expired key fails verification
        string expiredKey = LicenseService.SignKeyWithEcdsa("MONTHLY", "20200101", "OLD12345", testKey);
        Assert.False(LicenseService.VerifyKey(expiredKey, pubPem, now: new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero)).IsValid);

        // Garbage key fails
        Assert.False(LicenseService.VerifyKey("NOT-A-VALID-KEY").IsValid);
    }

    [Fact]
    public void EconomyService_V8_HarderEconomy_DeviceLimits_TrollQuotas_AndUltraImmunity()
    {
        var initial = _economy.GetSnapshot();
        Assert.Equal(30, initial.Coins);
        Assert.True(initial.Settings.RealWindowsRebootOnUpdate);
        Assert.Equal("ZSA2026", initial.BillingConfig.PromoCode);
        Assert.Equal("https://buy.stripe.com/eVq28rgC00Aggss7mj4Ja02", initial.BillingConfig.MaxMonthlyUrl);
        Assert.Equal("https://buy.stripe.com/3cI28r85u6YE5NO21Z4Ja03", initial.BillingConfig.MaxAnnualUrl);
        Assert.NotEqual(initial.BillingConfig.MaxMonthlyUrl, initial.BillingConfig.UltraMonthlyUrl);
        Assert.NotEqual(initial.BillingConfig.MonthlyUrl, initial.BillingConfig.ZSendProMonthlyUrl);
        Assert.False(initial.IsUltra);

        // Harder rewards
        var exam = _economy.RecordExamResult("INF.04", 3, 3, passed: true);
        Assert.Equal(10, exam.CoinsDelta);

        int beforeGame = _economy.GetSnapshot().Coins;
        _economy.GrantGameReward("runner", 500, 100);
        Assert.Equal(beforeGame + 60, _economy.GetSnapshot().Coins); // scaled down 40%

        int beforeEvent = _economy.GetSnapshot().Coins;
        _economy.RecordRandomEventReward(isMajor: false);
        Assert.Equal(beforeEvent + 5, _economy.GetSnapshot().Coins);
        _economy.RecordRandomEventReward(isMajor: true);
        Assert.Equal(beforeEvent + 13, _economy.GetSnapshot().Coins);

        // Free tier: MaxDevices = 1, TrollQuota = 0/0
        Assert.True(_economy.RegisterCurrentDevice("pc-1", "Sala 606 #1").Success);
        Assert.False(_economy.RegisterCurrentDevice("pc-2", "Sala 606 #2").Success);
        Assert.False(_economy.TryConsumeTrollQuota("one").Success);

        // Paid single troll credit works even on Free
        Assert.True(_economy.GrantTrollCredit("one").Success);
        Assert.True(_economy.TryConsumeTrollQuota("one").Success);
        Assert.False(_economy.TryConsumeTrollQuota("one").Success);

        // Monthly: MaxDevices = 2, TrollLimit5h = 2, Weekly = 6, no ALL, no immunity
        Assert.True(_economy.ActivateSubscription("monthly", "stripe").Success);
        var monthlySnap = _economy.GetSnapshot();
        Assert.True(monthlySnap.IsPremium);
        Assert.False(monthlySnap.IsUltra);
        Assert.Equal(2, monthlySnap.Subscription.MaxDevices);
        Assert.False(monthlySnap.Subscription.HasTrollImmunity);
        Assert.False(monthlySnap.Subscription.HasWindowsAccess);
        Assert.False(monthlySnap.Subscription.HasTorrentExemption);
        Assert.True(_economy.RegisterCurrentDevice("pc-2", "Sala 606 #2").Success);
        Assert.False(_economy.RegisterCurrentDevice("pc-3", "Sala 606 #3").Success);
        Assert.True(_economy.TryConsumeTrollQuota("one").Success);
        Assert.True(_economy.TryConsumeTrollQuota("one").Success);
        Assert.False(_economy.TryConsumeTrollQuota("one").Success); // 2/5h limit hit
        Assert.False(_economy.TryConsumeTrollQuota("all").Success); // Monthly cannot troll ALL

        // Annual: MaxDevices = 3, TrollLimit5h = 4, Weekly = 15
        Assert.True(_economy.ActivateSubscription("annual", "stripe").Success);
        Assert.Equal(3, _economy.GetSnapshot().Subscription.MaxDevices);
        Assert.True(_economy.RegisterCurrentDevice("pc-3", "Sala 606 #3").Success);
        Assert.False(_economy.RegisterCurrentDevice("pc-4", "Sala 606 #4").Success);

        // ULTRA Monthly (30 days) via demo key & ActivateSubscription
        Assert.True(_economy.ActivateLicenseKey("ZSA8-DEMO-ULTRA-M").Success);
        var ultraMonthlySnap = _economy.GetSnapshot();
        Assert.True(ultraMonthlySnap.IsUltra);
        Assert.Equal("ultra_monthly", ultraMonthlySnap.Subscription.PlanId);
        Assert.Equal("monthly", ultraMonthlySnap.Subscription.BillingCycle);
        Assert.NotNull(ultraMonthlySnap.Subscription.ExpiresAt);
        Assert.InRange((ultraMonthlySnap.Subscription.ExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);

        // ULTRA Annual (365 days) via demo license key: MaxDevices = 10, Immunity = true, WindowsAccess = true, TorrentExemption = true, CanTrollAll = true
        Assert.True(_economy.ActivateLicenseKey("ZSA8-DEMO-ULTRA-Y").Success);
        var ultraSnap = _economy.GetSnapshot();
        Assert.True(ultraSnap.IsUltra);
        Assert.Equal("ultra_annual", ultraSnap.Subscription.PlanId);
        Assert.Equal("annual", ultraSnap.Subscription.BillingCycle);
        Assert.NotNull(ultraSnap.Subscription.ExpiresAt);
        Assert.InRange((ultraSnap.Subscription.ExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 364, 366);
        Assert.Equal("blik_demo", ultraSnap.Subscription.ActivatedVia);
        Assert.Equal(10, ultraSnap.Subscription.MaxDevices);
        Assert.True(ultraSnap.HasZSendAnywherePro);
        Assert.True(ultraSnap.Subscription.HasTrollImmunity);
        Assert.True(ultraSnap.Subscription.HasWindowsAccess);
        Assert.True(ultraSnap.Subscription.HasTorrentExemption);
        Assert.True(ultraSnap.TrollQuota.HasImmunity);
        Assert.True(ultraSnap.TrollQuota.CanSendAll);
        Assert.True(_economy.RegisterCurrentDevice("pc-4", "Laptop Dom").Success);
        Assert.True(_economy.RegisterCurrentDevice("pc-5", "Sala 308 #9").Success);
        for (int i = 6; i <= 10; i++) Assert.True(_economy.RegisterCurrentDevice($"pc-{i}", $"PC {i}").Success);
        Assert.False(_economy.RegisterCurrentDevice("pc-11", "Extra PC").Success);
        Assert.True(_economy.UnlinkDevice("pc-5"));
        Assert.True(_economy.RegisterCurrentDevice("pc-11", "Extra PC").Success);
        Assert.True(_economy.TryConsumeTrollQuota("all").Success);
    }

    [Fact]
    public void EconomyService_V8_LibrusAccountProfiles_Quarantine_Bypass_AndHellSchedule()
    {
        var schedule = SchoolScheduleData.GetDemoWeeklySchedule();
        var terminarz = SchoolScheduleData.GetDemoTerminarz(new DateTime(2026, 11, 27));

        // Connect Student A, activate ULTRA + 5000 coins + device
        _economy.ConnectLibrus("4D AT", "Jan Kowalski", schedule, terminarz);
        var hashA = _economy.GetSnapshot().LibrusAccountHash;
        Assert.False(string.IsNullOrWhiteSpace(hashA));

        _economy.ActivateSubscription("ultra", "stripe");
        _economy.GrantCoinPack("coins_5000");
        _economy.RegisterCurrentDevice("dev-a", "PC-A");

        // Switch to Student B -> fresh free profile saved separately
        _economy.DisconnectLibrus();
        _economy.ActivateSubscription("free", "none");
        _economy.ConnectLibrus("1A ALO", "Anna Nowak", schedule, terminarz);
        Assert.NotEqual(hashA, _economy.GetSnapshot().LibrusAccountHash);

        // Reconnect Student A -> ULTRA, coins, and bound device restored!
        _economy.ConnectLibrus("4D AT", "Jan Kowalski", schedule, terminarz);
        var restoredA = _economy.GetSnapshot();
        Assert.Equal(hashA, restoredA.LibrusAccountHash);
        Assert.True(restoredA.IsUltra);
        Assert.True(restoredA.Coins >= 5000);
        Assert.Contains(restoredA.BoundDevices, d => d.DeviceId == "dev-a");

        // Quarantine log operations
        var qEntry = _economy.AddQuarantineEntry(new QuarantineEntry
        {
            OriginalFileName = "cheat_engine.exe",
            OriginalPath = @"C:\Downloads\cheat_engine.exe",
            QuarantinePath = @"C:\AppData\ZSA_OS\quarantine\cheat_engine.exe.quarantine",
            Reason = "Wykryto potencjalne zagrożenie",
            Engine = "Windows Defender + VirusTotal",
            SizeBytes = 102400
        });
        Assert.Single(_economy.GetSnapshot().QuarantineLog);
        Assert.True(_economy.RemoveQuarantineEntry(qEntry.Id));
        Assert.Empty(_economy.GetSnapshot().QuarantineLog);
        _economy.AddQuarantineEntry(new QuarantineEntry { OriginalFileName = "test.exe" });
        _economy.ClearQuarantine();
        Assert.Empty(_economy.GetSnapshot().QuarantineLog);

        // Security bypass & Hell schedule
        Assert.Equal(1, _economy.RecordSecurityBypassAttempt());
        Assert.Equal(1, _economy.GetSnapshot().SecurityBypassAttempts);
        _economy.ActivateHellSchedule("Fizyka", "Za dużo wzorów", 5);
        var hell = _economy.GetSnapshot().HellSchedule;
        Assert.True(hell.Active);
        Assert.Equal("Fizyka", hell.DislikedSubject);
        Assert.Equal("Za dużo wzorów", hell.ReasonText);
    }

    [Fact]
    public void EconomyService_SignContract_ResetsPointsStrikesAndSecurityBypass_PreventsInfiniteLoop()
    {
        // Trigger enough violations to hit negative points and ContractLockActive
        _economy.RecordViolation("TORRENT", "qBittorrent", 60);
        _economy.RecordSecurityBypassAttempt();
        _economy.RecordViolation("TORRENT", "qBittorrent", 60);
        _economy.RecordSecurityBypassAttempt();
        var lockViolation = _economy.RecordViolation("TORRENT", "qBittorrent", 60);
        Assert.True(lockViolation.TriggeredContractLock);

        var beforeSign = _economy.GetSnapshot();
        Assert.True(beforeSign.ContractLockActive);
        Assert.True(beforeSign.Points <= -100);
        Assert.Equal(2, beforeSign.SecurityBypassAttempts);

        // Sign the contract -> must reset points >= 0, strikes = 0, security bypass = 0, contract lock = false
        _economy.SignContract("ZSA-TEST-001", null, "Test contract");
        var afterSign = _economy.GetSnapshot();
        Assert.False(afterSign.ContractLockActive);
        Assert.Equal(0, afterSign.ViolationStrikes);
        Assert.Equal(0, afterSign.SecurityBypassAttempts);
        Assert.True(afterSign.Points >= 0);

        // Next single violation must NOT immediately re-lock with a Contract
        var nextSingle = _economy.RecordViolation("AI", "ChatGPT", 50);
        Assert.False(nextSingle.TriggeredContractLock);
        Assert.False(_economy.GetSnapshot().ContractLockActive);
    }

    [Fact]
    public void LicenseService_DefaultPublicKey_VerifiesRealSignedEcdsaKey()
    {
        // Signed with the real ZSA OS 8.0 ECDSA P-256 private key kept outside src/ and ZIP
        const string realSignedKey = "ZSA8-ULTRA-20271231-M75K2QQG-9YJo1iT4b0f_VssoYxdNulVZQup1FFypAzjTpXVGrV-aWV4yHfGjCz-ASeZsF7eytFjEuRqblm6qydPmOwRZig";
        var result = LicenseService.VerifyKey(realSignedKey, now: new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
        Assert.True(result.IsValid, result.Message);
        Assert.Equal("ultra_annual", result.PlanId);
        Assert.Equal("license_key", result.ActivatedVia);
    }
}
