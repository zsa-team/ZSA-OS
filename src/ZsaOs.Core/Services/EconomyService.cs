using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;

namespace ZsaOs.Core.Services;

public sealed class EconomyService
{
    public const int PremiumPermanentPrice = 2400;
    public const int PremiumCoinPrice = 2400;
    public const int MaxCoinPrice = 4800;
    public const int UltraCoinPrice = 7500;
    public const int ZetProCoinPrice = 1200;
    public const int ZcordPlusCoinPrice = 950;
    public const int ZcordProCoinPrice = 1800;
    public const int ZcordMaxCoinPrice = 3000;
    public const int MaxDailyExamCoins = 30;
    public const int MaxDailyGameCoins = 45;
    public const int MaxSingleGameRunCoins = 15;
    public const int RedemptionPassMinutes = 60;
    public const int RedemptionBonusPoints = 40;
    public const int WheelCooldownMinutes = 10;
    public const int WheelSkipCooldownCost = 20;
    public const int StudentSessionMinutes = 40;

    private readonly object _sync = new();
    private readonly StateStore _store;
    private ZsaState _state;
    private DateTimeOffset? _adminSessionExpiresAt;
    private DateTimeOffset? _accountSessionExpiresAt;

    public EconomyService(StateStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _state = _store.Load();

        // ZSA OS 9.4.3: Always re-enable Guardian on boot/startup and clear any leftover teacher exemption so reboot always re-locks Guardian.
        bool changed = false;
        if (!_state.Settings.GuardianEnabled)
        {
            _state.Settings.GuardianEnabled = true;
            changed = true;
        }

        if (_state.TeacherExemptionExpiresAt.HasValue)
        {
            _state.TeacherExemptionExpiresAt = null;
            changed = true;
        }

        if (changed)
        {
            SaveStateInternal();
        }
    }

    public StateStore Store => _store;

    public static (string Title, int Level, int NextRankPoints) CalculateRank(int points)
    {
        if (points < -100) return ("Niewolnik Kontraktu", 0, -100);
        if (points < 0) return ("Zagrożony Kontraktem", 1, 0);
        if (points < 150) return ("Pierwszak ZSA", 2, 150);
        if (points < 400) return ("Adept INF.03", 3, 400);
        if (points < 800) return ("Technik Programista ZSA", 4, 800);
        if (points < 1500) return ("Strażnik Dyscypliny MANS", 5, 1500);
        return ("Dyrektor Generalny ZSA", 6, 1500);
    }

    public ZsaStateSnapshot GetSnapshot(NewsItem? currentNews = null)
    {
        lock (_sync)
        {
            RefreshExpirations();
            var (rankTitle, rankLevel, nextRankPoints) = CalculateRank(_state.Points);
            var now = DateTimeOffset.Now;
            EnsureDailyCoinTrackingCurrent(now);

            int aiRemaining = _state.AiPassExpiresAt.HasValue && _state.AiPassExpiresAt > now
                ? (int)Math.Ceiling((_state.AiPassExpiresAt.Value - now).TotalSeconds)
                : 0;

            int gamesRemaining = _state.GamesPassExpiresAt.HasValue && _state.GamesPassExpiresAt > now
                ? (int)Math.Ceiling((_state.GamesPassExpiresAt.Value - now).TotalSeconds)
                : 0;

            int teacherExemptionRemaining = _state.TeacherExemptionExpiresAt.HasValue && _state.TeacherExemptionExpiresAt > now
                ? (int)Math.Ceiling((_state.TeacherExemptionExpiresAt.Value - now).TotalSeconds)
                : 0;

            ZsaSettings effectiveSettings = _state.Settings;
            if (ZsaEdition.IsDemoPresentation)
            {
                effectiveSettings = JsonSerializer.Deserialize<ZsaSettings>(
                    JsonSerializer.Serialize(_state.Settings, ZsaJsonOptions.Default),
                    ZsaJsonOptions.Default) ?? new ZsaSettings();
                effectiveSettings.AdsEnabled = false;
                effectiveSettings.CoinFlipRebootEnabled = false;
                effectiveSettings.MultiplayerTrollsOptIn = false;
            }

            int wheelCooldownRemaining = 0;
            if (_state.LastWheelSpinAt.HasValue)
            {
                var nextFreeAt = _state.LastWheelSpinAt.Value.AddMinutes(WheelCooldownMinutes);
                if (nextFreeAt > now)
                {
                    wheelCooldownRemaining = (int)Math.Ceiling((nextFreeAt - now).TotalSeconds);
                }
            }

            var latestNews = currentNews ?? _state.RecentNews.FirstOrDefault() ?? NewsBank.GetRandomSatiricalNews();
            var trollQuota = GetTrollQuotaStatusInternal(now);
            bool adminActive = IsAdminSessionActiveInternal(now);
            bool isUltra = adminActive || IsUltraInternal();
            bool isMax = adminActive || IsMaxInternal() || isUltra;
            bool isPremium = adminActive || _state.IsPremium;
            bool hasZSendPro = isUltra || (_state.ZSendProExpiresAt.HasValue && _state.ZSendProExpiresAt > now);
            string effectiveZcordTier = isUltra ? "max" : GetStoredActiveZcordTierInternal(now);
            bool includesAllStoreAppsPro = isUltra || _state.Subscription.IncludesAllStoreAppsPro;
            var stationDisplayName = string.IsNullOrWhiteSpace(_state.Settings.StationDisplayName)
                ? StationIdentityHelper.FormatStationName(_state.Settings.RoomNumber, _state.Settings.ComputerNumberOrName)
                : _state.Settings.StationDisplayName;
            var clonedSub = CloneSubscription(_state.Subscription);
            int effectiveMaxDevices = isUltra ? 10
                : isMax ? 5
                : (isPremium && string.Equals(clonedSub.PlanId, "annual", StringComparison.OrdinalIgnoreCase)) ? 3
                : isPremium ? 2
                : 1;
            clonedSub.MaxDevices = Math.Max(effectiveMaxDevices, clonedSub.MaxDevices);

            return new ZsaStateSnapshot
            {
                UserName = _state.UserName,
                Points = _state.Points,
                Coins = _state.Coins,
                RankTitle = rankTitle,
                RankLevel = rankLevel,
                NextRankPoints = nextRankPoints,
                IsPremium = isPremium,
                IsMax = isMax,
                IsUltra = isUltra,
                HasZSendAnywherePro = hasZSendPro,
                ZSendProExpiresAt = _state.ZSendProExpiresAt,
                ZcordTier = effectiveZcordTier,
                ZcordExpiresAt = _state.ZcordExpiresAt,
                DailyExamCoinsEarned = _state.DailyExamCoinsEarned,
                DailyGameCoinsEarned = _state.DailyGameCoinsEarned,
                MaxDailyExamCoins = MaxDailyExamCoins,
                MaxDailyGameCoins = MaxDailyGameCoins,
                IncludesAllStoreAppsPro = includesAllStoreAppsPro,
                PremiumExpiresAt = _state.PremiumExpiresAt,
                TrialUsed = _state.TrialUsed,
                IsTrialActive = _state.IsTrialActive,
                TrialExpiredPromptPending = _state.TrialExpiredPromptPending,
                ActiveTheme = _state.ActiveTheme,
                RoomNumber = _state.Settings.RoomNumber,
                ComputerNumberOrName = _state.Settings.ComputerNumberOrName,
                StationDisplayName = stationDisplayName,
                LibrusAccountHash = _state.LibrusAccountHash,
                Subscription = clonedSub,
                BoundDevices = _state.BoundDevices.Select(d => new BoundDeviceEntry
                {
                    DeviceId = d.DeviceId,
                    DeviceName = d.DeviceName,
                    FirstSeenAt = d.FirstSeenAt,
                    LastSeenAt = d.LastSeenAt,
                    IsCurrentDevice = d.IsCurrentDevice
                }).ToList(),
                TrollQuota = trollQuota,
                QuarantineLog = _state.QuarantineLog.Select(q => new QuarantineEntry
                {
                    Id = q.Id,
                    OriginalFileName = q.OriginalFileName,
                    OriginalPath = q.OriginalPath,
                    QuarantinePath = q.QuarantinePath,
                    Reason = q.Reason,
                    Engine = q.Engine,
                    QuarantinedAt = q.QuarantinedAt,
                    SizeBytes = q.SizeBytes
                }).ToList(),
                SecurityBypassAttempts = _state.SecurityBypassAttempts,
                HellSchedule = new HellScheduleState
                {
                    Active = _state.HellSchedule.Active,
                    DislikedSubject = _state.HellSchedule.DislikedSubject,
                    ReasonText = _state.HellSchedule.ReasonText,
                    ExpiresAt = _state.HellSchedule.ExpiresAt
                },
                BillingConfig = new BillingPublicConfig(),
                AiPassRemainingSec = aiRemaining,
                GamesPassRemainingSec = gamesRemaining,
                ViolationStrikes = _state.ViolationStrikes,
                MaxStrikes = _state.MaxStrikes,
                ContractLockActive = _state.ContractLockActive,
                ShieldCount = _state.ShieldCount,
                ExamSkipTokens = _state.ExamSkipTokens,
                LastWheelSpinAt = _state.LastWheelSpinAt,
                WheelCooldownRemainingSec = wheelCooldownRemaining,
                GuardianStats = new GuardianStats
                {
                    AiBlocked = _state.GuardianStats.AiBlocked,
                    GamesBlocked = _state.GuardianStats.GamesBlocked,
                    InstallersIntercepted = _state.GuardianStats.InstallersIntercepted,
                    UsbSharesCreated = _state.GuardianStats.UsbSharesCreated,
                    TorrentsBlocked = _state.GuardianStats.TorrentsBlocked,
                    BypassToolsBlocked = _state.GuardianStats.BypassToolsBlocked
                },
                RedemptionQuest = new RedemptionQuestState
                {
                    AdsWatched = _state.RedemptionQuest.AdsWatched,
                    AdsRequired = _state.RedemptionQuest.AdsRequired,
                    NewsViewed = _state.RedemptionQuest.NewsViewed,
                    NewsRequired = _state.RedemptionQuest.NewsRequired,
                    ExamPassed = _state.RedemptionQuest.ExamPassed,
                    Active = _state.RedemptionQuest.Active
                },
                YearlyContractStats = new YearlyContractStats
                {
                    Year = _state.YearlyContractStats.Year,
                    TotalSigned = _state.YearlyContractStats.TotalSigned,
                    DeltaPercent = _state.YearlyContractStats.DeltaPercent,
                    TrendLabel = _state.YearlyContractStats.TrendLabel
                },
                OwnedMerch = _state.OwnedMerch.ToList(),
                OwnedGames = _state.OwnedGames.ToList(),
                Achievements = _state.Achievements.ToList(),
                SignedContracts = _state.SignedContracts.ToList(),
                RemarksLog = _state.RemarksLog.Take(40).ToList(),
                Catalog = CatalogData.CreateCatalogSnapshot(),
                Settings = effectiveSettings,
                AssistantConfig = new AssistantConfig
                {
                    Provider = _state.AssistantConfig.Provider,
                    Model = _state.AssistantConfig.Model,
                    ApiKey = _state.AssistantConfig.ApiKey,
                    CustomEndpoint = _state.AssistantConfig.CustomEndpoint,
                    MascotX = _state.AssistantConfig.MascotX,
                    MascotY = _state.AssistantConfig.MascotY,
                    MascotCollapsed = _state.AssistantConfig.MascotCollapsed
                },
                LegitymacjaProfile = new LegitymacjaProfile
                {
                    FullName = string.IsNullOrWhiteSpace(_state.LegitymacjaProfile.FullName)
                        ? _state.UserName
                        : _state.LegitymacjaProfile.FullName,
                    ClassName = _state.LegitymacjaProfile.ClassName,
                    SchoolName = _state.LegitymacjaProfile.SchoolName,
                    CardNumber = _state.LegitymacjaProfile.CardNumber,
                    BirthDateText = _state.LegitymacjaProfile.BirthDateText,
                    StudentIdCode = _state.LegitymacjaProfile.StudentIdCode,
                    PrivacyMaskEnabled = _state.LegitymacjaProfile.PrivacyMaskEnabled,
                    AvatarBase64 = _state.LegitymacjaProfile.AvatarBase64
                },
                WeeklySchedule = _state.Librus.IsConnected
                    ? _state.Librus.WeeklySchedule.ToList()
                    : new List<ScheduleDayDto>(),
                LiveSchedule = SchoolScheduleData.GetCurrentStatus(
                    DateTime.Now,
                    _state.Librus.IsConnected ? _state.Librus.WeeklySchedule : null,
                    _state.Librus.ClassName),
                CurrentNews = latestNews,
                RecentNews = _state.RecentNews.Take(8).ToList(),
                Librus = new LibrusConnectionState
                {
                    IsConnected = _state.Librus.IsConnected,
                    IsDemoMode = _state.Librus.IsDemoMode,
                    ClassName = _state.Librus.ClassName,
                    StudentDisplayName = _state.Librus.StudentDisplayName,
                    SchoolName = _state.Librus.SchoolName,
                    SyncedAt = _state.Librus.SyncedAt,
                    WeeklySchedule = _state.Librus.WeeklySchedule.ToList()
                },
                Terminarz = _state.Terminarz.Select(t => new TerminarzItem
                {
                    Id = t.Id,
                    DateIso = t.DateIso,
                    DayKey = t.DayKey,
                    Type = t.Type,
                    Subject = t.Subject,
                    Topic = t.Topic,
                    Room = t.Room,
                    FromLibrus = t.FromLibrus,
                    IsDone = t.IsDone
                }).ToList(),
                SecretEvent = new SecretEventState
                {
                    UnlockedEndings = _state.SecretEvent.UnlockedEndings.ToList(),
                    TotalRuns = _state.SecretEvent.TotalRuns,
                    BossesDefeated = _state.SecretEvent.BossesDefeated,
                    ErnestDefeated = _state.SecretEvent.ErnestDefeated,
                    AgentPDefeated = _state.SecretEvent.AgentPDefeated,
                    WolodymyrDefeated = _state.SecretEvent.WolodymyrDefeated,
                    LastPlayedAt = _state.SecretEvent.LastPlayedAt
                },
                LastUpdateChangelog = _state.LastUpdateChangelog is null
                    ? null
                    : new PendingUpdateChangelog
                    {
                        Version = _state.LastUpdateChangelog.Version,
                        Title = _state.LastUpdateChangelog.Title,
                        Highlights = _state.LastUpdateChangelog.Highlights.ToList(),
                        CreatedAt = _state.LastUpdateChangelog.CreatedAt
                    },
                FlashcardsMasteredCount = _state.FlashcardsMasteredCount,
                ExcusesGeneratedCount = _state.ExcusesGeneratedCount,
                ProfileAvatarDataUrl = _state.ProfileAvatarDataUrl,
                AccountTwoFactorEnabled = _state.AccountTwoFactorEnabled,
                AccountSessionExpiresAt = GetActiveStudentSessionExpiresAtInternal(now),
                AppliedGrantIds = _state.AppliedGrantIds.ToList(),
                PurchaseHistory = _state.PurchaseHistory.ToList(),
                IsAdminSessionActive = adminActive,
                AdminSessionExpiresAt = adminActive ? _adminSessionExpiresAt : null,
                TeacherExemptionExpiresAt = _state.TeacherExemptionExpiresAt,
                TeacherExemptionRemainingSec = teacherExemptionRemaining,
                VaultIntegrity = _store.GetVaultIntegritySnapshot()
            };
        }
    }

    public bool IsAdminSessionActive
    {
        get
        {
            lock (_sync)
            {
                return IsAdminSessionActiveInternal(DateTimeOffset.Now);
            }
        }
    }

    public DateTimeOffset? AdminSessionExpiresAt
    {
        get
        {
            lock (_sync)
            {
                return IsAdminSessionActiveInternal(DateTimeOffset.Now) ? _adminSessionExpiresAt : null;
            }
        }
    }

    public void ActivateAdminSession(DateTimeOffset expiresAt)
    {
        lock (_sync)
        {
            // Ephemeral RAM-only admin elevation — NEVER persisted to state.json
            _adminSessionExpiresAt = expiresAt;
        }
    }

