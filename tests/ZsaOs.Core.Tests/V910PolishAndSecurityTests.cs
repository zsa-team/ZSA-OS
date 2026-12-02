using Xunit;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;

namespace ZsaOs.Core.Tests;

public sealed class V910PolishAndSecurityTests : IDisposable
{
    private readonly string _tempDir;

    public V910PolishAndSecurityTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "zsa_os_v910_tests_" + Guid.NewGuid().ToString("N"));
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

    [Fact]
    public void VersionInfo_IsV911_Build9110()
    {
        Assert.Equal("9.1.1", ZsaVersionInfo.AppVersion);
        Assert.Equal(9110, ZsaVersionInfo.BuildNumber);
        Assert.Equal("ZSA OS 9.1.1", ZsaVersionInfo.DisplayVersion);
    }

    [Fact]
    public void DefaultSettings_WallpaperMode_IsInteractive()
    {
        var settings = new ZsaSettings();
        Assert.Equal("interactive", settings.WallpaperMode);
    }

    [Fact]
    public void Permissions_FreeTier_DeniesSuppressionThemeAndSecurity()
    {
        var economy = CreateEconomy("free");
        var snap = economy.GetSnapshot();

        Assert.False(economy.ShouldSuppressAutoExams);
        Assert.False(snap.ShouldSuppressAutoExams);

        Assert.False(economy.CanAccessThemeSettings);
        Assert.False(snap.CanAccessThemeSettings);

        Assert.False(economy.CanAccessSecuritySettings);
        Assert.False(snap.CanAccessSecuritySettings);
    }

    [Theory]
    [InlineData("monthly")]
    [InlineData("annual")]
    public void Permissions_PremiumTier_SuppressesExamsAndAllowsTheme_DeniesSecurity(string planId)
    {
        var economy = CreateEconomy($"premium_{planId}");
        var result = economy.ActivateSubscription(planId, "stripe");
        Assert.True(result.Success, result.Message);

        var snap = economy.GetSnapshot();

        Assert.True(economy.ShouldSuppressAutoExams);
        Assert.True(snap.ShouldSuppressAutoExams);

        Assert.True(economy.CanAccessThemeSettings);
        Assert.True(snap.CanAccessThemeSettings);

        Assert.False(economy.CanAccessSecuritySettings);
        Assert.False(snap.CanAccessSecuritySettings);
    }

    [Theory]
    [InlineData("max_monthly")]
    [InlineData("ultra_annual")]
    public void Permissions_MaxAndUltra_AllowSuppressionThemeAndSecurity(string planId)
    {
        var economy = CreateEconomy($"tier_{planId}");
        var result = economy.ActivateSubscription(planId, "stripe");
        Assert.True(result.Success, result.Message);

        var snap = economy.GetSnapshot();

        Assert.True(economy.ShouldSuppressAutoExams);
        Assert.True(snap.ShouldSuppressAutoExams);

        Assert.True(economy.CanAccessThemeSettings);
        Assert.True(snap.CanAccessThemeSettings);

        Assert.True(economy.CanAccessSecuritySettings);
        Assert.True(snap.CanAccessSecuritySettings);
    }

    [Fact]
    public void Permissions_RamOnlyAdminSession_AllowsSuppressionThemeAndSecurity()
    {
        var economy = CreateEconomy("admin_ram");
        economy.ActivateAdminSession(DateTimeOffset.Now.AddHours(1));

        var snap = economy.GetSnapshot();

        Assert.True(economy.IsAdminSessionActive);
        Assert.True(economy.ShouldSuppressAutoExams);
        Assert.True(snap.ShouldSuppressAutoExams);

        Assert.True(economy.CanAccessThemeSettings);
        Assert.True(snap.CanAccessThemeSettings);

        Assert.True(economy.CanAccessSecuritySettings);
        Assert.True(snap.CanAccessSecuritySettings);

        economy.RevokeAdminSession();
        Assert.False(economy.ShouldSuppressAutoExams);
        Assert.False(economy.CanAccessThemeSettings);
        Assert.False(economy.CanAccessSecuritySettings);
    }

    [Fact]
    public void StaticAudit_ZeroLegacyBrandingAndForbiddenStrings()
    {
        var repoRoot = FindRepoRoot();
        var srcDir = Path.Combine(repoRoot, "src");
        var hubDir = Path.Combine(repoRoot, "src", "ZsaOs.Shell", "wwwroot", "hub");
        var zetWebDir = Path.Combine(repoRoot, "src", "ZsaOs.Zet", "wwwroot");

        Assert.True(Directory.Exists(srcDir), $"Expected src directory at {srcDir}");
        Assert.True(Directory.Exists(hubDir), $"Expected hub directory at {hubDir}");
        Assert.True(Directory.Exists(zetWebDir), $"Expected ZET wwwroot directory at {zetWebDir}");

        var textExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".cs", ".xaml", ".csproj", ".html", ".css", ".js", ".json", ".txt", ".md", ".xml", ".ps1"
        };

        var danyulyaHits = new List<string>();
        var v70Hits = new List<string>();
        var v80Hits = new List<string>();

        foreach (var file in EnumerateSourceFiles(srcDir, textExtensions))
        {
            var content = File.ReadAllText(file);
            var rel = Path.GetRelativePath(repoRoot, file);
            if (content.Contains("danyulya2009", StringComparison.OrdinalIgnoreCase)) danyulyaHits.Add(rel);
            if (content.Contains("ZSA OS 7.0", StringComparison.OrdinalIgnoreCase)) v70Hits.Add(rel);
            if (content.Contains("ZSA OS 8.0", StringComparison.OrdinalIgnoreCase)) v80Hits.Add(rel);
        }

        var blikDemoHits = new List<string>();
        var cloudHits = new List<string>();

        foreach (var file in EnumerateSourceFiles(hubDir, textExtensions))
        {
            var content = File.ReadAllText(file);
            var rel = Path.GetRelativePath(repoRoot, file);
            if (content.Contains("BLIK Demo", StringComparison.OrdinalIgnoreCase)) blikDemoHits.Add(rel);
            if (content.Contains("Cloud Sync", StringComparison.OrdinalIgnoreCase)) cloudHits.Add($"{rel} (Cloud Sync)");
            if (content.Contains("Cloudflare KV", StringComparison.OrdinalIgnoreCase)) cloudHits.Add($"{rel} (Cloudflare KV)");
        }

        foreach (var file in EnumerateSourceFiles(zetWebDir, textExtensions))
        {
            var content = File.ReadAllText(file);
            var rel = Path.GetRelativePath(repoRoot, file);
            if (content.Contains("BLIK Demo", StringComparison.OrdinalIgnoreCase)) blikDemoHits.Add(rel);
        }

        Assert.Empty(danyulyaHits);
        Assert.Empty(v70Hits);
        Assert.Empty(v80Hits);
        Assert.Empty(blikDemoHits);
        Assert.Empty(cloudHits);
    }

    private EconomyService CreateEconomy(string name)
    {
        var store = new StateStore(Path.Combine(_tempDir, $"state_{name}.json"));
        return new EconomyService(store);
    }

    private static IEnumerable<string> EnumerateSourceFiles(string rootDir, HashSet<string> extensions)
    {
        foreach (var file in Directory.EnumerateFiles(rootDir, "*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (extensions.Contains(Path.GetExtension(file)))
            {
                yield return file;
            }
        }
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
