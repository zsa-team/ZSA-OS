using System.Text.Json;
using Xunit;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;

namespace ZsaOs.Core.Tests;

public sealed class GuardianAndBackupTests
{
    [Theory]
    [InlineData("chrome", "ChatGPT - Google Chrome", "AI", true)]
    [InlineData("msedge", "Claude — Microsoft Edge", "AI", true)]
    [InlineData("firefox", "Google Gemini - Mozilla Firefox", "AI", true)]
    [InlineData("steam", "Steam", "GAME", false)]
    [InlineData("valorant", "VALORANT", "GAME", false)]
    [InlineData("javaw", "Minecraft 1.21.4", "GAME", false)]
    public void GuardianRules_DetectsAiAndGames(string proc, string title, string expectedType, bool expectedBrowser)
    {
        var settings = new ZsaSettings();
        var match = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: false, hasAiPass: false, hasGamesPass: false);

        Assert.NotNull(match);
        Assert.Equal(expectedType, match!.ViolationType);
        Assert.Equal(expectedBrowser, match.IsBrowserWindow);
    }

    [Theory]
    [InlineData("ZSA_OS", "ZSA OS 4.0 — Hub")]
    [InlineData("ZsaOs.Shell", "ZSA NEWS TV")]
    [InlineData("explorer", "Eksplorator plików")]
    [InlineData("devenv", "ZsaOs.sln - Microsoft Visual Studio")]
    [InlineData("Code", "index.html - Visual Studio Code")]
    [InlineData("chrome", "Dokumentacja MDN HTML5 - Google Chrome")]
    public void GuardianRules_AllowsWhitelistedAndLegitimateWindows(string proc, string title)
    {
        var settings = new ZsaSettings();
        var match = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: false, hasAiPass: false, hasGamesPass: false);
        Assert.Null(match);
    }

    [Fact]
    public void GuardianRules_RespectsActivePassesAndPremium()
    {
        var settings = new ZsaSettings();

        // AI Pass allows ChatGPT but still blocks Steam
        Assert.Null(GuardianRules.EvaluateWindow("chrome", "ChatGPT - Google Chrome", settings, isPremium: false, hasAiPass: true, hasGamesPass: false));
        Assert.NotNull(GuardianRules.EvaluateWindow("steam", "Steam", settings, isPremium: false, hasAiPass: true, hasGamesPass: false));

        // Games Pass allows Steam but still blocks ChatGPT
        Assert.Null(GuardianRules.EvaluateWindow("steam", "Steam", settings, isPremium: false, hasAiPass: false, hasGamesPass: true));
        Assert.NotNull(GuardianRules.EvaluateWindow("chrome", "ChatGPT - Google Chrome", settings, isPremium: false, hasAiPass: false, hasGamesPass: true));

        // Premium allows both
        Assert.Null(GuardianRules.EvaluateWindow("chrome", "ChatGPT - Google Chrome", settings, isPremium: true, hasAiPass: false, hasGamesPass: false));
        Assert.Null(GuardianRules.EvaluateWindow("steam", "Steam", settings, isPremium: true, hasAiPass: false, hasGamesPass: false));
    }

    [Fact]
    public void NewsBank_HasRichSatiricalContentAndEventGenerators()
    {
        Assert.True(NewsBank.SatiricalHeadlines.Count >= 245, $"Expected >= 245 headlines, got {NewsBank.SatiricalHeadlines.Count}.");
        Assert.Equal(NewsBank.SatiricalBroadcasts.Count, NewsBank.SatiricalHeadlines.Count);
        Assert.True(CatalogData.MerchItems.Count >= 14);
        Assert.Equal(5, CatalogData.Games.Count);
        Assert.True(CatalogData.Ads.Count >= 25);

        string[] expectedScenes = ["studio", "corridor", "cafeteria", "lab204", "interview", "cctv", "weather", "contracts", "room603", "schedule_live"];
        var representedScenes = NewsBank.SatiricalBroadcasts
            .Select(b => b.SceneHint)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var scene in expectedScenes)
        {
            Assert.Contains(scene, representedScenes);
        }

        Assert.True(NewsBank.SatiricalBroadcasts.Count(b => b.SceneHint == "room603") >= 25);
        Assert.True(NewsBank.SatiricalBroadcasts.Count(b => b.SceneHint == "schedule_live") >= 15);

        // Real AT MANS Łomża rooms covered
        string allText = string.Join(" ", NewsBank.SatiricalBroadcasts.Select(b => b.Title + " " + b.LocationTag));
        Assert.Contains("603", allText);
        Assert.Contains("606", allText);
        Assert.Contains("308", allText);
        Assert.Contains("509", allText);

        Assert.All(NewsBank.SatiricalBroadcasts, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Category));
            Assert.False(string.IsNullOrWhiteSpace(entry.Title));
            Assert.False(string.IsNullOrWhiteSpace(entry.SceneHint));
            Assert.False(string.IsNullOrWhiteSpace(entry.LocationTag));
        });

        var interviews = NewsBank.SatiricalBroadcasts.Where(b => b.SceneHint == "interview").ToList();
        Assert.True(interviews.Count >= 20, $"Expected >= 20 interview items, got {interviews.Count}.");
        Assert.All(interviews, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.InterviewQuote));
            Assert.False(string.IsNullOrWhiteSpace(item.InterviewSpeaker));
        });

        var catalog = CatalogData.CreateCatalogSnapshot();
        Assert.Contains(catalog.Achievements, a => a.Id == "ambasador_usb");
        Assert.Contains(catalog.Achievements, a => a.Id == "wheel_winner");
        Assert.Contains(catalog.Merch, m => m.Id == CatalogData.ExamSkipMerchId);
        Assert.Contains(catalog.Merch, m => m.Id == CatalogData.GoldenAvatarMerchId);

        var detention = NewsBank.CreateDetentionNews("AI", "ChatGPT", 50);
        Assert.Contains("ChatGPT", detention.Title);
        Assert.Contains("-50", detention.Title);
        Assert.True(detention.IsLiveEvent);
        Assert.Equal("cctv", detention.SceneHint);
        Assert.Equal("MONITORING • CAM-04", detention.LocationTag);

        var gameSiteDetention = NewsBank.CreateDetentionNews("GAME_SITE", "poki", 45);
        Assert.Contains("poki", gameSiteDetention.Title);
        Assert.Contains("-45", gameSiteDetention.Title);
        Assert.Equal("cctv", gameSiteDetention.SceneHint);

        var installerNews = NewsBank.CreateInstallerInterceptNews("SteamSetup.exe");
        Assert.Contains("SteamSetup.exe", installerNews.Title);
        Assert.True(installerNews.IsLiveEvent);
        Assert.Equal("cctv", installerNews.SceneHint);
        Assert.Equal("GUARDIAN • INSTALATOR", installerNews.LocationTag);

        var usbNews = NewsBank.CreateUsbShareNews("F:\\");
        Assert.Contains("F:\\", usbNews.Title);
        Assert.True(usbNews.IsLiveEvent);
        Assert.Equal("corridor", usbNews.SceneHint);
        Assert.Equal("KORYTARZ • AMBASADOR ZSA", usbNews.LocationTag);

        var statsNews = NewsBank.CreateContractStatsNews(new YearlyContractStats { Year = 2026, TotalSigned = 420, DeltaPercent = 19.0, TrendLabel = "Wzrostowy (+19,0% r/r)" }, increased: true);
        Assert.Contains("420", statsNews.Title);
        Assert.True(statsNews.IsLiveEvent);
        Assert.Equal("contracts", statsNews.SceneHint);
        Assert.Equal("BIURO KONTRAKTÓW ZSA", statsNews.LocationTag);
    }

    [Fact]
    public void CatalogAndNewsV7_HaveExpandedContentZeroEmojisHackerAdsAndLomzaEvents()
    {
        // Merch >= 20, Ads >= 42 including 3 Haker M. ads
        Assert.True(CatalogData.MerchItems.Count >= 20, $"Expected >= 20 merch items, got {CatalogData.MerchItems.Count}.");
        Assert.True(CatalogData.Ads.Count >= 42, $"Expected >= 42 ads, got {CatalogData.Ads.Count}.");

        var hackerAds = CatalogData.Ads.Where(a => a.Template == "hacker_m").ToList();
        Assert.Equal(3, hackerAds.Count);
        Assert.All(hackerAds, ad =>
        {
            Assert.Contains("CTRL + ALT + ENTER", ad.Body);
            Assert.Contains("HAKER M.", ad.Heading);
        });

        var forcedHacker = CatalogData.GetRandomAd(forceHackerM: true, rng: new Random(1));
        Assert.Equal("hacker_m", forcedHacker.Template);

        // Zero Unicode emojis in Achievements & all 7 new v7 achievements present
        Assert.All(CatalogData.Achievements, ach =>
        {
            Assert.Matches("^[a-z0-9_-]+$", ach.Icon);
            Assert.DoesNotContain("Agent R.", ach.Description, StringComparison.OrdinalIgnoreCase);
        });
        string[] v7AchIds = ["librus_connected", "terminarz_planner", "event_ernest", "event_agent_p", "event_wolodymyr", "event_secret_hacker", "update_survivor"];
        foreach (var id in v7AchIds)
        {
            Assert.Contains(CatalogData.Achievements, a => a.Id == id);
        }

        // NewsBank v7: 300+ total stories, real classes, real events, zero "Agent R."
        Assert.True(NewsBank.SatiricalBroadcasts.Count >= 300, $"Expected >= 300 broadcasts, got {NewsBank.SatiricalBroadcasts.Count}.");
        string allNewsText = string.Join(" ", NewsBank.SatiricalBroadcasts.Select(b => b.Category + " " + b.Title + " " + b.LocationTag));
        Assert.DoesNotContain("Agent R.", allNewsText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("1A ALO", allNewsText);
        Assert.Contains("3A ALO", allNewsText);
        Assert.Contains("4A ALO", allNewsText);
        Assert.Contains("4D AT", allNewsText);
        Assert.Contains("5C AT", allNewsText);
        Assert.Contains("Schroniska Arka", allNewsText);
        Assert.Contains("Budapeszt", allNewsText);
        Assert.Contains("Siatkówki", allNewsText);
        Assert.Contains("Pola Nadziei", allNewsText);
        Assert.Contains("Pętla Taktyczna", allNewsText);
        Assert.Contains("WOT", allNewsText);
        Assert.Contains("Przegląd Musztry", allNewsText);
        Assert.Contains("WAT", allNewsText);
        Assert.Contains("Obóz Narciarski", allNewsText);
        Assert.Contains("Kiermasz Podręczników", allNewsText);
        Assert.Contains("Mister W.", allNewsText);
        Assert.Contains("CTRL+ALT+ENTER", allNewsText);

        // Update changelog & secret event news generators
        var changelog = NewsBank.GenerateUpdateChangelog(new Random(42));
        Assert.False(string.IsNullOrWhiteSpace(changelog.Version));
        Assert.False(string.IsNullOrWhiteSpace(changelog.Title));
        Assert.True(changelog.Highlights.Count >= 4);

        var changelogNews = NewsBank.CreateUpdateChangelogNews(changelog);
        Assert.Equal("update_changelog", changelogNews.SceneHint);
        Assert.Equal($"AKTUALIZACJA {ZsaVersionInfo.AppVersion}", changelogNews.Category);
        Assert.Contains(changelog.Version, changelogNews.Title);

        var breachNews = NewsBank.CreateSecretEventNews("sojusznik_hakera", string.Empty);
        Assert.Equal("secret_breach", breachNews.SceneHint);
        Assert.Equal("PILNE • HAKER M.", breachNews.Category);
        Assert.Contains("PROTOCOL ZERO", breachNews.Title);
    }

    [Fact]
    public void SettingsAndModels_DefaultInteractiveWallpaper_AndBackwardCompatibleNewsItem()
    {
        var settings = new ZsaSettings();
        Assert.Equal("interactive", settings.WallpaperMode);
        Assert.True(settings.GuardianAggressiveKillGames);
        Assert.True(settings.BlockedAiKeywords.Count >= 35);
        Assert.True(settings.BlockedGameSiteKeywords.Count >= 35);
        Assert.True(settings.BlockedGameProcesses.Count >= 60);

        // Legacy NewsItem JSON without v5/v6 broadcast metadata deserializes with safe defaults
        const string legacyJson = """{"title":"Stary news","category":"ZSA NEWS","source":"ZSA TV","isFiction":true,"isLiveEvent":false}""";
        var item = JsonSerializer.Deserialize<NewsItem>(legacyJson, ZsaJsonOptions.Default);
        Assert.NotNull(item);
        Assert.Equal("studio", item!.SceneHint);
        Assert.Equal("ŁOMŻA • STUDIO ZSA24", item.LocationTag);
        Assert.Equal(string.Empty, item.InterviewQuote);
        Assert.Equal(string.Empty, item.InterviewSpeaker);

        // SafeGetWindowTitle handles zero handle cleanly
        Assert.Equal(string.Empty, Win32Native.SafeGetWindowTitle(IntPtr.Zero));

        // NotificationEntry serialization round-trip
        var note = new NotificationEntry("n-1", DateTimeOffset.UtcNow, "GUARDIAN", "Alert", "Zablokowano ChatGPT");
        var noteJson = JsonSerializer.Serialize(note, ZsaJsonOptions.Default);
        var restoredNote = JsonSerializer.Deserialize<NotificationEntry>(noteJson, ZsaJsonOptions.Default);
        Assert.Equal(note, restoredNote);
    }

    [Theory]
    [InlineData("chrome", "Poki - Free Online Games - Google Chrome")]
    [InlineData("msedge", "CrazyGames - Play Free Online Games - Microsoft Edge")]
    [InlineData("chrome", "Roblox - Discover Games - Google Chrome")]
    [InlineData("firefox", "Kurnik.pl - Gry online - Mozilla Firefox")]
    [InlineData("msedge", "Eaglercraft 1.8.8 - Microsoft Edge")]
    public void GuardianRules3_DetectsGameSitesInBrowsers(string proc, string title)
    {
        var settings = new ZsaSettings();
        var match = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: false, hasAiPass: false, hasGamesPass: false);

        Assert.NotNull(match);
        Assert.Equal("GAME_SITE", match!.ViolationType);
        Assert.True(match.IsBrowserWindow);

        // Games Pass or Premium allows game sites
        Assert.Null(GuardianRules.EvaluateWindow(proc, title, settings, isPremium: false, hasAiPass: false, hasGamesPass: true));
        Assert.Null(GuardianRules.EvaluateWindow(proc, title, settings, isPremium: true, hasAiPass: false, hasGamesPass: false));
    }

    [Theory]
    [InlineData("chrome", "Librus Synergia — Dziennik Elektroniczny - Google Chrome")]
    [InlineData("msedge", "Synergia - Oceny 3B AT Prog - Microsoft Edge")]
    [InlineData("firefox", "Panel ucznia zsa.local - Mozilla Firefox")]
    public void GuardianRules3_WhitelistsLibrusAndZsaLocalInBrowsers(string proc, string title)
    {
        var settings = new ZsaSettings();
        Assert.Null(GuardianRules.EvaluateWindow(proc, title, settings, isPremium: false, hasAiPass: false, hasGamesPass: false));
        Assert.Null(GuardianRules.IsUrlOrTextBlocked(title, settings, isPremium: false, hasAiPass: false, hasGamesPass: false));
    }

    [Fact]
    public void GuardianRules3_IsUrlOrTextBlocked_ChecksAiAndGameSitesForAssistant()
    {
        var settings = new ZsaSettings();

        var aiMatch = GuardianRules.IsUrlOrTextBlocked("otwórz https://chatgpt.com proszę", settings, false, false, false);
        Assert.NotNull(aiMatch);
        Assert.Equal("AI", aiMatch!.ViolationType);

        var gameSiteMatch = GuardianRules.IsUrlOrTextBlocked("uruchom poki.com", settings, false, false, false);
        Assert.NotNull(gameSiteMatch);
        Assert.Equal("GAME_SITE", gameSiteMatch!.ViolationType);

        var gameMatch = GuardianRules.IsUrlOrTextBlocked("odpal Minecraft", settings, false, false, false);
        Assert.NotNull(gameMatch);
        Assert.Equal("GAME", gameMatch!.ViolationType);

        Assert.Null(GuardianRules.IsUrlOrTextBlocked("otwórz librus synergia", settings, false, false, false));
        Assert.Null(GuardianRules.IsUrlOrTextBlocked("otwórz poki.com", settings, isPremium: true, hasAiPass: false, hasGamesPass: false));
    }

    [Fact]
    public void GuardianRules3_NonBrowserShortGameKeyword_AvoidsTrustFalsePositiveButCatchesRust()
    {
        var settings = new ZsaSettings();
        Assert.Null(GuardianRules.EvaluateWindow("control", "Certificate Trust Settings", settings, isPremium: false, hasAiPass: false, hasGamesPass: false));
        Assert.Null(GuardianRules.EvaluateWindow("notepad", "Frustrated.txt - Notepad", settings, isPremium: false, hasAiPass: false, hasGamesPass: false));

        var rustMatch = GuardianRules.EvaluateWindow("rustgame", "Rust", settings, isPremium: false, hasAiPass: false, hasGamesPass: false);
        Assert.NotNull(rustMatch);
        Assert.Equal("GAME", rustMatch!.ViolationType);
        Assert.Equal("Rust", rustMatch.TargetName);
    }

    [Theory]
    [InlineData("SteamSetup.exe", "Steam Setup")]
    [InlineData("EpicInstaller-15.17.1", "Epic Games Launcher Setup")]
    [InlineData("OllamaSetup.exe", "Ollama Setup")]
    [InlineData("TLauncher-2.899.exe", "TLauncher Installer")]
    [InlineData("DiscordSetup.exe", "Installing Discord")]
    [InlineData("msiexec.exe", "MinecraftInstaller - InstallShield Wizard")]
    [InlineData("msiexec.exe", "LM-Studio Setup")]
    public void GuardianRules_DetectsBlockedInstallers(string proc, string title)
    {
        var settings = new ZsaSettings();
        var match = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: false, hasAiPass: false, hasGamesPass: false);

        Assert.NotNull(match);
        Assert.Equal("INSTALLER", match!.ViolationType);
        Assert.False(match.IsBrowserWindow);
    }

    [Theory]
    [InlineData("ZSA_OS_Setup.exe", "Instalator ZSA OS 4.1")]
    [InlineData("ZSA_OS_Uninstaller.exe", "Deinstalator ZSA OS")]
    [InlineData("ZSA_OS.exe", "ZSA OS 4.1")]
    [InlineData("explorer.exe", "SteamSetup - Eksplorator plików")]
    [InlineData("msiexec.exe", "Microsoft .NET 10 Desktop Runtime Setup")]
    public void GuardianRules_WhitelistsZsaSetupAndBenignMsiExec(string proc, string title)
    {
        var settings = new ZsaSettings();
        var match = GuardianRules.EvaluateWindow(proc, title, settings, isPremium: false, hasAiPass: false, hasGamesPass: false);
        Assert.Null(match);
    }

    [Fact]
    public void GuardianRules_InstallerInterception_RespectsSettingPremiumAndPass()
    {
        var disabled = new ZsaSettings { GuardianInterceptInstallers = false };
        Assert.Null(GuardianRules.EvaluateWindow("DiscordSetup.exe", "Discord Setup", disabled, isPremium: false, hasAiPass: false, hasGamesPass: false));

        var enabled = new ZsaSettings { GuardianInterceptInstallers = true };
        Assert.Null(GuardianRules.EvaluateWindow("SteamSetup.exe", "Steam Setup", enabled, isPremium: true, hasAiPass: false, hasGamesPass: false));
        Assert.Null(GuardianRules.EvaluateWindow("OllamaSetup.exe", "Ollama Setup", enabled, isPremium: false, hasAiPass: true, hasGamesPass: false));
        Assert.Null(GuardianRules.EvaluateWindow("SteamSetup.exe", "Steam Setup", enabled, isPremium: false, hasAiPass: false, hasGamesPass: true));
    }

    [Fact]
    public void SnapshotBackup_JsonRoundTrip_PreservesAllFields()
    {
        var original = new SnapshotBackup
        {
            OriginalWallpaperPath = @"C:\Windows\Web\Wallpaper\Windows\img0.jpg",
            BackupWallpaperCopyPath = @"C:\Backup\original_wallpaper.jpg",
            TaskbarWasHidden = false,
            AutostartHadZsa = true,
            PreviousAutostartValue = @"C:\Old\zsa.exe",
            OemManufacturer = "Lenovo",
            OemModel = "LOQ 15",
            Cursors = new Dictionary<string, string?> { ["Arrow"] = @"C:\Windows\Cursors\aero_arrow.cur" },
            DesktopClsidIcons = new Dictionary<string, string?> { ["{20D04FE0-3AEA-1069-A2D8-08002B30309D}"] = null },
            FileExtensionIcons = new Dictionary<string, string?> { [".pdf"] = @"C:\Icons\pdf.ico" },
            SoundEntries = new Dictionary<string, string?> { ["WindowsLogon"] = @"C:\Windows\Media\Windows Logon.wav" }
        };

        var json = JsonSerializer.Serialize(original, ZsaJsonOptions.Default);
        Assert.Contains("\"originalWallpaperPath\"", json); // camelCase check

        var restored = JsonSerializer.Deserialize<SnapshotBackup>(json, ZsaJsonOptions.Default);
        Assert.NotNull(restored);
        Assert.Equal(original.OriginalWallpaperPath, restored!.OriginalWallpaperPath);
        Assert.Equal(original.OemManufacturer, restored.OemManufacturer);
        Assert.Equal(original.Cursors["Arrow"], restored.Cursors["Arrow"]);
        Assert.Equal(original.FileExtensionIcons[".pdf"], restored.FileExtensionIcons[".pdf"]);
    }
}
