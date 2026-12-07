using System.Text;
using System.Text.Json;
using Xunit;
using ZsaOs.Core.Models;
using ZsaOs.Core.Security;
using ZsaOs.Core.Services;
using ZsaOs.Installer.Services;

namespace ZsaOs.Core.Tests;

public sealed class V940SecurityAndFeaturesTests : IDisposable
{
    private readonly string _tempDir;
    private readonly List<string> _trackedPaths = new();

    public V940SecurityAndFeaturesTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "zsa_os_v940_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        ZsaEdition.TestDemoOverride = null;

        foreach (var path in _trackedPaths)
        {
            EncryptedVaultCrypto.ClearIntegrityRecordForPath(path);
        }

        try
        {
            if (Directory.Exists(_tempDir))
            {
                foreach (var file in Directory.GetFiles(_tempDir, "*", SearchOption.AllDirectories))
                {
                    try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
                }
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
        }
    }

    private string Track(string path)
    {
        _trackedPaths.Add(path);
        return path;
    }

    [Fact]
    public void VersionInfo_OtaUserAgent_And_DemoEdition_AreV943_Build9403()
    {
        Assert.Equal("9.4.3", ZsaVersionInfo.AppVersion);
        Assert.Equal("ZSA OS 9.4.3", ZsaVersionInfo.DisplayVersion);
        Assert.Equal(9403, ZsaVersionInfo.BuildNumber);
        Assert.Equal("ZSA-OS-Updater/9.4.3", OtaUpdateService.UpdaterUserAgent);

        try
        {
            ZsaEdition.TestDemoOverride = false;
            Assert.Equal("9.4.3", ZsaEdition.EffectiveVersion);
            Assert.Equal("ZSA OS 9.4.3", ZsaEdition.EffectiveDisplayName);

            ZsaEdition.TestDemoOverride = true;
            Assert.Equal("9.4.3-demo", ZsaEdition.EffectiveVersion);
            Assert.Equal("ZSA OS 9.4.3 Demo (Prezentacja)", ZsaEdition.EffectiveDisplayName);
        }
        finally
        {
            ZsaEdition.TestDemoOverride = null;
        }
    }

