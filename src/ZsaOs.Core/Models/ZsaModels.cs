using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZsaOs.Core.Models;

public static class ZsaVersionInfo
{
    public const string AppVersion = "9.4.0";
    public const string DisplayVersion = "ZSA OS 9.4.0";
    public const int BuildNumber = 9400;
    public const string EditionName = "AT MANS Łomża Edition";
}

public static class BillingEndpoint
{
    public const string DefaultUrl = "https://zsa-os-billing-v8.zsa-os.workers.dev";
    private const string DefaultHost = "zsa-os-billing-v8.zsa-os.workers.dev";

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return DefaultUrl;
        var address = value.Trim().TrimEnd('/');
        if (Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
            uri.Host.StartsWith("zsa-os-billing-v8.", StringComparison.OrdinalIgnoreCase) &&
            uri.Host.EndsWith(".workers.dev", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Host, DefaultHost, StringComparison.OrdinalIgnoreCase))
        {
            return DefaultUrl;
        }
        return address;
    }

    public static string PinOrAllowAdminOverride(string? value, bool allowAdminOverride = false)
    {
        if (!allowAdminOverride)
        {
            return DefaultUrl;
        }

        var normalized = Normalize(value);
        if (Uri.TryCreate(normalized, UriKind.Absolute, out var uri) &&
            string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return normalized;
        }

        return DefaultUrl;
    }
}

public static class StationIdentityHelper
{
    public static string FormatStationName(string? room, string? pcNumberOrName)
    {
        var r = room?.Trim() ?? string.Empty;
        var pc = pcNumberOrName?.Trim() ?? string.Empty;

        if (string.Equals(r, "603", StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrWhiteSpace(pc)
                ? "Sala 603 — Stanowisko"
                : $"Sala 603 — {pc}";
        }

        if (!string.IsNullOrWhiteSpace(r) && !string.IsNullOrWhiteSpace(pc))
        {
            return $"Sala {r} — PC #{pc}";
        }

        return Environment.MachineName;
    }
}

public static class ZsaJsonOptions
{
    public static readonly JsonSerializerOptions Default = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}

public sealed class ZsaState
{
    public string UserName { get; set; } = Environment.UserName;
    public int Points { get; set; } = 50;
    public int Coins { get; set; } = 15;
    public bool IsPremium { get; set; }
    public DateTimeOffset? PremiumExpiresAt { get; set; }
    public bool TrialUsed { get; set; }
    public bool IsTrialActive { get; set; }
    public bool TrialExpiredPromptPending { get; set; }
    public string ActiveTheme { get; set; } = "default";

    public string LibrusAccountHash { get; set; } = string.Empty;
    public PremiumSubscriptionState Subscription { get; set; } = new();
    public List<BoundDeviceEntry> BoundDevices { get; set; } = new();
    public List<DateTimeOffset> TrollUsageTimestamps { get; set; } = new();
    public int BonusTrollOneCredits { get; set; }
    public int BonusTrollAllCredits { get; set; }
    public List<QuarantineEntry> QuarantineLog { get; set; } = new();
    public int SecurityBypassAttempts { get; set; }
    public HellScheduleState HellSchedule { get; set; } = new();

    public DateTimeOffset? AiPassExpiresAt { get; set; }
    public DateTimeOffset? GamesPassExpiresAt { get; set; }

    public int ViolationStrikes { get; set; }
    public int MaxStrikes { get; set; } = 3;
    public bool ContractLockActive { get; set; }
    public int ShieldCount { get; set; }

    public int ExamsPassedCount { get; set; }
    public int ExamsFailedCount { get; set; }
    public int AdsWatchedTotal { get; set; }
    public int NewsViewedTotal { get; set; }
    public int GamesPlayedTotal { get; set; }

    public int ExamSkipTokens { get; set; }
    public DateTimeOffset? LastWheelSpinAt { get; set; }
    public GuardianStats GuardianStats { get; set; } = new();

    public RedemptionQuestState RedemptionQuest { get; set; } = new();
    public YearlyContractStats YearlyContractStats { get; set; } = new()
    {
        Year = DateTime.Now.Year,
        TotalSigned = 412,
        DeltaPercent = 18.4,
        TrendLabel = "Wzrostowy (+18,4% r/r)"
    };

    public List<string> OwnedMerch { get; set; } = new();
    public List<string> OwnedGames { get; set; } = new() { "runner", "bugblaster" };
    public List<string> Achievements { get; set; } = new();
    public List<SignedContractRecord> SignedContracts { get; set; } = new();
    public List<RemarkEntry> RemarksLog { get; set; } = new();
    public ZsaSettings Settings { get; set; } = new();
    public AssistantConfig AssistantConfig { get; set; } = new();
    public LegitymacjaProfile LegitymacjaProfile { get; set; } = new();
    public List<NewsItem> RecentNews { get; set; } = new();