    public void RevokeAdminSession()
    {
        lock (_sync)
        {
            _adminSessionExpiresAt = null;
        }
    }

    public bool HasActiveAiPass()
    {
        lock (_sync)
        {
            RefreshExpirations();
            var now = DateTimeOffset.Now;
            return IsAdminSessionActiveInternal(now) ||
                   _state.IsPremium ||
                   (_state.AiPassExpiresAt.HasValue && _state.AiPassExpiresAt > now);
        }
    }

    public bool HasActiveGamesPass()
    {
        lock (_sync)
        {
            RefreshExpirations();
            var now = DateTimeOffset.Now;
            return IsAdminSessionActiveInternal(now) ||
                   _state.IsPremium ||
                   (_state.GamesPassExpiresAt.HasValue && _state.GamesPassExpiresAt > now);
        }
    }

    public bool IsUltra()
    {
        lock (_sync)
        {
            RefreshExpirations();
            return IsAdminSessionActiveInternal(DateTimeOffset.Now) || IsUltraInternal();
        }
    }

    public bool IsMax()
    {
        lock (_sync)
        {
            RefreshExpirations();
            return IsAdminSessionActiveInternal(DateTimeOffset.Now) || IsMaxInternal() || IsUltraInternal();
        }
    }

    public bool IsMaxOrUltra() => IsMax();

    public bool CanAccessThemeSettings
    {
        get
        {
            lock (_sync)
            {
                RefreshExpirations();
                return IsAdminSessionActiveInternal(DateTimeOffset.Now) ||
                       _state.IsPremium ||
                       IsMaxInternal() ||
                       IsUltraInternal();
            }
        }
    }

    public bool CanAccessSecuritySettings
    {
        get
        {
            lock (_sync)
            {
                RefreshExpirations();
                return IsAdminSessionActiveInternal(DateTimeOffset.Now) ||
                       IsMaxInternal() ||
                       IsUltraInternal();
            }
        }
    }

    public bool ShouldSuppressAutoExams
    {
        get
        {
            lock (_sync)
            {
                RefreshExpirations();
                return IsAdminSessionActiveInternal(DateTimeOffset.Now) ||
                       _state.IsPremium ||
                       IsMaxInternal() ||
                       IsUltraInternal();
            }
        }
    }

    public bool HasZSendAnywherePro()
    {
        lock (_sync)
        {
            RefreshExpirations();
            var now = DateTimeOffset.Now;
            return IsAdminSessionActiveInternal(now) ||
                   IsUltraInternal() ||
                   (_state.ZSendProExpiresAt.HasValue && _state.ZSendProExpiresAt > now);
        }
    }

    public string GetEffectiveZcordTier()
    {
        lock (_sync)
        {
            RefreshExpirations();
            var now = DateTimeOffset.Now;
            if (IsAdminSessionActiveInternal(now) || IsUltraInternal())
            {
                return "max";
            }
            return GetStoredActiveZcordTierInternal(now);
        }
    }

    public PurchaseResult ActivateZcordTier(
        string tierOrPlanId = "zcord_plus_monthly",
        string activatedVia = "stripe",
        int? days = null,
        DateTimeOffset? explicitExpiresAt = null)
    {
        lock (_sync)
        {
            RefreshExpirations();
            var now = DateTimeOffset.Now;
            var norm = (tierOrPlanId ?? "zcord_plus_monthly").Trim().ToLowerInvariant();
            string tier = norm switch
            {
                "max" or "zcord_max" or "zcord_max_monthly" or "zcord_max_annual" => "max",
                "pro" or "zcord_pro" or "zcord_pro_monthly" or "zcord_pro_annual" => "pro",
                "plus" or "zcord_plus" or "zcord_plus_monthly" or "zcord_plus_annual" => "plus",
                _ => "free"
            };

            if (tier == "free")
            {
                return new PurchaseResult(false, $"Nieznany pakiet ZCord: {tierOrPlanId}.", _state.Coins);
            }

            bool isAnnual = norm.EndsWith("_annual", StringComparison.Ordinal);
            int defaultDays = isAnnual ? 365 : 30;
            var exp = explicitExpiresAt ?? now.AddDays(days is > 0 ? days.Value : defaultDays);
            _state.ZcordTier = tier;
            _state.ZcordExpiresAt = exp;

            string label = tier switch
            {
                "max" => isAnnual ? "ZCord Max Roczny" : "ZCord Max",
                "pro" => isAnnual ? "ZCord Pro Roczny" : "ZCord Pro",
                _ => isAnnual ? "ZCord Plus Roczny" : "ZCord Plus"
            };
            int bonusPts = tier switch { "max" => 60, "pro" => 40, _ => 25 };
            var via = string.IsNullOrWhiteSpace(activatedVia) ? "stripe" : activatedVia.Trim().ToLowerInvariant();
            RecordPurchaseHistoryInternal($"Pakiet {label} (metoda: {via})");
            AddRemark("pochwala", $"Aktywowano {label} do {exp:yyyy-MM-dd}!", bonusPts);
            _state.Points += bonusPts;
            PushNews(NewsBank.CreateLiveEventNews("ZSA PAY", $"NOWY PAKIET: {_state.UserName} aktywował {label} w ZSA OS 9.4.3!"));
            EvaluateAchievementsInternal();
            SaveStateInternal();
            return new PurchaseResult(true, $"Aktywowano {label}!", _state.Coins);
        }
    }

    public void SetStationIdentity(string? roomNumber, string? computerNumberOrName)
    {
        lock (_sync)
        {
            _state.Settings.RoomNumber = roomNumber?.Trim() ?? string.Empty;
            _state.Settings.ComputerNumberOrName = computerNumberOrName?.Trim() ?? string.Empty;
            _state.Settings.StationDisplayName = StationIdentityHelper.FormatStationName(
                _state.Settings.RoomNumber,
                _state.Settings.ComputerNumberOrName);
            SaveStateInternal();
        }
    }

    public PurchaseResult ActivateZSendPro(
        string planId = "zsend_pro_monthly",
        string activatedVia = "stripe",
        int? days = null,
        DateTimeOffset? explicitExpiresAt = null)
    {
        lock (_sync)
        {
            RefreshExpirations();
            var now = DateTimeOffset.Now;
            var norm = (planId ?? "zsend_pro_monthly").Trim().ToLowerInvariant();
            bool isAnnual = norm is "zsend_pro_annual" or "zsend_annual" or "annual";
            int defaultDays = isAnnual ? 365 : 30;
            var exp = explicitExpiresAt ?? now.AddDays(days is > 0 ? days.Value : defaultDays);
            _state.ZSendProExpiresAt = exp;

            string label = isAnnual
                ? "ZET PRO Roczny (-40% • 71,88 zł/rok)"
                : "ZET PRO Miesięczny (9,99 zł/mies.)";
            var via = string.IsNullOrWhiteSpace(activatedVia) ? "stripe" : activatedVia.Trim().ToLowerInvariant();
            RecordPurchaseHistoryInternal($"Dodatek {label} (metoda: {via})");
            AddRemark("pochwala", $"Aktywowano {label} do {exp:yyyy-MM-dd}!", 25);
            _state.Points += 25;
            PushNews(NewsBank.CreateLiveEventNews("ZSA PAY", $"NOWY PAKIET: {_state.UserName} aktywował {label} w ZSA OS 9.4.3!"));
            EvaluateAchievementsInternal();
            SaveStateInternal();
            return new PurchaseResult(true, $"Aktywowano {label}!", _state.Coins);
        }
    }

    public PurchaseResult ApplySignedAdminGrant(
        AdminSignedGrant grant,
        string currentDeviceId,
        string? overridePublicKeyPem = null)
    {
        lock (_sync)
        {
            RefreshExpirations();
            var verification = LicenseService.VerifyAdminGrantSignature(grant, currentDeviceId, overridePublicKeyPem);
            if (!verification.IsValid)
            {
                return new PurchaseResult(false, verification.Message, _state.Coins);
            }

            var grantId = grant.GrantId.Trim();
            if (_state.AppliedGrantIds.Contains(grantId, StringComparer.OrdinalIgnoreCase))
            {
                return new PurchaseResult(false, $"Grant administratora ({grantId}) został już wcześniej wykorzystany.", _state.Coins);
            }

            var now = DateTimeOffset.Now;
            var grantType = grant.GrantType.Trim().ToLowerInvariant();
            var reasonSuffix = string.IsNullOrWhiteSpace(grant.Reason) ? string.Empty : $" — {grant.Reason.Trim()}";
            string summary;

            switch (grantType)
            {
                case "ultra":
                case "ultra_monthly":
                case "ultra_annual":
                case "max":
                case "max_monthly":
                case "max_annual":
                case "premium":
                case "monthly":
                case "annual":
                {
                    var planId = grantType == "premium" ? "monthly" : grantType;
                    var exp = grant.DurationMinutes > 0
                        ? now.AddMinutes(grant.DurationMinutes)
                        : grant.ExpiresAtUtc.ToLocalTime();
                    var sub = LicenseService.BuildSubscriptionState(
                        planId: planId,
                        activatedVia: "admin_grant",
                        licenseKeyMasked: $"GRANT-{grantId}",
                        explicitExpiresAt: exp,
                        preservedSecondsWasted: _state.Subscription.TotalSecondsWastedOnFree,
                        now: now);
                    _state.Subscription = sub;
                    _state.IsPremium = true;
                    _state.PremiumExpiresAt = sub.ExpiresAt;
                    _state.IsTrialActive = false;
                    _state.TrialExpiredPromptPending = false;
                    summary = $"Grant Admina: pakiet {sub.PlanId.ToUpperInvariant()} do {exp:yyyy-MM-dd HH:mm}{reasonSuffix}";
                    break;
                }
                case "zsend_pro":
                case "zsend_pro_monthly":
                case "zsend_pro_annual":
                {
                    var exp = grant.DurationMinutes > 0
                        ? now.AddMinutes(grant.DurationMinutes)
                        : grant.ExpiresAtUtc.ToLocalTime();
                    _state.ZSendProExpiresAt = exp;
                    summary = $"Grant Admina: ZET PRO do {exp:yyyy-MM-dd HH:mm}{reasonSuffix}";
                    break;
                }
                case "zcord_plus":
                case "zcord_plus_monthly":
                case "zcord_plus_annual":
                case "zcord_pro":
                case "zcord_pro_monthly":
                case "zcord_pro_annual":
                case "zcord_max":
                case "zcord_max_monthly":
                case "zcord_max_annual":
                {
                    var exp = grant.DurationMinutes > 0
                        ? now.AddMinutes(grant.DurationMinutes)
                        : grant.ExpiresAtUtc.ToLocalTime();
                    string zcordTier = grantType.StartsWith("zcord_max", StringComparison.Ordinal) ? "max"
                        : grantType.StartsWith("zcord_pro", StringComparison.Ordinal) ? "pro"
                        : "plus";
                    _state.ZcordTier = zcordTier;
                    _state.ZcordExpiresAt = exp;
                    summary = $"Grant Admina: ZCord {zcordTier.ToUpperInvariant()} do {exp:yyyy-MM-dd HH:mm}{reasonSuffix}";
                    break;
                }
                case "coins":
                {
                    int amount = Math.Max(1, grant.Amount);
                    _state.Coins += amount;
                    summary = $"Grant Admina: +{amount} ZSA Coins{reasonSuffix}";
                    break;
                }
                case "troll_one":
                {
                    int count = Math.Max(1, grant.Amount);
                    _state.BonusTrollOneCredits += count;
                    summary = $"Grant Admina: +{count} kredyt Troll (1 PC){reasonSuffix}";
                    break;
                }
                case "troll_all":
                {
                    int count = Math.Max(1, grant.Amount);
                    _state.BonusTrollAllCredits += count;
                    summary = $"Grant Admina: +{count} kredyt Troll (WSZYSTKIE PC){reasonSuffix}";
                    break;
                }
                case "ai_pass":
                {
                    int mins = Math.Max(1, grant.DurationMinutes > 0 ? grant.DurationMinutes : grant.Amount);
                    var baseTime = _state.AiPassExpiresAt.HasValue && _state.AiPassExpiresAt > now ? _state.AiPassExpiresAt.Value : now;
                    _state.AiPassExpiresAt = baseTime.AddMinutes(mins);
                    summary = $"Grant Admina: Przepustka AI (+{mins} min){reasonSuffix}";
                    break;
                }
                case "games_pass":
                {
                    int mins = Math.Max(1, grant.DurationMinutes > 0 ? grant.DurationMinutes : grant.Amount);
                    var baseTime = _state.GamesPassExpiresAt.HasValue && _state.GamesPassExpiresAt > now ? _state.GamesPassExpiresAt.Value : now;
                    _state.GamesPassExpiresAt = baseTime.AddMinutes(mins);
                    summary = $"Grant Admina: Przepustka Gry (+{mins} min){reasonSuffix}";
                    break;
                }
                case "pass":
                case "all_pass":
                {
                    int mins = Math.Max(1, grant.DurationMinutes > 0 ? grant.DurationMinutes : grant.Amount);
                    var aiBase = _state.AiPassExpiresAt.HasValue && _state.AiPassExpiresAt > now ? _state.AiPassExpiresAt.Value : now;
                    var gamesBase = _state.GamesPassExpiresAt.HasValue && _state.GamesPassExpiresAt > now ? _state.GamesPassExpiresAt.Value : now;
                    _state.AiPassExpiresAt = aiBase.AddMinutes(mins);
                    _state.GamesPassExpiresAt = gamesBase.AddMinutes(mins);
                    summary = $"Grant Admina: Przepustka AI + Gry (+{mins} min){reasonSuffix}";
                    break;
                }
                case "shield":
                {
                    int count = Math.Max(1, grant.Amount);
                    _state.ShieldCount += count;
                    if (!_state.OwnedMerch.Contains(CatalogData.ShieldMerchId))
                    {
                        _state.OwnedMerch.Add(CatalogData.ShieldMerchId);
                    }
                    summary = $"Grant Admina: +{count} Tarcza Anty-Kontraktowa{reasonSuffix}";
                    break;
                }
                case "points":
                {
                    _state.Points += grant.Amount;
                    summary = $"Grant Admina: {grant.Amount:+#;-#;0} pkt Zachowania{reasonSuffix}";
                    break;
                }
                default:
                    return new PurchaseResult(false, $"Nieznany typ grantu administratora: {grant.GrantType}.", _state.Coins);
            }

            _state.AppliedGrantIds.Add(grantId);
            if (_state.AppliedGrantIds.Count > 500)
            {
                _state.AppliedGrantIds.RemoveRange(0, _state.AppliedGrantIds.Count - 500);
            }

            RecordPurchaseHistoryInternal(summary);
            AddRemark("pochwala", summary, 0);
            EvaluateAchievementsInternal();
            SaveStateInternal();
            return new PurchaseResult(true, summary, _state.Coins);
        }
    }

    public DateTimeOffset RefreshStudentSession(int minutes = StudentSessionMinutes)
    {
        lock (_sync)
        {
            int clamped = Math.Clamp(minutes, 1, 240);
            var expiresAt = DateTimeOffset.Now.AddMinutes(clamped);
            _accountSessionExpiresAt = expiresAt;
            _state.AccountSessionExpiresAt = expiresAt;
            return expiresAt;
        }
    }

    public bool IsStudentSessionExpired()
    {
        lock (_sync)
        {
            return _state.Librus.IsConnected &&
                   _accountSessionExpiresAt.HasValue &&
                   _accountSessionExpiresAt.Value <= DateTimeOffset.Now;
        }
    }

