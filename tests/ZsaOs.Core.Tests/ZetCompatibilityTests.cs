using Xunit;
using System.Text;
using ZsaOs.Zet.Services;

namespace ZsaOs.Core.Tests;

public sealed class ZetCompatibilityTests
{
    // PBKDF2 / AES-GCM vector produced by the mobile WebCrypto implementation.
    private const string WebCryptoPayload = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaG56nZ1/wzQoHcRu2780UcdcfqckU7t15CYELIjpLgUTB6NM=";

    [Fact]
    public void StandaloneHistorySurvivesItsLegacyDirectoryGoingOffline()
    {
        var fixture = Directory.CreateTempSubdirectory("zet-profile-");
        try
        {
            var legacy = fixture.CreateSubdirectory("ZSA_OS");
            var oldProfile = Path.Combine(legacy.FullName, "zsend_local.json");
            File.WriteAllText(oldProfile, """{"history":[{"id":"previous-transfer","fileName":"sala.txt"}]}""");
            var first = new ZSendSubscriptionService(fixture.FullName);
            Assert.Equal("previous-transfer", Assert.Single(first.GetHistory()).Id);
            File.WriteAllText(oldProfile, """{"history":[]}""");
            Assert.Single(new ZSendSubscriptionService(fixture.FullName).GetHistory());
            File.Delete(oldProfile);
            Assert.Equal("sala.txt", Assert.Single(new ZSendSubscriptionService(fixture.FullName).GetHistory()).FileName);
        }
        finally { fixture.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("ZSA1")]
    [InlineData("ZSND\u0001")]
    [InlineData("")]
    public void ReadsCurrentAndLegacyEnvelopes(string prefix)
    {
        byte[] file = [.. Encoding.ASCII.GetBytes(prefix), .. Convert.FromBase64String(WebCryptoPayload)];
        Assert.Equal("ZET · wiadomość", Encoding.UTF8.GetString(ZSendCryptoService.Decrypt(file, "Łomża")));
    }

    [Fact]
    public void NewDesktopFilesUseTheMobileHeader()
    {
        var file = ZSendCryptoService.Encrypt("plik"u8.ToArray(), "hasło");
        Assert.True(file.AsSpan().StartsWith("ZSA1"u8));
        Assert.Equal("plik", Encoding.UTF8.GetString(ZSendCryptoService.Decrypt(file, "hasło")));
    }
}
