using System.Net;
using System.Text;
using Xunit;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;

namespace ZsaOs.Core.Tests;

public sealed class V912ReliabilityTests
{
    private const string SampleSha256Upper = "640E2AC1C1FC98CA60EAFA7439D09814E54B045998088FF0020D96FAB0E4660B";
    private const string SampleSha256Lower = "640e2ac1c1fc98ca60eafa7439d09814e54b045998088ff0020d96fab0e4660b";

    [Fact]
    public void VersionInfo_And_OtaUserAgent_AreV930_Build9300()
    {
        Assert.Equal("9.3.0", ZsaVersionInfo.AppVersion);
        Assert.Equal("ZSA OS 9.3.0", ZsaVersionInfo.DisplayVersion);
        Assert.Equal(9300, ZsaVersionInfo.BuildNumber);
        Assert.Equal("ZSA-OS-Updater/9.3.0", OtaUpdateService.UpdaterUserAgent);
    }

    [Fact]
    public async Task OtaUpdateService_CdnFirstVersionJson_ParsesHighlightsSha256DownloadUrl_AndSkipsGitHubApi()
    {
        var recordedRequests = new List<(Uri Uri, bool NoCache, string UserAgent)>();
        const string manifestJson = $$"""
        {
            "version": "9.1.2",
            "tag": "v9.1.2",
            "buildNumber": 9120,
            "releasedAtUtc": "2026-12-02T20:15:00Z",
            "title": "ZSA OS 9.1.2 — Auto-Update i ZSA Guardian",
            "downloadUrl": "https://github.com/zsa-team/ZSA-OS/releases/download/v9.1.2/ZSA_OS_Release.zip",
            "sha256": "{{SampleSha256Upper}}",
            "highlights": [
                "CDN-first version.json bez limitów GitHub API",
                "Naprawiono zamykanie desktopowych aplikacji AI",
                "Dodano ZAS, ZET i ZTV do białej listy ZSA Guardian"
            ]
        }
        """;

        using var handler = new StubHttpMessageHandler(req =>
        {
            recordedRequests.Add((
                req.RequestUri!,
                req.Headers.CacheControl?.NoCache == true,
                req.Headers.UserAgent.ToString()));

            if (req.RequestUri!.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) &&
                req.RequestUri.AbsolutePath.Equals("/zsa-team/ZSA-OS/releases/latest/download/version.json", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(manifestJson, Encoding.UTF8, "application/json")
                };
            }

            throw new InvalidOperationException($"Unexpected fallback call to {req.RequestUri}");
        });

        using var http = new HttpClient(handler);
        var service = new OtaUpdateService(http);

        var info = await service.CheckForUpdateAsync("zsa-team/ZSA-OS", "9.1.1");

        Assert.Single(recordedRequests);
        Assert.Contains("?t=", recordedRequests[0].Uri.Query);
        Assert.True(recordedRequests[0].NoCache);
        Assert.Contains(OtaUpdateService.UpdaterUserAgent, recordedRequests[0].UserAgent);

        Assert.True(info.UpdateAvailable);
        Assert.Equal("9.1.1", info.CurrentVersion);
        Assert.Equal("9.1.2", info.LatestVersion);
        Assert.Equal("https://github.com/zsa-team/ZSA-OS/releases/download/v9.1.2/ZSA_OS_Release.zip", info.DownloadUrl);
        Assert.Equal("ZSA_OS_Release.zip", info.AssetFileName);
        Assert.Equal(SampleSha256Lower, info.ExpectedSha256);
        Assert.Equal("ZSA OS 9.1.2 — Auto-Update i ZSA Guardian", info.ReleaseName);
        Assert.Equal(
            "CDN-first version.json bez limitów GitHub API\nNaprawiono zamykanie desktopowych aplikacji AI\nDodano ZAS, ZET i ZTV do białej listy ZSA Guardian",
            info.ReleaseNotes);
        Assert.Equal("https://github.com/zsa-team/ZSA-OS/releases/tag/v9.1.2", info.ReleasePageUrl);
        Assert.Equal(DateTimeOffset.Parse("2026-12-02T20:15:00Z"), info.PublishedAtUtc);
        Assert.Equal(string.Empty, info.ErrorMessage);