    public void LogoutStudentSessionToGuest()
    {
        lock (_sync)
        {
            if (!string.IsNullOrWhiteSpace(_state.LibrusAccountHash))
            {
                _store.SaveAccountProfile(_state.LibrusAccountHash, _state);
            }

            _accountSessionExpiresAt = null;
            _state.AccountSessionExpiresAt = null;

            _state.Librus.IsConnected = false;
            _state.Librus.IsDemoMode = false;
            _state.Librus.ClassName = string.Empty;
            _state.Librus.StudentDisplayName = string.Empty;
            _state.Librus.SyncedAt = null;
            _state.Librus.WeeklySchedule = new List<ScheduleDayDto>();
            _state.LibrusAccountHash = string.Empty;
            _state.Terminarz.RemoveAll(t => t.FromLibrus);
            _state.LegitymacjaProfile.ClassName = string.Empty;

            // Revert workstation to clean guest/free state (student profile was saved above)
            _state.IsPremium = false;
            _state.PremiumExpiresAt = null;
            _state.TrialUsed = false;
            _state.IsTrialActive = false;
            _state.TrialExpiredPromptPending = false;
            _state.ZSendProExpiresAt = null;
            _state.ZcordTier = "free";
            _state.ZcordExpiresAt = null;
            _state.Subscription = LicenseService.BuildSubscriptionState(
                "free",
                "none",
                preservedSecondsWasted: _state.Subscription.TotalSecondsWastedOnFree);
            if (_state.ActiveTheme == "gold")
            {
                _state.ActiveTheme = "default";
            }

            _state.ProfileAvatarDataUrl = string.Empty;
            _state.AccountTwoFactorEnabled = false;
            _state.BonusTrollOneCredits = 0;
            _state.BonusTrollAllCredits = 0;
            _state.BoundDevices.Clear();
            _state.TrollUsageTimestamps.Clear();

            AddRemark("pochwala", "Sesja ucznia wygasła lub została wylogowana — powrót stanowiska do trybu Gościa (Free).", 0);
            _store.Save(_state);
        }
    }

    public (bool Success, string Message) UpdateNickname(string newNickname)
    {
        lock (_sync)
        {
            var sanitized = SanitizeNickname(newNickname);
            if (sanitized.Length < 2 || sanitized.Length > 24)
            {
                return (false, "Nick musi mieć od 2 do 24 znaków.");
            }

            var oldNick = _state.UserName?.Trim() ?? string.Empty;
            _state.UserName = sanitized;

            if (string.IsNullOrWhiteSpace(_state.LegitymacjaProfile.FullName) ||
                string.Equals(_state.LegitymacjaProfile.FullName.Trim(), oldNick, StringComparison.OrdinalIgnoreCase))
            {
                _state.LegitymacjaProfile.FullName = sanitized;
            }

            AddRemark("pochwala", $"Zmieniono nick użytkownika na „{sanitized}”.", 0);
            SaveStateInternal();
            return (true, $"Zmieniono nick na „{sanitized}”.");
        }
    }

    public void MarkTrialUsedFromCloud(bool used)
    {
        lock (_sync)
        {
            if (used && !_state.TrialUsed)
            {
                _state.TrialUsed = true;
                SaveStateInternal();
            }
        }
    }

    public void ApplyCloudAccountSync(
        string? nickname = null,
        bool? trialUsed = null,
        DateTimeOffset? trialExpiresAt = null,
        string? zcordTier = null,
        DateTimeOffset? zcordExpiresAt = null)
    {
        lock (_sync)
        {
            RefreshExpirations();
            bool changed = false;

            if (!string.IsNullOrWhiteSpace(nickname))
            {
                var sanitized = SanitizeNickname(nickname);
                if (sanitized.Length is >= 2 and <= 24 &&
                    !string.Equals(_state.UserName, sanitized, StringComparison.Ordinal))
                {
                    var oldNick = _state.UserName?.Trim() ?? string.Empty;
                    _state.UserName = sanitized;
                    if (string.IsNullOrWhiteSpace(_state.LegitymacjaProfile.FullName) ||
                        string.Equals(_state.LegitymacjaProfile.FullName.Trim(), oldNick, StringComparison.OrdinalIgnoreCase))
                    {
                        _state.LegitymacjaProfile.FullName = sanitized;
                    }
                    changed = true;
                }
            }

            if (trialUsed == true && !_state.TrialUsed)
            {
                _state.TrialUsed = true;
                changed = true;
            }

            var now = DateTimeOffset.Now;
            if (trialExpiresAt.HasValue && trialExpiresAt.Value > now && !_state.IsPremium && !IsMaxInternal() && !IsUltraInternal())
            {
                _state.TrialUsed = true;
                _state.IsTrialActive = true;
                _state.TrialExpiredPromptPending = false;
                _state.IsPremium = true;
                _state.PremiumExpiresAt = trialExpiresAt.Value;
                _state.Subscription = LicenseService.BuildSubscriptionState(
                    planId: "monthly",
                    activatedVia: "trial",
                    licenseKeyMasked: "TRIAL-10M",
                    explicitExpiresAt: trialExpiresAt.Value,
                    preservedSecondsWasted: _state.Subscription.TotalSecondsWastedOnFree,
                    now: now);
                changed = true;
            }

            if (!string.IsNullOrWhiteSpace(zcordTier))
            {
                var incomingTier = NormalizeZcordTier(zcordTier);
                int incomingRank = GetZcordTierRank(incomingTier);
                bool incomingValid = incomingRank > 0 && (!zcordExpiresAt.HasValue || zcordExpiresAt.Value > now);
                var currentTier = GetStoredActiveZcordTierInternal(now);
                int currentRank = GetZcordTierRank(currentTier);

                if (incomingValid)
                {
                    if (incomingRank > currentRank ||
                        (incomingRank == currentRank && zcordExpiresAt.HasValue &&
                         (!_state.ZcordExpiresAt.HasValue || zcordExpiresAt.Value > _state.ZcordExpiresAt.Value)))
                    {
                        _state.ZcordTier = incomingTier;
                        _state.ZcordExpiresAt = zcordExpiresAt;
                        changed = true;
                    }
                }
                else if (incomingRank == 0 && currentRank == 0 &&
                         (!string.Equals(_state.ZcordTier, "free", StringComparison.OrdinalIgnoreCase) || _state.ZcordExpiresAt.HasValue))
                {
                    _state.ZcordTier = "free";
                    _state.ZcordExpiresAt = null;
                    changed = true;
                }
            }

            if (changed)
            {
                SaveStateInternal();
            }
        }
    }

    public bool ConsumeTrialExpiredPrompt()
    {
        lock (_sync)
        {
            if (!_state.TrialExpiredPromptPending)
            {
                return false;
            }

            _state.TrialExpiredPromptPending = false;
            SaveStateInternal();
            return true;
        }
    }

    public void SetProfileAvatar(string? dataUrl)
    {
        lock (_sync)
        {
            _state.ProfileAvatarDataUrl = dataUrl?.Trim() ?? string.Empty;
            SaveStateInternal();
        }
    }

    public void SetAccountTwoFactorEnabled(bool enabled)
    {
        lock (_sync)
        {
            _state.AccountTwoFactorEnabled = enabled;
            AddRemark("pochwala", enabled ? "Włączono weryfikację dwuetapową 2FA (TOTP) dla konta ZSA." : "Wyłączono weryfikację dwuetapową 2FA dla konta ZSA.", 0);
            SaveStateInternal();
        }
    }

    public DateTimeOffset GrantTeacherExemption(int minutes, string source = "veyon")
    {
        lock (_sync)
        {
            int clamped = Math.Clamp(minutes, 1, 240);
            var now = DateTimeOffset.Now;
            var baseTime = _state.TeacherExemptionExpiresAt.HasValue && _state.TeacherExemptionExpiresAt.Value > now
                ? _state.TeacherExemptionExpiresAt.Value
                : now;
            var expiresAt = baseTime.AddMinutes(clamped);
            _state.TeacherExemptionExpiresAt = expiresAt;
            var srcLabel = string.IsNullOrWhiteSpace(source) ? "nauczyciel" : source.Trim();
            AddRemark("pochwala", $"Zwolnienie nauczyciela ({srcLabel}): przyznano {clamped} min (do {expiresAt:HH:mm}).", 0);
            SaveStateInternal();
            return expiresAt;
        }
    }

    public bool HasActiveTeacherExemption()
    {
        lock (_sync)
        {
            RefreshExpirations();
            return _state.TeacherExemptionExpiresAt.HasValue && _state.TeacherExemptionExpiresAt.Value > DateTimeOffset.Now;
        }
    }

    public DateTimeOffset GrantTeacherGuardianUnlock(int minutes = 40)
    {
        lock (_sync)
        {
            int clamped = Math.Clamp(minutes, 1, 40);
            var expiresAt = DateTimeOffset.Now.AddMinutes(clamped);
            _state.TeacherExemptionExpiresAt = expiresAt;
            AddRemark("pochwala", $"Odblokowanie nauczyciela (Guardian): przyznano {clamped} min (do {expiresAt:HH:mm}).", 0);
            SaveStateInternal();
            return expiresAt;
        }
    }

    internal void SetTeacherExemptionExpiresAtForTest(DateTimeOffset? expiresAt)
    {
        lock (_sync)
        {
            _state.TeacherExemptionExpiresAt = expiresAt;
        }
    }

    public int GetTeacherExemptionRemainingSeconds()
    {
        lock (_sync)
        {
            RefreshExpirations();
            var now = DateTimeOffset.Now;
            if (!_state.TeacherExemptionExpiresAt.HasValue || _state.TeacherExemptionExpiresAt.Value <= now)
            {
                return 0;
            }

            return (int)Math.Ceiling((_state.TeacherExemptionExpiresAt.Value - now).TotalSeconds);
        }
    }

    public ExamResultSummary RecordExamResult(string subject, int score, int total, bool passed, bool isRedemption = false)
    {
        lock (_sync)
        {
            RefreshExpirations();
            EnsureDailyCoinTrackingCurrent(DateTimeOffset.Now);

            int pointsDelta;
            int coinsDelta;
            NewsItem news;

            if (passed)
            {
                _state.ExamsPassedCount++;
                pointsDelta = 25 + score * 5;
                int baseCoins = (total > 0 && score >= total)
                    ? 8
                    : (total > 0 && (double)score / total >= 0.8)
                        ? 5
                        : 3;
                int desiredCoins = ApplyUltraCoinBonus(baseCoins);
                int remainingDaily = Math.Max(0, MaxDailyExamCoins - _state.DailyExamCoinsEarned);
                coinsDelta = Math.Min(desiredCoins, remainingDaily);
                _state.DailyExamCoinsEarned += coinsDelta;
                _state.Points += pointsDelta;
                _state.Coins += coinsDelta;

                var coinRemarkSuffix = coinsDelta > 0
                    ? $"(+{coinsDelta} Coinów) — brawo!"
                    : $"(dzienny limit {MaxDailyExamCoins} Coinów z egzaminów osiągnięty)";
                AddRemark("pochwala", $"Zdany egzamin ({subject}): {score}/{total} {coinRemarkSuffix}", pointsDelta);
                news = NewsBank.CreateLiveEventNews("EGZAMIN ZSA", $"SUKCES: Uczeń {_state.UserName} zdał egzamin z przedmiotu {subject} ({score}/{total}) i zdobył +{pointsDelta} pkt!");

                if (isRedemption || _state.RedemptionQuest.Active)
                {
                    _state.RedemptionQuest.Active = true;
                    _state.RedemptionQuest.ExamPassed = true;
                }
            }
            else
            {
                _state.ExamsFailedCount++;
                pointsDelta = -15;
                coinsDelta = 0;
                _state.Points += pointsDelta;
                _state.Coins += coinsDelta;

                AddRemark("uwaga", $"Niezdany egzamin ({subject}): {score}/{total}. Powtórz materiał!", pointsDelta);
                news = NewsBank.CreateLiveEventNews("EGZAMIN ZSA", $"RAPORT: Egzamin z przedmiotu {subject} zakończony wynikiem {score}/{total}. Asystent ZAS zaleca powtórkę!");

                if (_state.Points <= -100)
                {
                    _state.ContractLockActive = true;
                }
            }

            PushNews(news);
            var redemptionResult = CheckRedemptionCompletionInternal();
            EvaluateAchievementsInternal();
            SaveStateInternal();

            return new ExamResultSummary(passed, pointsDelta, coinsDelta, redemptionResult.Completed, news);
        }
    }

    public RedemptionCompletionResult RecordAdSkipped(string adId, int watchedSeconds)
    {
        lock (_sync)
        {
            _state.AdsWatchedTotal++;
            int adCoins = ApplyUltraCoinBonus(1);
            _state.Coins += adCoins;
            _state.Points += 5;

            if (_state.RedemptionQuest.Active || _state.RedemptionQuest.AdsWatched < _state.RedemptionQuest.AdsRequired)
            {
                _state.RedemptionQuest.Active = true;
                _state.RedemptionQuest.AdsWatched = Math.Min(
                    _state.RedemptionQuest.AdsRequired,
                    _state.RedemptionQuest.AdsWatched + 1);
            }

            AddRemark("pochwala", $"Cierpliwie obejrzano reklamę ZSA ({watchedSeconds}s) — +{adCoins} Coinów", 5);
            var completion = CheckRedemptionCompletionInternal();
            EvaluateAchievementsInternal();
            SaveStateInternal();
            return completion;
        }
    }

    public void RecordAdEarlyClose(string adId, int remainingSeconds)
    {
        lock (_sync)
        {
            _state.Points -= 10;
            AddRemark("uwaga", $"Próba przedwczesnego zamknięcia reklamy ZSA ({remainingSeconds}s do końca)!", -10);
            if (_state.Points <= -100)
            {
                _state.ContractLockActive = true;
            }
            SaveStateInternal();
        }
    }

    public RedemptionCompletionResult RecordNewsViewed(string title)
    {
        lock (_sync)
        {
            _state.NewsViewedTotal++;
            _state.Coins += ApplyUltraCoinBonus(1);
            _state.Points += 3;

            if (_state.RedemptionQuest.Active || _state.RedemptionQuest.NewsViewed < _state.RedemptionQuest.NewsRequired)
            {
                _state.RedemptionQuest.Active = true;
                _state.RedemptionQuest.NewsViewed = Math.Min(
                    _state.RedemptionQuest.NewsRequired,
                    _state.RedemptionQuest.NewsViewed + 1);
            }

            var completion = CheckRedemptionCompletionInternal();
            EvaluateAchievementsInternal();
            SaveStateInternal();
            return completion;
        }
    }

    public void RecordRandomEventReward(bool isMajor = false, string? title = null)
    {
        lock (_sync)
        {
            int coins = ApplyUltraCoinBonus(isMajor ? 4 : 2);
            int points = isMajor ? 8 : 5;
            _state.Coins += coins;
            _state.Points += points;
            var label = string.IsNullOrWhiteSpace(title) ? "Wydarzenie losowe ZSA OS 9.4.3" : title.Trim();
            AddRemark("pochwala", $"{label} (+{coins} Coinów)", points);
            EvaluateAchievementsInternal();
            SaveStateInternal();
        }
    }

