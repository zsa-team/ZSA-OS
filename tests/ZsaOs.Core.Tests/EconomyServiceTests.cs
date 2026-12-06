using Xunit;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;

namespace ZsaOs.Core.Tests;

public sealed class EconomyServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly StateStore _store;
    private readonly EconomyService _economy;

    public EconomyServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "zsa_os_tests_" + Guid.NewGuid().ToString("N"));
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
    [InlineData(-150, "Niewolnik Kontraktu", 0)]
    [InlineData(-50, "Zagrożony Kontraktem", 1)]
    [InlineData(0, "Pierwszak ZSA", 2)]
    [InlineData(200, "Adept INF.03", 3)]
    [InlineData(500, "Technik Programista ZSA", 4)]
    [InlineData(1000, "Strażnik Dyscypliny MANS", 5)]
    [InlineData(1600, "Dyrektor Generalny ZSA", 6)]
    public void CalculateRank_ReturnsExpectedPolishRank(int points, string expectedTitle, int expectedLevel)
    {
        var (title, level, _) = EconomyService.CalculateRank(points);
        Assert.Equal(expectedTitle, title);
        Assert.Equal(expectedLevel, level);
    }

    [Fact]
    public void RecordExamResult_Passed_GrantsPointsCoinsAndAchievement()
    {
        var before = _economy.GetSnapshot();
        var summary = _economy.RecordExamResult("INF.03", score: 3, total: 3, passed: true);
        var after = _economy.GetSnapshot();

        Assert.True(summary.Passed);
        Assert.True(summary.PointsDelta > 0);
        Assert.True(summary.CoinsDelta > 0);
        Assert.True(after.Points > before.Points);
        Assert.True(after.Coins > before.Coins);
        Assert.Contains("first_exam", after.Achievements);
    }

    [Fact]
    public void RecordAdSkipped_GrantsCoinsAndPoints()
    {
        var before = _economy.GetSnapshot();
        _economy.RecordAdSkipped("ad_01", 15);
        var after = _economy.GetSnapshot();

        Assert.Equal(before.Coins + 1, after.Coins);
        Assert.Equal(before.Points + 5, after.Points);
    }

    [Fact]
    public void BuyPremium_TrialAndPermanent_WorksCorrectly()
    {
        // Trial requires Librus connection in ZSA OS 9.1.1+
        var trialWithoutLibrus = _economy.BuyPremium(isTrial: true);
        Assert.False(trialWithoutLibrus.Success);

        _economy.ConnectLibrus(
            "3B AT",
            "Janek",
            SchoolScheduleData.GetDemoWeeklySchedule(),
            SchoolScheduleData.GetDemoTerminarz(new DateTime(2026, 11, 25)),
            isDemo: false,
            librusIdentityKey: "librus_janek_3b");

        var trial = _economy.BuyPremium(isTrial: true);
        Assert.True(trial.Success);

        var snap = _economy.GetSnapshot();
        Assert.True(snap.IsPremium);
        Assert.True(snap.TrialUsed);
        Assert.True(snap.IsTrialActive);
        Assert.NotNull(snap.PremiumExpiresAt);
        Assert.Contains("vip_member", snap.Achievements);

        // Give enough coins for 30-day ZSA Premium (2400 coins in ZSA OS 9.2.0)
        _economy.AddCoinsAndPoints(EconomyService.PremiumCoinPrice, 0);
        var perm = _economy.BuyPremium(isTrial: false);
        Assert.True(perm.Success);

        var snapPerm = _economy.GetSnapshot();
        Assert.True(snapPerm.IsPremium);
        Assert.False(snapPerm.IsTrialActive);
        Assert.NotNull(snapPerm.PremiumExpiresAt);
        Assert.InRange((snapPerm.PremiumExpiresAt!.Value - DateTimeOffset.Now).TotalDays, 29, 31);
        Assert.True(_economy.SetTheme("gold"));
        Assert.Equal("gold", _economy.GetSnapshot().ActiveTheme);
    }

    [Fact]
    public void BuyMerchAndShield_AbsorbsNextViolationWithoutStrikes()
    {
        _economy.AddCoinsAndPoints(400, 0);

        var buyShield = _economy.BuyMerch(CatalogData.ShieldMerchId);
        Assert.True(buyShield.Success);
        Assert.Equal(1, _economy.GetSnapshot().ShieldCount);
        Assert.Contains("shield_owner", _economy.GetSnapshot().Achievements);

        var violation = _economy.RecordViolation("AI", "ChatGPT", 50);
        Assert.True(violation.ShieldAbsorbed);
        Assert.Equal(0, violation.PenaltyPoints);
        Assert.Equal(0, violation.Strikes);
        Assert.False(violation.TriggeredContractLock);
        Assert.Equal(0, _economy.GetSnapshot().ShieldCount);
    }

    [Fact]
    public void BuyGame_UnlocksPaidGame()
    {
        _economy.AddCoinsAndPoints(300, 0);
        var res = _economy.BuyGame("flappy");
        Assert.True(res.Success);
        Assert.Contains("flappy", _economy.GetSnapshot().OwnedGames);
    }

    [Fact]
    public void RedemptionQuest_ThreeAdsThreeNewsOneExam_Grants60MinPassAnd40Points()
    {
        _economy.StartRedemptionQuest();

        _economy.RecordAdSkipped("ad_01", 15);
        _economy.RecordAdSkipped("ad_02", 15);
        _economy.RecordAdSkipped("ad_03", 15);

        _economy.RecordNewsViewed("News 1");
        _economy.RecordNewsViewed("News 2");
        _economy.RecordNewsViewed("News 3");

        var pointsBeforeExam = _economy.GetSnapshot().Points;
        var examSummary = _economy.RecordExamResult("INF.03", 3, 3, passed: true, isRedemption: true);

        Assert.True(examSummary.RedemptionCompleted);

        var snap = _economy.GetSnapshot();
        Assert.True(snap.AiPassRemainingSec > 3500);
        Assert.True(snap.GamesPassRemainingSec > 3500);
        Assert.True(_economy.HasActiveAiPass());
        Assert.True(_economy.HasActiveGamesPass());
        Assert.Contains("redemption_hero", snap.Achievements);
        // Exam points (+40) + Redemption bonus (+40) + achievements (+10/+20)
        Assert.True(snap.Points >= pointsBeforeExam + 80);
    }

    [Fact]
    public void ContractLockout_TriggeredAt3Strikes_AndClearedBySigning()
    {
        var v1 = _economy.RecordViolation("AI", "ChatGPT", 50);
        Assert.False(v1.TriggeredContractLock);
        Assert.Equal(1, v1.Strikes);

        var v2 = _economy.RecordViolation("GAME", "Steam", 50);
        Assert.False(v2.TriggeredContractLock);
        Assert.Equal(2, v2.Strikes);

        var v3 = _economy.RecordViolation("AI", "Claude", 50);
        Assert.True(v3.TriggeredContractLock);
        Assert.True(_economy.GetSnapshot().ContractLockActive);

        int yearlyBefore = _economy.GetSnapshot().YearlyContractStats.TotalSigned;
        // 1x1 transparent PNG in base64
        const string tinyPng = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";
        var signed = _economy.SignContract("ZSA-2026-99999", tinyPng);

        var snapAfter = _economy.GetSnapshot();
        Assert.False(snapAfter.ContractLockActive);
        Assert.Equal(0, snapAfter.ViolationStrikes);
        Assert.Equal(yearlyBefore + 1, snapAfter.YearlyContractStats.TotalSigned);
        Assert.Single(snapAfter.SignedContracts);
        Assert.Equal("ZSA-2026-99999", signed.SerialNumber);
        Assert.True(File.Exists(Path.Combine(_store.SignaturesDirectory, signed.SignatureFile)));
        Assert.Contains("contract_signed", snapAfter.Achievements);
    }

    [Fact]
    public void ContractLockout_TriggeredWhenPointsDropToMinus100()
    {
        // Starting points = 50 -> 3 violations of 50 = -100, or single penalty of 150
        var v = _economy.RecordViolation("AI", "DeepSeek", 150);
        Assert.True(v.TriggeredContractLock);
        Assert.True(_economy.GetSnapshot().ContractLockActive);
    }

    [Fact]
    public void RecordViolation_TracksGuardianStatsAndInstallerDefaultPenalty()
    {
        var startPoints = _economy.GetSnapshot().Points;

        var inst = _economy.RecordViolation("INSTALLER", "SteamSetup.exe");
        Assert.False(inst.ShieldAbsorbed);
        Assert.Equal(40, inst.PenaltyPoints);
        Assert.Contains("SteamSetup.exe", inst.NewsItem.Title);
        Assert.Equal(startPoints - 40, _economy.GetSnapshot().Points);

        _economy.RecordViolation("AI", "ChatGPT");
        _economy.RecordViolation("GAME", "Valorant");

        var stats = _economy.GetSnapshot().GuardianStats;
        Assert.Equal(1, stats.InstallersIntercepted);
        Assert.Equal(1, stats.AiBlocked);
        Assert.Equal(1, stats.GamesBlocked);
    }

    [Fact]
    public void RecordUsbShareCreated_GrantsRewardsAchievementAndNews()
    {
        var before = _economy.GetSnapshot();
        var news = _economy.RecordUsbShareCreated("E:\\");
        var after = _economy.GetSnapshot();

        Assert.Equal(before.Coins + 12, after.Coins);
        // +20 points from USB share + 10 points from unlocking ambasador_usb achievement
        Assert.Equal(before.Points + 30, after.Points);
        Assert.Equal(1, after.GuardianStats.UsbSharesCreated);
        Assert.Contains("ambasador_usb", after.Achievements);
        Assert.Contains("E:\\", news.Title);
        Assert.True(news.IsLiveEvent);
    }

    [Fact]
    public void SpinFortuneWheel_FreeSpinCooldownAndPaidSkip_WorksCorrectly()
    {
        // 1. Free spin succeeds and unlocks wheel_winner
        var spin1 = _economy.SpinFortuneWheel(payToSkipCooldown: false, rng: new FixedRandom(0));
        Assert.True(spin1.Success);
        Assert.Equal(0, spin1.SegmentIndex);
        Assert.Equal(120, spin1.CoinsDelta);
        Assert.True(spin1.CooldownRemainingSec > 0);
        Assert.Contains("wheel_winner", _economy.GetSnapshot().Achievements);

        // 2. Immediate free spin fails due to cooldown
        var blocked = _economy.SpinFortuneWheel(payToSkipCooldown: false, rng: new FixedRandom(3));
        Assert.False(blocked.Success);
        Assert.Equal("cooldown", blocked.PrizeType);
        Assert.True(blocked.CooldownRemainingSec > 0);

        // 3. Paid spin succeeds and deducts 20 coins
        int coinsBeforePaid = _economy.GetSnapshot().Coins;
        var paid = _economy.SpinFortuneWheel(payToSkipCooldown: true, rng: new FixedRandom(3));
        Assert.True(paid.Success);
        Assert.Equal(3, paid.SegmentIndex);
        Assert.Equal(50, paid.PointsDelta);
        Assert.Equal(coinsBeforePaid - EconomyService.WheelSkipCooldownCost, _economy.GetSnapshot().Coins);

        // 4. Paid spin with insufficient coins fails
        _economy.AddCoinsAndPoints(-_economy.GetSnapshot().Coins, 0);
        var noCoins = _economy.SpinFortuneWheel(payToSkipCooldown: true, rng: new FixedRandom(6));
        Assert.False(noCoins.Success);
        Assert.Equal("insufficient_coins", noCoins.PrizeType);
    }

    [Fact]
    public void SpinFortuneWheel_AllEightSegments_ReturnExpectedPrizes()
    {
        _economy.AddCoinsAndPoints(500, 0);

        var s1 = _economy.SpinFortuneWheel(payToSkipCooldown: true, rng: new FixedRandom(1));
        Assert.True(s1.Success);
        Assert.Equal(15, s1.PassMinutes);
        Assert.True(_economy.HasActiveAiPass());
        Assert.True(_economy.HasActiveGamesPass());

        var s2 = _economy.SpinFortuneWheel(payToSkipCooldown: true, rng: new FixedRandom(2));
        Assert.True(s2.Success);
        Assert.True(s2.TriggerExam);

        var s4 = _economy.SpinFortuneWheel(payToSkipCooldown: true, rng: new FixedRandom(4));
        Assert.True(s4.Success);
        Assert.Equal("shield", s4.PrizeType);
        Assert.Equal(1, _economy.GetSnapshot().ShieldCount);

        var s5 = _economy.SpinFortuneWheel(payToSkipCooldown: true, rng: new FixedRandom(5));
        Assert.True(s5.Success);
        Assert.True(s5.TriggerAd);

        var s6 = _economy.SpinFortuneWheel(payToSkipCooldown: true, rng: new FixedRandom(6));
        Assert.True(s6.Success);
        Assert.Equal(40, s6.CoinsDelta);

        var s7 = _economy.SpinFortuneWheel(payToSkipCooldown: true, rng: new FixedRandom(7));
        Assert.True(s7.Success);
        Assert.Equal(-15, s7.PointsDelta);
    }

    [Fact]
    public void ExamSkipTokens_BuyAndConsume_WorksCorrectly()
    {
        Assert.False(_economy.TryConsumeExamSkipToken());

        _economy.AddCoinsAndPoints(200, 0);
        var buy = _economy.BuyMerch(CatalogData.ExamSkipMerchId);
        Assert.True(buy.Success);
        Assert.Equal(1, _economy.GetSnapshot().ExamSkipTokens);

        Assert.True(_economy.TryConsumeExamSkipToken());
        Assert.Equal(0, _economy.GetSnapshot().ExamSkipTokens);
        Assert.False(_economy.TryConsumeExamSkipToken());
    }

    [Fact]
    public void RecordViolation_GameSite_Penalizes45IncrementsGamesBlockedAndCreatesCctvNews()
    {
        var startPoints = _economy.GetSnapshot().Points;
        var res = _economy.RecordViolation("GAME_SITE", "poki");

        Assert.False(res.ShieldAbsorbed);
        Assert.Equal(45, res.PenaltyPoints);
        Assert.Equal("cctv", res.NewsItem.SceneHint);
        Assert.Contains("poki", res.NewsItem.Title);

        var snap = _economy.GetSnapshot();
        Assert.Equal(startPoints - 45, snap.Points);
        Assert.Equal(1, snap.GuardianStats.GamesBlocked);
    }

    [Fact]
    public void AssistantConfig_MascotPosition_AndLegitymacjaProfile_PersistAndExposeInSnapshot()
    {
        var initialSnap = _economy.GetSnapshot();
        Assert.Equal("offline", initialSnap.AssistantConfig.Provider);
        Assert.False(initialSnap.Librus.IsConnected);
        Assert.Equal(string.Empty, initialSnap.LegitymacjaProfile.ClassName);
        Assert.Equal("ZSA/2026/NOWY", initialSnap.LegitymacjaProfile.CardNumber);
        Assert.Equal("ZSA-MANS-000", initialSnap.LegitymacjaProfile.StudentIdCode);
        Assert.True(initialSnap.LegitymacjaProfile.PrivacyMaskEnabled);
        Assert.Equal(initialSnap.UserName, initialSnap.LegitymacjaProfile.FullName);
        Assert.Empty(initialSnap.WeeklySchedule);
        Assert.NotNull(initialSnap.LiveSchedule);
        Assert.Equal("unlinked", initialSnap.LiveSchedule.State);

        _economy.UpdateAssistantConfig(new AssistantConfig
        {
            Provider = "groq",
            Model = "llama-3.3-70b-versatile",
            ApiKey = "test-key",
            CustomEndpoint = "https://api.groq.com/openai/v1",
            MascotX = 120,
            MascotY = 240,
            MascotCollapsed = true
        });

        _economy.SaveMascotPosition(300, 400, collapsed: false);

        _economy.UpdateLegitymacjaProfile(new LegitymacjaProfile
        {
            FullName = "Uczeń 4D AT",
            ClassName = "4D AT",
            SchoolName = "Akademickie Technikum MANS w Łomży",
            CardNumber = "ZSA/2026/4D",
            BirthDateText = "—",
            StudentIdCode = "4D-MANS-007",
            PrivacyMaskEnabled = false,
            AvatarBase64 = "data:image/png;base64,AA=="
        });

        // Reload from disk to verify persistence
        var reloaded = new EconomyService(_store).GetSnapshot();
        Assert.Equal("groq", reloaded.AssistantConfig.Provider);
        Assert.Equal("llama-3.3-70b-versatile", reloaded.AssistantConfig.Model);
        Assert.Equal(300, reloaded.AssistantConfig.MascotX);
        Assert.Equal(400, reloaded.AssistantConfig.MascotY);
        Assert.False(reloaded.AssistantConfig.MascotCollapsed);

        Assert.Equal("Uczeń 4D AT", reloaded.LegitymacjaProfile.FullName);
        Assert.Equal("4D AT", reloaded.LegitymacjaProfile.ClassName);
        Assert.False(reloaded.LegitymacjaProfile.PrivacyMaskEnabled);
        Assert.Equal("data:image/png;base64,AA==", reloaded.LegitymacjaProfile.AvatarBase64);
    }

    [Fact]
    public void StateStore_BackfillsV8DefaultsAndClearsLegacy3BClassWhenUnlinked()
    {
        var legacyPath = Path.Combine(_tempDir, "legacy_state.json");
        File.WriteAllText(legacyPath, """{"userName":"Tester","legitymacjaProfile":{"className":"3B AT Prog","cardNumber":"ZSA/2026/3B","studentIdCode":"3B-MANS-041"},"settings":{"settingsSchemaVersion":6,"realWindowsRebootOnUpdate":false,"periodicExamIntervalMinutes":99,"sessionUpdateDelayMinutes":0,"blockedAiKeywords":["ChatGPT"],"blockedGameProcesses":["steam"]}}""");

        var legacyStore = new StateStore(legacyPath);
        var loaded = legacyStore.Load();

        Assert.Equal(11, loaded.Settings.SettingsSchemaVersion);
        Assert.True(loaded.Settings.RealWindowsRebootOnUpdate);
        Assert.True(loaded.Settings.BlockedTorrentProcesses.Count >= 12);
        Assert.True(loaded.Settings.BlockedTorrentKeywords.Count >= 11);
        Assert.Equal(30, loaded.Settings.PeriodicExamIntervalMinutes);
        Assert.Equal(1, loaded.Settings.SessionUpdateDelayMinutes);
        Assert.Equal("offline", loaded.AssistantConfig.Provider);
        Assert.False(loaded.Librus.IsConnected);
        Assert.Equal(string.Empty, loaded.LegitymacjaProfile.ClassName);
        Assert.Equal("ZSA/2026/NOWY", loaded.LegitymacjaProfile.CardNumber);
        Assert.Equal("ZSA-MANS-000", loaded.LegitymacjaProfile.StudentIdCode);

        // Also test schema < 6 backfills keyword lists AND migrates to 8
        var v5Path = Path.Combine(_tempDir, "v5_state.json");
        File.WriteAllText(v5Path, """{"userName":"OldUser","settings":{"blockedAiKeywords":["ChatGPT"],"blockedGameProcesses":["steam"]}}""");
        var v5Loaded = new StateStore(v5Path).Load();
        Assert.True(v5Loaded.Settings.BlockedGameSiteKeywords.Count >= 35);
        Assert.True(v5Loaded.Settings.BlockedAiKeywords.Count >= 35);
        Assert.True(v5Loaded.Settings.BlockedGameProcesses.Count >= 60);
        Assert.True(v5Loaded.Settings.BlockedTorrentProcesses.Count >= 12);
        Assert.True(v5Loaded.Settings.RealWindowsRebootOnUpdate);
        Assert.Equal(11, v5Loaded.Settings.SettingsSchemaVersion);
        Assert.Equal(string.Empty, v5Loaded.LegitymacjaProfile.ClassName);
    }

    [Fact]
    public void StateStore_UserKeywordDeletionsPersistAcrossSaveAndLoad()
    {
        var snap = _economy.GetSnapshot();
        var updated = snap.Settings;
        Assert.True(updated.BlockedGameSiteKeywords.Remove("poki"));
        Assert.True(updated.BlockedAiKeywords.Remove("chatgpt"));
        Assert.True(updated.BlockedGameProcesses.Remove("steam"));

        _economy.UpdateSettings(updated);

        var reloaded = new EconomyService(_store).GetSnapshot().Settings;
        Assert.Equal(11, reloaded.SettingsSchemaVersion);
        Assert.DoesNotContain("poki", reloaded.BlockedGameSiteKeywords, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("chatgpt", reloaded.BlockedAiKeywords, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("steam", reloaded.BlockedGameProcesses, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Librus_ConnectAndDisconnect_SyncsScheduleTerminarzAndPreservesManualItems()
    {
        // Add a manual Terminarz entry before connecting Librus
        var manual = _economy.AddTerminarzItem(new TerminarzItem
        {
            DateIso = "2026-12-01",
            Type = "Projekt",
            Subject = "Informatyka",
            Topic = "Własna aplikacja WPF",
            Room = "s. 606",
            FromLibrus = false
        });
        Assert.Contains("terminarz_planner", _economy.GetSnapshot().Achievements);

        var demoSchedule = SchoolScheduleData.GetDemoWeeklySchedule();
        var demoTerminarz = SchoolScheduleData.GetDemoTerminarz(new DateTime(2026, 11, 25));
        _economy.ConnectLibrus("3B AT Prog", "Janek", demoSchedule, demoTerminarz, isDemo: true);

        var connected = _economy.GetSnapshot();
        Assert.True(connected.Librus.IsConnected);
        Assert.True(connected.Librus.IsDemoMode);
        Assert.Equal("3B AT Prog", connected.Librus.ClassName);
        Assert.Equal("3B AT Prog", connected.LegitymacjaProfile.ClassName);
        Assert.Equal(5, connected.WeeklySchedule.Count);
        Assert.NotEqual("unlinked", connected.LiveSchedule.State);
        Assert.Equal(6, connected.Terminarz.Count); // 1 manual + 5 Librus
        Assert.Contains("librus_connected", connected.Achievements);

        // Disconnect clears Librus schedule, class, and Librus terminarz, but keeps manual entry
        _economy.DisconnectLibrus();
        var disconnected = _economy.GetSnapshot();
        Assert.False(disconnected.Librus.IsConnected);
        Assert.Equal(string.Empty, disconnected.Librus.ClassName);
        Assert.Equal(string.Empty, disconnected.LegitymacjaProfile.ClassName);
        Assert.Empty(disconnected.WeeklySchedule);
        Assert.Equal("unlinked", disconnected.LiveSchedule.State);
        Assert.Single(disconnected.Terminarz);
        Assert.Equal(manual.Id, disconnected.Terminarz[0].Id);
    }

    [Fact]
    public void Terminarz_ToggleAndDelete_WorksAndPersists()
    {
        var added = _economy.AddTerminarzItem(new TerminarzItem
        {
            DateIso = "2026-12-04",
            Type = "Sprawdzian",
            Subject = "Chemia",
            Topic = "Kwasy i zasady",
            Room = "s. Lab5"
        });

        Assert.False(added.IsDone);
        Assert.True(_economy.ToggleTerminarzDone(added.Id));
        Assert.True(_economy.GetSnapshot().Terminarz.Single(t => t.Id == added.Id).IsDone);

        Assert.True(_economy.DeleteTerminarzItem(added.Id));
        Assert.Empty(_economy.GetSnapshot().Terminarz);
        Assert.False(_economy.DeleteTerminarzItem("nonexistent"));
    }

    [Fact]
    public void UpdateChangelog_SetAndConsume_UnlocksAchievementAndPublishesTvNews()
    {
        Assert.Null(_economy.ConsumePendingUpdateChangelog());

        var changelog = NewsBank.GenerateUpdateChangelog(new Random(7));
        _economy.SetPendingUpdateChangelog(changelog);

        var consumed = _economy.ConsumePendingUpdateChangelog();
        Assert.NotNull(consumed);
        Assert.Equal(changelog.Version, consumed!.Version);
        Assert.Null(_economy.ConsumePendingUpdateChangelog());

        var snap = _economy.GetSnapshot();
        Assert.NotNull(snap.LastUpdateChangelog);
        Assert.Equal(changelog.Version, snap.LastUpdateChangelog!.Version);
        Assert.Contains("update_survivor", snap.Achievements);
        Assert.Equal("update_changelog", snap.RecentNews[0].SceneHint);
    }

    [Fact]
    public void SecretEventOutcome_TracksEndingsBossesRewardsPassesAndMatrixTheme()
    {
        var before = _economy.GetSnapshot();

        var news1 = _economy.RecordSecretEventOutcome(
            endingId: "wyzwoliciel_603",
            ernestDefeated: true,
            agentPDefeated: true,
            wolodymyrDefeated: false,
            coinsReward: 250,
            pointsReward: 120,
            passMinutes: 60,
            unlockMatrixTheme: false);

        Assert.Equal("secret_breach", news1.SceneHint);
        var snap1 = _economy.GetSnapshot();
        Assert.Equal(before.Coins + 250, snap1.Coins);
        Assert.True(snap1.Points >= before.Points + 120);
        Assert.True(_economy.HasActiveAiPass());
        Assert.True(_economy.HasActiveGamesPass());
        Assert.Equal(1, snap1.SecretEvent.TotalRuns);
        Assert.True(snap1.SecretEvent.ErnestDefeated);
        Assert.True(snap1.SecretEvent.AgentPDefeated);
        Assert.False(snap1.SecretEvent.WolodymyrDefeated);
        Assert.Contains("wyzwoliciel_603", snap1.SecretEvent.UnlockedEndings);
        Assert.Contains("event_ernest", snap1.Achievements);
        Assert.Contains("event_agent_p", snap1.Achievements);

        // Second run: secret Protocol Zero unlocking Matrix theme and Wołodymyr Z.
        _economy.RecordSecretEventOutcome(new SecretEventOutcomeRecord(
            EndingId: "sojusznik_hakera",
            EndingTitle: "SOJUSZNIK HAKERA M.",
            ErnestDefeated: true,
            AgentPDefeated: true,
            WolodymyrDefeated: true,
            CoinsReward: 400,
            PointsReward: 200,
            PassMinutes: 90,
            UnlockMatrixTheme: true,
            NewsHeadline: "PILNE: Haker M. przejmuje rdzeń ZSA-NT 7.0!"));

        var snap2 = _economy.GetSnapshot();
        Assert.Equal("matrix", snap2.ActiveTheme);
        Assert.Equal(2, snap2.SecretEvent.TotalRuns);
        Assert.Equal(2, snap2.SecretEvent.UnlockedEndings.Count);
        Assert.True(snap2.SecretEvent.WolodymyrDefeated);
        Assert.Contains("event_wolodymyr", snap2.Achievements);
        Assert.Contains("event_secret_hacker", snap2.Achievements);
    }

    [Fact]
    public void FlashcardsAndExcuses_IncrementCountersAndGrantCoins()
    {
        var before = _economy.GetSnapshot();
        _economy.RecordFlashcardMastered();
        _economy.RecordFlashcardMastered();
        _economy.RecordExcuseGenerated();

        var after = _economy.GetSnapshot();
        Assert.Equal(before.Coins + 2, after.Coins);
        Assert.Equal(2, after.FlashcardsMasteredCount);
        Assert.Equal(1, after.ExcusesGeneratedCount);
    }

    private sealed class FixedRandom : Random
    {
        private readonly int _value;
        public FixedRandom(int value) => _value = value;
        public override int Next(int minValue, int maxValue) => Math.Clamp(_value, minValue, maxValue - 1);
    }
}