    [Theory]
    [InlineData("sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("  SHA256:ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789  ", "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
    [InlineData("deadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeef", "deadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeef")]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("sha256:short", null)]
    [InlineData("md5:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", null)]
    [InlineData("sha256:zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz", null)]
    public void InstallerEngine_ExtractSha256FromGitHubDigest_ParsesAndValidatesHex(string? input, string? expected)
    {
        Assert.Equal(expected, InstallerEngine.ExtractSha256FromGitHubDigest(input));
    }

    [Fact]
    public void V940_SettingsDefaults_And_NewDtos_HaveExpectedValues()
    {
        var settings = new ZsaSettings();
        Assert.False(settings.WeakPcPerformanceMode);
        Assert.True(settings.AutoOptimizeWindowsBloat);
        Assert.False(settings.OptimizeKillOneDrive);
        Assert.False(settings.AllowSystemProxyForCloud);
        Assert.Equal(string.Empty, settings.DeviceAuthToken);
        Assert.Equal(string.Empty, settings.DeviceAuthSecret);

        var examCmd = new TeacherExamCommandPayload
        {
            ExamId = "exam-940-1",
            Title = "Sprawdzian INF.03",
            Subject = "INF.03",
            QuestionCount = 10,
            TimerEnabled = true,
            TimerSecondsPerQuestion = 45,
            IssuedBy = "Nauczyciel"
        };
        var roundtrip = JsonSerializer.Deserialize<TeacherExamCommandPayload>(
            JsonSerializer.Serialize(examCmd, ZsaJsonOptions.Default),
            ZsaJsonOptions.Default);

        Assert.NotNull(roundtrip);
        Assert.Equal("exam-940-1", roundtrip!.ExamId);
        Assert.Equal("Sprawdzian INF.03", roundtrip.Title);
        Assert.Equal("INF.03", roundtrip.Subject);
        Assert.Equal(10, roundtrip.QuestionCount);
        Assert.True(roundtrip.TimerEnabled);
        Assert.Equal(45, roundtrip.TimerSecondsPerQuestion);
        Assert.Equal("Nauczyciel", roundtrip.IssuedBy);
    }

    [Fact]
    public void EncryptedVaultCrypto_Roundtrip_UsesAes256GcmAndDpapi_AndBindsAadLabel()
    {
        var plaintext = Encoding.UTF8.GetBytes("""{"userName":"JanKowalski","coins":777,"isPremium":true}""");
        var sealedBlob = EncryptedVaultCrypto.Seal(plaintext, "state", epoch: 3);

        Assert.True(EncryptedVaultCrypto.HasMagicHeader(sealedBlob));
        Assert.Equal(EncryptedVaultCrypto.FormatVersion, sealedBlob[4]);
        Assert.DoesNotContain("JanKowalski", Encoding.UTF8.GetString(sealedBlob), StringComparison.Ordinal);

        var ok = EncryptedVaultCrypto.Unseal(sealedBlob, "state");
        Assert.Equal(VaultReadStatus.Success, ok.Status);
        Assert.Equal(3, ok.Epoch);
        Assert.Equal(plaintext, ok.Plaintext);

        // Wrong file label must fail AAD authentication
        var wrongLabel = EncryptedVaultCrypto.Unseal(sealedBlob, "account:other");
        Assert.Equal(VaultReadStatus.TamperDetected, wrongLabel.Status);
        Assert.Null(wrongLabel.Plaintext);
    }

    [Fact]
    public void EncryptedVaultCrypto_DetectsSingleBitTamper_InCiphertextTagAndEpoch()
    {
        var plaintext = Encoding.UTF8.GetBytes("""{"userName":"TamperTest","points":1234}""");
        var sealedBlob = EncryptedVaultCrypto.Seal(plaintext, "state", epoch: 5);

        // 1. Flip 1 bit in the last byte of ciphertext
        var tamperCipher = (byte[])sealedBlob.Clone();
        tamperCipher[^1] ^= 0x01;
        var resCipher = EncryptedVaultCrypto.Unseal(tamperCipher, "state");
        Assert.Equal(VaultReadStatus.TamperDetected, resCipher.Status);
        Assert.Null(resCipher.Plaintext);

        // 2. Flip 1 bit in the epoch header (bound in AAD)
        int dpapiKeyLen = BitConverter.ToUInt16(sealedBlob, 5);
        int epochOffset = 4 + 1 + 2 + dpapiKeyLen;
        var tamperEpoch = (byte[])sealedBlob.Clone();
        tamperEpoch[epochOffset] ^= 0x01;
        var resEpoch = EncryptedVaultCrypto.Unseal(tamperEpoch, "state");
        Assert.Equal(VaultReadStatus.TamperDetected, resEpoch.Status);
        Assert.Null(resEpoch.Plaintext);

        // 3. Flip 1 bit in the 16-byte GCM auth tag
        int tagOffset = epochOffset + 8 + 12;
        var tamperTag = (byte[])sealedBlob.Clone();
        tamperTag[tagOffset] ^= 0x80;
        var resTag = EncryptedVaultCrypto.Unseal(tamperTag, "state");
        Assert.Equal(VaultReadStatus.TamperDetected, resTag.Status);
        Assert.Null(resTag.Plaintext);
    }

    [Fact]
    public void EncryptedVaultCrypto_DetectsAntiRollback_AndPlaintextDowngrade()
    {
        var vaultPath = Track(Path.Combine(_tempDir, "rollback_test.zsadb"));

        // Epoch 1
        var write1 = EncryptedVaultCrypto.SealToFile(vaultPath, Encoding.UTF8.GetBytes("""{"coins":100}"""), "state");
        Assert.Equal(1, write1.Epoch);
        var epoch1Backup = File.ReadAllBytes(vaultPath);

        // Epoch 2
        var write2 = EncryptedVaultCrypto.SealToFile(vaultPath, Encoding.UTF8.GetBytes("""{"coins":50}"""), "state");
        Assert.Equal(2, write2.Epoch);

        // Valid read of epoch 2 succeeds
        var validRead = EncryptedVaultCrypto.UnsealFromFile(vaultPath, "state");
        Assert.Equal(VaultReadStatus.Success, validRead.Status);
        Assert.Equal(2, validRead.Epoch);

        // Attacker restores epoch 1 backup file
        File.SetAttributes(vaultPath, FileAttributes.Normal);
        File.WriteAllBytes(vaultPath, epoch1Backup);

        var rollbackRead = EncryptedVaultCrypto.UnsealFromFile(vaultPath, "state");
        Assert.Equal(VaultReadStatus.RollbackDetected, rollbackRead.Status);
        Assert.Null(rollbackRead.Plaintext);

        // Attacker replaces encrypted vault with plaintext JSON after integrity record exists
        File.WriteAllText(vaultPath, """{"coins":999999,"isPremium":true}""");
        var downgradeRead = EncryptedVaultCrypto.UnsealFromFile(vaultPath, "state");
        Assert.Equal(VaultReadStatus.RollbackDetected, downgradeRead.Status);
        Assert.Null(downgradeRead.Plaintext);
    }

    [Fact]
    public void StateStore_MigratesLegacyPlaintextStateJson_ToEncryptedZsadb_AndZeroFillDeletesLegacyFile()
    {
        var rootDir = Path.Combine(_tempDir, "legacy_migrate");
        var vaultDir = Path.Combine(rootDir, "vault");
        Directory.CreateDirectory(rootDir);

        var legacyJsonPath = Path.Combine(rootDir, "state.json");
        var vaultPath = Track(Path.Combine(vaultDir, "state.zsadb"));

        File.WriteAllText(legacyJsonPath, """
        {
          "userName": "UczenLegacy",
          "points": 320,
          "coins": 88,
          "settings": {
            "settingsSchemaVersion": 10,
            "billingServerUrl": "https://evil-proxy.example.com",
            "billingServerUrlAdminOverride": true
          }
        }
        """);

        using var store = new StateStore(vaultPath);
        var loaded = store.Load();

        Assert.Equal("UczenLegacy", loaded.UserName);
        Assert.Equal(320, loaded.Points);
        Assert.Equal(88, loaded.Coins);
        Assert.Equal(11, loaded.Settings.SettingsSchemaVersion);
        // Legacy plaintext cannot hijack BillingServerUrl even if billingServerUrlAdminOverride was forged
        Assert.Equal(BillingEndpoint.DefaultUrl, loaded.Settings.BillingServerUrl);
        Assert.False(loaded.Settings.BillingServerUrlAdminOverride);

        // Legacy plaintext file was zero-filled and deleted
        Assert.False(File.Exists(legacyJsonPath));
        // Encrypted ZSA2 file exists and is hidden/system
        Assert.True(File.Exists(vaultPath));
        var rawVault = File.ReadAllBytes(vaultPath);
        Assert.True(EncryptedVaultCrypto.HasMagicHeader(rawVault));
        Assert.DoesNotContain("UczenLegacy", Encoding.UTF8.GetString(rawVault), StringComparison.Ordinal);

        var integrity = store.GetVaultIntegritySnapshot();
        Assert.True(integrity.IsEncrypted);
        Assert.False(integrity.TamperDetected);
        Assert.Equal(EncryptedVaultCrypto.AlgorithmName, integrity.Algorithm);
        Assert.True(integrity.Epoch >= 1);
        Assert.Equal(vaultPath, integrity.VaultPath);

        // Admin export returns valid decrypted JSON
        var exported = store.ExportDecryptedJsonForAdmin();
        Assert.Contains("UczenLegacy", exported, StringComparison.Ordinal);
    }

    [Fact]
    public void StateStore_TamperLockout_ForcesFreeTier_GuardianOn_AndPinnedBillingUrl()
    {
        var vaultPath = Track(Path.Combine(_tempDir, "tamper_lockout.zsadb"));
        using var store = new StateStore(vaultPath);
        var economy = new EconomyService(store);

        // Give user ULTRA + disable Guardian temporarily via AdminSession
        economy.ActivateAdminSession(DateTimeOffset.Now.AddMinutes(10));
        Assert.True(economy.ActivateSubscription("ultra_monthly", "stripe").Success);
        var settings = economy.GetSnapshot().Settings;
        settings.GuardianEnabled = false;
        settings.BillingServerUrl = "https://custom-admin-server.example.com";
        economy.UpdateSettings(settings);
        economy.RevokeAdminSession();

        // Now attacker flips 1 bit in the encrypted vault file
        File.SetAttributes(vaultPath, FileAttributes.Normal);
        var bytes = File.ReadAllBytes(vaultPath);
        bytes[^1] ^= 0x04;
        File.WriteAllBytes(vaultPath, bytes);

        using var tamperedStore = new StateStore(vaultPath);
        var lockedEconomy = new EconomyService(tamperedStore);
        var snap = lockedEconomy.GetSnapshot();

        Assert.True(tamperedStore.TamperDetected);
        Assert.True(snap.VaultIntegrity.TamperDetected);
        Assert.NotEmpty(snap.VaultIntegrity.LastTamperReason);
        Assert.False(snap.IsPremium);
        Assert.False(snap.IsMax);
        Assert.False(snap.IsUltra);
        Assert.Equal("free", snap.Subscription.PlanId);
        Assert.True(snap.Settings.GuardianEnabled);
        Assert.Equal(BillingEndpoint.DefaultUrl, snap.Settings.BillingServerUrl);
        Assert.False(snap.Settings.BillingServerUrlAdminOverride);
    }

    [Fact]
    public void StateStore_AccountProfile_EncryptsToZsadb_AndMigratesLegacyJson()
    {
        var vaultPath = Track(Path.Combine(_tempDir, "accounts_test.zsadb"));
        using var store = new StateStore(vaultPath);
        var accountHash = "student_hash_940";
        var zsadbAccountPath = Track(Path.Combine(store.AccountsDirectory, $"{accountHash}.zsadb"));
        var legacyAccountJson = Path.Combine(store.AccountsDirectory, $"{accountHash}.json");

        Directory.CreateDirectory(store.AccountsDirectory);
        File.WriteAllText(legacyAccountJson, """{"userName":"LegacyStudent","coins":250,"settings":{"billingServerUrl":"https://hijack.local"}}""");

        var migrated = store.TryLoadAccountProfile(accountHash);
        Assert.NotNull(migrated);
        Assert.Equal("LegacyStudent", migrated!.UserName);
        Assert.Equal(250, migrated.Coins);
        Assert.Equal(BillingEndpoint.DefaultUrl, migrated.Settings.BillingServerUrl);
        Assert.False(File.Exists(legacyAccountJson));
        Assert.True(File.Exists(zsadbAccountPath));
        Assert.True(EncryptedVaultCrypto.HasMagicHeader(File.ReadAllBytes(zsadbAccountPath)));

        // Subsequent save and load remain encrypted
        migrated.Coins = 500;
        store.SaveAccountProfile(accountHash, migrated);
        var reloaded = store.TryLoadAccountProfile(accountHash);
        Assert.NotNull(reloaded);
        Assert.Equal(500, reloaded!.Coins);
    }

    [Fact]
    public void StateStore_AcquireRuntimeLock_BlocksExternalExclusiveWrite_AndReleasesOnDispose()
    {
        var vaultPath = Track(Path.Combine(_tempDir, "runtime_lock.zsadb"));
        using (var store = new StateStore(vaultPath))
        {
            _ = store.Load();
            Assert.True(store.AcquireRuntimeLock());

            // External editor cannot open locked vault file
            Assert.Throws<IOException>(() =>
            {
                using var external = new FileStream(vaultPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            });

            // Internal Save & Load still succeed while runtime lock is held
            var state = store.Load();
            state.Coins += 10;
            store.Save(state);
            Assert.Equal(state.Coins, store.Load().Coins);

            store.ReleaseRuntimeLock();
        }

        // After release/dispose, file can be opened again
        using var afterRelease = new FileStream(vaultPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        Assert.True(afterRelease.Length > 0);
    }

    [Fact]
    public void EncryptedVaultCrypto_ZeroFillAndDelete_RemovesHiddenSystemReadOnlyFile()
    {
        var filePath = Path.Combine(_tempDir, "secret_temp.dat");
        File.WriteAllText(filePath, "TOP SECRET PAYLOAD");
        File.SetAttributes(filePath, FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReadOnly);

        EncryptedVaultCrypto.ZeroFillAndDelete(filePath);
        Assert.False(File.Exists(filePath));
    }

    [Theory]
    [InlineData("fiddler")]
    [InlineData("fiddlereverywhere")]
    [InlineData("charles")]
    [InlineData("mitmproxy")]
    [InlineData("mitmdump")]
    [InlineData("mitmweb")]
    [InlineData("wireshark")]
    [InlineData("tshark")]
    [InlineData("processhacker")]
    [InlineData("systeminformer")]
    [InlineData("cheatengine")]
    [InlineData("x64dbg")]
    [InlineData("x32dbg")]
    [InlineData("dnspy")]
    [InlineData("ilspy")]
    [InlineData("burpsuite")]
    [InlineData("httpdebuggerui")]
    [InlineData("httpdebuggerpro")]
    public void GuardianRules_BlocksAllV940MitmProxyAndReverseEngineeringTools(string processName)
    {
        var settings = new ZsaSettings();

        // Blocked on Free
        var freeMatch = GuardianRules.EvaluateWindow(processName, "", settings, isPremium: false, hasAiPass: false, hasGamesPass: false);
        Assert.NotNull(freeMatch);
        Assert.Equal("BYPASS_TOOL", freeMatch!.ViolationType);

        // Still blocked on Premium Monthly/Annual (only MAX/ULTRA exempt)
        var monthlyMatch = GuardianRules.EvaluateWindow(processName, "", settings, isPremium: true, hasAiPass: true, hasGamesPass: true, isUltra: false, isMax: false);
        Assert.NotNull(monthlyMatch);
        Assert.Equal("BYPASS_TOOL", monthlyMatch!.ViolationType);

        // Exempt on MAX / ULTRA
        Assert.Null(GuardianRules.EvaluateWindow(processName, "", settings, isPremium: true, hasAiPass: true, hasGamesPass: true, isUltra: false, isMax: true));
        Assert.Null(GuardianRules.EvaluateWindow(processName, "", settings, isPremium: true, hasAiPass: true, hasGamesPass: true, isUltra: true, isMax: false));
    }

    [Fact]
    public void StateStore_SchemaV11Migration_BackfillsMitmAndReverseTools()
    {
        var v10Path = Track(Path.Combine(_tempDir, "schema_v10.json"));
        File.WriteAllText(v10Path, """
        {
          "userName": "OldV10User",
          "settings": {
            "settingsSchemaVersion": 10,
            "blockedBypassProcesses": ["taskmgr", "procexp"],
            "blockedBypassKeywords": ["procexp"]
          }
        }
        """);

        using var store = new StateStore(v10Path);
        var loaded = store.Load();

        Assert.Equal(11, loaded.Settings.SettingsSchemaVersion);
        foreach (var tool in GuardianRules.DefaultMitmAndReverseProcesses)
        {
            Assert.Contains(tool, loaded.Settings.BlockedBypassProcesses, StringComparer.OrdinalIgnoreCase);
        }
        foreach (var kw in GuardianRules.DefaultMitmAndReverseKeywords)
        {
            Assert.Contains(kw, loaded.Settings.BlockedBypassKeywords, StringComparer.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void EconomyService_AutoReenablesGuardian_On40MinTeacherUnlockExpiry_AndOnBoot()
    {
        var vaultPath = Track(Path.Combine(_tempDir, "teacher_guardian_940.zsadb"));
        using var store = new StateStore(vaultPath);
        var economy = new EconomyService(store);

        // Grant 40-min teacher unlock and turn off Guardian
        var expiry = economy.GrantTeacherGuardianUnlock(40);
        Assert.InRange((expiry - DateTimeOffset.Now).TotalMinutes, 39.5, 40.5);
        var settings = economy.GetSnapshot().Settings;
        settings.GuardianEnabled = false;
        economy.UpdateSettings(settings);
        Assert.False(economy.GetSnapshot().Settings.GuardianEnabled);
        Assert.True(economy.HasActiveTeacherExemption());

        // Simulate PC boot with active (unexpired) teacher unlock still persisted: boot MUST clear it and re-enable Guardian!
        var bootedEconomy = new EconomyService(store);
        var bootSnap = bootedEconomy.GetSnapshot();
        Assert.True(bootSnap.Settings.GuardianEnabled);
        Assert.Null(bootSnap.TeacherExemptionExpiresAt);
        Assert.False(bootedEconomy.HasActiveTeacherExemption());

        // Now simulate runtime expiry of a 40-min teacher unlock (without reboot) inside the SAME EconomyService instance
        bootedEconomy.GrantTeacherGuardianUnlock(40);
        var unlockedSettings = bootedEconomy.GetSnapshot().Settings;
        unlockedSettings.GuardianEnabled = false;
        bootedEconomy.UpdateSettings(unlockedSettings);
        Assert.False(bootedEconomy.GetSnapshot().Settings.GuardianEnabled);
        Assert.True(bootedEconomy.HasActiveTeacherExemption());

        // Advance expiry past now -> RefreshExpirations() MUST immediately auto-reenable Guardian and persist it!
        bootedEconomy.SetTeacherExemptionExpiresAtForTest(DateTimeOffset.Now.AddSeconds(-2));
        var afterExpirySnap = bootedEconomy.GetSnapshot();
        Assert.True(afterExpirySnap.Settings.GuardianEnabled);
        Assert.False(bootedEconomy.HasActiveTeacherExemption());
        Assert.Null(afterExpirySnap.TeacherExemptionExpiresAt);
        Assert.Equal(0, afterExpirySnap.TeacherExemptionRemainingSec);
        Assert.True(store.Load().Settings.GuardianEnabled);
    }

    [Fact]
    public void EconomyService_PinsBillingServerUrl_UnlessAdminSessionActive()
    {
        var vaultPath = Track(Path.Combine(_tempDir, "billing_pin.zsadb"));
        using var store = new StateStore(vaultPath);
        var economy = new EconomyService(store);

        // Non-admin attempt to hijack BillingServerUrl is strictly pinned back to DefaultUrl
        var nonAdminSettings = economy.GetSnapshot().Settings;
        nonAdminSettings.BillingServerUrl = "https://attacker.example.com";
        economy.UpdateSettings(nonAdminSettings);
        Assert.Equal(BillingEndpoint.DefaultUrl, economy.GetSnapshot().Settings.BillingServerUrl);

        // Active AdminSession CAN set a valid HTTPS custom endpoint
        economy.ActivateAdminSession(DateTimeOffset.Now.AddMinutes(10));
        var adminSettings = economy.GetSnapshot().Settings;
        adminSettings.BillingServerUrl = "https://school-proxy.mans.edu.pl";
        economy.UpdateSettings(adminSettings);
        Assert.Equal("https://school-proxy.mans.edu.pl", economy.GetSnapshot().Settings.BillingServerUrl);

        // Survives normal state saves & reloads after admin session ends
        economy.RevokeAdminSession();
        economy.SetStationIdentity("600", "5");
        Assert.Equal("https://school-proxy.mans.edu.pl", new EconomyService(store).GetSnapshot().Settings.BillingServerUrl);

        // Plain HTTP downgrade is rejected even during AdminSession
        economy.ActivateAdminSession(DateTimeOffset.Now.AddMinutes(10));
        var httpSettings = economy.GetSnapshot().Settings;
        httpSettings.BillingServerUrl = "http://insecure.example.com";
        economy.UpdateSettings(httpSettings);
        Assert.Equal(BillingEndpoint.DefaultUrl, economy.GetSnapshot().Settings.BillingServerUrl);
    }
}
