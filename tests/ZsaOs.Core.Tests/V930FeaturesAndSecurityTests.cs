using Xunit;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;

namespace ZsaOs.Core.Tests;

public sealed class V930FeaturesAndSecurityTests : IDisposable
{
    private readonly string _tempDir;

    public V930FeaturesAndSecurityTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "zsa_os_v930_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        ZsaEdition.TestDemoOverride = null;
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
    public void VersionInfo_And_OtaUserAgent_AreV930_Build9300()
    {
        Assert.Equal("9.3.0", ZsaVersionInfo.AppVersion);
        Assert.Equal("ZSA OS 9.3.0", ZsaVersionInfo.DisplayVersion);
        Assert.Equal(9300, ZsaVersionInfo.BuildNumber);
        Assert.Equal("ZSA-OS-Updater/9.3.0", OtaUpdateService.UpdaterUserAgent);
    }

    [Fact]
    public void ZsaEdition_EffectiveVersion_And_DisplayName_SwitchBetweenStandardAndDemo()
    {
        try
        {
            ZsaEdition.TestDemoOverride = false;
            Assert.False(ZsaEdition.IsDemoPresentation);
            Assert.Equal("9.3.0", ZsaEdition.EffectiveVersion);
            Assert.Equal("ZSA OS 9.3.0", ZsaEdition.EffectiveDisplayName);

            ZsaEdition.TestDemoOverride = true;
            Assert.True(ZsaEdition.IsDemoPresentation);
            Assert.Equal("9.3.0-demo", ZsaEdition.EffectiveVersion);
            Assert.Equal("ZSA OS 9.3.0 Demo (Prezentacja)", ZsaEdition.EffectiveDisplayName);
        }
        finally
        {
            ZsaEdition.TestDemoOverride = null;
        }
    }

    [Fact]
    public void ZsaEdition_DemoMode_SuppressesAdsCoinFlipAndTrollsInSnapshotWithoutMutatingStoredSettings()
    {
        var (_, economy) = CreateEconomy("demo_suppress");

        try
        {
            ZsaEdition.TestDemoOverride = false;
            var normalSnap = economy.GetSnapshot();
            Assert.True(normalSnap.Settings.AdsEnabled);
            Assert.True(normalSnap.Settings.CoinFlipRebootEnabled);
            Assert.True(normalSnap.Settings.MultiplayerTrollsOptIn);

            ZsaEdition.TestDemoOverride = true;
            var demoSnap = economy.GetSnapshot();
            Assert.False(demoSnap.Settings.AdsEnabled);
            Assert.False(demoSnap.Settings.CoinFlipRebootEnabled);
            Assert.False(demoSnap.Settings.MultiplayerTrollsOptIn);

            ZsaEdition.TestDemoOverride = false;
            var restoredSnap = economy.GetSnapshot();
            Assert.True(restoredSnap.Settings.AdsEnabled);
            Assert.True(restoredSnap.Settings.CoinFlipRebootEnabled);
            Assert.True(restoredSnap.Settings.MultiplayerTrollsOptIn);
        }
        finally
        {
            ZsaEdition.TestDemoOverride = null;
        }
    }

    [Fact]
    public void ZsaSettings_ShowDesktopPcInfo_DefaultsToTrue()
    {
        var settings = new ZsaSettings();
        Assert.True(settings.ShowDesktopPcInfo);

        var (_, economy) = CreateEconomy("desktop_pc_info");
        Assert.True(economy.GetSnapshot().Settings.ShowDesktopPcInfo);
    }

    [Fact]
    public void EconomyService_Startup_AlwaysReenablesGuardian_AndClearsExpiredTeacherExemption()
    {
        var store = new StateStore(Path.Combine(_tempDir, "state_boot_guardian.json"));
        var persisted = store.Load();
        persisted.Settings.GuardianEnabled = false;
        persisted.TeacherExemptionExpiresAt = DateTimeOffset.Now.AddMinutes(-5);
        store.Save(persisted);

        // Simulate fresh PC boot / startup
        var economy = new EconomyService(store);
        var snap = economy.GetSnapshot();

        Assert.True(snap.Settings.GuardianEnabled);
        Assert.Null(snap.TeacherExemptionExpiresAt);
        Assert.Equal(0, snap.TeacherExemptionRemainingSec);
        Assert.False(economy.HasActiveTeacherExemption());
        Assert.Equal(0, economy.GetTeacherExemptionRemainingSeconds());

        // Verify persisted state on disk was updated as well
        var reloaded = store.Load();
        Assert.True(reloaded.Settings.GuardianEnabled);
        Assert.Null(reloaded.TeacherExemptionExpiresAt);
    }

