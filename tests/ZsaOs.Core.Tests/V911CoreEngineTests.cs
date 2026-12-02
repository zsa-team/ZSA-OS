using System.Text.Json;
using Xunit;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;

namespace ZsaOs.Core.Tests;

public sealed class V911CoreEngineTests : IDisposable
{
    private readonly string _tempDir;

    public V911CoreEngineTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "zsa_os_v911_tests_" + Guid.NewGuid().ToString("N"));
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
    public void MaxDevices_ReflectsEffectiveTier_ForAdminUltraMaxAnnualMonthlyAndFree()
    {
        var (_, economy) = CreateEconomy("max_devices");

        // Free -> 1
        Assert.Equal(1, economy.GetSnapshot().Subscription.MaxDevices);

        // RAM-only Admin Session on otherwise Free state -> effective ULTRA -> MaxDevices == 10
        economy.ActivateAdminSession(DateTimeOffset.Now.AddHours(1));
        var adminSnap = economy.GetSnapshot();
        Assert.True(adminSnap.IsUltra);
        Assert.Equal(10, adminSnap.Subscription.MaxDevices);
        economy.RevokeAdminSession();
        Assert.Equal(1, economy.GetSnapshot().Subscription.MaxDevices);

        // Monthly -> 2
        Assert.True(economy.ActivateSubscription("monthly", "stripe").Success);
        Assert.Equal(2, economy.GetSnapshot().Subscription.MaxDevices);

        // Annual -> 3
        Assert.True(economy.ActivateSubscription("annual", "stripe").Success);
        Assert.Equal(3, economy.GetSnapshot().Subscription.MaxDevices);

        // MAX -> 5
        Assert.True(economy.ActivateSubscription("max_monthly", "stripe").Success);
        Assert.Equal(5, economy.GetSnapshot().Subscription.MaxDevices);

        // ULTRA -> 10
        Assert.True(economy.ActivateSubscription("ultra_monthly", "stripe").Success);
        Assert.Equal(10, economy.GetSnapshot().Subscription.MaxDevices);
    }

    [Fact]
    public void UpdateNickname_ValidatesSanitizesAndPersists()
    {
        var (store, economy) = CreateEconomy("nickname");

        // Too short
        var tooShort = economy.UpdateNickname("A");
        Assert.False(tooShort.Success);

        // Too long (> 24 chars)
        var tooLong = economy.UpdateNickname("BardzoDlugiNickKtoryPrzekracza24Znaki");
        Assert.False(tooLong.Success);

        // HTML & control characters stripped
        var valid = economy.UpdateNickname("  <b>Kacper\t\r\n_ZSA</b>  ");
        Assert.True(valid.Success);

        var snap = economy.GetSnapshot();
        Assert.Equal("Kacper_ZSA", snap.UserName);
        Assert.Equal("Kacper_ZSA", snap.LegitymacjaProfile.FullName);

        // Persisted across reload
        var reloaded = new EconomyService(store).GetSnapshot();
        Assert.Equal("Kacper_ZSA", reloaded.UserName);
        Assert.Equal("Kacper_ZSA", reloaded.LegitymacjaProfile.FullName);
    }

    [Fact]
    public void ConnectLibrus_PreservesCustomNickname_AndHashesUniqueIdentityKey()
    {
        var (_, economy) = CreateEconomy("librus_nick");
        var schedule = SchoolScheduleData.GetDemoWeeklySchedule();
        var terminarz = SchoolScheduleData.GetDemoTerminarz(new DateTime(2026, 12, 2));

        // User sets custom nickname (e.g. during installer or profile edit)
        Assert.True(economy.UpdateNickname("MarekDev").Success);

        // Connect Librus with raw numeric display name "22" and unique identity key
        economy.ConnectLibrus("3B AT", "22", schedule, terminarz, isDemo: false, librusIdentityKey: "librus_uid_99123");
        var snap1 = economy.GetSnapshot();

        // Custom nickname MUST NOT be overwritten by "22"
        Assert.Equal("MarekDev", snap1.UserName);
        Assert.False(string.IsNullOrWhiteSpace(snap1.LibrusAccountHash));

        // Another user with same raw number "22" but different unique Librus identity key gets a DIFFERENT hash
        economy.DisconnectLibrus();
        economy.ConnectLibrus("3B AT", "22", schedule, terminarz, isDemo: false, librusIdentityKey: "librus_uid_55441");
        var snap2 = economy.GetSnapshot();
        Assert.NotEqual(snap1.LibrusAccountHash, snap2.LibrusAccountHash);
        Assert.Equal("MarekDev", snap2.UserName);
    }

    [Fact]
    public void Trial_EnforcesLibrusLogin_OneTimeOnly_AndExpiryPrompt()
    {
        var (store, economy) = CreateEconomy("trial_rules");
        var schedule = SchoolScheduleData.GetDemoWeeklySchedule();
        var terminarz = SchoolScheduleData.GetDemoTerminarz(new DateTime(2026, 12, 2));

        // 1. Blocked when not logged into Librus
        var notLogged = economy.BuyPremium(isTrial: true);
        Assert.False(notLogged.Success);
        Assert.Contains("Librus", notLogged.Message, StringComparison.OrdinalIgnoreCase);

        // 2. Connect Librus -> 10-min Premium trial succeeds once
        economy.ConnectLibrus("4D AT", "Piotr", schedule, terminarz, isDemo: false, librusIdentityKey: "piotr_4d");
        var first = economy.BuyPremium(isTrial: true);
        Assert.True(first.Success, first.Message);

        var activeSnap = economy.GetSnapshot();
        Assert.True(activeSnap.IsPremium);
        Assert.False(activeSnap.IsMax);
        Assert.False(activeSnap.IsUltra);
        Assert.True(activeSnap.TrialUsed);
        Assert.True(activeSnap.IsTrialActive);
        Assert.False(activeSnap.TrialExpiredPromptPending);
        Assert.NotNull(activeSnap.PremiumExpiresAt);
        Assert.InRange((activeSnap.PremiumExpiresAt!.Value - DateTimeOffset.Now).TotalMinutes, 8.5, 10.5);

        // 3. Blocked on 2nd attempt
        var second = economy.BuyPremium(isTrial: true);
        Assert.False(second.Success);
        Assert.Contains("wykorzystany", second.Message, StringComparison.OrdinalIgnoreCase);

        // 4. Simulate trial expiration in persisted state and reload -> sets TrialExpiredPromptPending
        var persisted = store.Load();
        persisted.PremiumExpiresAt = DateTimeOffset.Now.AddMinutes(-1);
        persisted.Subscription.ExpiresAt = persisted.PremiumExpiresAt;
        store.Save(persisted);

        var reloaded = new EconomyService(store);
        var expiredSnap = reloaded.GetSnapshot();
        Assert.False(expiredSnap.IsPremium);
        Assert.False(expiredSnap.IsTrialActive);
        Assert.True(expiredSnap.TrialUsed);
        Assert.True(expiredSnap.TrialExpiredPromptPending);

        // 5. ConsumeTrialExpiredPrompt clears the flag
        Assert.True(reloaded.ConsumeTrialExpiredPrompt());
        Assert.False(reloaded.GetSnapshot().TrialExpiredPromptPending);
        Assert.False(reloaded.ConsumeTrialExpiredPrompt());

        // 6. Still blocked after expiry because TrialUsed == true
        var third = reloaded.BuyPremium(isTrial: true);
        Assert.False(third.Success);
    }

    [Fact]
    public void Trial_CloudSync_BlocksReuseAndSyncsNickname()
    {
        var (_, economy) = CreateEconomy("trial_cloud");
        var schedule = SchoolScheduleData.GetDemoWeeklySchedule();
        var terminarz = SchoolScheduleData.GetDemoTerminarz(new DateTime(2026, 12, 2));

        economy.ConnectLibrus("2A AT", "Ola", schedule, terminarz, isDemo: false, librusIdentityKey: "ola_2a");
        economy.ApplyCloudAccountSync(nickname: "OlaZSA", trialUsed: true);

        var snap = economy.GetSnapshot();
        Assert.Equal("OlaZSA", snap.UserName);
        Assert.True(snap.TrialUsed);

        var blocked = economy.BuyPremium(isTrial: true);
        Assert.False(blocked.Success);
    }

    [Fact]
    public void TrollQuotaStatus_ExposesFiveHourAndWeeklyResetCountdowns()
    {
        var (_, economy) = CreateEconomy("troll_countdown");
        Assert.True(economy.ActivateSubscription("monthly", "stripe").Success);

        // Before any usage: reset timestamps are null and countdowns are 0
        var before = economy.GetTrollQuotaStatus();
        Assert.Null(before.FiveHourResetAt);
        Assert.Null(before.WeeklyResetAt);
        Assert.Equal(0, before.FiveHourResetInSeconds);
        Assert.Equal(0, before.WeeklyResetInSeconds);

        // Consume 1 troll -> 5h (~18000s) and 7d (~604800s) reset countdowns populated
        var consumed = economy.TryConsumeTrollQuota("one");
        Assert.True(consumed.Success);
        Assert.NotNull(consumed.Quota.FiveHourResetAt);
        Assert.NotNull(consumed.Quota.WeeklyResetAt);
        Assert.InRange(consumed.Quota.FiveHourResetInSeconds, 17900, 18005);
        Assert.InRange(consumed.Quota.WeeklyResetInSeconds, 604700, 604805);
    }

    [Fact]
    public void LicenseService_RejectsAllLegacyDemoKeys()
    {
        var (_, economy) = CreateEconomy("no_demo_keys");
        string[] demoKeys =
        {
            "ZSA8-DEMO-MONTHLY", "ZSA9-DEMO-MONTHLY",
            "ZSA8-DEMO-ANNUAL", "ZSA9-DEMO-ANNUAL",
            "ZSA8-DEMO-MAX-M", "ZSA9-DEMO-MAX-M",
            "ZSA8-DEMO-MAX-Y", "ZSA9-DEMO-MAX-Y",
            "ZSA8-DEMO-ULTRA-M", "ZSA9-DEMO-ULTRA-M",
            "ZSA8-DEMO-ULTRA-Y", "ZSA9-DEMO-ULTRA-Y",
            "ZSA8-DEMO-ZSEND-M", "ZSA9-DEMO-ZSEND-M",
            "ZSA8-DEMO-ZSEND-Y", "ZSA9-DEMO-ZSEND-Y"
        };

        foreach (var key in demoKeys)
        {
            Assert.False(LicenseService.VerifyKey(key).IsValid, $"Expected demo key {key} to be rejected.");
            Assert.False(economy.ActivateLicenseKey(key).Success, $"Expected ActivateLicenseKey({key}) to fail.");
        }
    }
}