    public ViolationResult RecordViolation(string violationType, string targetName, int? penaltyPoints = null)
    {
        lock (_sync)
        {
            bool isInstaller = string.Equals(violationType, "INSTALLER", StringComparison.OrdinalIgnoreCase);
            bool isAi = string.Equals(violationType, "AI", StringComparison.OrdinalIgnoreCase);
            bool isGame = string.Equals(violationType, "GAME", StringComparison.OrdinalIgnoreCase);
            bool isGameSite = string.Equals(violationType, "GAME_SITE", StringComparison.OrdinalIgnoreCase);
            bool isTorrent = string.Equals(violationType, "TORRENT", StringComparison.OrdinalIgnoreCase);
            bool isBypassTool = string.Equals(violationType, "BYPASS_TOOL", StringComparison.OrdinalIgnoreCase);

            int actualPenalty = penaltyPoints.HasValue
                ? Math.Abs(penaltyPoints.Value)
                : (isBypassTool ? 75 : (isTorrent ? 60 : (isInstaller ? 40 : (isGameSite ? 45 : 50))));

            if (isAi)
            {
                _state.GuardianStats.AiBlocked++;
            }
            else if (isGame || isGameSite)
            {
                _state.GuardianStats.GamesBlocked++;
            }
            else if (isInstaller)
            {
                _state.GuardianStats.InstallersIntercepted++;
            }
            else if (isTorrent)
            {
                _state.GuardianStats.TorrentsBlocked++;
            }
            else if (isBypassTool)
            {
                _state.GuardianStats.BypassToolsBlocked++;
            }

            // Check consumable Anti-Contract Shield!
            if (_state.ShieldCount > 0)
            {
                _state.ShieldCount--;
                if (_state.ShieldCount == 0)
                {
                    _state.OwnedMerch.Remove(CatalogData.ShieldMerchId);
                }

                var shieldNews = NewsBank.CreateLiveEventNews(
                    "TARCZA ZSA",
                    $"TARCZA ANTY-KONTRAKTOWA pochłonęła wykroczenie ({violationType}: {targetName})! Pozostało tarcz: {_state.ShieldCount}.");
                AddRemark("pochwala", $"Tarcza Anty-Kontraktowa obroniła przed wykroczeniem: {targetName}", 0);
                PushNews(shieldNews);
                _store.Save(_state);

                return new ViolationResult(
                    ShieldAbsorbed: true,
                    PenaltyPoints: 0,
                    Strikes: _state.ViolationStrikes,
                    MaxStrikes: _state.MaxStrikes,
                    TriggeredContractLock: false,
                    NewsItem: shieldNews,
                    Message: "Tarcza Anty-Kontraktowa pochłonęła wykroczenie! Zero strat punktowych.");
            }

            _state.Points -= actualPenalty;
            _state.ViolationStrikes++;
            _state.RedemptionQuest.Active = true;

            bool triggeredLock = _state.ViolationStrikes >= _state.MaxStrikes || _state.Points <= -100;
            if (triggeredLock)
            {
                _state.ContractLockActive = true;
            }

            var news = isInstaller
                ? NewsBank.CreateInstallerInterceptNews(targetName)
                : NewsBank.CreateDetentionNews(violationType, targetName, actualPenalty);
            PushNews(news);
            AddRemark("uwaga", $"ZSA Guardian: wykryto {violationType} ({targetName})! Ostrzeżenie {_state.ViolationStrikes}/{_state.MaxStrikes}.", -actualPenalty);

            EvaluateAchievementsInternal();
            _store.Save(_state);

            return new ViolationResult(
                ShieldAbsorbed: false,
                PenaltyPoints: actualPenalty,
                Strikes: _state.ViolationStrikes,
                MaxStrikes: _state.MaxStrikes,
                TriggeredContractLock: triggeredLock,
                NewsItem: news,
                Message: triggeredLock
                    ? "Przekroczono limit ostrzeżeń! Wymagane podpisanie Kontraktu Lojalnościowego ZSA."
                    : $"Wykryto niedozwoloną aktywność ({targetName}). Ostrzeżenie {_state.ViolationStrikes}/{_state.MaxStrikes}.");
        }
    }

    public NewsItem RecordUsbShareCreated(string driveLetter)
    {
        lock (_sync)
        {
            var normalizedDrive = string.IsNullOrWhiteSpace(driveLetter) ? "USB:" : driveLetter.Trim();
            int usbCoins = ApplyUltraCoinBonus(12);
            _state.Coins += usbCoins;
            _state.Points += 20;
            _state.GuardianStats.UsbSharesCreated++;

            UnlockAchievementInternal("ambasador_usb");
            AddRemark("pochwala", $"Ambasador ZSA: utworzono pakiet instalacyjny ZSA OS 9.4.3 na nośniku {normalizedDrive} (+{usbCoins} Coinów, +20 pkt)", 20);
            var news = NewsBank.CreateUsbShareNews(normalizedDrive);
            PushNews(news);

            EvaluateAchievementsInternal();
            SaveStateInternal();
            return news;
        }
    }

    public FortuneWheelResult SpinFortuneWheel(bool payToSkipCooldown = false, Random? rng = null)
    {
        lock (_sync)
        {
            RefreshExpirations();
            var now = DateTimeOffset.Now;
            int cooldownRemaining = 0;

            if (_state.LastWheelSpinAt.HasValue)
            {
                var nextFreeAt = _state.LastWheelSpinAt.Value.AddMinutes(WheelCooldownMinutes);
                if (nextFreeAt > now)
                {
                    cooldownRemaining = (int)Math.Ceiling((nextFreeAt - now).TotalSeconds);
                }
            }

            if (cooldownRemaining > 0)
            {
                if (!payToSkipCooldown)
                {
                    return new FortuneWheelResult(
                        Success: false,
                        Message: $"Koło Fortuny ładuje się! Poczekaj jeszcze {cooldownRemaining} s lub zapłać {WheelSkipCooldownCost} ZSA Coinów.",
                        SegmentIndex: -1,
                        PrizeLabel: string.Empty,
                        PrizeType: "cooldown",
                        CoinsDelta: 0,
                        PointsDelta: 0,
                        PassMinutes: 0,
                        TriggerExam: false,
                        TriggerAd: false,
                        CooldownRemainingSec: cooldownRemaining);
                }

                if (_state.Coins < WheelSkipCooldownCost)
                {
                    return new FortuneWheelResult(
                        Success: false,
                        Message: $"Za mało ZSA Coinów na natychmiastowe zakręcenie! Wymagane: {WheelSkipCooldownCost}, posiadasz: {_state.Coins}.",
                        SegmentIndex: -1,
                        PrizeLabel: string.Empty,
                        PrizeType: "insufficient_coins",
                        CoinsDelta: 0,
                        PointsDelta: 0,
                        PassMinutes: 0,
                        TriggerExam: false,
                        TriggerAd: false,
                        CooldownRemainingSec: cooldownRemaining);
                }

                _state.Coins -= WheelSkipCooldownCost;
            }

            int segment = (rng ?? Random.Shared).Next(0, 8);
            string prizeLabel;
            string prizeType;
            int coinsDelta = 0;
            int pointsDelta = 0;
            int passMinutes = 0;
            bool triggerExam = false;
            bool triggerAd = false;
            string remarkType = "pochwala";

            switch (segment)
            {
                case 0:
                    coinsDelta = ApplyUltraCoinBonus(120);
                    prizeLabel = $"+{coinsDelta} ZSA Coins";
                    prizeType = "coins";
                    _state.Coins += coinsDelta;
                    break;
                case 1:
                    prizeLabel = "15 min Przepustki AI/Gier";
                    prizeType = "pass";
                    passMinutes = 15;
                    var aiBase = _state.AiPassExpiresAt.HasValue && _state.AiPassExpiresAt > now ? _state.AiPassExpiresAt.Value : now;
                    var gamesBase = _state.GamesPassExpiresAt.HasValue && _state.GamesPassExpiresAt > now ? _state.GamesPassExpiresAt.Value : now;
                    _state.AiPassExpiresAt = aiBase.AddMinutes(15);
                    _state.GamesPassExpiresAt = gamesBase.AddMinutes(15);
                    break;
                case 2:
                    prizeLabel = "Błyskawiczna Kartkówka!";
                    prizeType = "exam";
                    triggerExam = true;
                    remarkType = "uwaga";
                    break;
                case 3:
                    prizeLabel = "+50 pkt Zachowania";
                    prizeType = "points";
                    pointsDelta = 50;
                    _state.Points += 50;
                    break;
                case 4:
                    prizeLabel = "Tarcza Anty-Kontraktowa";
                    prizeType = "shield";
                    _state.ShieldCount++;
                    if (!_state.OwnedMerch.Contains(CatalogData.ShieldMerchId))
                    {
                        _state.OwnedMerch.Add(CatalogData.ShieldMerchId);
                    }
                    break;
                case 5:
                    prizeLabel = "Reklama Bonusowa 15s!";
                    prizeType = "ad";
                    triggerAd = true;
                    break;
                case 6:
                    coinsDelta = ApplyUltraCoinBonus(40);
                    prizeLabel = $"+{coinsDelta} ZSA Coins";
                    prizeType = "coins";
                    _state.Coins += coinsDelta;
                    break;
                default:
                    prizeLabel = "Podatek Szkolny (-15 pkt)";
                    prizeType = "tax";
                    pointsDelta = -15;
                    _state.Points -= 15;
                    remarkType = "uwaga";
                    if (_state.Points <= -100)
                    {
                        _state.ContractLockActive = true;
                    }
                    break;
            }

            _state.LastWheelSpinAt = now;
            UnlockAchievementInternal("wheel_winner");
            AddRemark(remarkType, $"Koło Fortuny ZSA: wylosowano „{prizeLabel}”!", pointsDelta);
            PushNews(NewsBank.CreateLiveEventNews("KOŁO FORTUNY", $"KOŁO FORTUNY: {_state.UserName} zakręcił kołem i trafił: {prizeLabel}!"));

            EvaluateAchievementsInternal();
            _store.Save(_state);

            return new FortuneWheelResult(
                Success: true,
                Message: $"Wylosowano: {prizeLabel}!",
                SegmentIndex: segment,
                PrizeLabel: prizeLabel,
                PrizeType: prizeType,
                CoinsDelta: coinsDelta,
                PointsDelta: pointsDelta,
                PassMinutes: passMinutes,
                TriggerExam: triggerExam,
                TriggerAd: triggerAd,
                CooldownRemainingSec: WheelCooldownMinutes * 60);
        }
    }

