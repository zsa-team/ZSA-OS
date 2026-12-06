using System.Text.Json;
using Xunit;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;

namespace ZsaOs.Core.Tests;

public sealed class V901StoreAndTiersTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _statePath;

    public V901StoreAndTiersTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "zsa_os_v901_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _statePath = Path.Combine(_tempDir, "state.json");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    [Fact]
    public void StateStore_AutoMigratesLegacyWorkerDomain_AndLegacyGitHubRepo()
    {
        var legacyJson = """
        {
          "userName": "UczenTest",
          "settings": {
            "settingsSchemaVersion": 9,
            "billingServerUrl": "https://zsa-os-billing-v8.danyulya2009.workers.dev/",
            "gitHubRepo": "ZSA-OS/ZSA-OS"
          }
        }
        """;
        File.WriteAllText(_statePath, legacyJson);

        var store = new StateStore(_statePath);
        var loaded = store.Load();

        Assert.Equal("https://zsa-os-billing-v8.zsa-os.workers.dev", loaded.Settings.BillingServerUrl);
        Assert.Equal("zsa-team/ZSA-OS", loaded.Settings.GitHubRepo);
        Assert.True(loaded.Settings.SettingsSchemaVersion >= 10);

        // Verify migration was persisted back to disk in encrypted ZSA2 vault format
        var rawBytes = File.ReadAllBytes(_statePath);
        Assert.True(ZsaOs.Core.Security.EncryptedVaultCrypto.HasMagicHeader(rawBytes));
        var decryptedJson = store.ExportDecryptedJsonForAdmin();
        Assert.DoesNotContain("danyulya2009", decryptedJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("zsa-os.workers.dev", decryptedJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("zsa-team/ZSA-OS", decryptedJson, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("600", "3", "Sala 600 — PC #3")]
    [InlineData("603", "Bunkier-E", "Sala 603 — Bunkier-E")]
    [InlineData(" 603 ", "  Bunkier-E  ", "Sala 603 — Bunkier-E")]
    [InlineData("603", "", "Sala 603 — Stanowisko")]
    [InlineData("606", "12", "Sala 606 — PC #12")]
    public void StationIdentityHelper_FormatStationName_HandlesRegularAndRoom603(
        string room, string pc, string expected)
    {
        Assert.Equal(expected, StationIdentityHelper.FormatStationName(room, pc));
    }

    [Theory]
    [InlineData("max_monthly")]
    [InlineData("max_annual")]
    public void TierHierarchy_Max_HasExpectedLimitsAndNoZSendPro(string planId)
    {
        var store = new StateStore(Path.Combine(_tempDir, $"state_{planId}.json"));
        var economy = new EconomyService(store);

        var result = economy.ActivateSubscription(planId, "stripe");
        Assert.True(result.Success, result.Message);

        var snap = economy.GetSnapshot();
        Assert.Equal(planId, snap.Subscription.PlanId);
        Assert.Equal(5, snap.Subscription.MaxDevices);
        Assert.Equal(10, snap.Subscription.TrollLimit5h);
        Assert.Equal(40, snap.Subscription.TrollLimitWeekly);
        Assert.Equal(0, snap.Subscription.CoinRewardBonusPercent);
        Assert.True(snap.IsMaxOrUltra);
        Assert.False(snap.IsUltra);
        Assert.False(snap.HasZSendAnywherePro);
        Assert.False(snap.IncludesAllStoreAppsPro);
        Assert.False(economy.HasZSendAnywherePro());
    }

    [Theory]
    [InlineData("ultra_monthly")]
    [InlineData("ultra_annual")]
    public void TierHierarchy_Ultra_Has10Devices_25To100Trolls_25PercentBonus_AndAllStoreAppsPro(string planId)
    {
        var store = new StateStore(Path.Combine(_tempDir, $"state_{planId}.json"));
        var economy = new EconomyService(store);

        var result = economy.ActivateSubscription(planId, "stripe");
        Assert.True(result.Success, result.Message);

        var snap = economy.GetSnapshot();
        Assert.Equal(planId, snap.Subscription.PlanId);
        Assert.Equal(10, snap.Subscription.MaxDevices);
        Assert.Equal(25, snap.Subscription.TrollLimit5h);
        Assert.Equal(100, snap.Subscription.TrollLimitWeekly);
        Assert.Equal(25, snap.Subscription.CoinRewardBonusPercent);
        Assert.True(snap.IsUltra);
        Assert.True(snap.IsMaxOrUltra);
        Assert.True(snap.HasZSendAnywherePro);
        Assert.True(snap.IncludesAllStoreAppsPro);
        Assert.True(economy.HasZSendAnywherePro());
    }

    [Fact]
    public void TierHierarchy_StandaloneZSendPro_GrantsZSendWithoutUltra()
    {
        var store = new StateStore(Path.Combine(_tempDir, "state_zsend_pro.json"));
        var economy = new EconomyService(store);

        var result = economy.ActivateSubscription("zsend_pro_monthly", "stripe");
        Assert.True(result.Success, result.Message);

        var snap = economy.GetSnapshot();
        Assert.True(snap.HasZSendAnywherePro);
        Assert.True(economy.HasZSendAnywherePro());
        Assert.False(snap.IsUltra);
        Assert.False(snap.IsMaxOrUltra);
        Assert.False(snap.IncludesAllStoreAppsPro);
    }

    [Fact]
    public void SourceAudit_ZeroLegacyDomain_AndZeroStaleV80ReferencesInSrc()
    {
        var repoRoot = FindRepoRoot();
        var srcDir = Path.Combine(repoRoot, "src");
        Assert.True(Directory.Exists(srcDir), $"Expected src directory at {srcDir}");

        var textExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".cs", ".xaml", ".csproj", ".html", ".css", ".js", ".json", ".txt", ".md", ".xml", ".ps1"
        };

        var legacyDomainHits = new List<string>();
        var staleV80Hits = new List<string>();

        foreach (var file in Directory.EnumerateFiles(srcDir, "*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!textExtensions.Contains(Path.GetExtension(file)))
            {
                continue;
            }

            var content = File.ReadAllText(file);
            if (content.Contains("danyulya2009", StringComparison.OrdinalIgnoreCase))
            {
                legacyDomainHits.Add(Path.GetRelativePath(repoRoot, file));
            }

            if (content.Contains("ZSA OS 8.0", StringComparison.OrdinalIgnoreCase))
            {
                staleV80Hits.Add(Path.GetRelativePath(repoRoot, file));
            }
        }

        Assert.Empty(legacyDomainHits);
        Assert.Empty(staleV80Hits);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ZsaOs.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate ZsaOs.sln above " + AppContext.BaseDirectory);
    }
}
