using System.Text;
using System.Text.Json;
using ZsaOs.Core.Models;
using ZsaOs.Core.Security;

namespace ZsaOs.Core.Services;

public sealed class StateStore : IDisposable
{
    private const string VaultFileLabel = "state";

    private readonly object _sync = new();
    private bool _runtimeLockEnabled;
    private FileStream? _lockFileStream;
    private FileStream? _vaultFileLockStream;

    private bool _isEncrypted;
    private long _currentEpoch;
    private bool _tamperDetected;
    private string _lastTamperReason = string.Empty;
    private bool _aclHardened;
    private bool _disposed;

    public string StateFilePath { get; }
    public string VaultDirectory { get; }
    public string DataDirectory { get; }
    public string SignaturesDirectory { get; }
    public string AccountsDirectory { get; }
    public string? LegacyStateFilePath { get; }

    public bool TamperDetected
    {
        get { lock (_sync) return _tamperDetected; }
    }

    public string LastTamperReason
    {
        get { lock (_sync) return _lastTamperReason; }
    }

    public StateStore(string? customStateFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customStateFilePath))
        {
            StateFilePath = Path.GetFullPath(customStateFilePath);
            VaultDirectory = Path.GetDirectoryName(StateFilePath) ?? AppContext.BaseDirectory;
            DataDirectory = VaultDirectory;

            if (StateFilePath.EndsWith(".zsadb", StringComparison.OrdinalIgnoreCase))
            {
                var siblingJson = Path.ChangeExtension(StateFilePath, ".json");
                if (File.Exists(siblingJson))
                {
                    LegacyStateFilePath = siblingJson;
                }
                else
                {
                    var dirName = Path.GetFileName(VaultDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    if (string.Equals(dirName, "vault", StringComparison.OrdinalIgnoreCase))
                    {
                        var parentDir = Path.GetDirectoryName(VaultDirectory);
                        if (!string.IsNullOrWhiteSpace(parentDir))
                        {
                            LegacyStateFilePath = Path.Combine(parentDir, "state.json");
                        }
                    }
                    else
                    {
                        LegacyStateFilePath = siblingJson;
                    }
                }
            }
        }
        else
        {
            DataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZSA_OS");
            VaultDirectory = Path.Combine(DataDirectory, "vault");
            StateFilePath = Path.Combine(VaultDirectory, "state.zsadb");
            LegacyStateFilePath = Path.Combine(DataDirectory, "state.json");
        }

        SignaturesDirectory = Path.Combine(DataDirectory, "signatures");
        AccountsDirectory = Path.Combine(DataDirectory, "accounts");
    }

    public bool AcquireRuntimeLock()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(VaultDirectory);
                if (_lockFileStream is null)
                {
                    var lockPath = Path.Combine(VaultDirectory, ".vault.lock");
                    try
                    {
                        if (File.Exists(lockPath))
                        {
                            File.SetAttributes(lockPath, FileAttributes.Normal);
                        }
                    }
                    catch
                    {
                    }

                    _lockFileStream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    try
                    {
                        File.SetAttributes(lockPath, FileAttributes.Hidden | FileAttributes.System);
                    }
                    catch
                    {
                    }
                }

                _runtimeLockEnabled = true;
                AcquireVaultFileExclusiveHandleInternal();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public void ReleaseRuntimeLock()
    {
        lock (_sync)
        {
            _runtimeLockEnabled = false;
            ReleaseVaultFileExclusiveHandleInternal();

            if (_lockFileStream is not null)
            {
                try { _lockFileStream.Dispose(); } catch { }
                _lockFileStream = null;
            }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _runtimeLockEnabled = false;
            ReleaseVaultFileExclusiveHandleInternal();

            if (_lockFileStream is not null)
            {
                try { _lockFileStream.Dispose(); } catch { }
                _lockFileStream = null;
            }
        }
    }

    public void ClearIntegrityRecord()
    {
        EncryptedVaultCrypto.ClearIntegrityRecordForPath(StateFilePath);
    }

    public VaultIntegritySnapshot GetVaultIntegritySnapshot()
    {
        lock (_sync)
        {
            return new VaultIntegritySnapshot
            {
                IsEncrypted = _isEncrypted,
                Algorithm = EncryptedVaultCrypto.AlgorithmName,
                Epoch = _currentEpoch,
                TamperDetected = _tamperDetected,
                LastTamperReason = _lastTamperReason,
                AclHardened = _aclHardened,
                VaultPath = StateFilePath
            };
        }
    }

    public string ExportDecryptedJsonForAdmin()
    {
        lock (_sync)
        {
            return WithVaultUnlocked(() =>
            {
                if (!File.Exists(StateFilePath))
                {
                    return "{}";
                }

                var result = EncryptedVaultCrypto.UnsealFromFile(StateFilePath, VaultFileLabel, verifyIntegrity: true);
                if (result.Status is VaultReadStatus.Success or VaultReadStatus.LegacyPlaintext &&
                    result.Plaintext is not null)
                {
                    return Encoding.UTF8.GetString(result.Plaintext);
                }

                return JsonSerializer.Serialize(new
                {
                    error = result.Status.ToString(),
                    reason = result.Reason,
                    vaultPath = StateFilePath
                }, ZsaJsonOptions.Default);
            });
        }
    }

    public ZsaState Load()
    {
        lock (_sync)
        {
            return WithVaultUnlocked(() =>
            {
                try
                {
                    if (!File.Exists(StateFilePath))
                    {
                        // Detect deletion of a previously initialized encrypted vault
                        if (EncryptedVaultCrypto.HasIntegrityRecord(StateFilePath))
                        {
                            return TriggerTamperLockdown("Encrypted vault file missing despite existing integrity record.");
                        }

                        // Seamless first-time migration from legacy state.json -> vault\state.zsadb
                        if (!string.IsNullOrWhiteSpace(LegacyStateFilePath) &&
                            !string.Equals(LegacyStateFilePath, StateFilePath, StringComparison.OrdinalIgnoreCase) &&
                            File.Exists(LegacyStateFilePath))
                        {
                            ZsaState? migrated = null;
                            try
                            {
                                var legacyJson = File.ReadAllText(LegacyStateFilePath);
                                migrated = JsonSerializer.Deserialize<ZsaState>(legacyJson, ZsaJsonOptions.Default);
                            }
                            catch
                            {
                                migrated = null;
                            }

                            migrated ??= new ZsaState();
                            migrated.Settings ??= new ZsaSettings();
                            migrated.Settings.BillingServerUrlAdminOverride = false;
                            NormalizeState(migrated);
                            SaveInternal(migrated);
                            EncryptedVaultCrypto.ZeroFillAndDelete(LegacyStateFilePath);
                            return migrated;
                        }

                        var initial = new ZsaState();
                        NormalizeState(initial);
                        SaveInternal(initial);
                        return initial;
                    }

                    var read = EncryptedVaultCrypto.UnsealFromFile(StateFilePath, VaultFileLabel, verifyIntegrity: true);

                    if (read.Status is VaultReadStatus.TamperDetected or VaultReadStatus.RollbackDetected)
                    {
                        return TriggerTamperLockdown(read.Reason);
                    }

                    if (read.Status == VaultReadStatus.LegacyPlaintext && read.Plaintext is not null)
                    {
                        var legacyText = Encoding.UTF8.GetString(read.Plaintext);
                        var state = JsonSerializer.Deserialize<ZsaState>(legacyText, ZsaJsonOptions.Default) ?? new ZsaState();
                        state.Settings ??= new ZsaSettings();
                        state.Settings.BillingServerUrlAdminOverride = false;
                        NormalizeState(state);
                        // Immediately encrypt legacy plaintext file in-place and establish integrity record
                        SaveInternal(state);
                        return state;
                    }

                    if (read.Status == VaultReadStatus.Success && read.Plaintext is not null)
                    {
                        var json = Encoding.UTF8.GetString(read.Plaintext);
                        var state = JsonSerializer.Deserialize<ZsaState>(json, ZsaJsonOptions.Default);
                        if (state is null)
                        {
                            return TriggerTamperLockdown("Decrypted vault payload is null.");
                        }

                        _isEncrypted = true;
                        _currentEpoch = read.Epoch;
                        _tamperDetected = false;
                        _lastTamperReason = string.Empty;

                        var previousUrl = state.Settings?.BillingServerUrl;
                        var previousSchema = state.Settings?.SettingsSchemaVersion;
                        NormalizeState(state);
                        if (state.Settings is { } updated &&
                            (previousUrl != updated.BillingServerUrl || previousSchema != updated.SettingsSchemaVersion))
                        {
                            try { SaveInternal(state); }
                            catch (IOException) { }
                            catch (UnauthorizedAccessException) { }
                        }

                        return state;
                    }

                    return TriggerTamperLockdown("Unexpected vault read failure.");
                }
                catch (JsonException ex)
                {
                    return TriggerTamperLockdown($"Vault JSON deserialization failed: {ex.Message}");
                }
                catch
                {
                    var fallback = new ZsaState();
                    NormalizeState(fallback);
                    return fallback;
                }
            });
        }
    }

    public void Save(ZsaState state)
    {
        lock (_sync)
        {
            NormalizeState(state);
            WithVaultUnlocked(() => SaveInternal(state));
        }
    }

    public void Save(ZsaState state, bool allowCustomBillingUrl)
    {
        lock (_sync)
        {
            state.Settings ??= new ZsaSettings();
            if (allowCustomBillingUrl)
            {
                var candidate = BillingEndpoint.PinOrAllowAdminOverride(state.Settings.BillingServerUrl, allowAdminOverride: true);
                state.Settings.BillingServerUrl = candidate;
                state.Settings.BillingServerUrlAdminOverride = !string.Equals(
                    candidate,
                    BillingEndpoint.DefaultUrl,
                    StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                state.Settings.BillingServerUrlAdminOverride = false;
                state.Settings.BillingServerUrl = BillingEndpoint.DefaultUrl;
            }

            NormalizeState(state);
            WithVaultUnlocked(() => SaveInternal(state));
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
            var targetPath = Path.Combine(AccountsDirectory, $"{safeHash}.zsadb");
            var legacyJsonPath = Path.Combine(AccountsDirectory, $"{safeHash}.json");
            var jsonBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(state, ZsaJsonOptions.Default));
            EncryptedVaultCrypto.SealToFile(targetPath, jsonBytes, $"account:{safeHash}", trackIntegrity: true, applyHardening: true);
            if (File.Exists(legacyJsonPath))
            {
                EncryptedVaultCrypto.ZeroFillAndDelete(legacyJsonPath);
            }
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
                var zsadbPath = Path.Combine(AccountsDirectory, $"{safeHash}.zsadb");
                var legacyJsonPath = Path.Combine(AccountsDirectory, $"{safeHash}.json");
                var label = $"account:{safeHash}";

                if (File.Exists(zsadbPath))
                {
                    var result = EncryptedVaultCrypto.UnsealFromFile(zsadbPath, label, verifyIntegrity: true);
                    if (result.Status != VaultReadStatus.Success || result.Plaintext is null)
                    {
                        return null;
                    }

                    var loaded = JsonSerializer.Deserialize<ZsaState>(Encoding.UTF8.GetString(result.Plaintext), ZsaJsonOptions.Default);
                    if (loaded is null)
                    {
                        return null;
                    }

                    NormalizeState(loaded);
                    return loaded;
                }

                // Do not fall back to legacy plaintext if encrypted account vault was previously initialized and deleted
                if (EncryptedVaultCrypto.HasIntegrityRecord(zsadbPath))
                {
                    return null;
                }

                if (!File.Exists(legacyJsonPath))
                {
                    return null;
                }

                var legacyJson = File.ReadAllText(legacyJsonPath);
                var migrated = JsonSerializer.Deserialize<ZsaState>(legacyJson, ZsaJsonOptions.Default);
                if (migrated is null)
                {
                    return null;
                }

                migrated.Settings ??= new ZsaSettings();
                migrated.Settings.BillingServerUrlAdminOverride = false;
                NormalizeState(migrated);

                // Immediately migrate legacy account profile to encrypted .zsadb and zero-fill delete .json
                Directory.CreateDirectory(AccountsDirectory);
                var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(migrated, ZsaJsonOptions.Default));
                EncryptedVaultCrypto.SealToFile(zsadbPath, bytes, label, trackIntegrity: true, applyHardening: true);
                EncryptedVaultCrypto.ZeroFillAndDelete(legacyJsonPath);

                return migrated;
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

    private ZsaState TriggerTamperLockdown(string reason)
    {
        _tamperDetected = true;
        _lastTamperReason = string.IsNullOrWhiteSpace(reason) ? "Vault integrity verification failed." : reason;
        _isEncrypted = EncryptedVaultCrypto.HasIntegrityRecord(StateFilePath);

        var lockdown = new ZsaState
        {
            IsPremium = false,
            PremiumExpiresAt = null,
            TrialUsed = true,
            IsTrialActive = false,
            TrialExpiredPromptPending = false,
            AiPassExpiresAt = null,
            GamesPassExpiresAt = null,
            TeacherExemptionExpiresAt = null,
            ZSendProExpiresAt = null,
            ZcordTier = "free",
            ZcordExpiresAt = null,
            SecurityBypassAttempts = 1,
            Subscription = new PremiumSubscriptionState { PlanId = "free", BillingCycle = "none", ActivatedVia = "none" },
            Settings = new ZsaSettings
            {
                GuardianEnabled = true,
                BillingServerUrl = BillingEndpoint.DefaultUrl,
                BillingServerUrlAdminOverride = false
            }
        };

        NormalizeState(lockdown);
        return lockdown;
    }

    private void SaveInternal(ZsaState state)
    {
        Directory.CreateDirectory(VaultDirectory);
        var json = JsonSerializer.Serialize(state, ZsaJsonOptions.Default);
        var utf8Bytes = Encoding.UTF8.GetBytes(json);
        var result = EncryptedVaultCrypto.SealToFile(
            StateFilePath,
            utf8Bytes,
            VaultFileLabel,
            trackIntegrity: true,
            applyHardening: true);

        _isEncrypted = true;
        _currentEpoch = result.Epoch;
        _aclHardened = result.AclHardened;
    }

    private T WithVaultUnlocked<T>(Func<T> action)
    {
        ReleaseVaultFileExclusiveHandleInternal();
        try
        {
            return action();
        }
        finally
        {
            if (_runtimeLockEnabled && !_disposed)
            {
                AcquireVaultFileExclusiveHandleInternal();
            }
        }
    }

    private void WithVaultUnlocked(Action action)
    {
        ReleaseVaultFileExclusiveHandleInternal();
        try
        {
            action();
        }
        finally
        {
            if (_runtimeLockEnabled && !_disposed)
            {
                AcquireVaultFileExclusiveHandleInternal();
            }
        }
    }

    private void AcquireVaultFileExclusiveHandleInternal()
    {
        if (_vaultFileLockStream is not null || !File.Exists(StateFilePath))
        {
            return;
        }

        try
        {
            _vaultFileLockStream = new FileStream(StateFilePath, FileMode.Open, FileAccess.Read, FileShare.None);
        }
        catch
        {
            // Non-fatal if OS/AV briefly inspects the file
        }
    }

    private void ReleaseVaultFileExclusiveHandleInternal()
    {
        if (_vaultFileLockStream is not null)
        {
            try { _vaultFileLockStream.Dispose(); } catch { }
            _vaultFileLockStream = null;
        }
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
        bool needsV11Migration = state.Settings.SettingsSchemaVersion < 11;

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

        if (needsV11Migration)
        {
            if (state.Settings.BlockedBypassProcesses is null || state.Settings.BlockedBypassProcesses.Count == 0)
            {
                state.Settings.BlockedBypassProcesses = defaults.BlockedBypassProcesses;
            }
            else
            {
                MergeMissingKeywords(state.Settings.BlockedBypassProcesses, GuardianRules.DefaultMitmAndReverseProcesses);
            }

            if (state.Settings.BlockedBypassKeywords is null || state.Settings.BlockedBypassKeywords.Count == 0)
            {
                state.Settings.BlockedBypassKeywords = defaults.BlockedBypassKeywords;
            }
            else
            {
                MergeMissingKeywords(state.Settings.BlockedBypassKeywords, GuardianRules.DefaultMitmAndReverseKeywords);
            }

            state.Settings.SettingsSchemaVersion = 11;
        }

        state.Settings.BillingServerUrl = BillingEndpoint.PinOrAllowAdminOverride(
            state.Settings.BillingServerUrl,
            allowAdminOverride: state.Settings.BillingServerUrlAdminOverride);

        state.Settings.GitHubRepo ??= defaults.GitHubRepo;
        state.Settings.VeyonApprovalKeyword ??= defaults.VeyonApprovalKeyword;
        state.Settings.TeacherWebhookUrl ??= string.Empty;
        state.Settings.VirusTotalApiKey ??= string.Empty;
        state.Settings.DeviceAuthToken ??= string.Empty;
        state.Settings.DeviceAuthSecret ??= string.Empty;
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

    private static void MergeMissingKeywords(List<string> target, IEnumerable<string> defaults)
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
