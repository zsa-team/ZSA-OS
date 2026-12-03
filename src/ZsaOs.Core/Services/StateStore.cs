using System.Text.Json;
using ZsaOs.Core.Models;

namespace ZsaOs.Core.Services;

public sealed class StateStore
{
    private readonly object _sync = new();

    public string StateFilePath { get; }
    public string DataDirectory { get; }
    public string SignaturesDirectory { get; }
    public string AccountsDirectory { get; }

    public StateStore(string? customStateFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customStateFilePath))
        {
            StateFilePath = Path.GetFullPath(customStateFilePath);
            DataDirectory = Path.GetDirectoryName(StateFilePath) ?? AppContext.BaseDirectory;
        }
        else
        {
            DataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZSA_OS");
            StateFilePath = Path.Combine(DataDirectory, "state.json");
        }

        SignaturesDirectory = Path.Combine(DataDirectory, "signatures");
        AccountsDirectory = Path.Combine(DataDirectory, "accounts");
    }

    public ZsaState Load()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(StateFilePath))
                {
                    var initial = new ZsaState();
                    NormalizeState(initial);
                    SaveInternal(initial);
                    return initial;
                }

                var json = File.ReadAllText(StateFilePath);
                var state = JsonSerializer.Deserialize<ZsaState>(json, ZsaJsonOptions.Default);
                if (state is null)
                {
                    state = new ZsaState();
                    SaveInternal(state);
                }

                var previousUrl = state.Settings?.BillingServerUrl;
                var previousSchema = state.Settings?.SettingsSchemaVersion;
                NormalizeState(state);
                if (state.Settings is { } updated && (previousUrl != updated.BillingServerUrl || previousSchema != updated.SettingsSchemaVersion))
                {
                    try { SaveInternal(state); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                return state;
            }
            catch
            {
                var fallback = new ZsaState();
                NormalizeState(fallback);
                return fallback;
            }
        }
    }

    public void Save(ZsaState state)
    {
        lock (_sync)
        {
            NormalizeState(state);
            SaveInternal(state);
        }
    }

    public void SaveAccountProfile(string accountHash, ZsaState state)
    {
        if (string.IsNullOrWhiteSpace(accountHash) || state is null)
        {
            return;
        }

        var safeHash = SanitizeAccountHash(accountHash);
        if (string.IsNullOrWhiteSpace(safeHash))
        {
            return;
        }

        lock (_sync)
        {
            NormalizeState(state);
            Directory.CreateDirectory(AccountsDirectory);
            var targetPath = Path.Combine(AccountsDirectory, $"{safeHash}.json");
            var tempPath = targetPath + ".tmp";
            var json = JsonSerializer.Serialize(state, ZsaJsonOptions.Default);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, targetPath, overwrite: true);
        }
    }

    public ZsaState? TryLoadAccountProfile(string accountHash)
    {
        if (string.IsNullOrWhiteSpace(accountHash))
        {
            return null;
        }

        var safeHash = SanitizeAccountHash(accountHash);
        if (string.IsNullOrWhiteSpace(safeHash))
        {
            return null;
        }

        lock (_sync)
        {
            try
            {
                var path = Path.Combine(AccountsDirectory, $"{safeHash}.json");
                if (!File.Exists(path))
                {
                    return null;
                }

                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<ZsaState>(json, ZsaJsonOptions.Default);
                if (loaded is null)
                {
                    return null;
                }

                NormalizeState(loaded);
                return loaded;
            }
            catch
            {
                return null;
            }
        }
    }

    private static string SanitizeAccountHash(string hash) =>
        string.Concat(hash.Trim().Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_'));

    public string SaveSignaturePng(string serialNumber, string? base64Png)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(SignaturesDirectory);
            var safeSerial = string.Concat(serialNumber.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_'));
            if (string.IsNullOrWhiteSpace(safeSerial))
            {
                safeSerial = $"ZSA-{DateTime.Now:yyyyMMddHHmmss}";
            }

            var fileName = $"{safeSerial}.png";
            var fullPath = Path.Combine(SignaturesDirectory, fileName);

            if (!string.IsNullOrWhiteSpace(base64Png))
            {
                var payload = base64Png;
                var commaIdx = payload.IndexOf(',');
                if (commaIdx >= 0)
                {
                    payload = payload[(commaIdx + 1)..];
                }

                try
                {
                    var bytes = Convert.FromBase64String(payload);
                    File.WriteAllBytes(fullPath, bytes);
                }
                catch
                {
                    // Fallback: write minimal placeholder if invalid base64
                    File.WriteAllBytes(fullPath, Array.Empty<byte>());
                }
            }
            else
            {
                File.WriteAllBytes(fullPath, Array.Empty<byte>());
            }

            return fileName;
        }
    }

    private void SaveInternal(ZsaState state)
    {
        Directory.CreateDirectory(DataDirectory);
        var json = JsonSerializer.Serialize(state, ZsaJsonOptions.Default);
        var tempPath = StateFilePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, StateFilePath, overwrite: true);
    }

    private static void NormalizeState(ZsaState state)
    {
        state.OwnedMerch ??= new List<string>();
        state.OwnedGames ??= new List<string>();
        if (!state.OwnedGames.Contains("runner")) state.OwnedGames.Add("runner");
        if (!state.OwnedGames.Contains("bugblaster")) state.OwnedGames.Add("bugblaster");
        state.Achievements ??= new List<string>();
        state.SignedContracts ??= new List<SignedContractRecord>();
        state.RemarksLog ??= new List<RemarkEntry>();
        state.RecentNews ??= new List<NewsItem>();
        state.RedemptionQuest ??= new RedemptionQuestState();
        state.YearlyContractStats ??= new YearlyContractStats();
        state.GuardianStats ??= new GuardianStats();
        state.Settings ??= new ZsaSettings();
        state.AssistantConfig ??= new AssistantConfig();
        state.LegitymacjaProfile ??= new LegitymacjaProfile();
        state.Librus ??= new LibrusConnectionState();
        state.Librus.WeeklySchedule ??= new List<ScheduleDayDto>();
        state.Librus.ClassName ??= string.Empty;
        state.Librus.StudentDisplayName ??= string.Empty;
        if (string.IsNullOrWhiteSpace(state.Librus.SchoolName))
        {
            state.Librus.SchoolName = "Akademickie Technikum MANS w Łomży";
        }

        state.Terminarz ??= new List<TerminarzItem>();
        state.SecretEvent ??= new SecretEventState();
        state.SecretEvent.UnlockedEndings ??= new List<string>();

        state.LibrusAccountHash ??= string.Empty;
        state.Subscription ??= new PremiumSubscriptionState();
        state.BoundDevices ??= new List<BoundDeviceEntry>();
        state.TrollUsageTimestamps ??= new List<DateTimeOffset>();
        state.QuarantineLog ??= new List<QuarantineEntry>();
        state.HellSchedule ??= new HellScheduleState();
        state.HellSchedule.DislikedSubject ??= string.Empty;
        state.HellSchedule.ReasonText ??= string.Empty;
        state.ProfileAvatarDataUrl ??= string.Empty;
        state.AppliedGrantIds ??= new List<string>();
        state.PurchaseHistory ??= new List<string>();
        var normZcord = (state.ZcordTier ?? "free").Trim().ToLowerInvariant();
        state.ZcordTier = normZcord is "plus" or "pro" or "max" ? normZcord : "free";
        state.DailyCoinsDateIso ??= string.Empty;
        if (state.DailyExamCoinsEarned < 0) state.DailyExamCoinsEarned = 0;
        if (state.DailyGameCoinsEarned < 0) state.DailyGameCoinsEarned = 0;

        NormalizeSubscriptionDefaults(state);

        if (string.IsNullOrWhiteSpace(state.AssistantConfig.Provider))
        {
            state.AssistantConfig.Provider = "offline";
        }
        if (string.IsNullOrWhiteSpace(state.AssistantConfig.Model))
        {
            state.AssistantConfig.Model = "llama-3.1-8b-instant";
        }

        state.LegitymacjaProfile.ClassName ??= string.Empty;
        if (string.IsNullOrWhiteSpace(state.LegitymacjaProfile.SchoolName))
        {
            state.LegitymacjaProfile.SchoolName = "Akademickie Technikum MANS w Łomży";
        }
        if (string.IsNullOrWhiteSpace(state.LegitymacjaProfile.CardNumber))
        {
            state.LegitymacjaProfile.CardNumber = "ZSA/2026/NOWY";
        }
        if (string.IsNullOrWhiteSpace(state.LegitymacjaProfile.BirthDateText))
        {
            state.LegitymacjaProfile.BirthDateText = "—";
        }
        if (string.IsNullOrWhiteSpace(state.LegitymacjaProfile.StudentIdCode))
        {
            state.LegitymacjaProfile.StudentIdCode = "ZSA-MANS-000";
        }

        if (string.IsNullOrWhiteSpace(state.Settings.WallpaperMode))
        {
            state.Settings.WallpaperMode = "interactive";
        }

        var defaults = new ZsaSettings();
        bool needsV6Migration = state.Settings.SettingsSchemaVersion < 6;
        bool needsV7Migration = state.Settings.SettingsSchemaVersion < 7;
        bool needsV8Migration = state.Settings.SettingsSchemaVersion < 8;
        bool needsV9Migration = state.Settings.SettingsSchemaVersion < 9;
        bool needsV10Migration = state.Settings.SettingsSchemaVersion < 10;

        if (needsV6Migration)
        {
            if (state.Settings.BlockedGameSiteKeywords is null || state.Settings.BlockedGameSiteKeywords.Count == 0)
            {
                state.Settings.BlockedGameSiteKeywords = defaults.BlockedGameSiteKeywords;
            }
            else
            {
                MergeMissingKeywords(state.Settings.BlockedGameSiteKeywords, defaults.BlockedGameSiteKeywords);
            }

            if (state.Settings.BlockedAiKeywords is null || state.Settings.BlockedAiKeywords.Count == 0)
            {
                state.Settings.BlockedAiKeywords = defaults.BlockedAiKeywords;
            }
            else
            {
                MergeMissingKeywords(state.Settings.BlockedAiKeywords, defaults.BlockedAiKeywords);
            }

            if (state.Settings.BlockedGameProcesses is null || state.Settings.BlockedGameProcesses.Count == 0)
            {
                state.Settings.BlockedGameProcesses = defaults.BlockedGameProcesses;
            }
            else
            {
                MergeMissingKeywords(state.Settings.BlockedGameProcesses, defaults.BlockedGameProcesses);
            }

            if (state.Settings.BlockedInstallerKeywords is null || state.Settings.BlockedInstallerKeywords.Count == 0)
            {
                state.Settings.BlockedInstallerKeywords = defaults.BlockedInstallerKeywords;
            }
        }
        else
        {
            state.Settings.BlockedGameSiteKeywords ??= new List<string>();
            state.Settings.BlockedAiKeywords ??= new List<string>();
            state.Settings.BlockedGameProcesses ??= new List<string>();
            state.Settings.BlockedInstallerKeywords ??= new List<string>();
        }

        if (needsV7Migration)
        {
            if (!state.Librus.IsConnected &&
                string.Equals(state.LegitymacjaProfile.ClassName.Trim(), "3B AT Prog", StringComparison.OrdinalIgnoreCase))
            {
                state.LegitymacjaProfile.ClassName = string.Empty;
            }

            if (!state.Librus.IsConnected &&
                string.Equals(state.LegitymacjaProfile.CardNumber.Trim(), "ZSA/2026/3B", StringComparison.OrdinalIgnoreCase))
            {
                state.LegitymacjaProfile.CardNumber = "ZSA/2026/NOWY";
            }

            if (!state.Librus.IsConnected &&
                string.Equals(state.LegitymacjaProfile.StudentIdCode.Trim(), "3B-MANS-041", StringComparison.OrdinalIgnoreCase))
            {
                state.LegitymacjaProfile.StudentIdCode = "ZSA-MANS-000";
            }
        }

        if (needsV8Migration)
        {
            state.Settings.RealWindowsRebootOnUpdate = true;

            if (state.Settings.BlockedTorrentProcesses is null || state.Settings.BlockedTorrentProcesses.Count == 0)
            {
                state.Settings.BlockedTorrentProcesses = defaults.BlockedTorrentProcesses;
            }
            else
            {
                MergeMissingKeywords(state.Settings.BlockedTorrentProcesses, defaults.BlockedTorrentProcesses);
            }

            if (state.Settings.BlockedTorrentKeywords is null || state.Settings.BlockedTorrentKeywords.Count == 0)
            {
                state.Settings.BlockedTorrentKeywords = defaults.BlockedTorrentKeywords;
            }
            else
            {
                MergeMissingKeywords(state.Settings.BlockedTorrentKeywords, defaults.BlockedTorrentKeywords);
            }

            state.Settings.SettingsSchemaVersion = 8;
        }
        else
        {
            state.Settings.BlockedTorrentProcesses ??= new List<string>();
            state.Settings.BlockedTorrentKeywords ??= new List<string>();
        }

        if (needsV9Migration)
        {
            if (string.IsNullOrWhiteSpace(state.Settings.GitHubRepo))
            {
                state.Settings.GitHubRepo = defaults.GitHubRepo;
            }
            if (string.IsNullOrWhiteSpace(state.Settings.VeyonApprovalKeyword))
            {
                state.Settings.VeyonApprovalKeyword = defaults.VeyonApprovalKeyword;
            }

            if (state.Settings.BlockedBypassProcesses is null || state.Settings.BlockedBypassProcesses.Count == 0)
            {
                state.Settings.BlockedBypassProcesses = defaults.BlockedBypassProcesses;
            }
            else
            {
                MergeMissingKeywords(state.Settings.BlockedBypassProcesses, defaults.BlockedBypassProcesses);
            }

            if (state.Settings.BlockedBypassKeywords is null || state.Settings.BlockedBypassKeywords.Count == 0)
            {
                state.Settings.BlockedBypassKeywords = defaults.BlockedBypassKeywords;
            }
            else
            {
                MergeMissingKeywords(state.Settings.BlockedBypassKeywords, defaults.BlockedBypassKeywords);
            }

            state.Settings.SettingsSchemaVersion = 9;
        }
        else
        {
            state.Settings.BlockedBypassProcesses ??= new List<string>();
            state.Settings.BlockedBypassKeywords ??= new List<string>();
        }

        if (needsV10Migration)
        {
            if (string.IsNullOrWhiteSpace(state.Settings.GitHubRepo) ||
                string.Equals(state.Settings.GitHubRepo.Trim(), "ZSA-OS/ZSA-OS", StringComparison.OrdinalIgnoreCase))
            {
                state.Settings.GitHubRepo = "zsa-team/ZSA-OS";
            }

            state.Settings.SettingsSchemaVersion = 10;
        }

        state.Settings.BillingServerUrl = BillingEndpoint.Normalize(state.Settings.BillingServerUrl);

        state.Settings.GitHubRepo ??= defaults.GitHubRepo;
        state.Settings.VeyonApprovalKeyword ??= defaults.VeyonApprovalKeyword;
        state.Settings.TeacherWebhookUrl ??= string.Empty;
        state.Settings.VirusTotalApiKey ??= string.Empty;
        state.Settings.RoomNumber ??= string.Empty;
        state.Settings.ComputerNumberOrName ??= string.Empty;
        if (string.IsNullOrWhiteSpace(state.Settings.StationDisplayName) &&
            (!string.IsNullOrWhiteSpace(state.Settings.RoomNumber) || !string.IsNullOrWhiteSpace(state.Settings.ComputerNumberOrName)))
        {
            state.Settings.StationDisplayName = StationIdentityHelper.FormatStationName(
                state.Settings.RoomNumber,
                state.Settings.ComputerNumberOrName);
        }
        state.Settings.StationDisplayName ??= string.Empty;
        state.Settings.CoinFlipIntervalMinutes = Math.Clamp(
            state.Settings.CoinFlipIntervalMinutes <= 0 ? 10 : state.Settings.CoinFlipIntervalMinutes,
            1,
            60);
        state.Settings.PeriodicExamIntervalMinutes = Math.Clamp(state.Settings.PeriodicExamIntervalMinutes, 2, 30);
        state.Settings.SessionUpdateDelayMinutes = Math.Clamp(state.Settings.SessionUpdateDelayMinutes, 1, 60);

        if (state.MaxStrikes <= 0) state.MaxStrikes = 3;
        if (string.IsNullOrWhiteSpace(state.UserName)) state.UserName = Environment.UserName;
    }

    private static void NormalizeSubscriptionDefaults(ZsaState state)
    {
        var sub = state.Subscription;
        sub.PlanId = (sub.PlanId ?? "free").Trim().ToLowerInvariant();
        if (sub.PlanId is not ("free" or "monthly" or "annual" or "max" or "max_monthly" or "max_annual" or "ultra" or "ultra_monthly" or "ultra_annual"))
        {
            sub.PlanId = "free";
        }

        sub.BillingCycle = string.IsNullOrWhiteSpace(sub.BillingCycle) ? "none" : sub.BillingCycle.Trim().ToLowerInvariant();
        sub.ActivatedVia = string.IsNullOrWhiteSpace(sub.ActivatedVia) ? "none" : sub.ActivatedVia.Trim().ToLowerInvariant();
        sub.LicenseKeyMasked ??= string.Empty;

        if (sub.PlanId == "free")
        {
            sub.MaxDevices = 1;
            sub.HasTrollImmunity = false;
            sub.HasWindowsAccess = false;
            sub.HasTorrentExemption = false;
            sub.HasBypassExemption = false;
            sub.HasSilentVeyon = false;
            sub.TrollLimit5h = 0;
            sub.TrollLimitWeekly = 0;
            sub.CanTrollAllPcs = false;
            sub.CoinRewardBonusPercent = 0;
            sub.IncludesAllStoreAppsPro = false;
        }
        else if (sub.PlanId == "monthly")
        {
            sub.MaxDevices = Math.Max(2, sub.MaxDevices);
            if (sub.TrollLimit5h <= 0) sub.TrollLimit5h = 2;
            if (sub.TrollLimitWeekly <= 0) sub.TrollLimitWeekly = 6;
            sub.HasTrollImmunity = false;
            sub.HasWindowsAccess = false;
            sub.HasTorrentExemption = false;
            sub.HasBypassExemption = false;
            sub.HasSilentVeyon = false;
            sub.CanTrollAllPcs = false;
            sub.CoinRewardBonusPercent = 0;
            sub.IncludesAllStoreAppsPro = false;
        }
        else if (sub.PlanId == "annual")
        {
            sub.MaxDevices = Math.Max(3, sub.MaxDevices);
            if (sub.TrollLimit5h <= 0) sub.TrollLimit5h = 4;
            if (sub.TrollLimitWeekly <= 0) sub.TrollLimitWeekly = 15;
            sub.HasTrollImmunity = false;
            sub.HasWindowsAccess = false;
            sub.HasTorrentExemption = false;
            sub.HasBypassExemption = false;
            sub.HasSilentVeyon = false;
            sub.CanTrollAllPcs = false;
            sub.CoinRewardBonusPercent = 0;
            sub.IncludesAllStoreAppsPro = false;
        }
        else if (sub.PlanId is "max" or "max_monthly" or "max_annual")
        {
            sub.MaxDevices = Math.Max(5, sub.MaxDevices);
            if (sub.TrollLimit5h <= 0) sub.TrollLimit5h = 10;
            if (sub.TrollLimitWeekly <= 0) sub.TrollLimitWeekly = 40;
            sub.HasTrollImmunity = true;
            sub.HasWindowsAccess = true;
            sub.HasTorrentExemption = true;
            sub.HasBypassExemption = true;
            sub.HasSilentVeyon = true;
            sub.CanTrollAllPcs = true;
            sub.CoinRewardBonusPercent = 0;
            sub.IncludesAllStoreAppsPro = false;
        }
        else if (sub.PlanId is "ultra" or "ultra_monthly" or "ultra_annual")
        {
            sub.MaxDevices = Math.Max(10, sub.MaxDevices);
            if (sub.TrollLimit5h < 25) sub.TrollLimit5h = 25;
            if (sub.TrollLimitWeekly < 100) sub.TrollLimitWeekly = 100;
            sub.HasTrollImmunity = true;
            sub.HasWindowsAccess = true;
            sub.HasTorrentExemption = true;
            sub.HasBypassExemption = true;
            sub.HasSilentVeyon = true;
            sub.CanTrollAllPcs = true;
            sub.CoinRewardBonusPercent = 25;
            sub.IncludesAllStoreAppsPro = true;
        }
    }

    private static void MergeMissingKeywords(List<string> target, List<string> defaults)
    {
        var existing = new HashSet<string>(target, StringComparer.OrdinalIgnoreCase);
        foreach (var item in defaults)
        {
            if (existing.Add(item))
            {
                target.Add(item);
            }
        }
    }
}