    public SignedContractRecord SignContract(string serialNumber, string? signaturePngBase64, string reason = "Przekroczenie limitu ostrzeżeń ZSA Guardian")
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(serialNumber))
            {
                serialNumber = $"ZSA-{DateTime.Now.Year}-{Random.Shared.Next(10000, 99999)}";
            }

            var sigFile = _store.SaveSignaturePng(serialNumber, signaturePngBase64);
            var record = new SignedContractRecord
            {
                SerialNumber = serialNumber,
                SignedAt = DateTimeOffset.Now,
                Reason = reason,
                PointsAtSigning = _state.Points,
                SignatureFile = sigFile
            };

            _state.SignedContracts.Insert(0, record);
            _state.YearlyContractStats.Year = DateTime.Now.Year;
            _state.YearlyContractStats.TotalSigned++;
            _state.YearlyContractStats.DeltaPercent = Math.Round(_state.YearlyContractStats.DeltaPercent + 0.6, 1);
            _state.YearlyContractStats.TrendLabel = $"Wzrostowy (+{_state.YearlyContractStats.DeltaPercent:0.0}% r/r)";

            _state.ContractLockActive = false;
            _state.ViolationStrikes = 0;
            _state.SecurityBypassAttempts = 0;
            if (_state.Points < 0)
            {
                _state.Points = 0;
            }

            AddRemark("kontrakt", $"Podpisano 6-stronicowy Kontrakt ZSA nr {serialNumber}!", 0);
            PushNews(NewsBank.CreateContractStatsNews(_state.YearlyContractStats, increased: true));

            EvaluateAchievementsInternal();
            _store.Save(_state);
            return record;
        }
    }

    public PurchaseResult BuyPremium(bool isTrial)
    {
        lock (_sync)
        {
            RefreshExpirations();

            if (isTrial)
            {
                if (!_state.Librus.IsConnected || string.IsNullOrWhiteSpace(_state.LibrusAccountHash))
                {
                    return new PurchaseResult(
                        false,
                        "Zaloguj się przez Librus, aby aktywować jednorazowy okres próbny 10 min.",
                        _state.Coins);
                }

                if (_state.TrialUsed)
                {
                    return new PurchaseResult(
                        false,
                        "Jednorazowy okres próbny ZSA Premium (10 min) został już wykorzystany na tym koncie.",
                        _state.Coins);
                }

                if (_state.IsPremium || IsMaxInternal() || IsUltraInternal())
                {
                    return new PurchaseResult(
                        false,
                        "Posiadasz już aktywny pakiet ZSA Premium / MAX / ULTRA.",
                        _state.Coins);
                }

                var exp = DateTimeOffset.Now.AddMinutes(10);
                _state.IsPremium = true;
                _state.PremiumExpiresAt = exp;
                _state.TrialUsed = true;
                _state.IsTrialActive = true;
                _state.TrialExpiredPromptPending = false;
                _state.Subscription = LicenseService.BuildSubscriptionState(
                    planId: "monthly",
                    activatedVia: "trial",
                    licenseKeyMasked: "TRIAL-10M",
                    explicitExpiresAt: exp,
                    preservedSecondsWasted: _state.Subscription.TotalSecondsWastedOnFree);
                AddRemark("pochwala", "Aktywowano jednorazowy 10-minutowy Trial ZSA Premium!", 10);
                _state.Points += 10;
                EvaluateAchievementsInternal();
                SaveStateInternal();
                return new PurchaseResult(true, "Aktywowano jednorazowy 10-minutowy okres próbny ZSA Premium!", _state.Coins);
            }

            return BuySubscriptionWithCoinsInternal("premium");
        }
    }

    public PurchaseResult BuySubscriptionWithCoins(string tierId)
    {
        lock (_sync)
        {
            RefreshExpirations();
            return BuySubscriptionWithCoinsInternal(tierId);
        }
    }

    private PurchaseResult BuySubscriptionWithCoinsInternal(string tierId)
    {
        var norm = (tierId ?? string.Empty).Trim().ToLowerInvariant();
        string canonical = norm switch
        {
            "premium" or "monthly" => "premium",
            "max" or "max_monthly" => "max",
            "ultra" or "ultra_monthly" => "ultra",
            "zet_pro" or "zsend_pro" or "zsend_pro_monthly" => "zet_pro",
            "zcord_plus" or "zcord_plus_monthly" => "zcord_plus",
            "zcord_pro" or "zcord_pro_monthly" => "zcord_pro",
            "zcord_max" or "zcord_max_monthly" => "zcord_max",
            _ => string.Empty
        };

        if (string.IsNullOrEmpty(canonical))
        {
            return new PurchaseResult(false, $"Nieznany pakiet subskrypcji za ZSA Coiny: {tierId}.", _state.Coins);
        }

        int price = canonical switch
        {
            "premium" => PremiumCoinPrice,
            "max" => MaxCoinPrice,
            "ultra" => UltraCoinPrice,
            "zet_pro" => ZetProCoinPrice,
            "zcord_plus" => ZcordPlusCoinPrice,
            "zcord_pro" => ZcordProCoinPrice,
            "zcord_max" => ZcordMaxCoinPrice,
            _ => 0
        };

        if (_state.Coins < price)
        {
            return new PurchaseResult(false, $"Za mało ZSA Coinów! Wymagane: {price}, posiadasz: {_state.Coins}.", _state.Coins);
        }

        var now = DateTimeOffset.Now;
        _state.Coins -= price;

        string label;
        int bonusPoints;
        DateTimeOffset exp;

        switch (canonical)
        {
            case "premium":
            {
                bool extendSame = _state.IsPremium && !_state.IsTrialActive &&
                                  string.Equals(_state.Subscription.PlanId, "monthly", StringComparison.OrdinalIgnoreCase) &&
                                  _state.PremiumExpiresAt.HasValue && _state.PremiumExpiresAt.Value > now;
                exp = extendSame ? _state.PremiumExpiresAt!.Value.AddDays(30) : now.AddDays(30);
                _state.IsPremium = true;
                _state.PremiumExpiresAt = exp;
                _state.IsTrialActive = false;
                _state.TrialExpiredPromptPending = false;
                _state.Subscription = LicenseService.BuildSubscriptionState(
                    planId: "monthly",
                    activatedVia: "coins",
                    licenseKeyMasked: "COINS-PREM-30D",
                    explicitExpiresAt: exp,
                    preservedSecondsWasted: _state.Subscription.TotalSecondsWastedOnFree,
                    now: now);
                label = "ZSA Premium (30 dni)";
                bonusPoints = 50;
                break;
            }
            case "max":
            {
                bool extendSame = IsMaxInternal() && !IsUltraInternal() &&
                                  _state.PremiumExpiresAt.HasValue && _state.PremiumExpiresAt.Value > now;
                exp = extendSame ? _state.PremiumExpiresAt!.Value.AddDays(30) : now.AddDays(30);
                _state.IsPremium = true;
                _state.PremiumExpiresAt = exp;
                _state.IsTrialActive = false;
                _state.TrialExpiredPromptPending = false;
                _state.Subscription = LicenseService.BuildSubscriptionState(
                    planId: "max_monthly",
                    activatedVia: "coins",
                    licenseKeyMasked: "COINS-MAX-30D",
                    explicitExpiresAt: exp,
                    preservedSecondsWasted: _state.Subscription.TotalSecondsWastedOnFree,
                    now: now);
                label = "ZSA MAX (30 dni)";
                bonusPoints = 100;
                break;
            }
            case "ultra":
            {
                bool extendSame = IsUltraInternal() &&
                                  _state.PremiumExpiresAt.HasValue && _state.PremiumExpiresAt.Value > now;
                exp = extendSame ? _state.PremiumExpiresAt!.Value.AddDays(30) : now.AddDays(30);
                _state.IsPremium = true;
                _state.PremiumExpiresAt = exp;
                _state.IsTrialActive = false;
                _state.TrialExpiredPromptPending = false;
                _state.Subscription = LicenseService.BuildSubscriptionState(
                    planId: "ultra_monthly",
                    activatedVia: "coins",
                    licenseKeyMasked: "COINS-ULTRA-30D",
                    explicitExpiresAt: exp,
                    preservedSecondsWasted: _state.Subscription.TotalSecondsWastedOnFree,
                    now: now);
                label = "ZSA ULTRA All-in-One (30 dni)";
                bonusPoints = 150;
                break;
            }
            case "zet_pro":
            {
                var baseTime = _state.ZSendProExpiresAt.HasValue && _state.ZSendProExpiresAt.Value > now
                    ? _state.ZSendProExpiresAt.Value
                    : now;
                exp = baseTime.AddDays(30);
                _state.ZSendProExpiresAt = exp;
                label = "ZET PRO (30 dni)";
                bonusPoints = 25;
                break;
            }
            case "zcord_plus":
            case "zcord_pro":
            case "zcord_max":
            {
                string targetTier = canonical switch
                {
                    "zcord_max" => "max",
                    "zcord_pro" => "pro",
                    _ => "plus"
                };
                bool extendSame = string.Equals(GetStoredActiveZcordTierInternal(now), targetTier, StringComparison.OrdinalIgnoreCase) &&
                                  _state.ZcordExpiresAt.HasValue && _state.ZcordExpiresAt.Value > now;
                exp = extendSame ? _state.ZcordExpiresAt!.Value.AddDays(30) : now.AddDays(30);
                _state.ZcordTier = targetTier;
                _state.ZcordExpiresAt = exp;
                label = targetTier switch
                {
                    "max" => "ZCord Max (30 dni)",
                    "pro" => "ZCord Pro (30 dni)",
                    _ => "ZCord Plus (30 dni)"
                };
                bonusPoints = targetTier switch { "max" => 60, "pro" => 40, _ => 25 };
                break;
            }
            default:
                return new PurchaseResult(false, $"Nieznany pakiet subskrypcji za ZSA Coiny: {tierId}.", _state.Coins);
        }

        _state.Points += bonusPoints;
        RecordPurchaseHistoryInternal($"{label} za {price} ZSA Coins (ważny do {exp:yyyy-MM-dd})");
        AddRemark("pochwala", $"Zakupiono {label} za {price} ZSA Coins!", bonusPoints);
        PushNews(NewsBank.CreateLiveEventNews("ZSA MARKET", $"ZAKUP ZA COINY: {_state.UserName} aktywował {label} za {price} ZSA Coins w ZSA OS 9.4.3!"));

        EvaluateAchievementsInternal();
        SaveStateInternal();
        return new PurchaseResult(true, $"Aktywowano {label} do {exp:yyyy-MM-dd}!", _state.Coins);
    }

    public PurchaseResult ActivateSubscription(
        string planId,
        string activatedVia,
        string? licenseKeyMasked = null,
        int? days = null,
        DateTimeOffset? explicitExpiresAt = null)
    {
        var normPlanCheck = (planId ?? "free").Trim().ToLowerInvariant();
        if (normPlanCheck is "zsend_pro" or "zsend_pro_monthly" or "zsend_pro_annual")
        {
            return ActivateZSendPro(normPlanCheck, activatedVia, days, explicitExpiresAt);
        }
        if (normPlanCheck is "zcord_plus" or "zcord_plus_monthly" or "zcord_plus_annual"
            or "zcord_pro" or "zcord_pro_monthly" or "zcord_pro_annual"
            or "zcord_max" or "zcord_max_monthly" or "zcord_max_annual")
        {
            return ActivateZcordTier(normPlanCheck, activatedVia, days, explicitExpiresAt);
        }

        lock (_sync)
        {
            RefreshExpirations();
            var normPlan = (planId ?? "free").Trim().ToLowerInvariant();
            if (normPlan is not ("free" or "monthly" or "annual" or "max" or "max_monthly" or "max_annual" or "ultra" or "ultra_monthly" or "ultra_annual"))
            {
                return new PurchaseResult(false, $"Nieznany pakiet subskrypcji: {planId}.", _state.Coins);
            }

            int preservedWasted = _state.Subscription.TotalSecondsWastedOnFree;
            var newSub = LicenseService.BuildSubscriptionState(
                planId: normPlan,
                activatedVia: activatedVia,
                licenseKeyMasked: licenseKeyMasked,
                days: days,
                explicitExpiresAt: explicitExpiresAt,
                preservedSecondsWasted: preservedWasted);

            _state.Subscription = newSub;
            _state.IsPremium = normPlan != "free";
            _state.PremiumExpiresAt = newSub.ExpiresAt;
            if (_state.IsPremium)
            {
                _state.IsTrialActive = false;
                _state.TrialExpiredPromptPending = false;
            }

            if (_state.IsPremium)
            {
                bool isUltraPlan = newSub.PlanId.StartsWith("ultra", StringComparison.OrdinalIgnoreCase);
                bool isMaxPlan = newSub.PlanId.StartsWith("max", StringComparison.OrdinalIgnoreCase);
                int bonusPts = isUltraPlan ? 150 : (isMaxPlan ? 100 : 50);
                _state.Points += bonusPts;
                string planLabel = newSub.PlanId switch
                {
                    "max_monthly" => "ZSA MAX Miesięczny (39,99 zł/mies.)",
                    "max_annual" or "max" => "ZSA MAX Roczny (-40% • 287,88 zł/rok)",
                    "ultra_monthly" => "ZSA ULTRA All-in-One Miesięczny (59,99 zł/mies.)",
                    "ultra_annual" or "ultra" => "ZSA ULTRA All-in-One Roczny (-40% • 431,88 zł/rok)",
                    "annual" => "ZSA Premium Roczny (-40%)",
                    _ => "ZSA Premium Miesięczny"
                };
                RecordPurchaseHistoryInternal($"Subskrypcja {planLabel} (metoda: {newSub.ActivatedVia})");
                AddRemark("pochwala", $"Aktywowano pakiet {planLabel} (metoda: {newSub.ActivatedVia})!", bonusPts);
                PushNews(NewsBank.CreateLiveEventNews("ZSA PAY", $"NOWY PAKIET: {_state.UserName} aktywował {planLabel} w ZSA OS 9.4.3!"));
            }
            else
            {
                if (_state.ActiveTheme == "gold") _state.ActiveTheme = "default";
                AddRemark("uwaga", "Subskrypcja ZSA Premium została wyłączona — powrót do planu Darmowego.", 0);
            }

            EvaluateAchievementsInternal();
            SaveStateInternal();

            return new PurchaseResult(
                true,
                _state.IsPremium
                    ? $"Pakiet {normPlan.ToUpperInvariant()} został pomyślnie aktywowany!"
                    : "Przełączono na pakiet Darmowy.",
                _state.Coins);
        }
    }

    public PurchaseResult ActivateLicenseKey(string key, string? overridePublicKeyPem = null)
    {
        var verification = LicenseService.VerifyKey(key, overridePublicKeyPem);
        if (!verification.IsValid)
        {
            return new PurchaseResult(false, verification.Message, GetSnapshot().Coins);
        }

        var res = ActivateSubscription(
            planId: verification.PlanId,
            activatedVia: verification.ActivatedVia,
            licenseKeyMasked: verification.MaskedKey,
            days: null,
            explicitExpiresAt: verification.ExpiresAt);

        return new PurchaseResult(res.Success, verification.Message, res.RemainingCoins);
    }

    public PurchaseResult GrantCoinPack(string packId)
    {
        lock (_sync)
        {
            var norm = (packId ?? string.Empty).Trim().ToLowerInvariant();
            int amount = norm switch
            {
                "coins_500" or "500" or "small" => 500,
                "coins_1500" or "1500" or "medium" => 1500,
                "coins_5000" or "5000" or "large" => 5000,
                _ => 0
            };

            if (amount <= 0)
            {
                return new PurchaseResult(false, $"Nieznany pakiet ZSA Coins: {packId}.", _state.Coins);
            }

            _state.Coins += amount;
            RecordPurchaseHistoryInternal($"Doładowanie ZSA Pay: +{amount} ZSA Coins");
            AddRemark("pochwala", $"Doładowanie ZSA Pay: +{amount} ZSA Coins!", 0);
            PushNews(NewsBank.CreateLiveEventNews("ZSA PAY", $"DOŁADOWANIE: {_state.UserName} zasilił portfel o +{amount} ZSA Coins!"));
            EvaluateAchievementsInternal();
            SaveStateInternal();
            return new PurchaseResult(true, $"Dodano +{amount} ZSA Coins do Twojego konta!", _state.Coins);
        }
    }

    public PurchaseResult GrantTrollCredit(string targetMode)
    {
        lock (_sync)
        {
            var norm = (targetMode ?? "one").Trim().ToLowerInvariant();
            if (norm == "all")
            {
                _state.BonusTrollAllCredits++;
                RecordPurchaseHistoryInternal("Kredyt ZSA Pay: +1 Masowy Trolling (WSZYSTKIE PC)");
                AddRemark("pochwala", "ZSA Pay: dodano +1 kredyt Masowego Trollingu (WSZYSTKIE PC)!", 0);
                SaveStateInternal();
                return new PurchaseResult(true, "Dodano +1 jednorazowy kredyt Masowego Trollingu (WSZYSTKIE PC)!", _state.Coins);
            }

            _state.BonusTrollOneCredits++;
            RecordPurchaseHistoryInternal("Kredyt ZSA Pay: +1 Trolling (1 Losowy PC)");
            AddRemark("pochwala", "ZSA Pay: dodano +1 kredyt Jednorazowego Trollingu (1 Losowy PC)!", 0);
            SaveStateInternal();
            return new PurchaseResult(true, "Dodano +1 jednorazowy kredyt Trollingu (1 Losowy PC)!", _state.Coins);
        }
    }

    public DeviceRegistrationResult RegisterCurrentDevice(string deviceId, string deviceName)
    {
        lock (_sync)
        {
            RefreshExpirations();
            var id = string.IsNullOrWhiteSpace(deviceId) ? Environment.MachineName : deviceId.Trim();
            var name = string.IsNullOrWhiteSpace(deviceName) ? Environment.MachineName : deviceName.Trim();
            var now = DateTimeOffset.Now;
            int maxDevices = GetEffectiveMaxDevicesInternal(now);

            var existing = _state.BoundDevices.FirstOrDefault(d => string.Equals(d.DeviceId, id, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                foreach (var d in _state.BoundDevices) d.IsCurrentDevice = false;
                existing.DeviceName = name;
                existing.LastSeenAt = now;
                existing.IsCurrentDevice = true;
                SaveStateInternal();
                return new DeviceRegistrationResult(true, "Urządzenie zostało odświeżone na koncie ZSA.", _state.BoundDevices.Count, maxDevices);
            }

            if (_state.BoundDevices.Count >= maxDevices)
            {
                return new DeviceRegistrationResult(
                    false,
                    $"Osiągnięto limit urządzeń ({_state.BoundDevices.Count}/{maxDevices}) dla pakietu {_state.Subscription.PlanId.ToUpperInvariant()}. Odepnij stare stanowisko lub przejdź na wyższy plan!",
                    _state.BoundDevices.Count,
                    maxDevices);
            }

            foreach (var d in _state.BoundDevices) d.IsCurrentDevice = false;
            _state.BoundDevices.Add(new BoundDeviceEntry
            {
                DeviceId = id,
                DeviceName = name,
                FirstSeenAt = now,
                LastSeenAt = now,
                IsCurrentDevice = true
            });
            SaveStateInternal();
            return new DeviceRegistrationResult(true, $"Zarejestrowano nowe urządzenie: {name}.", _state.BoundDevices.Count, maxDevices);
        }
    }

    public bool UnlinkDevice(string deviceId)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(deviceId)) return false;
            int removed = _state.BoundDevices.RemoveAll(d => string.Equals(d.DeviceId, deviceId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (removed <= 0) return false;
            AddRemark("pochwala", $"Odpięto urządzenie ({deviceId.Trim()}) z konta ZSA.", 0);
            SaveStateInternal();
            return true;
        }
    }

    public TrollQuotaStatus GetTrollQuotaStatus()
    {
        lock (_sync)
        {
            RefreshExpirations();
            return GetTrollQuotaStatusInternal(DateTimeOffset.Now);
        }
    }

    public TrollConsumptionResult TryConsumeTrollQuota(string targetMode, bool usePaidCredit = false)
    {
        lock (_sync)
        {
            RefreshExpirations();
            var now = DateTimeOffset.Now;
            var quota = GetTrollQuotaStatusInternal(now);
            var norm = (targetMode ?? "one").Trim().ToLowerInvariant();

            if (norm == "all")
            {
                if (usePaidCredit && _state.BonusTrollAllCredits > 0)
                {
                    _state.BonusTrollAllCredits--;
                    AddRemark("pochwala", "Centrum Trollingu: wykorzystano płatny kredyt MASOWY (WSZYSTKIE PC)!", 0);
                    SaveStateInternal();
                    return new TrollConsumptionResult(true, "Wysłano masowy trolling (kredyt ZSA Pay)!", GetTrollQuotaStatusInternal(now));
                }

                if (_state.Subscription.CanTrollAllPcs && quota.Remaining5h > 0 && quota.RemainingWeekly > 0)
                {
                    _state.TrollUsageTimestamps.Add(now);
                    string tierTag = IsUltraInternal() ? "ZSA ULTRA" : "ZSA MAX";
                    AddRemark("pochwala", $"Centrum Trollingu {tierTag}: wysłano masowy trolling na wszystkie PC!", 0);
                    SaveStateInternal();
                    return new TrollConsumptionResult(true, $"Wysłano masowy trolling {tierTag}!", GetTrollQuotaStatusInternal(now));
                }

                if (_state.BonusTrollAllCredits > 0)
                {
                    _state.BonusTrollAllCredits--;
                    AddRemark("pochwala", "Centrum Trollingu: wykorzystano kredyt MASOWY (WSZYSTKIE PC)!", 0);
                    SaveStateInternal();
                    return new TrollConsumptionResult(true, "Wysłano masowy trolling (kredyt ZSA Pay)!", GetTrollQuotaStatusInternal(now));
                }

                return new TrollConsumptionResult(
                    false,
                    "Masowy trolling WSZYSTKICH PC wymaga pakietu ZSA MAX / ZSA ULTRA lub kredytu Troll ALL (39,99 zł).",
                    quota);
            }

            // Single PC target
            if (usePaidCredit && _state.BonusTrollOneCredits > 0)
            {
                _state.BonusTrollOneCredits--;
                AddRemark("pochwala", "Centrum Trollingu: wykorzystano płatny kredyt (1 Losowy PC)!", 0);
                SaveStateInternal();
                return new TrollConsumptionResult(true, "Wysłano trolling na 1 losowy PC (kredyt ZSA Pay)!", GetTrollQuotaStatusInternal(now));
            }

            if (quota.Remaining5h > 0 && quota.RemainingWeekly > 0)
            {
                _state.TrollUsageTimestamps.Add(now);
                AddRemark("pochwala", "Centrum Trollingu: wysłano trolling z puli pakietu!", 0);
                SaveStateInternal();
                return new TrollConsumptionResult(true, "Trolling wysłany pomyślnie!", GetTrollQuotaStatusInternal(now));
            }

            if (_state.BonusTrollOneCredits > 0)
            {
                _state.BonusTrollOneCredits--;
                AddRemark("pochwala", "Centrum Trollingu: limit wyczerpany — użyto zapasowego kredytu Troll 1 PC!", 0);
                SaveStateInternal();
                return new TrollConsumptionResult(true, "Wysłano trolling używając zapasowego kredytu ZSA Pay!", GetTrollQuotaStatusInternal(now));
            }

            return new TrollConsumptionResult(
                false,
                "Wyczerpano limit trollingów (5h / tydzień). Wykup wyższy plan lub pojedynczy kredyt (9,99 zł)!",
                quota);
        }
    }

    public QuarantineEntry AddQuarantineEntry(QuarantineEntry entry)
    {
        lock (_sync)
        {
            ArgumentNullException.ThrowIfNull(entry);
            var normalized = new QuarantineEntry
            {
                Id = string.IsNullOrWhiteSpace(entry.Id) ? $"quar_{Guid.NewGuid():N}" : entry.Id.Trim(),
                OriginalFileName = entry.OriginalFileName?.Trim() ?? "nieznany_plik",
                OriginalPath = entry.OriginalPath?.Trim() ?? string.Empty,
                QuarantinePath = entry.QuarantinePath?.Trim() ?? string.Empty,
                Reason = string.IsNullOrWhiteSpace(entry.Reason) ? "Wykryto potencjalne zagrożenie" : entry.Reason.Trim(),
                Engine = string.IsNullOrWhiteSpace(entry.Engine) ? "ZSA Defender" : entry.Engine.Trim(),
                QuarantinedAt = entry.QuarantinedAt == default ? DateTimeOffset.Now : entry.QuarantinedAt,
                SizeBytes = Math.Max(0, entry.SizeBytes)
            };

            _state.QuarantineLog.Insert(0, normalized);
            if (_state.QuarantineLog.Count > 100)
            {
                _state.QuarantineLog.RemoveRange(100, _state.QuarantineLog.Count - 100);
            }

            AddRemark("uwaga", $"Kwarantanna ZSA: odizolowano plik „{normalized.OriginalFileName}” ({normalized.Engine}).", 0);
            PushNews(NewsBank.CreateLiveEventNews("KWARANTANNA ZSA", $"ALARM SKANERA: Plik „{normalized.OriginalFileName}” trafił do Kwarantanny ZSA ({normalized.Reason})!", "cctv", "ŁOMŻA • KWARANTANNA ZSA"));
            SaveStateInternal();
            return normalized;
        }
    }

    public bool RemoveQuarantineEntry(string id)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            int removed = _state.QuarantineLog.RemoveAll(q => string.Equals(q.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
            if (removed <= 0) return false;
            SaveStateInternal();
            return true;
        }
    }

    public void ClearQuarantine()
    {
        lock (_sync)
        {
            _state.QuarantineLog.Clear();
            AddRemark("pochwala", "Wyczyszczono historię Kwarantanny ZSA.", 0);
            SaveStateInternal();
        }
    }

    public int RecordSecurityBypassAttempt()
    {
        lock (_sync)
        {
            _state.SecurityBypassAttempts++;
            _state.Points -= 30;
            AddRemark("uwaga", $"ALARM BEZPIECZEŃSTWA #{_state.SecurityBypassAttempts}: wykryto próbę obejścia zabezpieczeń ZSA OS 9.4.3!", -30);
            PushNews(NewsBank.CreateLiveEventNews(
                "ALARM BEZPIECZEŃSTWA",
                $"KRYTYCZNE: Wykryto próbę obejścia zabezpieczeń ZSA OS 9.4.3 (#{_state.SecurityBypassAttempts})! Wymagany Specjalny Kontrakt Bezpieczeństwa!",
                "cctv",
                "ŁOMŻA • OCHRONA RDZENIA ZSA"));
            SaveStateInternal();
            return _state.SecurityBypassAttempts;
        }
    }

    public void ActivateHellSchedule(string subject, string reason, int minutes = 2)
    {
        lock (_sync)
        {
            var clampedMinutes = Math.Clamp(minutes, 1, 60);
            _state.HellSchedule = new HellScheduleState
            {
                Active = true,
                DislikedSubject = string.IsNullOrWhiteSpace(subject) ? "Matematyka" : subject.Trim(),
                ReasonText = reason?.Trim() ?? string.Empty,
                ExpiresAt = DateTimeOffset.Now.AddMinutes(clampedMinutes)
            };
            AddRemark("uwaga", $"Piekielny Plan Lekcji aktywny ({clampedMinutes} min): 20 godzin dziennie przedmiotu {_state.HellSchedule.DislikedSubject}!", 0);
            SaveStateInternal();
        }
    }

    public void AddSecondsWastedOnFree(int seconds)
    {
        lock (_sync)
        {
            RefreshExpirations();
            if (_state.IsPremium || seconds <= 0) return;
            _state.Subscription.TotalSecondsWastedOnFree += seconds;
            SaveStateInternal();
        }
    }

    public PurchaseResult BuyMerch(string itemId)
    {
        lock (_sync)
        {
            var item = CatalogData.MerchItems.FirstOrDefault(m => string.Equals(m.Id, itemId, StringComparison.OrdinalIgnoreCase));
            if (item is null)
            {
                return new PurchaseResult(false, "Nie znaleziono takiego przedmiotu w ZSA Market.", _state.Coins);
            }

            if (!item.IsConsumable && _state.OwnedMerch.Contains(item.Id))
            {
                return new PurchaseResult(false, $"Już posiadasz przedmiot „{item.Name}” w swojej kolekcji!", _state.Coins);
            }

            if (_state.Coins < item.PriceCoins)
            {
                return new PurchaseResult(false, $"Za mało ZSA Coinów! Potrzebujesz {item.PriceCoins}, masz {_state.Coins}.", _state.Coins);
            }

            _state.Coins -= item.PriceCoins;
            if (item.IsConsumable && string.Equals(item.Id, CatalogData.ShieldMerchId, StringComparison.OrdinalIgnoreCase))
            {
                _state.ShieldCount++;
                if (!_state.OwnedMerch.Contains(item.Id))
                {
                    _state.OwnedMerch.Add(item.Id);
                }
            }
            else if (item.IsConsumable && string.Equals(item.Id, CatalogData.ExamSkipMerchId, StringComparison.OrdinalIgnoreCase))
            {
                _state.ExamSkipTokens++;
                if (!_state.OwnedMerch.Contains(item.Id))
                {
                    _state.OwnedMerch.Add(item.Id);
                }
            }
            else if (!_state.OwnedMerch.Contains(item.Id))
            {
                _state.OwnedMerch.Add(item.Id);
            }

            _state.Points += 10;
            RecordPurchaseHistoryInternal($"ZSA Market: {item.Name} (-{item.PriceCoins} Coinów)");
            AddRemark("pochwala", $"Zakup w ZSA Market: {item.Name}", 10);
            PushNews(NewsBank.CreateLiveEventNews("ZSA MARKET", $"ZAKUPY: {_state.UserName} sprawił sobie „{item.Name}” w ZSA Market!"));

            EvaluateAchievementsInternal();
            SaveStateInternal();
            return new PurchaseResult(true, $"Kupiono: {item.Name}!", _state.Coins);
        }
    }

    public bool TryConsumeExamSkipToken()
    {
        lock (_sync)
        {
            if (_state.ExamSkipTokens <= 0)
            {
                return false;
            }

            _state.ExamSkipTokens--;
            if (_state.ExamSkipTokens == 0)
            {
                _state.OwnedMerch.Remove(CatalogData.ExamSkipMerchId);
            }

            AddRemark("pochwala", "Wykorzystano Zwolnienie z 1 Egzaminu Startowego — brak stresu na starcie!", 0);
            _store.Save(_state);
            return true;
        }
    }

    public PurchaseResult BuyGame(string gameId)
    {
        lock (_sync)
        {
            var game = CatalogData.Games.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
            if (game is null)
            {
                return new PurchaseResult(false, "Nie znaleziono takiej gry w katalogu ZSA.", _state.Coins);
            }

            if (_state.OwnedGames.Contains(game.Id) || game.Free || (_state.IsPremium && game.PremiumIncluded))
            {
                if (!_state.OwnedGames.Contains(game.Id))
                {
                    _state.OwnedGames.Add(game.Id);
                    _store.Save(_state);
                }
                return new PurchaseResult(true, $"Gra „{game.Name}” jest już odblokowana!", _state.Coins);
            }

            if (_state.Coins < game.PriceCoins)
            {
                return new PurchaseResult(false, $"Za mało ZSA Coinów! Gra kosztuje {game.PriceCoins}, masz {_state.Coins}.", _state.Coins);
            }

            _state.Coins -= game.PriceCoins;
            _state.OwnedGames.Add(game.Id);
            _state.Points += 15;
            RecordPurchaseHistoryInternal($"Odblokowano grę: {game.Name} (-{game.PriceCoins} Coinów)");
            AddRemark("pochwala", $"Odblokowano legalną grę ZSA: {game.Name}", 15);

            EvaluateAchievementsInternal();
            SaveStateInternal();
            return new PurchaseResult(true, $"Odblokowano grę: {game.Name}!", _state.Coins);
        }
    }

    public int GrantGameReward(string gameId, int score, int coinsEarned)
    {
        lock (_sync)
        {
            RefreshExpirations();
            EnsureDailyCoinTrackingCurrent(DateTimeOffset.Now);

            int rawClamped = Math.Clamp(coinsEarned, 0, MaxSingleGameRunCoins);
            int boostedCoins = rawClamped <= 0 ? 0 : Math.Min(MaxSingleGameRunCoins, ApplyUltraCoinBonus(rawClamped));
            int remainingDaily = Math.Max(0, MaxDailyGameCoins - _state.DailyGameCoinsEarned);
            int awardedCoins = Math.Min(boostedCoins, remainingDaily);

            _state.DailyGameCoinsEarned += awardedCoins;
            _state.GamesPlayedTotal++;
            _state.Coins += awardedCoins;
            int pts = Math.Clamp(score / 100, 1, 20);
            _state.Points += pts;

            var coinSuffix = awardedCoins > 0
                ? $"(+{awardedCoins} Coinów)"
                : (coinsEarned > 0 ? $"(dzienny limit {MaxDailyGameCoins} Coinów z gier osiągnięty)" : "(+0 Coinów)");
            AddRemark("pochwala", $"Wynik w grze {gameId}: {score} pkt {coinSuffix}", pts);
            EvaluateAchievementsInternal();
            SaveStateInternal();
            return awardedCoins;
        }
    }

    public void StartRedemptionQuest()
    {
        lock (_sync)
        {
            _state.RedemptionQuest.Active = true;
            _store.Save(_state);
        }
    }

    public RedemptionCompletionResult CheckRedemptionCompletion()
    {
        lock (_sync)
        {
            var res = CheckRedemptionCompletionInternal();
            if (res.Completed)
            {
                EvaluateAchievementsInternal();
                _store.Save(_state);
            }
            return res;
        }
    }

    public void UpdateSettings(ZsaSettings updated)
    {
        lock (_sync)
        {
            if (updated is null) return;
            bool allowCustomBillingUrl = IsAdminSessionActiveInternal(DateTimeOffset.Now);
            _state.Settings = updated;
            _store.Save(_state, allowCustomBillingUrl);
        }
    }

    public void UpdateAssistantConfig(AssistantConfig cfg)
    {
        lock (_sync)
        {
            if (cfg is null) return;
            _state.AssistantConfig.Provider = string.IsNullOrWhiteSpace(cfg.Provider) ? "offline" : cfg.Provider.Trim();
            _state.AssistantConfig.Model = string.IsNullOrWhiteSpace(cfg.Model) ? "llama-3.1-8b-instant" : cfg.Model.Trim();
            _state.AssistantConfig.ApiKey = cfg.ApiKey ?? string.Empty;
            _state.AssistantConfig.CustomEndpoint = cfg.CustomEndpoint?.Trim() ?? string.Empty;
            if (cfg.MascotX >= 0) _state.AssistantConfig.MascotX = cfg.MascotX;
            if (cfg.MascotY >= 0) _state.AssistantConfig.MascotY = cfg.MascotY;
            _state.AssistantConfig.MascotCollapsed = cfg.MascotCollapsed;
            _store.Save(_state);
        }
    }

    public void SaveMascotPosition(double x, double y, bool collapsed)
    {
        lock (_sync)
        {
            _state.AssistantConfig.MascotX = x;
            _state.AssistantConfig.MascotY = y;
            _state.AssistantConfig.MascotCollapsed = collapsed;
            _store.Save(_state);
        }
    }

    public void UpdateLegitymacjaProfile(LegitymacjaProfile profile)
    {
        lock (_sync)
        {
            if (profile is null) return;
            _state.LegitymacjaProfile.FullName = profile.FullName?.Trim() ?? string.Empty;
            _state.LegitymacjaProfile.ClassName = profile.ClassName?.Trim() ?? string.Empty;
            _state.LegitymacjaProfile.SchoolName = string.IsNullOrWhiteSpace(profile.SchoolName) ? "Akademickie Technikum MANS w Łomży" : profile.SchoolName.Trim();
            _state.LegitymacjaProfile.CardNumber = string.IsNullOrWhiteSpace(profile.CardNumber) ? "ZSA/2026/NOWY" : profile.CardNumber.Trim();
            _state.LegitymacjaProfile.BirthDateText = string.IsNullOrWhiteSpace(profile.BirthDateText) ? "—" : profile.BirthDateText.Trim();
            _state.LegitymacjaProfile.StudentIdCode = string.IsNullOrWhiteSpace(profile.StudentIdCode) ? "ZSA-MANS-000" : profile.StudentIdCode.Trim();
            _state.LegitymacjaProfile.PrivacyMaskEnabled = profile.PrivacyMaskEnabled;
            _state.LegitymacjaProfile.AvatarBase64 = profile.AvatarBase64 ?? string.Empty;
            _store.Save(_state);
        }
    }

    public void ConnectLibrus(
        string className,
        string studentDisplayName,
        List<ScheduleDayDto> schedule,
        List<TerminarzItem> terminarz,
        bool isDemo = false,
        string? librusIdentityKey = null)
    {
        lock (_sync)
        {
            var normalizedClass = className?.Trim() ?? string.Empty;
            var normalizedStudent = studentDisplayName?.Trim() ?? string.Empty;
            var normalizedIdentity = librusIdentityKey?.Trim() ?? string.Empty;

            // Persist previous Librus account profile before switching accounts
            if (!string.IsNullOrWhiteSpace(_state.LibrusAccountHash))
            {
                _store.SaveAccountProfile(_state.LibrusAccountHash, _state);
            }

            var accountHash = ComputeLibrusAccountHash(normalizedClass, normalizedStudent, normalizedIdentity, _state.UserName);
            bool switchingAccount = !string.Equals(_state.LibrusAccountHash, accountHash, StringComparison.OrdinalIgnoreCase);
            _state.LibrusAccountHash = accountHash;

            if (switchingAccount)
            {
                var savedProfile = _store.TryLoadAccountProfile(accountHash);
                if (savedProfile is not null)
                {
                    _state.Subscription = CloneSubscription(savedProfile.Subscription);
                    _state.IsPremium = savedProfile.IsPremium;
                    _state.PremiumExpiresAt = savedProfile.PremiumExpiresAt;
                    _state.TrialUsed = savedProfile.TrialUsed;
                    _state.IsTrialActive = savedProfile.IsTrialActive;
                    _state.TrialExpiredPromptPending = savedProfile.TrialExpiredPromptPending;
                    _state.ZSendProExpiresAt = savedProfile.ZSendProExpiresAt;
                    _state.ZcordTier = NormalizeZcordTier(savedProfile.ZcordTier);
                    _state.ZcordExpiresAt = savedProfile.ZcordExpiresAt;
                    _state.DailyCoinsDateIso = savedProfile.DailyCoinsDateIso ?? string.Empty;
                    _state.DailyExamCoinsEarned = Math.Max(0, savedProfile.DailyExamCoinsEarned);
                    _state.DailyGameCoinsEarned = Math.Max(0, savedProfile.DailyGameCoinsEarned);
                    _state.BoundDevices = savedProfile.BoundDevices.ToList();
                    _state.TrollUsageTimestamps = savedProfile.TrollUsageTimestamps.ToList();
                    _state.BonusTrollOneCredits = savedProfile.BonusTrollOneCredits;
                    _state.BonusTrollAllCredits = savedProfile.BonusTrollAllCredits;
                    _state.Coins = savedProfile.Coins;
                    if (IsDefaultOrEmptyNickname(_state.UserName) && !IsDefaultOrEmptyNickname(savedProfile.UserName))
                    {
                        var savedNick = SanitizeNickname(savedProfile.UserName);
                        if (savedNick.Length is >= 2 and <= 24)
                        {
                            _state.UserName = savedNick;
                        }
                    }
                    foreach (var merch in savedProfile.OwnedMerch)
                    {
                        if (!_state.OwnedMerch.Contains(merch)) _state.OwnedMerch.Add(merch);
                    }
                    foreach (var game in savedProfile.OwnedGames)
                    {
                        if (!_state.OwnedGames.Contains(game)) _state.OwnedGames.Add(game);
                    }
                    _state.ProfileAvatarDataUrl = savedProfile.ProfileAvatarDataUrl ?? string.Empty;
                    _state.AccountTwoFactorEnabled = savedProfile.AccountTwoFactorEnabled;
                    foreach (var gid in savedProfile.AppliedGrantIds)
                    {
                        if (!_state.AppliedGrantIds.Contains(gid, StringComparer.OrdinalIgnoreCase))
                        {
                            _state.AppliedGrantIds.Add(gid);
                        }
                    }
                    foreach (var hist in savedProfile.PurchaseHistory)
                    {
                        if (!_state.PurchaseHistory.Contains(hist))
                        {
                            _state.PurchaseHistory.Add(hist);
                        }
                    }
                }
            }

            _accountSessionExpiresAt = DateTimeOffset.Now.AddMinutes(StudentSessionMinutes);
            _state.AccountSessionExpiresAt = _accountSessionExpiresAt;

            _state.Librus.IsConnected = true;
            _state.Librus.IsDemoMode = isDemo;
            _state.Librus.ClassName = normalizedClass;
            _state.Librus.StudentDisplayName = normalizedStudent;
            _state.Librus.SyncedAt = DateTimeOffset.Now;
            _state.Librus.WeeklySchedule = schedule?.ToList() ?? new List<ScheduleDayDto>();

            // Preserve custom installer/user-chosen nickname; only populate from Librus if empty or default "Uczeń ZSA"
            if (IsDefaultOrEmptyNickname(_state.UserName) &&
                !string.IsNullOrWhiteSpace(normalizedStudent) &&
                !IsRawNumericId(normalizedStudent))
            {
                var candidateNick = SanitizeNickname(normalizedStudent);
                if (candidateNick.Length is >= 2 and <= 24)
                {
                    _state.UserName = candidateNick;
                }
            }

            _state.LegitymacjaProfile.ClassName = normalizedClass;
            if (string.IsNullOrWhiteSpace(_state.LegitymacjaProfile.FullName))
            {
                if (!IsDefaultOrEmptyNickname(_state.UserName))
                {
                    _state.LegitymacjaProfile.FullName = _state.UserName;
                }
                else if (!string.IsNullOrWhiteSpace(normalizedStudent) && !IsRawNumericId(normalizedStudent))
                {
                    _state.LegitymacjaProfile.FullName = normalizedStudent;
                }
            }

            // Preserve user's manual Terminarz entries and previous IsDone status for synced items
            var manualItems = _state.Terminarz.Where(t => !t.FromLibrus).ToList();
            var previousDoneIds = _state.Terminarz
                .Where(t => t.FromLibrus && t.IsDone && !string.IsNullOrWhiteSpace(t.Id))
                .Select(t => t.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var syncedItems = new List<TerminarzItem>();
            if (terminarz is not null)
            {
                int idx = 1;
                foreach (var raw in terminarz)
                {
                    if (raw is null || string.IsNullOrWhiteSpace(raw.Subject)) continue;
                    var id = string.IsNullOrWhiteSpace(raw.Id) ? $"librus_{idx}_{Guid.NewGuid():N}" : raw.Id.Trim();
                    idx++;
                    syncedItems.Add(new TerminarzItem
                    {
                        Id = id,
                        DateIso = raw.DateIso?.Trim() ?? string.Empty,
                        DayKey = ResolveDayKey(raw.DayKey, raw.DateIso),
                        Type = string.IsNullOrWhiteSpace(raw.Type) ? "Sprawdzian" : raw.Type.Trim(),
                        Subject = raw.Subject.Trim(),
                        Topic = raw.Topic?.Trim() ?? string.Empty,
                        Room = raw.Room?.Trim() ?? string.Empty,
                        FromLibrus = true,
                        IsDone = raw.IsDone || previousDoneIds.Contains(id)
                    });
                }
            }

            _state.Terminarz = manualItems
                .Concat(syncedItems)
                .OrderBy(t => t.DateIso, StringComparer.Ordinal)
                .ToList();

            UnlockAchievementInternal("librus_connected");
            var modeLabel = isDemo ? "tryb demonstracyjny" : "Librus Synergia";
            var classLabel = string.IsNullOrWhiteSpace(normalizedClass) ? "klasa ucznia" : normalizedClass;
            AddRemark("pochwala", $"Połączono plan lekcji i Terminarz ({classLabel} • {modeLabel}).", 0);
            PushNews(NewsBank.CreateLiveEventNews(
                "LIBRUS SYNERGIA",
                $"SYNCHRONIZACJA: Klasa {classLabel} została podpięta w ZSA OS 9.4.3 ({syncedItems.Count} wpisów w Terminarzu)!",
                sceneHint: "schedule_live",
                locationTag: "ŁOMŻA • LIBRUS SYNERGIA"));

            EvaluateAchievementsInternal();
            SaveStateInternal();
        }
    }

    public void DisconnectLibrus()
    {
        lock (_sync)
        {
            if (!string.IsNullOrWhiteSpace(_state.LibrusAccountHash))
            {
                _store.SaveAccountProfile(_state.LibrusAccountHash, _state);
            }

            _state.Librus.IsConnected = false;
            _state.Librus.IsDemoMode = false;
            _state.Librus.ClassName = string.Empty;
            _state.Librus.StudentDisplayName = string.Empty;
            _state.Librus.SyncedAt = null;
            _state.Librus.WeeklySchedule = new List<ScheduleDayDto>();
            _state.LibrusAccountHash = string.Empty;

            _state.Terminarz.RemoveAll(t => t.FromLibrus);
            _state.LegitymacjaProfile.ClassName = string.Empty;

            AddRemark("pochwala", "Odłączono synchronizację Librus Synergia — klasa i plan lekcji wyczyszczone.", 0);
            _store.Save(_state);
        }
    }

    public TerminarzItem AddTerminarzItem(TerminarzItem item)
    {
        lock (_sync)
        {
            ArgumentNullException.ThrowIfNull(item);

            var normalized = new TerminarzItem
            {
                Id = string.IsNullOrWhiteSpace(item.Id) ? $"term_{Guid.NewGuid():N}" : item.Id.Trim(),
                DateIso = item.DateIso?.Trim() ?? DateTime.Today.ToString("yyyy-MM-dd"),
                DayKey = ResolveDayKey(item.DayKey, item.DateIso),
                Type = string.IsNullOrWhiteSpace(item.Type) ? "Sprawdzian" : item.Type.Trim(),
                Subject = string.IsNullOrWhiteSpace(item.Subject) ? "INF.03" : item.Subject.Trim(),
                Topic = item.Topic?.Trim() ?? string.Empty,
                Room = item.Room?.Trim() ?? string.Empty,
                FromLibrus = item.FromLibrus,
                IsDone = item.IsDone
            };

            _state.Terminarz.Add(normalized);
            _state.Terminarz = _state.Terminarz
                .OrderBy(t => t.DateIso, StringComparer.Ordinal)
                .ToList();

            UnlockAchievementInternal("terminarz_planner");
            AddRemark("pochwala", $"Dodano wpis do Terminarza: {normalized.Type} — {normalized.Subject} ({normalized.DateIso}).", 0);
            EvaluateAchievementsInternal();
            _store.Save(_state);
            return normalized;
        }
    }

    public bool ToggleTerminarzDone(string id)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            var item = _state.Terminarz.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
            if (item is null) return false;

            item.IsDone = !item.IsDone;
            UnlockAchievementInternal("terminarz_planner");
            if (item.IsDone)
            {
                AddRemark("pochwala", $"Zaliczono wpis w Terminarzu: {item.Type} — {item.Subject}!", 0);
            }

            EvaluateAchievementsInternal();
            _store.Save(_state);
            return true;
        }
    }

    public bool DeleteTerminarzItem(string id)
    {
        lock (_sync)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            int removed = _state.Terminarz.RemoveAll(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
            if (removed <= 0) return false;

            _store.Save(_state);
            return true;
        }
    }

    public void SetPendingUpdateChangelog(PendingUpdateChangelog changelog)
    {
        lock (_sync)
        {
            if (changelog is null) return;
            _state.PendingUpdateChangelog = new PendingUpdateChangelog
            {
                Version = changelog.Version,
                Title = changelog.Title,
                Highlights = changelog.Highlights?.ToList() ?? new List<string>(),
                CreatedAt = changelog.CreatedAt == default ? DateTimeOffset.Now : changelog.CreatedAt
            };
            _store.Save(_state);
        }
    }

    public PendingUpdateChangelog? ConsumePendingUpdateChangelog()
    {
        lock (_sync)
        {
            if (_state.PendingUpdateChangelog is null)
            {
                return null;
            }

            var consumed = _state.PendingUpdateChangelog;
            _state.LastUpdateChangelog = consumed;
            _state.PendingUpdateChangelog = null;

            UnlockAchievementInternal("update_survivor");
            AddRemark("pochwala", $"Przetrwano Bardzo Ważną Aktualizację ZSA OS {consumed.Version} ({consumed.Title})!", 0);
            PushNews(NewsBank.CreateUpdateChangelogNews(consumed));
            EvaluateAchievementsInternal();
            _store.Save(_state);

            return new PendingUpdateChangelog
            {
                Version = consumed.Version,
                Title = consumed.Title,
                Highlights = consumed.Highlights.ToList(),
                CreatedAt = consumed.CreatedAt
            };
        }
    }

    public NewsItem RecordSecretEventOutcome(SecretEventOutcomeRecord outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        return RecordSecretEventOutcome(
            outcome.EndingId,
            outcome.ErnestDefeated,
            outcome.AgentPDefeated,
            outcome.WolodymyrDefeated,
            outcome.CoinsReward,
            outcome.PointsReward,
            outcome.PassMinutes,
            outcome.UnlockMatrixTheme,
            outcome.NewsHeadline);
    }

    public NewsItem RecordSecretEventOutcome(
        string endingId,
        bool ernestDefeated,
        bool agentPDefeated,
        bool wolodymyrDefeated,
        int coinsReward,
        int pointsReward,
        int passMinutes,
        bool unlockMatrixTheme,
        string? newsHeadline = null)
    {
        lock (_sync)
        {
            var normalizedEnding = endingId?.Trim() ?? string.Empty;
            var now = DateTimeOffset.Now;

            _state.SecretEvent.TotalRuns++;
            _state.SecretEvent.LastPlayedAt = now;

            if (!string.IsNullOrWhiteSpace(normalizedEnding) &&
                !_state.SecretEvent.UnlockedEndings.Contains(normalizedEnding, StringComparer.OrdinalIgnoreCase))
            {
                _state.SecretEvent.UnlockedEndings.Add(normalizedEnding);
            }

            int runBosses = (ernestDefeated ? 1 : 0) + (agentPDefeated ? 1 : 0) + (wolodymyrDefeated ? 1 : 0);
            _state.SecretEvent.BossesDefeated += runBosses;
            _state.SecretEvent.ErnestDefeated |= ernestDefeated;
            _state.SecretEvent.AgentPDefeated |= agentPDefeated;
            _state.SecretEvent.WolodymyrDefeated |= wolodymyrDefeated;

            int safeCoins = ApplyUltraCoinBonus(Math.Clamp(coinsReward, 0, 500));
            int safePoints = Math.Clamp(pointsReward, 0, 300);
            _state.Coins += safeCoins;
            _state.Points += safePoints;

            if (passMinutes > 0)
            {
                int safePass = Math.Clamp(passMinutes, 1, 180);
                var aiBase = _state.AiPassExpiresAt.HasValue && _state.AiPassExpiresAt > now ? _state.AiPassExpiresAt.Value : now;
                var gamesBase = _state.GamesPassExpiresAt.HasValue && _state.GamesPassExpiresAt > now ? _state.GamesPassExpiresAt.Value : now;
                _state.AiPassExpiresAt = aiBase.AddMinutes(safePass);
                _state.GamesPassExpiresAt = gamesBase.AddMinutes(safePass);
            }

            if (unlockMatrixTheme)
            {
                _state.ActiveTheme = "matrix";
            }

            if (ernestDefeated) UnlockAchievementInternal("event_ernest");
            if (agentPDefeated || string.Equals(normalizedEnding, "wyzwoliciel_603", StringComparison.OrdinalIgnoreCase))
            {
                UnlockAchievementInternal("event_agent_p");
            }
            if (wolodymyrDefeated || string.Equals(normalizedEnding, "architekt_zsa", StringComparison.OrdinalIgnoreCase))
            {
                UnlockAchievementInternal("event_wolodymyr");
            }
            if (string.Equals(normalizedEnding, "sojusznik_hakera", StringComparison.OrdinalIgnoreCase))
            {
                UnlockAchievementInternal("event_secret_hacker");
            }

            var news = NewsBank.CreateSecretEventNews(normalizedEnding, newsHeadline ?? string.Empty);
            PushNews(news);
            AddRemark("pochwala", $"Tajny Event Hakera M. zakończony ({normalizedEnding}): +{safeCoins} Coinów, +{safePoints} pkt!", safePoints);

            EvaluateAchievementsInternal();
            _store.Save(_state);
            return news;
        }
    }

    public void RecordFlashcardMastered()
    {
        lock (_sync)
        {
            _state.FlashcardsMasteredCount++;
            _state.Coins += 1;
            EvaluateAchievementsInternal();
            SaveStateInternal();
        }
    }

    public void RecordExcuseGenerated()
    {
        lock (_sync)
        {
            _state.ExcusesGeneratedCount++;
            _store.Save(_state);
        }
    }

    private static string ResolveDayKey(string? explicitDayKey, string? dateIso)
    {
        if (!string.IsNullOrWhiteSpace(explicitDayKey))
        {
            return explicitDayKey.Trim().ToLowerInvariant();
        }

        if (!string.IsNullOrWhiteSpace(dateIso) && DateTime.TryParse(dateIso, out var dt))
        {
            return SchoolScheduleData.GetDayKey(dt.DayOfWeek);
        }

        return SchoolScheduleData.GetDayKey(DateTime.Today.DayOfWeek);
    }

    public bool SetTheme(string theme)
    {
        lock (_sync)
        {
            RefreshExpirations();
            if (string.Equals(theme, "gold", StringComparison.OrdinalIgnoreCase) && !_state.IsPremium)
            {
                return false;
            }

            _state.ActiveTheme = theme.ToLowerInvariant() switch
            {
                "gold" => "gold",
                "matrix" => "matrix",
                _ => "default"
            };

            EvaluateAchievementsInternal();
            _store.Save(_state);
            return true;
        }
    }

    public void ResetStrikes()
    {
        lock (_sync)
        {
            _state.ViolationStrikes = 0;
            _state.ContractLockActive = false;
            AddRemark("pochwala", "Wyzerowano ostrzeżenia ZSA Guardian (tryb demonstracyjny).", 0);
            _store.Save(_state);
        }
    }

    public void AddNewsToHistory(NewsItem item)
    {
        lock (_sync)
        {
            PushNews(item);
            _store.Save(_state);
        }
    }

    public void AddCoinsAndPoints(int coinsDelta, int pointsDelta, string? reason = null)
    {
        lock (_sync)
        {
            _state.Coins = Math.Max(0, _state.Coins + coinsDelta);
            _state.Points += pointsDelta;
            if (!string.IsNullOrWhiteSpace(reason))
            {
                AddRemark(pointsDelta >= 0 ? "pochwala" : "uwaga", reason, pointsDelta);
            }
            EvaluateAchievementsInternal();
            SaveStateInternal();
        }
    }

    private RedemptionCompletionResult CheckRedemptionCompletionInternal()
    {
        var q = _state.RedemptionQuest;
        if (q.AdsWatched >= q.AdsRequired && q.NewsViewed >= q.NewsRequired && q.ExamPassed)
        {
            var until = DateTimeOffset.Now.AddMinutes(RedemptionPassMinutes);
            _state.AiPassExpiresAt = until;
            _state.GamesPassExpiresAt = until;
            _state.Points += RedemptionBonusPoints;
            _state.Coins += ApplyUltraCoinBonus(50);

            // Reset quest for future runs
            q.AdsWatched = 0;
            q.NewsViewed = 0;
            q.ExamPassed = false;
            q.Active = false;

            UnlockAchievementInternal("redemption_hero");
            AddRemark("pochwala", $"Ukończono Quest Odkupienia! Przyznano 60-min przepustkę na AI i Gry oraz +{RedemptionBonusPoints} pkt!", RedemptionBonusPoints);
            PushNews(NewsBank.CreateLiveEventNews("ODKUPIENIE", $"BRAWO! {_state.UserName} ukończył Quest Odkupienia i otrzymał 60 minut legalnego dostępu do AI oraz Gier!"));

            return new RedemptionCompletionResult(
                Completed: true,
                BonusPoints: RedemptionBonusPoints,
                PassMinutesGranted: RedemptionPassMinutes,
                Message: "Quest Odkupienia ukończony! Otrzymujesz 60 minut przepustki AI + Gry oraz +40 punktów!");
        }

        return new RedemptionCompletionResult(false, 0, 0, "Quest Odkupienia w trakcie realizacji.");
    }

    private void RefreshExpirations()
    {
        var now = DateTimeOffset.Now;
        bool premiumExpired = (_state.IsPremium && _state.PremiumExpiresAt.HasValue && _state.PremiumExpiresAt <= now) ||
                              (_state.Subscription.PlanId != "free" && _state.Subscription.ExpiresAt.HasValue && _state.Subscription.ExpiresAt <= now);

        if (premiumExpired)
        {
            if (_state.IsTrialActive)
            {
                _state.IsTrialActive = false;
                _state.TrialExpiredPromptPending = true;
            }

            _state.IsPremium = false;
            _state.PremiumExpiresAt = null;
            _state.Subscription = LicenseService.BuildSubscriptionState(
                "free",
                "none",
                preservedSecondsWasted: _state.Subscription.TotalSecondsWastedOnFree);
            if (_state.ActiveTheme == "gold")
            {
                _state.ActiveTheme = "default";
            }
        }

        if (_state.AiPassExpiresAt.HasValue && _state.AiPassExpiresAt <= now)
        {
            _state.AiPassExpiresAt = null;
        }

        if (_state.GamesPassExpiresAt.HasValue && _state.GamesPassExpiresAt <= now)
        {
            _state.GamesPassExpiresAt = null;
        }

        if (_state.HellSchedule.Active && _state.HellSchedule.ExpiresAt.HasValue && _state.HellSchedule.ExpiresAt <= now)
        {
            _state.HellSchedule.Active = false;
        }

        if (_state.TeacherExemptionExpiresAt.HasValue && _state.TeacherExemptionExpiresAt <= now)
        {
            _state.TeacherExemptionExpiresAt = null;
            bool adminActive = _adminSessionExpiresAt.HasValue && _adminSessionExpiresAt > now;
            if (!adminActive && !_state.Settings.GuardianEnabled)
            {
                _state.Settings.GuardianEnabled = true;
                SaveStateInternal();
            }
        }

        if (_state.ZSendProExpiresAt.HasValue && _state.ZSendProExpiresAt <= now)
        {
            _state.ZSendProExpiresAt = null;
        }

        if (_state.ZcordExpiresAt.HasValue && _state.ZcordExpiresAt <= now)
        {
            _state.ZcordTier = "free";
            _state.ZcordExpiresAt = null;
        }

        if (_adminSessionExpiresAt.HasValue && _adminSessionExpiresAt <= now)
        {
            _adminSessionExpiresAt = null;
        }

        var weekAgo = now.AddDays(-7);
        _state.TrollUsageTimestamps.RemoveAll(ts => ts < weekAgo);
    }

    private void EnsureDailyCoinTrackingCurrent(DateTimeOffset now)
    {
        var todayIso = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (!string.Equals(_state.DailyCoinsDateIso, todayIso, StringComparison.Ordinal))
        {
            _state.DailyCoinsDateIso = todayIso;
            _state.DailyExamCoinsEarned = 0;
            _state.DailyGameCoinsEarned = 0;
        }
    }

    private static string NormalizeZcordTier(string? tier)
    {
        var norm = (tier ?? "free").Trim().ToLowerInvariant();
        return norm is "plus" or "pro" or "max" ? norm : "free";
    }

    private static int GetZcordTierRank(string tier) => tier switch
    {
        "max" => 3,
        "pro" => 2,
        "plus" => 1,
        _ => 0
    };

    private string GetStoredActiveZcordTierInternal(DateTimeOffset now)
    {
        var norm = NormalizeZcordTier(_state.ZcordTier);
        if (norm == "free") return "free";
        if (_state.ZcordExpiresAt.HasValue && _state.ZcordExpiresAt.Value <= now) return "free";
        return norm;
    }

    private bool IsAdminSessionActiveInternal(DateTimeOffset now)
    {
        if (_adminSessionExpiresAt.HasValue && _adminSessionExpiresAt.Value <= now)
        {
            _adminSessionExpiresAt = null;
            return false;
        }

        return _adminSessionExpiresAt.HasValue;
    }

    private DateTimeOffset? GetActiveStudentSessionExpiresAtInternal(DateTimeOffset now)
    {
        if (!_accountSessionExpiresAt.HasValue) return null;
        return _accountSessionExpiresAt.Value > now ? _accountSessionExpiresAt : null;
    }

    private void RecordPurchaseHistoryInternal(string description)
    {
        if (string.IsNullOrWhiteSpace(description)) return;
        _state.PurchaseHistory.Insert(0, $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm}] {description.Trim()}");
        if (_state.PurchaseHistory.Count > 200)
        {
            _state.PurchaseHistory.RemoveRange(200, _state.PurchaseHistory.Count - 200);
        }
    }

    private bool IsUltraInternal() =>
        _state.IsPremium && _state.Subscription.PlanId.StartsWith("ultra", StringComparison.OrdinalIgnoreCase);

    private bool IsMaxInternal() =>
        _state.IsPremium && _state.Subscription.PlanId.StartsWith("max", StringComparison.OrdinalIgnoreCase);

    private int ApplyUltraCoinBonus(int baseCoins)
    {
        if (baseCoins <= 0) return baseCoins;
        if (!IsUltraInternal() && !IsAdminSessionActiveInternal(DateTimeOffset.Now)) return baseCoins;
        return (int)Math.Round(baseCoins * 1.25, MidpointRounding.AwayFromZero);
    }

    private int GetEffectiveMaxDevicesInternal(DateTimeOffset now)
    {
        bool adminActive = IsAdminSessionActiveInternal(now);
        bool isUltra = adminActive || IsUltraInternal();
        bool isMax = adminActive || IsMaxInternal() || isUltra;
        bool isPremium = adminActive || _state.IsPremium;
        int effective = isUltra ? 10
            : isMax ? 5
            : (isPremium && string.Equals(_state.Subscription.PlanId, "annual", StringComparison.OrdinalIgnoreCase)) ? 3
            : isPremium ? 2
            : 1;
        return Math.Max(effective, Math.Max(1, _state.Subscription.MaxDevices));
    }

    private TrollQuotaStatus GetTrollQuotaStatusInternal(DateTimeOffset now)
    {
        var fiveHoursAgo = now.AddHours(-5);
        var weekAgo = now.AddDays(-7);
        var stamps5h = _state.TrollUsageTimestamps.Where(ts => ts >= fiveHoursAgo).ToList();
        var stampsWeekly = _state.TrollUsageTimestamps.Where(ts => ts >= weekAgo).ToList();
        int used5h = stamps5h.Count;
        int usedWeekly = stampsWeekly.Count;
        int limit5h = Math.Max(0, _state.Subscription.TrollLimit5h);
        int limitWeekly = Math.Max(0, _state.Subscription.TrollLimitWeekly);
        int rem5h = Math.Max(0, limit5h - used5h);
        int remWeekly = Math.Max(0, limitWeekly - usedWeekly);

        DateTimeOffset? fiveHourResetAt = stamps5h.Count > 0 ? stamps5h.Min().AddHours(5) : null;
        DateTimeOffset? weeklyResetAt = stampsWeekly.Count > 0 ? stampsWeekly.Min().AddDays(7) : null;
        int fiveHourResetInSeconds = fiveHourResetAt.HasValue && fiveHourResetAt.Value > now
            ? (int)Math.Ceiling((fiveHourResetAt.Value - now).TotalSeconds)
            : 0;
        int weeklyResetInSeconds = weeklyResetAt.HasValue && weeklyResetAt.Value > now
            ? (int)Math.Ceiling((weeklyResetAt.Value - now).TotalSeconds)
            : 0;

        bool canOne = (rem5h > 0 && remWeekly > 0) || _state.BonusTrollOneCredits > 0;
        bool canAll = (_state.Subscription.CanTrollAllPcs && rem5h > 0 && remWeekly > 0) || _state.BonusTrollAllCredits > 0;

        return new TrollQuotaStatus
        {
            Used5h = used5h,
            Limit5h = limit5h,
            Remaining5h = rem5h,
            UsedWeekly = usedWeekly,
            LimitWeekly = limitWeekly,
            RemainingWeekly = remWeekly,
            BonusTrollOneCredits = _state.BonusTrollOneCredits,
            BonusTrollAllCredits = _state.BonusTrollAllCredits,
            CanSendOne = canOne,
            CanSendAll = canAll,
            HasImmunity = _state.Subscription.HasTrollImmunity,
            FiveHourResetAt = fiveHourResetAt,
            WeeklyResetAt = weeklyResetAt,
            FiveHourResetInSeconds = fiveHourResetInSeconds,
            WeeklyResetInSeconds = weeklyResetInSeconds
        };
    }

    private static PremiumSubscriptionState CloneSubscription(PremiumSubscriptionState s) => new()
    {
        PlanId = s.PlanId,
        BillingCycle = s.BillingCycle,
        ActivatedVia = s.ActivatedVia,
        StartedAt = s.StartedAt,
        ExpiresAt = s.ExpiresAt,
        LicenseKeyMasked = s.LicenseKeyMasked,
        MaxDevices = s.MaxDevices,
        HasTrollImmunity = s.HasTrollImmunity,
        HasWindowsAccess = s.HasWindowsAccess,
        HasTorrentExemption = s.HasTorrentExemption,
        HasBypassExemption = s.HasBypassExemption,
        HasSilentVeyon = s.HasSilentVeyon,
        TrollLimit5h = s.TrollLimit5h,
        TrollLimitWeekly = s.TrollLimitWeekly,
        CanTrollAllPcs = s.CanTrollAllPcs,
        CoinRewardBonusPercent = s.CoinRewardBonusPercent,
        IncludesAllStoreAppsPro = s.IncludesAllStoreAppsPro,
        TotalSecondsWastedOnFree = s.TotalSecondsWastedOnFree
    };

    private static string ComputeLibrusAccountHash(
        string normalizedClass,
        string normalizedStudent,
        string? librusIdentityKey = null,
        string? fallbackUserName = null)
    {
        string seed;
        if (!string.IsNullOrWhiteSpace(librusIdentityKey))
        {
            seed = $"librus-id|{librusIdentityKey.Trim().ToLowerInvariant()}|zsa-os-8.0-mans-salt";
        }
        else if (IsRawNumericId(normalizedStudent) && string.IsNullOrWhiteSpace(normalizedClass) && !string.IsNullOrWhiteSpace(fallbackUserName))
        {
            seed = $"librus-num|{normalizedStudent.Trim()}|{fallbackUserName.Trim().ToLowerInvariant()}|zsa-os-8.0-mans-salt";
        }
        else
        {
            seed = $"{normalizedClass.Trim().ToLowerInvariant()}|{normalizedStudent.Trim().ToLowerInvariant()}|zsa-os-8.0-mans-salt";
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..32];
    }

    private static string SanitizeNickname(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var withoutHtml = Regex.Replace(raw, "<[^>]*>", string.Empty);
        var sb = new StringBuilder(withoutHtml.Length);
        foreach (var ch in withoutHtml)
        {
            if (char.IsControl(ch) || ch is '<' or '>') continue;
            sb.Append(ch);
        }

        return Regex.Replace(sb.ToString().Trim(), @"\s{2,}", " ");
    }

    private static bool IsDefaultOrEmptyNickname(string? nick)
    {
        if (string.IsNullOrWhiteSpace(nick)) return true;
        var trimmed = nick.Trim();
        return string.Equals(trimmed, "Uczeń ZSA", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, "Uczen ZSA", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRawNumericId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = value.Trim();
        return trimmed.All(char.IsDigit);
    }

    private void SaveStateInternal()
    {
        _store.Save(_state);
        if (!string.IsNullOrWhiteSpace(_state.LibrusAccountHash))
        {
            _store.SaveAccountProfile(_state.LibrusAccountHash, _state);
        }
    }

    private void EvaluateAchievementsInternal()
    {
        if (_state.ExamsPassedCount >= 1) UnlockAchievementInternal("first_exam");
        if (_state.ExamsPassedCount >= 5) UnlockAchievementInternal("exam_master");
        if (_state.AdsWatchedTotal >= 5) UnlockAchievementInternal("ad_viewer");
        if (_state.NewsViewedTotal >= 5) UnlockAchievementInternal("news_junkie");
        if (_state.OwnedMerch.Count >= 1) UnlockAchievementInternal("first_merch");
        if (_state.OwnedMerch.Count >= 5) UnlockAchievementInternal("collector");
        if (_state.IsPremium) UnlockAchievementInternal("vip_member");
        if (_state.GamesPlayedTotal >= 1) UnlockAchievementInternal("gamer");
        if (_state.OwnedGames.Count >= CatalogData.Games.Count) UnlockAchievementInternal("all_games");
        if (_state.ShieldCount > 0 || _state.OwnedMerch.Contains(CatalogData.ShieldMerchId)) UnlockAchievementInternal("shield_owner");
        if (_state.SignedContracts.Count >= 1) UnlockAchievementInternal("contract_signed");
        if (_state.Coins >= 500) UnlockAchievementInternal("rich_student");
        if (_state.Points >= 400) UnlockAchievementInternal("high_rank");
        if (_state.Points >= 1500) UnlockAchievementInternal("director");
        if (_state.ActiveTheme == "gold") UnlockAchievementInternal("gold_theme");
    }

    private void UnlockAchievementInternal(string achievementId)
    {
        if (_state.Achievements.Contains(achievementId)) return;
        _state.Achievements.Add(achievementId);
        var def = CatalogData.Achievements.FirstOrDefault(a => a.Id == achievementId);
        if (def is not null)
        {
            AddRemark("osiagniecie", $"Odblokowano osiągnięcie: {def.Title}", 10);
            _state.Points += 10;
        }
    }

    private void AddRemark(string type, string title, int deltaPoints)
    {
        _state.RemarksLog.Insert(0, new RemarkEntry
        {
            Timestamp = DateTimeOffset.Now,
            Type = type,
            Title = title,
            DeltaPoints = deltaPoints
        });

        if (_state.RemarksLog.Count > 100)
        {
            _state.RemarksLog.RemoveRange(100, _state.RemarksLog.Count - 100);
        }
    }

    private void PushNews(NewsItem item)
    {
        _state.RecentNews.Insert(0, item);
        if (_state.RecentNews.Count > 20)
        {
            _state.RecentNews.RemoveRange(20, _state.RecentNews.Count - 20);
        }
    }
}
