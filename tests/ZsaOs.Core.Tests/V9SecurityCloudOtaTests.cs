using System.Security.Cryptography;
using Xunit;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;

namespace ZsaOs.Core.Tests;

public sealed class V9SecurityCloudOtaTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _statePath;
    private readonly StateStore _store;
    private readonly EconomyService _economy;

    public V9SecurityCloudOtaTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "zsa_os_v9_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _statePath = Path.Combine(_tempDir, "state.json");
        _store = new StateStore(_statePath);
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

    [Fact]
    public void TotpService_Rfc6238Roundtrip_DriftWindow_RecoveryCodes_AndDpapi()
    {
        // RFC 6238 SHA-1 test vector ("12345678901234567890" -> Base32 "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ")
        const string rfcSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        var t59 = DateTimeOffset.FromUnixTimeSeconds(59);
        Assert.Equal("287082", TotpService.ComputeCode(rfcSecret, t59));
        Assert.True(TotpService.VerifyCode(rfcSecret, "287082", t59, allowedDriftSteps: 0));

        // Random secret roundtrip & otpauth URI
        string secret = TotpService.GenerateSecretBase32();
        Assert.True(secret.Length >= 16);
        string uri = TotpService.BuildOtpAuthUri("jan.kowalski@zsa.edu.pl", secret, "ZSA_OS");
        Assert.StartsWith("otpauth://totp/", uri);
        Assert.Contains($"secret={secret}", uri);

        var baseTime = new DateTimeOffset(2026, 11, 30, 12, 0, 15, TimeSpan.Zero);
        string currentCode = TotpService.ComputeCode(secret, baseTime);
        string prevCode = TotpService.ComputeCode(secret, baseTime.AddSeconds(-30));
        string nextCode = TotpService.ComputeCode(secret, baseTime.AddSeconds(30));
        string tooOldCode = TotpService.ComputeCode(secret, baseTime.AddSeconds(-90));

        // Exact & +/- 1 step drift accepted
        Assert.True(TotpService.VerifyCode(secret, currentCode, baseTime, allowedDriftSteps: 1));
        Assert.True(TotpService.VerifyCode(secret, prevCode, baseTime, allowedDriftSteps: 1));
        Assert.True(TotpService.VerifyCode(secret, nextCode, baseTime, allowedDriftSteps: 1));

        // Out-of-window and wrong codes rejected
        if (tooOldCode != currentCode && tooOldCode != prevCode && tooOldCode != nextCode)
        {
            Assert.False(TotpService.VerifyCode(secret, tooOldCode, baseTime, allowedDriftSteps: 1));
        }
        string wrongCode = currentCode == "000000" ? "999999" : "000000";
        Assert.False(TotpService.VerifyCode(secret, wrongCode, baseTime, allowedDriftSteps: 0));
        Assert.False(TotpService.VerifyCode(secret, "123", baseTime, allowedDriftSteps: 1));

        // Recovery codes generation, hashing & verification
        var recoveryCodes = TotpService.GenerateRecoveryCodes(6);
        Assert.Equal(6, recoveryCodes.Count);
        var hashes = recoveryCodes.Select(TotpService.HashRecoveryCode).ToList();
        Assert.True(TotpService.VerifyRecoveryCode(recoveryCodes[0], hashes[0]));
        Assert.True(TotpService.VerifyRecoveryCode(recoveryCodes[2].ToLowerInvariant(), hashes, out var matchedHash));
        Assert.Equal(hashes[2], matchedHash);
        Assert.False(TotpService.VerifyRecoveryCode("XXXX-YYYY", hashes, out _));

        // Windows DPAPI roundtrip
        string protectedBlob = TotpService.ProtectLocalSecret(secret);
        Assert.False(string.IsNullOrWhiteSpace(protectedBlob));
        Assert.NotEqual(secret, protectedBlob);
        Assert.Equal(secret, TotpService.UnprotectLocalSecret(protectedBlob));
    }

    [Theory]
    [InlineData("9.0.0", "8.0.0", 1)]
    [InlineData("v9.1.0", "9.0.9", 1)]
    [InlineData("9.0.1", "9.0.0", 1)]
    [InlineData("9.0.0", "9.0.0", 0)]
    [InlineData("v9.0.0", "9.0", 0)]
    [InlineData("8.9.9", "9.0.0", -1)]
    [InlineData("9.0.0", "9.0.0-beta.1", 1)]
    [InlineData("9.0.0-alpha.1", "9.0.0", -1)]
    [InlineData("9.0.0-beta.2", "9.0.0-beta.1", 1)]
    public void OtaUpdateService_CompareSemVer_OrdersVersionsCorrectly(string a, string b, int expectedSign)
    {
        int cmp = OtaUpdateService.CompareSemVer(a, b);
        Assert.Equal(expectedSign, Math.Sign(cmp));
    }

    [Fact]
    public void AdminSignedGrant_VerifyAndApply_EnforcesSignatureDeviceAndReplayProtection()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string pubPem = ecdsa.ExportSubjectPublicKeyInfoPem();
        const string deviceId = "ZSA-LAB-606-PC04";
        var now = DateTimeOffset.UtcNow;

        // 1. Valid ECDSA-signed coins grant succeeds
        var validCoinsGrant = new AdminSignedGrant
        {
            GrantId = "GRANT-V9-COINS-001",
            TargetDeviceId = deviceId,
            GrantType = "coins",
            Amount = 250,
            DurationMinutes = 0,
            IssuedAtUtc = now,
            ExpiresAtUtc = now.AddHours(2),
            Reason = "Nagroda konkursowa INF.04"
        };
        validCoinsGrant.Signature = LicenseService.SignAdminGrantWithEcdsa(validCoinsGrant, ecdsa);

        var verifyOk = LicenseService.VerifyAdminGrantSignature(validCoinsGrant, deviceId, pubPem, now);
        Assert.True(verifyOk.IsValid, verifyOk.Message);

        int coinsBefore = _economy.GetSnapshot().Coins;
        var applyOk = _economy.ApplySignedAdminGrant(validCoinsGrant, deviceId, pubPem);
        Assert.True(applyOk.Success, applyOk.Message);
        Assert.Equal(coinsBefore + 250, _economy.GetSnapshot().Coins);

        // 2. Replay of the same grantId is rejected
        var replayRes = _economy.ApplySignedAdminGrant(validCoinsGrant, deviceId, pubPem);
        Assert.False(replayRes.Success);
        Assert.Equal(coinsBefore + 250, _economy.GetSnapshot().Coins);

        // 3. Tampered grant amount is rejected
        var tamperedGrant = new AdminSignedGrant
        {
            GrantId = "GRANT-V9-COINS-002",
            TargetDeviceId = deviceId,
            GrantType = "coins",
            Amount = 100,
            DurationMinutes = 0,
            IssuedAtUtc = now,
            ExpiresAtUtc = now.AddHours(2),
            Reason = "Original"
        };
        tamperedGrant.Signature = LicenseService.SignAdminGrantWithEcdsa(tamperedGrant, ecdsa);
        tamperedGrant.Amount = 999999; // tamper after signing

        Assert.False(LicenseService.VerifyAdminGrantSignature(tamperedGrant, deviceId, pubPem, now).IsValid);
        var applyTampered = _economy.ApplySignedAdminGrant(tamperedGrant, deviceId, pubPem);
        Assert.False(applyTampered.Success);

        // 4. Wrong deviceId is rejected
        var wrongDeviceGrant = new AdminSignedGrant
        {
            GrantId = "GRANT-V9-ULTRA-003",
            TargetDeviceId = "OTHER-PC-999",
            GrantType = "ultra",
            Amount = 0,
            DurationMinutes = 60,
            IssuedAtUtc = now,
            ExpiresAtUtc = now.AddHours(2),
            Reason = "Targeted"
        };
        wrongDeviceGrant.Signature = LicenseService.SignAdminGrantWithEcdsa(wrongDeviceGrant, ecdsa);

        Assert.False(LicenseService.VerifyAdminGrantSignature(wrongDeviceGrant, deviceId, pubPem, now).IsValid);
        Assert.False(_economy.ApplySignedAdminGrant(wrongDeviceGrant, deviceId, pubPem).Success);
        Assert.False(_economy.GetSnapshot().IsUltra);

        // 5. Wildcard "ALL" grant succeeds for any device
        var allGrant = new AdminSignedGrant
        {
            GrantId = "GRANT-V9-ULTRA-ALL-004",
            TargetDeviceId = "ALL",
            GrantType = "ultra",
            Amount = 0,
            DurationMinutes = 90,
            IssuedAtUtc = now,
            ExpiresAtUtc = now.AddHours(2),
            Reason = "Dzień Otwarty ZSA"
        };
        allGrant.Signature = LicenseService.SignAdminGrantWithEcdsa(allGrant, ecdsa);

        Assert.True(_economy.ApplySignedAdminGrant(allGrant, deviceId, pubPem).Success);
        Assert.True(_economy.GetSnapshot().IsUltra);
    }

    [Fact]
    public void EconomyService_AdminSession_IsRamOnly_NeverPersisted_AndRevokesImmediately()
    {
        Assert.False(_economy.IsUltra());
        Assert.False(_economy.GetSnapshot().IsUltra);

        // Activate ephemeral RAM-only Admin Session
        var expiresAt = DateTimeOffset.Now.AddMinutes(30);
        _economy.ActivateAdminSession(expiresAt);

        Assert.True(_economy.IsAdminSessionActive);
        Assert.True(_economy.IsUltra());
        var elevatedSnap = _economy.GetSnapshot();
        Assert.True(elevatedSnap.IsUltra);
        Assert.True(elevatedSnap.IsPremium);

        // Trigger a normal state save while admin session is active — must NOT persist ULTRA to disk
        _economy.SetProfileAvatar("data:image/png;base64,iVBORw0KGgo=");

        // Load a brand-new EconomyService instance from the exact same state.json file
        var reloadedEconomy = new EconomyService(new StateStore(_statePath));
        Assert.False(reloadedEconomy.IsAdminSessionActive);
        Assert.False(reloadedEconomy.IsUltra());
        Assert.False(reloadedEconomy.GetSnapshot().IsUltra);
        Assert.False(reloadedEconomy.GetSnapshot().IsPremium);

        // Revoking admin session immediately reverts elevation in memory
        _economy.RevokeAdminSession();
        Assert.False(_economy.IsAdminSessionActive);
        Assert.False(_economy.IsUltra());
        Assert.False(_economy.GetSnapshot().IsUltra);
    }

    [Fact]
    public void EconomyService_StudentSession_ProfileAvatar_TwoFactor_AndTeacherExemption()
    {
        var schedule = SchoolScheduleData.GetDemoWeeklySchedule();
        var terminarz = SchoolScheduleData.GetDemoTerminarz(new DateTime(2026, 11, 30));

        // Connect student & verify 40-min session refresh
        _economy.ConnectLibrus("4D AT", "Jan Kowalski", schedule, terminarz);
        var exp = _economy.RefreshStudentSession();
        Assert.InRange((exp - DateTimeOffset.Now).TotalMinutes, 39, 41);
        Assert.False(_economy.IsStudentSessionExpired());

        // Set profile avatar & 2FA flag
        const string avatarData = "data:image/png;base64,AAAA";
        _economy.SetProfileAvatar(avatarData);
        _economy.SetAccountTwoFactorEnabled(true);
        _economy.ActivateSubscription("ultra", "stripe");

        var activeSnap = _economy.GetSnapshot();
        Assert.Equal(avatarData, activeSnap.ProfileAvatarDataUrl);
        Assert.True(activeSnap.AccountTwoFactorEnabled);
        Assert.True(activeSnap.IsUltra);
        Assert.True(activeSnap.Librus.IsConnected);

        // GrantTeacherExemption & HasActiveTeacherExemption
        Assert.False(_economy.HasActiveTeacherExemption());
        var teacherExp = _economy.GrantTeacherExemption(45, "veyon");
        Assert.InRange((teacherExp - DateTimeOffset.Now).TotalMinutes, 44, 46);
        Assert.True(_economy.HasActiveTeacherExemption());

        // LogoutStudentSessionToGuest reverts workstation to clean Free guest state
        _economy.LogoutStudentSessionToGuest();
        var guestSnap = _economy.GetSnapshot();
        Assert.False(guestSnap.Librus.IsConnected);
        Assert.False(guestSnap.IsUltra);
        Assert.False(guestSnap.IsPremium);
        Assert.Equal("free", guestSnap.Subscription.PlanId);
        Assert.Equal(string.Empty, guestSnap.ProfileAvatarDataUrl);
        Assert.False(guestSnap.AccountTwoFactorEnabled);
        Assert.Null(guestSnap.AccountSessionExpiresAt);
    }

    [Theory]
    [InlineData("taskmgr", "Menedżer zadań")]
    [InlineData("taskmgr.exe", "")]
    [InlineData("processhacker", "Process Hacker 2")]
    [InlineData("dnspy", "dnSpy v6.1.8")]
    [InlineData("revouninstaller", "Revo Uninstaller Pro")]
    public void GuardianRules_BlocksBypassToolsOnFreeAndMonthly_AndExemptsOnlyUltra(string proc, string title)
    {
        var settings = new ZsaSettings();

        // Free -> blocked as BYPASS_TOOL
        var freeMatch = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: false, hasAiPass: false, hasGamesPass: false, isUltra: false);
        Assert.NotNull(freeMatch);
        Assert.Equal("BYPASS_TOOL", freeMatch!.ViolationType);

        // Monthly / Annual Premium (isPremium = true, isUltra = false) -> STILL blocked as BYPASS_TOOL
        var monthlyMatch = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: true, hasAiPass: true, hasGamesPass: true, isUltra: false);
        Assert.NotNull(monthlyMatch);
        Assert.Equal("BYPASS_TOOL", monthlyMatch!.ViolationType);

        // ULTRA (isUltra = true) -> strictly exempt!
        var ultraMatch = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: true, hasAiPass: true, hasGamesPass: true, isUltra: true);
        Assert.Null(ultraMatch);
    }
}