        // Same version -> UpdateAvailable must be false
        var upToDate = await service.CheckForUpdateAsync("zsa-team/ZSA-OS", "9.1.2");
        Assert.False(upToDate.UpdateAvailable);
        Assert.Equal("9.1.2", upToDate.LatestVersion);
    }

    [Fact]
    public async Task OtaUpdateService_ApiFallback_SelectsZsaOsReleaseZip_EvenWhenCompanionZipsAppearEarlier()
    {
        var requestedUrls = new List<string>();
        const string apiJson = $$"""
        {
            "tag_name": "v9.1.2",
            "name": "ZSA OS 9.1.2",
            "body": "Opis wydania z GitHub API",
            "html_url": "https://github.com/zsa-team/ZSA-OS/releases/tag/v9.1.2",
            "published_at": "2026-12-02T20:30:00Z",
            "assets": [
                {
                    "name": "ZAS_Release.zip",
                    "browser_download_url": "https://github.com/zsa-team/ZSA-OS/releases/download/v9.1.2/ZAS_Release.zip",
                    "size": 12000000,
                    "digest": "sha256:1111111111111111111111111111111111111111111111111111111111111111"
                },
                {
                    "name": "ZET_Release.zip",
                    "browser_download_url": "https://github.com/zsa-team/ZSA-OS/releases/download/v9.1.2/ZET_Release.zip",
                    "size": 11000000,
                    "digest": "sha256:2222222222222222222222222222222222222222222222222222222222222222"
                },
                {
                    "name": "ZSA_OS_9.1.2_win-x64.zip",
                    "browser_download_url": "https://github.com/zsa-team/ZSA-OS/releases/download/v9.1.2/ZSA_OS_9.1.2_win-x64.zip",
                    "size": 95000000,
                    "digest": "sha256:3333333333333333333333333333333333333333333333333333333333333333"
                },
                {
                    "name": "ZTV_Release.zip",
                    "browser_download_url": "https://github.com/zsa-team/ZSA-OS/releases/download/v9.1.2/ZTV_Release.zip",
                    "size": 10000000,
                    "digest": "sha256:4444444444444444444444444444444444444444444444444444444444444444"
                },
                {
                    "name": "ZSA_OS_Release.zip",
                    "browser_download_url": "https://github.com/zsa-team/ZSA-OS/releases/download/v9.1.2/ZSA_OS_Release.zip",
                    "size": 48500000,
                    "digest": "sha256:{{SampleSha256Lower}}"
                }
            ]
        }
        """;

        using var handler = new StubHttpMessageHandler(req =>
        {
            requestedUrls.Add(req.RequestUri!.ToString());

            if (req.RequestUri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            if (req.RequestUri.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(apiJson, Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var service = new OtaUpdateService(http);

        var info = await service.CheckForUpdateAsync("zsa-team/ZSA-OS", "9.1.1");

        Assert.Equal(2, requestedUrls.Count);
        Assert.Contains("releases/latest/download/version.json", requestedUrls[0]);
        Assert.Equal("https://api.github.com/repos/zsa-team/ZSA-OS/releases/latest", requestedUrls[1]);

        Assert.True(info.UpdateAvailable);
        Assert.Equal("9.1.2", info.LatestVersion);
        Assert.Equal("ZSA_OS_Release.zip", info.AssetFileName);
        Assert.Equal("https://github.com/zsa-team/ZSA-OS/releases/download/v9.1.2/ZSA_OS_Release.zip", info.DownloadUrl);
        Assert.Equal(SampleSha256Lower, info.ExpectedSha256);
        Assert.Equal(48500000, info.AssetSizeBytes);
        Assert.Equal(string.Empty, info.ErrorMessage);
    }

    [Fact]
    public async Task OtaUpdateService_ApiFallback_PrefersNonWinX64ZsaOsZip_AndRejectsCompanionOnlyAssets()
    {
        const string nonWinX64ApiJson = """
        {
            "tag_name": "v9.1.2",
            "name": "ZSA OS 9.1.2",
            "assets": [
                { "name": "ZAS_Release.zip", "browser_download_url": "https://example.invalid/ZAS_Release.zip", "size": 100 },
                { "name": "ZSA_OS_9.1.2_win-x64.zip", "browser_download_url": "https://example.invalid/ZSA_OS_9.1.2_win-x64.zip", "size": 200 },
                { "name": "ZSA_OS_9.1.2.zip", "browser_download_url": "https://example.invalid/ZSA_OS_9.1.2.zip", "size": 300 }
            ]
        }
        """;

        using var handler1 = new StubHttpMessageHandler(req =>
            req.RequestUri!.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(nonWinX64ApiJson, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        using var http1 = new HttpClient(handler1);
        var info1 = await new OtaUpdateService(http1).CheckForUpdateAsync("zsa-team/ZSA-OS", "9.1.1");
        Assert.Equal("ZSA_OS_9.1.2.zip", info1.AssetFileName);
        Assert.Equal("https://example.invalid/ZSA_OS_9.1.2.zip", info1.DownloadUrl);

        const string companionOnlyApiJson = """
        {
            "tag_name": "v9.1.2",
            "name": "ZSA OS 9.1.2",
            "assets": [
                { "name": "ZAS_Release.zip", "browser_download_url": "https://example.invalid/ZAS_Release.zip", "size": 100 },
                { "name": "ZET_Release.zip", "browser_download_url": "https://example.invalid/ZET_Release.zip", "size": 100 },
                { "name": "ZTV_Release.zip", "browser_download_url": "https://example.invalid/ZTV_Release.zip", "size": 100 }
            ]
        }
        """;

        using var handler2 = new StubHttpMessageHandler(req =>
            req.RequestUri!.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(companionOnlyApiJson, Encoding.UTF8, "application/json") }
                : new HttpResponseMessage(HttpStatusCode.NotFound));

        using var http2 = new HttpClient(handler2);
        var info2 = await new OtaUpdateService(http2).CheckForUpdateAsync("zsa-team/ZSA-OS", "9.1.1");
        Assert.Equal(string.Empty, info2.DownloadUrl);
    }

    [Theory]
    [InlineData("zas", "ZAS — Asystent AI")]
    [InlineData("ZAS.exe", "ZAS — Asystent AI (ChatGPT / Claude)")]
    [InlineData("zsaos.zas", "ZAS — Asystent AI")]
    [InlineData("zet", "ZET — Transfer Plików ZSA")]
    [InlineData("ZET.exe", "ZET")]
    [InlineData("zsaos.zet", "ZET")]
    [InlineData("ztv", "ZSA 24 TV — Na żywo")]
    [InlineData("ZTV.exe", "ZTV")]
    [InlineData("zsaos.ztv", "ZTV")]
    public void GuardianRules_WhitelistsOwnZsaStoreApps(string processName, string windowTitle)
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

    [Theory]
    [InlineData("ChatGPT", "ChatGPT")]
    [InlineData("ChatGPT.exe", "")]
    [InlineData("Claude", "Claude")]
    [InlineData("Claude.exe", "Claude — Desktop")]
    [InlineData("Cursor", "Cursor")]
    [InlineData("Perplexity", "Perplexity AI")]
    public void GuardianRules_FlagsDesktopAiApps_AsNonBrowserAiViolations(string processName, string windowTitle)
    {
        var settings = new ZsaSettings();
        var match = GuardianRules.EvaluateWindow(
            processName,
            windowTitle,
            settings,
            isPremium: false,
            hasAiPass: false,
            hasGamesPass: false);

        Assert.NotNull(match);
        Assert.Equal("AI", match!.ViolationType);
        Assert.False(match.IsBrowserWindow);

        // AI Pass and Premium exempt desktop AI apps
        Assert.Null(GuardianRules.EvaluateWindow(processName, windowTitle, settings, isPremium: false, hasAiPass: true, hasGamesPass: false));
        Assert.Null(GuardianRules.EvaluateWindow(processName, windowTitle, settings, isPremium: true, hasAiPass: false, hasGamesPass: false));
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_responder(request));
        }
    }
}