    [Fact]
    public void GrantTeacherGuardianUnlock_Clamps1To40Minutes_TracksRemainingSeconds_AndAutoExpires()
    {
        var (store, economy) = CreateEconomy("teacher_unlock");

        Assert.Equal(0, economy.GetTeacherExemptionRemainingSeconds());
        Assert.Equal(0, economy.GetSnapshot().TeacherExemptionRemainingSec);

        // Default 40 minutes
        var defaultExpiry = economy.GrantTeacherGuardianUnlock();
        Assert.InRange((defaultExpiry - DateTimeOffset.Now).TotalMinutes, 39.5, 40.5);
        Assert.True(economy.HasActiveTeacherExemption());
        Assert.InRange(economy.GetTeacherExemptionRemainingSeconds(), 2370, 2401);
        Assert.InRange(economy.GetSnapshot().TeacherExemptionRemainingSec, 2370, 2401);

        // Clamped upper bound (>40 -> 40)
        var upperExpiry = economy.GrantTeacherGuardianUnlock(120);
        Assert.InRange((upperExpiry - DateTimeOffset.Now).TotalMinutes, 39.5, 40.5);

        // Clamped lower bound (<1 -> 1)
        var lowerExpiry = economy.GrantTeacherGuardianUnlock(0);
        Assert.InRange((lowerExpiry - DateTimeOffset.Now).TotalMinutes, 0.5, 1.5);
        Assert.InRange(economy.GetTeacherExemptionRemainingSeconds(), 30, 61);

        // Simulate expiry in persisted state
        var persisted = store.Load();
        persisted.TeacherExemptionExpiresAt = DateTimeOffset.Now.AddSeconds(-2);
        store.Save(persisted);

        var expiredEconomy = new EconomyService(store);
        Assert.False(expiredEconomy.HasActiveTeacherExemption());
        Assert.Equal(0, expiredEconomy.GetTeacherExemptionRemainingSeconds());
        Assert.Equal(0, expiredEconomy.GetSnapshot().TeacherExemptionRemainingSec);
        Assert.Null(expiredEconomy.GetSnapshot().TeacherExemptionExpiresAt);
    }

    [Fact]
    public void WindowsCustomizationService_WiresComputerIco_UnknownIco_AndAll30NewFileTypeIcons()
    {
        Assert.Equal(
            ("DefaultIcon", "computer.ico"),
            WindowsCustomizationService.DesktopClsidMap["{20D04FE0-3AEA-1069-A2D8-08002B30309D}"]);

        Assert.Equal("unknown.ico", WindowsCustomizationService.ShellIconMap["0"]);

        var expectedMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".txt"] = "txt.ico",
            [".rtf"] = "rtf.ico",
            [".csv"] = "csv.ico",
            [".json"] = "json.ico",
            [".xml"] = "xml.ico",
            [".yaml"] = "yaml.ico",
            [".yml"] = "yaml.ico",
            [".html"] = "html.ico",
            [".htm"] = "html.ico",
            [".css"] = "css.ico",
            [".md"] = "markdown.ico",
            [".markdown"] = "markdown.ico",
            [".ini"] = "ini.ico",
            [".config"] = "config.ico",
            [".cfg"] = "config.ico",
            [".conf"] = "config.ico",
            [".log"] = "log.ico",
            [".dat"] = "dat.ico",
            [".bin"] = "bin.ico",
            [".tmp"] = "tmp.ico",
            [".temp"] = "tmp.ico",
            [".bak"] = "backup.ico",
            [".backup"] = "backup.ico",
            [".cer"] = "certificate.ico",
            [".crt"] = "certificate.ico",
            [".pem"] = "certificate.ico",
            [".pfx"] = "certificate.ico",
            [".der"] = "certificate.ico",
            [".ttf"] = "font.ico",
            [".otf"] = "font.ico",
            [".woff"] = "font.ico",
            [".woff2"] = "font.ico",
            [".fon"] = "font.ico",
            [".torrent"] = "torrent.ico",
            [".db"] = "database.ico",
            [".sqlite"] = "database.ico",
            [".sqlite3"] = "database.ico",
            [".sql"] = "database.ico",
            [".mdb"] = "database.ico",
            [".accdb"] = "database.ico",
            [".reg"] = "registry.ico",
            [".msi"] = "installer.ico",
            [".msp"] = "installer.ico",
            [".iso"] = "iso.ico",
            [".img"] = "iso.ico",
            [".vhd"] = "virtual_disk.ico",
            [".vhdx"] = "virtual_disk.ico",
            [".ico"] = "icon.ico",
            [".cur"] = "cursor.ico",
            [".ani"] = "cursor.ico",
            [".enc"] = "encrypted.ico",
            [".aes"] = "encrypted.ico",
            [".gpg"] = "encrypted.ico",
            [".lock"] = "locked_file.ico",
            [".lck"] = "locked_file.ico"
        };

        foreach (var (ext, iconFile) in expectedMappings)
        {
            Assert.True(
                WindowsCustomizationService.ExtensionIconMap.TryGetValue(ext, out var actual),
                $"Missing ExtensionIconMap entry for {ext}");
            Assert.Equal(iconFile, actual);
        }
    }
}