    public LibrusConnectionState Librus { get; set; } = new();
    public List<TerminarzItem> Terminarz { get; set; } = new();
    public SecretEventState SecretEvent { get; set; } = new();
    public PendingUpdateChangelog? PendingUpdateChangelog { get; set; }
    public PendingUpdateChangelog? LastUpdateChangelog { get; set; }
    public int FlashcardsMasteredCount { get; set; }
    public int ExcusesGeneratedCount { get; set; }

    public string ProfileAvatarDataUrl { get; set; } = string.Empty;
    public bool AccountTwoFactorEnabled { get; set; }

    [JsonIgnore]
    public DateTimeOffset? AccountSessionExpiresAt { get; set; }

    public List<string> AppliedGrantIds { get; set; } = new();
    public List<string> PurchaseHistory { get; set; } = new();
    public DateTimeOffset? TeacherExemptionExpiresAt { get; set; }
    public DateTimeOffset? ZSendProExpiresAt { get; set; }
    public string ZcordTier { get; set; } = "free";
    public DateTimeOffset? ZcordExpiresAt { get; set; }
    public string DailyCoinsDateIso { get; set; } = string.Empty;
    public int DailyExamCoinsEarned { get; set; }
    public int DailyGameCoinsEarned { get; set; }
}

public sealed class PremiumSubscriptionState
{
    public string PlanId { get; set; } = "free";
    public string BillingCycle { get; set; } = "none";
    public string ActivatedVia { get; set; } = "none";
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string LicenseKeyMasked { get; set; } = string.Empty;
    public int MaxDevices { get; set; } = 1;
    public bool HasTrollImmunity { get; set; }
    public bool HasWindowsAccess { get; set; }
    public bool HasTorrentExemption { get; set; }
    public bool HasBypassExemption { get; set; }
    public bool HasSilentVeyon { get; set; }
    public int TrollLimit5h { get; set; }
    public int TrollLimitWeekly { get; set; }
    public bool CanTrollAllPcs { get; set; }
    public int CoinRewardBonusPercent { get; set; }
    public bool IncludesAllStoreAppsPro { get; set; }
    public int TotalSecondsWastedOnFree { get; set; }
}

public sealed class BoundDeviceEntry
{
    public string DeviceId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public DateTimeOffset FirstSeenAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset LastSeenAt { get; set; } = DateTimeOffset.Now;
    public bool IsCurrentDevice { get; set; }
}

public sealed class TrollQuotaStatus
{
    public int Used5h { get; set; }
    public int Limit5h { get; set; }
    public int Remaining5h { get; set; }
    public int UsedWeekly { get; set; }
    public int LimitWeekly { get; set; }
    public int RemainingWeekly { get; set; }
    public int BonusTrollOneCredits { get; set; }
    public int BonusTrollAllCredits { get; set; }
    public bool CanSendOne { get; set; }
    public bool CanSendAll { get; set; }
    public bool HasImmunity { get; set; }
    public DateTimeOffset? FiveHourResetAt { get; set; }
    public DateTimeOffset? WeeklyResetAt { get; set; }
    public int FiveHourResetInSeconds { get; set; }
    public int WeeklyResetInSeconds { get; set; }
}

public sealed class QuarantineEntry
{
    public string Id { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string OriginalPath { get; set; } = string.Empty;
    public string QuarantinePath { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Engine { get; set; } = string.Empty;
    public DateTimeOffset QuarantinedAt { get; set; } = DateTimeOffset.Now;
    public long SizeBytes { get; set; }
}

public sealed class HellScheduleState
{
    public bool Active { get; set; }
    public string DislikedSubject { get; set; } = string.Empty;
    public string ReasonText { get; set; } = string.Empty;
    public DateTimeOffset? ExpiresAt { get; set; }
}

public sealed class BillingPublicConfig
{
    public string MonthlyUrl { get; set; } = "https://buy.stripe.com/dRm8wPadCbeUdgggWT4Ja00";
    public string AnnualUrl { get; set; } = "https://buy.stripe.com/3cI5kD1H696M6RS4a74Ja01";
    public string MaxMonthlyUrl { get; set; } = "https://buy.stripe.com/eVq28rgC00Aggss7mj4Ja02";
    public string MaxAnnualUrl { get; set; } = "https://buy.stripe.com/3cI28r85u6YE5NO21Z4Ja03";
    public string UltraMonthlyUrl { get; set; } = "https://buy.stripe.com/28E9AT4Ti96Mdgg0XV4Ja09";
    public string UltraAnnualUrl { get; set; } = "https://buy.stripe.com/3cI14nfxWfva2BC0XV4Ja0a";
    public string UltraUrl { get; set; } = "https://buy.stripe.com/3cI14nfxWfva2BC0XV4Ja0a";
    public string ZSendProMonthlyUrl { get; set; } = "https://buy.stripe.com/00w28rfxWfvaccc21Z4Ja0b";
    public string ZSendProAnnualUrl { get; set; } = "https://buy.stripe.com/28E00jbhGbeUa44bCz4Ja0c";
    public string ZcordPlusMonthlyUrl { get; set; } = "https://buy.stripe.com/4gM00j85uer64JKayv4Ja0d";
    public string ZcordPlusAnnualUrl { get; set; } = "https://buy.stripe.com/aFaaEXdpOdn2dggayv4Ja0e";
    public string ZcordProMonthlyUrl { get; set; } = "https://buy.stripe.com/5kQcN5etS3Msfoo3634Ja0f";
    public string ZcordProAnnualUrl { get; set; } = "https://buy.stripe.com/3cI14n5Xm82I0tu7mj4Ja0g";
    public string ZcordMaxMonthlyUrl { get; set; } = "https://buy.stripe.com/eVq28r85uciYgssbCz4Ja0h";
    public string ZcordMaxAnnualUrl { get; set; } = "https://buy.stripe.com/00w00jadC1Ek1xy3634Ja0i";
    public string CustomerPortalUrl { get; set; } = "https://billing.stripe.com/p/login/dRm8wPadCbeUdgggWT4Ja00";
    public string Coins500Url { get; set; } = "https://buy.stripe.com/aFa4gzfxW2Iodggayv4Ja04";
    public string Coins1500Url { get; set; } = "https://buy.stripe.com/bJe9ATdpO6YE2BC5eb4Ja05";
    public string Coins5000Url { get; set; } = "https://buy.stripe.com/fZu7sLdpO4Qwdgg7mj4Ja06";
    public string TrollOneUrl { get; set; } = "https://buy.stripe.com/bJe3cvbhG6YEccc8qn4Ja07";
    public string TrollAllUrl { get; set; } = "https://buy.stripe.com/00wcN5clK6YE0tu5eb4Ja08";
    public string PromoCode { get; set; } = "ZSA2026";
}

public sealed class MemeItem
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Caption { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
}

public sealed class LibrusConnectionState
{
    public bool IsConnected { get; set; }
    public bool IsDemoMode { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public string StudentDisplayName { get; set; } = string.Empty;
    public string SchoolName { get; set; } = "Akademickie Technikum MANS w Łomży";
    public DateTimeOffset? SyncedAt { get; set; }
    public List<ScheduleDayDto> WeeklySchedule { get; set; } = new();
}

public sealed class TerminarzItem
{
    public string Id { get; set; } = string.Empty;
    public string DateIso { get; set; } = string.Empty;
    public string DayKey { get; set; } = string.Empty;
    public string Type { get; set; } = "Sprawdzian";
    public string Subject { get; set; } = string.Empty;
    public string Topic { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public bool FromLibrus { get; set; }
    public bool IsDone { get; set; }
}

public sealed class SecretEventState
{
    public List<string> UnlockedEndings { get; set; } = new();
    public int TotalRuns { get; set; }
    public int BossesDefeated { get; set; }
    public bool ErnestDefeated { get; set; }
    public bool AgentPDefeated { get; set; }
    public bool WolodymyrDefeated { get; set; }
    public DateTimeOffset? LastPlayedAt { get; set; }
}

public sealed class PendingUpdateChangelog
{
    public string Version { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<string> Highlights { get; set; } = new();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
}

public sealed record SecretEventOutcomeRecord(
    string EndingId,
    string EndingTitle,
    bool ErnestDefeated,
    bool AgentPDefeated,
    bool WolodymyrDefeated,
    int CoinsReward,
    int PointsReward,
    int PassMinutes,
    bool UnlockMatrixTheme,
    string NewsHeadline = "");

public sealed class AssistantConfig
{
    public string Provider { get; set; } = "offline";
    public string Model { get; set; } = "llama-3.1-8b-instant";
    public string ApiKey { get; set; } = string.Empty;
    public string CustomEndpoint { get; set; } = string.Empty;
    public double MascotX { get; set; } = -1;
    public double MascotY { get; set; } = -1;
    public bool MascotCollapsed { get; set; }
}

public sealed class LegitymacjaProfile
{
    public string FullName { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string SchoolName { get; set; } = "Akademickie Technikum MANS w Łomży";
    public string CardNumber { get; set; } = "ZSA/2026/NOWY";
    public string BirthDateText { get; set; } = "—";
    public string StudentIdCode { get; set; } = "ZSA-MANS-000";
    public bool PrivacyMaskEnabled { get; set; } = true;
    public string AvatarBase64 { get; set; } = string.Empty;
}

public sealed record BellSlot(
    int Number,
    string StartTime,
    string EndTime,
    TimeSpan Start,
    TimeSpan End);

public sealed class ScheduleLessonEntry
{
    public int LessonNumber { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public bool IsSubstitution { get; set; }
    public string Note { get; set; } = string.Empty;
}

public sealed class ScheduleDayDto
{
    public DayOfWeek DayOfWeek { get; set; }
    public string DayKey { get; set; } = string.Empty;
    public string DayNamePl { get; set; } = string.Empty;
    public List<ScheduleLessonEntry> Lessons { get; set; } = new();
}

public sealed class LiveScheduleStatus
{
    public string State { get; set; } = "weekend";
    public string DayNamePl { get; set; } = string.Empty;
    public ScheduleLessonEntry? CurrentLesson { get; set; }
    public ScheduleLessonEntry? NextLesson { get; set; }
    public int RemainingSeconds { get; set; }
    public bool IsRoom603Alert { get; set; }
    public string BannerText { get; set; } = string.Empty;
}

public sealed class ZsaSettings
{
    public int SettingsSchemaVersion { get; set; } = 0;
    public bool AdsEnabled { get; set; } = true;
    public int AdIntervalSeconds { get; set; } = 55;
    public bool AdChaosMode { get; set; }
    public bool BootExamEnabled { get; set; } = true;
    public int BootExamQuestionCount { get; set; } = 3;
    public bool GuardianEnabled { get; set; } = true;
    public bool GuardianCloseAiTab { get; set; } = true;
    public bool GuardianAggressiveKillGames { get; set; } = true;
    public bool OnlineRssEnabled { get; set; } = true;
    public bool MascotEnabled { get; set; } = true;
    public bool SoundEnabled { get; set; } = true;
    public bool AutostartEnabled { get; set; } = true;
    public string WallpaperMode { get; set; } = "interactive";
    public bool GuardianInterceptInstallers { get; set; } = true;
    public bool UsbSharePromptEnabled { get; set; } = true;
    public bool PeriodicExamEnabled { get; set; } = true;
    public int PeriodicExamIntervalMinutes { get; set; } = 5;
    public bool SessionUpdatePrankEnabled { get; set; } = true;
    public int SessionUpdateDelayMinutes { get; set; } = 10;
    public bool RealWindowsRebootOnUpdate { get; set; } = true;
    public bool CoinFlipRebootEnabled { get; set; } = true;
    public int CoinFlipIntervalMinutes { get; set; } = 10;
    public bool MultiplayerTrollsOptIn { get; set; } = true;
    public string BillingServerUrl { get; set; } = BillingEndpoint.DefaultUrl;
    public string VirusTotalApiKey { get; set; } = string.Empty;
    public bool AutoQuarantineLabMode { get; set; } = true;
    public string GitHubRepo { get; set; } = "zsa-team/ZSA-OS";
    public bool OtaAutoUpdateEnabled { get; set; } = true;
    public bool VeyonSilentTeacherEnabled { get; set; } = true;
    public string VeyonApprovalKeyword { get; set; } = "ZSA-OK";
    public string TeacherWebhookUrl { get; set; } = string.Empty;
    public string RoomNumber { get; set; } = string.Empty;
    public string ComputerNumberOrName { get; set; } = string.Empty;
    public string StationDisplayName { get; set; } = string.Empty;
    public bool ShowDesktopPcInfo { get; set; } = true;
    public bool WeakPcPerformanceMode { get; set; } = false;
    public bool AutoOptimizeWindowsBloat { get; set; } = true;
    public bool OptimizeKillOneDrive { get; set; } = false;
    public bool AllowSystemProxyForCloud { get; set; } = false;
    public string DeviceAuthToken { get; set; } = string.Empty;
    public string DeviceAuthSecret { get; set; } = string.Empty;
    public bool BillingServerUrlAdminOverride { get; set; } = false;

    public List<string> BlockedAiKeywords { get; set; } = new()
    {
        "chatgpt", "openai", "claude", "anthropic", "gemini", "aistudio",
        "deepseek", "copilot", "perplexity", "grok", "x.ai", "character.ai",
        "poe.com", "mistral", "le chat", "qwen", "kimi", "notebooklm",
        "cursor", "v0.dev", "bolt.new", "lovable", "blackbox.ai", "phind",
        "huggingchat", "midjourney", "suno", "udio", "elevenlabs", "runway",
        "ollama", "lm studio", "meta.ai", "you.com", "replit"
    };

    public List<string> BlockedGameSiteKeywords { get; set; } = new()
    {
        "poki", "crazygames", "friv", "y8.com", "gry.pl", "jeja.pl",
        "kurnik", "krunker", "agar.io", "slither.io", "diep.io", "shellshock",
        "roblox", "eaglercraft", "coolmathgames", "itch.io", "miniclip", "kongregate",
        "geoguessr", "gartic", "skribbl", "chess.com", "lichess", "tetris",
        "2048", "store.steampowered", "epicgames", "geforce now", "xbox cloud", "now.gg",
        "brawl stars", "armor games", "paper.io", "wordle", "skribbl.io"
    };

    public List<string> BlockedGameProcesses { get; set; } = new()
    {
        "steam", "steamwebhelper", "epicgameslauncher", "battle.net",
        "riotclientservices", "riotclientux", "eadesktop", "upc", "galaxyclient",
        "valorant", "valorant-win64-shipping", "league of legends", "leagueclient", "leagueclientux",
        "cs2", "csgo", "dota2", "minecraft", "javaw", "tlauncher",
        "lunarclient", "prismlauncher", "multimc", "robloxplayerbeta", "fortniteclient-win64-shipping",
        "gta5", "gtav", "fivem", "rdr2", "cyberpunk2077",
        "witcher3", "eldenring", "r5apex", "overwatch", "terraria",
        "stardew valley", "hollow_knight", "geometrydash", "among us", "lethal company",
        "phasmophobia", "balatro", "osu!", "aces", "worldoftanks",
        "genshinimpact", "starrail", "rocketleague", "brawlhalla", "deadbydaylight",
        "rustclient", "escapefromtarkov", "pubg", "palworld", "helldivers2",
        "factorio", "rimworld", "subnautica", "undertale", "celeste", "cuphead"
    };

    public List<string> BlockedInstallerKeywords { get; set; } = new()
    {
        "steamsetup", "epicinstaller", "riotclient", "minecraftinstaller",
        "robloxplayerinstaller", "ollamasetup", "lm-studio", "tlauncher",
        "discordsetup", "battlenetsetup"
    };

    public List<string> BlockedTorrentProcesses { get; set; } = new()
    {
        "utorrent", "bittorrent", "qbittorrent", "transmission", "transmission-qt",
        "deluge", "mediaget", "zona", "vuze", "tixati", "frostwire", "webtorrent"
    };

    public List<string> BlockedTorrentKeywords { get; set; } = new()
    {
        "utorrent", "bittorrent", "qbittorrent", "thepiratebay", "1337x",
        "rarbg", "rutracker", "torrenty", "ex-torrenty", "mediaget", "zona"
    };

    public List<string> BlockedBypassProcesses { get; set; } = new()
    {
        "taskmgr", "procexp", "procexp64", "processhacker", "systeminformer",
        "autoruns", "autoruns64", "regedit", "mmc", "gpedit",
        "dnspy", "ilspy", "x64dbg", "x32dbg", "ollydbg",
        "cheatengine", "cheatengine-x86_64", "revo", "revouninstaller",
        "geek", "iobituninstaller", "bcuninstaller", "psexec", "killswitch",
        "fiddler", "fiddlereverywhere", "charles", "mitmproxy", "mitmdump",
        "mitmweb", "wireshark", "tshark", "burpsuite", "httpdebuggerui",
        "httpdebuggerpro"
    };

    public List<string> BlockedBypassKeywords { get; set; } = new()
    {
        "processhacker", "systeminformer", "procexp", "autoruns", "cheatengine",
        "dnspy", "ilspy", "x64dbg", "revouninstaller", "iobituninstaller",
        "bcuninstaller", "bypass zsa", "kill zsa", "disable zsa",
        "fiddler", "fiddlereverywhere", "charles", "mitmproxy", "mitmdump",
        "mitmweb", "wireshark", "tshark", "burpsuite", "httpdebugger"
    };
}

public sealed class GuardianStats
{
    public int AiBlocked { get; set; }
    public int GamesBlocked { get; set; }
    public int InstallersIntercepted { get; set; }
    public int UsbSharesCreated { get; set; }
    public int TorrentsBlocked { get; set; }
    public int BypassToolsBlocked { get; set; }
}

public sealed class RedemptionQuestState
{
    public int AdsWatched { get; set; }
    public int AdsRequired { get; set; } = 3;
    public int NewsViewed { get; set; }
    public int NewsRequired { get; set; } = 3;
    public bool ExamPassed { get; set; }
    public bool Active { get; set; }
}

public sealed class YearlyContractStats
{
    public int Year { get; set; } = DateTime.Now.Year;
    public int TotalSigned { get; set; } = 412;
    public double DeltaPercent { get; set; } = 18.4;
    public string TrendLabel { get; set; } = "Wzrostowy (+18,4% r/r)";
}

public sealed class SignedContractRecord
{
    public string SerialNumber { get; set; } = string.Empty;
    public DateTimeOffset SignedAt { get; set; } = DateTimeOffset.Now;
    public string Reason { get; set; } = string.Empty;
    public int PointsAtSigning { get; set; }
    public string SignatureFile { get; set; } = string.Empty;
}

public sealed class RemarkEntry
{
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public string Type { get; set; } = "pochwala";
    public string Title { get; set; } = string.Empty;
    public int DeltaPoints { get; set; }
}

public sealed class NewsItem
{
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "ZSA NEWS";
    public string Source { get; set; } = "Redakcja ZSA TV";
    public bool IsFiction { get; set; } = true;
    public bool IsLiveEvent { get; set; }
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public string SceneHint { get; set; } = "studio";
    public string LocationTag { get; set; } = "ŁOMŻA • STUDIO ZSA24";
    public string InterviewQuote { get; set; } = string.Empty;
    public string InterviewSpeaker { get; set; } = string.Empty;
}

public sealed record NotificationEntry(
    string Id,
    DateTimeOffset Timestamp,
    string Category,
    string Title,
    string Body);

public sealed class ExamQuestion
{
    public string Id { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string[] Options { get; set; } = Array.Empty<string>();
    public int CorrectIndex { get; set; }
    public string DifficultyLevel { get; set; } = "podstawowy";
}

public sealed class AdCopy
{
    public string Id { get; set; } = string.Empty;
    public string Topic { get; set; } = string.Empty;
    public string Heading { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Badge { get; set; } = string.Empty;
    public string Accent { get; set; } = "#FA771D";
    public string Template { get; set; } = string.Empty;
}

public sealed class MerchItem
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int PriceCoins { get; set; }
    public string IconType { get; set; } = "gift";
    public bool IsConsumable { get; set; }
}

public sealed class GameItem
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int PriceCoins { get; set; }
    public bool Free { get; set; }
    public bool PremiumIncluded { get; set; } = true;
    public string IconType { get; set; } = "game";
}

public sealed class AchievementDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = "trophy";
}

public sealed class CatalogSnapshot
{
    public List<MerchItem> Merch { get; set; } = new();
    public List<GameItem> Games { get; set; } = new();
    public List<AchievementDefinition> Achievements { get; set; } = new();
    public List<MemeItem> Memes { get; set; } = new();
}

public sealed class ZsaStateSnapshot
{
    public string UserName { get; set; } = string.Empty;
    public int Points { get; set; }
    public int Coins { get; set; }
    public string RankTitle { get; set; } = string.Empty;
    public int RankLevel { get; set; }
    public int NextRankPoints { get; set; }

    public bool IsPremium { get; set; }
    public bool IsMax { get; set; }
    public bool IsUltra { get; set; }
    public bool IsMaxOrUltra => IsMax || IsUltra;
    public bool HasMaxPrivileges => IsMax || IsUltra;
    public bool HasZSendAnywherePro { get; set; }
    public DateTimeOffset? ZSendProExpiresAt { get; set; }
    public string ZcordTier { get; set; } = "free";
    public DateTimeOffset? ZcordExpiresAt { get; set; }
    public int DailyExamCoinsEarned { get; set; }
    public int DailyGameCoinsEarned { get; set; }
    public int MaxDailyExamCoins { get; set; } = 30;
    public int MaxDailyGameCoins { get; set; } = 45;
    public bool IncludesAllStoreAppsPro { get; set; }
    public DateTimeOffset? PremiumExpiresAt { get; set; }
    public bool TrialUsed { get; set; }
    public bool IsTrialActive { get; set; }
    public bool TrialExpiredPromptPending { get; set; }
    public string ActiveTheme { get; set; } = "default";
    public string RoomNumber { get; set; } = string.Empty;
    public string ComputerNumberOrName { get; set; } = string.Empty;
    public string StationDisplayName { get; set; } = string.Empty;

    public string LibrusAccountHash { get; set; } = string.Empty;
    public PremiumSubscriptionState Subscription { get; set; } = new();
    public List<BoundDeviceEntry> BoundDevices { get; set; } = new();
    public TrollQuotaStatus TrollQuota { get; set; } = new();
    public List<QuarantineEntry> QuarantineLog { get; set; } = new();
    public int SecurityBypassAttempts { get; set; }
    public HellScheduleState HellSchedule { get; set; } = new();
    public BillingPublicConfig BillingConfig { get; set; } = new();

    public int AiPassRemainingSec { get; set; }
    public int GamesPassRemainingSec { get; set; }
    public int ViolationStrikes { get; set; }
    public int MaxStrikes { get; set; }
    public bool ContractLockActive { get; set; }
    public int ShieldCount { get; set; }
    public int ExamSkipTokens { get; set; }
    public DateTimeOffset? LastWheelSpinAt { get; set; }
    public int WheelCooldownRemainingSec { get; set; }

    public GuardianStats GuardianStats { get; set; } = new();
    public RedemptionQuestState RedemptionQuest { get; set; } = new();
    public YearlyContractStats YearlyContractStats { get; set; } = new();

    public List<string> OwnedMerch { get; set; } = new();
    public List<string> OwnedGames { get; set; } = new();
    public List<string> Achievements { get; set; } = new();
    public List<SignedContractRecord> SignedContracts { get; set; } = new();
    public List<RemarkEntry> RemarksLog { get; set; } = new();
    public CatalogSnapshot Catalog { get; set; } = new();
    public ZsaSettings Settings { get; set; } = new();
    public AssistantConfig AssistantConfig { get; set; } = new();
    public LegitymacjaProfile LegitymacjaProfile { get; set; } = new();
    public List<ScheduleDayDto> WeeklySchedule { get; set; } = new();
    public LiveScheduleStatus LiveSchedule { get; set; } = new();
    public NewsItem? CurrentNews { get; set; }
    public List<NewsItem> RecentNews { get; set; } = new();
    public LibrusConnectionState Librus { get; set; } = new();
    public List<TerminarzItem> Terminarz { get; set; } = new();
    public SecretEventState SecretEvent { get; set; } = new();
    public PendingUpdateChangelog? LastUpdateChangelog { get; set; }
    public int FlashcardsMasteredCount { get; set; }
    public int ExcusesGeneratedCount { get; set; }

    public string ProfileAvatarDataUrl { get; set; } = string.Empty;
    public bool AccountTwoFactorEnabled { get; set; }
    public DateTimeOffset? AccountSessionExpiresAt { get; set; }
    public List<string> AppliedGrantIds { get; set; } = new();
    public List<string> PurchaseHistory { get; set; } = new();
    public bool IsAdminSessionActive { get; set; }
    public DateTimeOffset? AdminSessionExpiresAt { get; set; }
    public DateTimeOffset? TeacherExemptionExpiresAt { get; set; }
    public int TeacherExemptionRemainingSec { get; set; }
    public VaultIntegritySnapshot VaultIntegrity { get; set; } = new();

    public bool CanAccessThemeSettings => IsPremium || IsMaxOrUltra || IsAdminSessionActive;
    public bool CanAccessSecuritySettings => IsMaxOrUltra || IsAdminSessionActive;
    public bool ShouldSuppressAutoExams => IsPremium || IsMaxOrUltra || IsAdminSessionActive;
}

public sealed class InstallOptions
{
    public bool ApplyWallpaper { get; set; } = true;
    public bool ApplyIcons { get; set; } = true;
    public bool ApplyCursors { get; set; } = true;
    public bool ApplySounds { get; set; } = true;
    public bool EnableAutostart { get; set; } = true;
    public bool ApplyOemBranding { get; set; } = true;
    public bool EnableBootExam { get; set; } = true;
    public bool EnableGuardian { get; set; } = true;
    public string UserName { get; set; } = Environment.UserName;
    public string RoomNumber { get; set; } = string.Empty;
    public string ComputerNumberOrName { get; set; } = string.Empty;
    public string StationDisplayName { get; set; } = string.Empty;
}

public sealed class SnapshotBackup
{
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public string? OriginalWallpaperPath { get; set; }
    public string? BackupWallpaperCopyPath { get; set; }
    public string? OriginalDesktopBgColor { get; set; }
    public bool TaskbarWasHidden { get; set; }
    public Dictionary<string, string?> Cursors { get; set; } = new();
    public Dictionary<string, string?> DesktopClsidIcons { get; set; } = new();
    public Dictionary<string, string?> RecycleBinIcons { get; set; } = new();
    public Dictionary<string, string?> ShellIcons { get; set; } = new();
    public Dictionary<string, string?> FileExtensionIcons { get; set; } = new();
    public Dictionary<string, string?> SoundEntries { get; set; } = new();
    public bool AutostartHadZsa { get; set; }
    public string? PreviousAutostartValue { get; set; }
    public string? OemManufacturer { get; set; }
    public string? OemModel { get; set; }
    public string? OemLogo { get; set; }
    public string? OemSupportUrl { get; set; }
    public string? OemSupportHours { get; set; }
}

public sealed record GuardianMatch(
    string ViolationType,
    string TargetName,
    bool IsBrowserWindow,
    string ProcessName);

public sealed record ViolationResult(
    bool ShieldAbsorbed,
    int PenaltyPoints,
    int Strikes,
    int MaxStrikes,
    bool TriggeredContractLock,
    NewsItem NewsItem,
    string Message);

public sealed record RedemptionCompletionResult(
    bool Completed,
    int BonusPoints,
    int PassMinutesGranted,
    string Message);

public sealed record PurchaseResult(
    bool Success,
    string Message,
    int RemainingCoins);

public sealed record ExamResultSummary(
    bool Passed,
    int PointsDelta,
    int CoinsDelta,
    bool RedemptionCompleted,
    NewsItem NewsItem);

public sealed record FortuneWheelResult(
    bool Success,
    string Message,
    int SegmentIndex,
    string PrizeLabel,
    string PrizeType,
    int CoinsDelta,
    int PointsDelta,
    int PassMinutes,
    bool TriggerExam,
    bool TriggerAd,
    int CooldownRemainingSec);

public sealed record LicenseVerificationResult(
    bool IsValid,
    string PlanId,
    string BillingCycle,
    string ActivatedVia,
    DateTimeOffset? ExpiresAt,
    string MaskedKey,
    string Message);

public sealed record DeviceRegistrationResult(
    bool Success,
    string Message,
    int BoundCount,
    int MaxDevices);

public sealed record TrollConsumptionResult(
    bool Success,
    string Message,
    TrollQuotaStatus Quota);

public sealed class AdminSignedGrant
{
    public string GrantId { get; set; } = string.Empty;
    public string TargetDeviceId { get; set; } = string.Empty;
    public string GrantType { get; set; } = string.Empty;
    public int Amount { get; set; }
    public int DurationMinutes { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAtUtc { get; set; } = DateTimeOffset.UtcNow.AddHours(1);
    public string Reason { get; set; } = string.Empty;
    public string Signature { get; set; } = string.Empty;
}

public sealed record AdminGrantVerificationResult(
    bool IsValid,
    string Message);

public sealed class FleetDeviceDto
{
    public string DeviceId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string RoomNumber { get; set; } = string.Empty;
    public string StationDisplayName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string AppVersion { get; set; } = ZsaVersionInfo.AppVersion;
    public string PlanId { get; set; } = "free";
    public string ClassName { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
    public DateTimeOffset LastSeenUtc { get; set; } = DateTimeOffset.UtcNow;
    public int ViolationStrikes { get; set; }
    public int Points { get; set; }
    public int Coins { get; set; }
}

public sealed class FleetCommandDto
{
    public string CommandId { get; set; } = string.Empty;
    public string TargetDeviceId { get; set; } = string.Empty;
    public string CommandType { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public DateTimeOffset IssuedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public string IssuedBy { get; set; } = string.Empty;
    public string Signature { get; set; } = string.Empty;
}

public sealed class VeyonAlertRecord
{
    public string Id { get; set; } = string.Empty;
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    public string Source { get; set; } = "veyon";
    public string Message { get; set; } = string.Empty;
    public bool Approved { get; set; }
    public int ExemptionMinutes { get; set; }
}

public sealed class CloudAccountSyncResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset SyncedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string AccountHash { get; set; } = string.Empty;
    public bool PulledFromCloud { get; set; }
    public bool PushedToCloud { get; set; }
    public bool TwoFactorRequired { get; set; }
}

public sealed class OtaReleaseInfo
{
    public bool UpdateAvailable { get; set; }
    public string CurrentVersion { get; set; } = ZsaVersionInfo.AppVersion;
    public string LatestVersion { get; set; } = string.Empty;
    public string ReleaseName { get; set; } = string.Empty;
    public string ReleaseNotes { get; set; } = string.Empty;
    public string ReleasePageUrl { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string AssetFileName { get; set; } = string.Empty;
    public string ExpectedSha256 { get; set; } = string.Empty;
    public long AssetSizeBytes { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
}

public sealed record OtaDownloadResult(
    bool Success,
    string FilePath,
    string ActualSha256,
    bool Sha256Verified,
    string Message);

public sealed class StoreReviewDto
{
    public string Id { get; set; } = string.Empty;
    public string AppId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorClass { get; set; } = string.Empty;
    public int Rating { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class BlockReportDto
{
    public string Id { get; set; } = string.Empty;
    public string ServiceName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string ReporterStation { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TeacherExamCommandPayload
{
    public string ExamId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public int QuestionCount { get; set; } = 5;
    public bool TimerEnabled { get; set; }
    public int TimerSecondsPerQuestion { get; set; } = 30;
    public string IssuedBy { get; set; } = string.Empty;
}

public sealed class VaultIntegritySnapshot
{
    public bool IsEncrypted { get; set; }
    public string Algorithm { get; set; } = "AES-256-GCM + DPAPI-HKDF";
    public long Epoch { get; set; }
    public bool TamperDetected { get; set; }
    public string LastTamperReason { get; set; } = string.Empty;
    public bool AclHardened { get; set; }
    public string VaultPath { get; set; } = string.Empty;
}
