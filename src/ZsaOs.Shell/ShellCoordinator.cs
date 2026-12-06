using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Services;
using ZsaOs.Shell.Windows;

namespace ZsaOs.Shell;

public sealed class ShellCoordinator : IDisposable
{
    private const int MaxNotifications = 50;
    private static readonly HttpClient SharedCloudHttp = new() { Timeout = TimeSpan.FromSeconds(12) };

    private readonly StateStore _store;
    private readonly EconomyService _economy;
    private readonly WindowsCustomizationService _customization;
    private readonly AudioService _audio;
    private readonly GlobalHotkeyService _hotkey;
    private readonly AdminChordAndKioskHookService _adminKioskHook;
    private readonly FleetAndVeyonService _fleetVeyon;
    private readonly OtaUpdateService _otaService;
    private readonly NewsBroadcastService _news;
    private readonly AdSchedulerService _adScheduler;
    private readonly GuardianService _guardian;
    private readonly DownloadScannerService _downloadScanner;
    private readonly TrollDirectorService _trollDirector;
    private readonly RandomEventService _randomEvents;
    private readonly ScheduleEventService _scheduleEvents;
    private readonly PeriodicExamService _periodicExam;
    private readonly SessionUpdatePrankService _updatePrank;
    private readonly WindowTrackerService _windowTracker;
    private readonly NetworkMonitorService _networkMonitor;
    private readonly SystemHardwareService _hardwareService;
    private readonly SystemOptimizerService _optimizer;
    private readonly WorkAreaAndFullscreenService _workAreaFullscreen;
    private readonly IncognitoDesktopService _incognitoDesktop;
    private readonly DesktopIconsService _desktopIcons;
    private readonly WindowThumbnailCaptureService _thumbnailCapture = new();
    private readonly UsbShareService _usbShare;
    private readonly ShellWatchdogService _watchdog;
    private readonly DispatcherTimer _freeWasteTimer;
    private readonly DispatcherTimer _sessionEnforcementTimer;
    private readonly DispatcherTimer _otaCheckTimer;
    private readonly List<NotificationEntry> _notifications = new();

    private AdminPanelWindow? _adminPanelWindow;
    private string? _adminBearerToken;
    private bool _studentFiveMinWarned;
    private bool _trialExpiredWindowOpened;
    private bool _otaInFlight;
    private string _lastRecordedAppKey = string.Empty;
    private DateTimeOffset _lastRecordedAppUtc = DateTimeOffset.MinValue;
    private IReadOnlyList<TrackedWindowItem> _lastTrackedWindows = Array.Empty<TrackedWindowItem>();

    private TaskbarWindow? _taskbar;
    private StartMenuWindow? _startMenu;
    private TrayFlyoutWindow? _trayFlyout;
    private NetworkFlyoutWindow? _networkFlyout;
    private AltTabSwitcherWindow? _altTabSwitcher;
    private TaskViewWindow? _taskViewWindow;
    private DesktopTransitionOverlayWindow? _entryTransitionOverlay;
    private WindowsModeControlWindow? _windowsModeControl;
    private TvWallpaperWindow? _tvWallpaper;
    private HubWindow? _hubWindow;
    private ZsaBrowserWindow? _browserWindow;
    private LibrusWindow? _librusWindow;
    private BootExamWindow? _activeExamWindow;
    private ContractLockoutWindow? _activeContractWindow;
    private AlarmWindow? _activeAlarmWindow;
    private InstallerInterceptWindow? _activeInterceptWindow;
    private UsbShareWindow? _activeUsbShareWindow;
    private BsodWindow? _activeBsodWindow;
    private UpdateCountdownWindow? _activeUpdateCountdownWindow;
    private SecretEventWindow? _activeSecretEventWindow;
    private ResourceThrottleWindow? _activeThrottleWindow;
    private CoinFlipRebootWindow? _activeCoinFlipWindow;

    private ulong _prevCpuIdle;
    private ulong _prevCpuKernel;
    private ulong _prevCpuUser;
    private bool _hasCpuBaseline;

    private int _unreadNotificationsCount;
    private bool _pendingSecurityExamAfterContract;
    private bool _tvIntentionallyHidden;
    private bool _isWindowsWallpaperMode;
    private string _savedWallpaperModeBeforeWindows = "borderless";
    private bool _desktopRevealed;
    private bool _desktopPreWarmed;
    private bool _tamperAlertSent;
    private bool _isShuttingDown;
    private bool _disposed;

    public ShellCoordinator()
    {
        IncognitoDesktopService.SweepOrphanedIncognitoDirs();

        _store = new StateStore();
        _economy = new EconomyService(_store);
        _store.AcquireRuntimeLock();
        _customization = new WindowsCustomizationService();
        _audio = new AudioService(() => _economy.GetSnapshot().Settings.SoundEnabled);
        _hardwareService = new SystemHardwareService();
        _optimizer = new SystemOptimizerService();
        _workAreaFullscreen = new WorkAreaAndFullscreenService();
        _workAreaFullscreen.FullscreenStateChanged += isFs =>
        {
            if (_isShuttingDown || _isWindowsWallpaperMode) return;
            _taskbar?.SetFullscreenHidden(isFs);
            if (isFs)
            {
                _startMenu?.HideAnimated();
                _trayFlyout?.Hide();
                _networkFlyout?.HideFlyout();
            }
        };
        _workAreaFullscreen.WallpaperOccludedChanged += occluded =>
        {
            if (_isShuttingDown) return;
            _tvWallpaper?.SetCanvasPaused(occluded);
        };
        _incognitoDesktop = new IncognitoDesktopService();
        _incognitoDesktop.IncognitoExiting += OnIncognitoExiting;
        _incognitoDesktop.IncognitoStateChanged += OnIncognitoStateChanged;
        _incognitoDesktop.IncognitoWiped += OnIncognitoWiped;
        _desktopIcons = new DesktopIconsService(_incognitoDesktop);

        _hotkey = new GlobalHotkeyService();
        _hotkey.EmergencyHotkeyPressed += () => Application.Current.Dispatcher.BeginInvoke(ShowEmergencyMenu);
        _hotkey.SecretEventHotkeyPressed += () => Application.Current.Dispatcher.BeginInvoke(OpenSecretEventWindow);

        _adminKioskHook = new AdminChordAndKioskHookService(
            isKioskGuardActive: () =>
            {
                if (_isShuttingDown || _disposed || _isWindowsWallpaperMode) return false;
                var foreground = Win32Native.GetForegroundWindow();
                if (foreground == IntPtr.Zero) return false;
                Win32Native.GetWindowThreadProcessId(foreground, out var foregroundPid);
                if (foregroundPid != Environment.ProcessId) return false;
                var s = _economy.GetSnapshot();
                return s.Settings.GuardianEnabled && !s.IsMaxOrUltra && !s.IsAdminSessionActive;
            },
            isModalGateActive: () => IsModalGateActive());
        _adminKioskHook.AdminChordTriggered += OpenAdminPanelWindow;
        _adminKioskHook.CustomTaskManagerRequested += () => OpenApp("taskmgr");
        _adminKioskHook.WinKeyStartMenuRequested += ToggleStartMenu;
        _adminKioskHook.AltTabStepRequested += reverse => Application.Current.Dispatcher.BeginInvoke(() => HandleAltTabStep(reverse));
        _adminKioskHook.AltTabCommitRequested += () => Application.Current.Dispatcher.BeginInvoke(HandleAltTabCommit);
        _adminKioskHook.WinTabTaskViewRequested += () => Application.Current.Dispatcher.BeginInvoke(ToggleTaskView);

        _otaService = new OtaUpdateService();

        _news = new NewsBroadcastService(_economy);
        _news.NewsBroadcasted += OnNewsBroadcasted;

        _adScheduler = new AdSchedulerService(
            economy: _economy,
            audio: _audio,
            isBlockedByModalGate: () => IsModalGateActive(),
            openAppCallback: OpenApp,
            stateChangedCallback: BroadcastState,
            mascotSayCallback: MascotSay,
            onEmergencyExit: ShowEmergencyMenu);

        _guardian = new GuardianService(
            economy: _economy,
            isPaused: () => IsModalGateActive());
        _guardian.ViolationDetected += OnGuardianViolation;
        _guardian.CustomTaskManagerRequested += () => OpenApp("taskmgr");

        _downloadScanner = new DownloadScannerService(_economy);
        _downloadScanner.ThreatDetected += OnDownloadThreatDetected;

        _trollDirector = new TrollDirectorService(
            economy: _economy,
            audio: _audio,
            adScheduler: _adScheduler,
            onLaunchTrollExam: (subject, level, questions) =>
            {
                OpenExamWindow(
                    questionCount: questions.Count,
                    forcedSubject: subject,
                    isBootGate: true,
                    isRedemption: false,
                    skipSplash: true,
                    examReason: $"CENTRUM TROLLINGU • EGZAMIN {questions.Count} PYTAŃ ({subject} — {level})",
                    preselectedQuestions: questions);
            },
            onForceContract: () => OpenContractWindow(
                isPreviewMode: false,
                reason: "Centrum Trollingu ZSA OS 9.4.1: wymuszony Kontrakt Lojalnościowy!",
                isSecurityContract: false),
            onLaunchCoinFlip: doubleFlip => StartCoinFlipReboot(doubleFlip),
            onPushBreakingNews: news => _news.PushLiveEvent(news),
            onOpenApp: OpenApp,
            onStateChanged: BroadcastState,
            onMascotSay: MascotSay,
            onEmergencyExit: ShowEmergencyMenu);

        _fleetVeyon = new FleetAndVeyonService(
            economy: _economy,
            onAdminTroll: (trollType, sender) =>
            {
                if (ZsaEdition.IsDemoPresentation) return;
                if (_economy.GetSnapshot().IsMaxOrUltra) return;
                _trollDirector.ExecuteTrollLocally(trollType, sender);
            },
            onAdminMessage: (title, text) =>
            {
                _audio.Play("bell");
                RecordNotification("ADMIN", title, text);
                MascotSay($"{title}: {text}", "happy");
                _hubWindow?.PushToast($"{title}: {text}", "info");
            },
            onAdminOpen: target =>
            {
                if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    OpenBrowserWindow(target);
                }
                else
                {
                    var mapped = target.Trim().ToLowerInvariant() switch
                    {
                        "schedule" => "plan",
                        "flashcards" => "fiszki",
                        _ => target
                    };
                    OpenApp(mapped);
                }
            },
            onAdminAd: () =>
            {
                if (ZsaEdition.IsDemoPresentation) return;
                if (_economy.GetSnapshot().IsMaxOrUltra) return;
                _adScheduler.SpawnAd();
            },
            onAdminOtaUpdate: () => _ = CheckAndApplyOtaUpdateAsync(manualTrigger: true),
            onNotification: (title, message) =>
            {
                _audio.Play("pass");
                RecordNotification("SYSTEM", title, message);
                MascotSay(message, "happy");
                _hubWindow?.PushToast(message, "info");
            },
            onStateChanged: BroadcastState,
            isIncognitoActive: () => _incognitoDesktop.IsIncognitoActive,
            onDownloadDecision: HandleDownloadDecision,
            onTeacherExam: cmd => Application.Current?.Dispatcher?.BeginInvoke(() => OpenTeacherOrAdminTest(cmd, kind: "teacher_exam")));

        _randomEvents = new RandomEventService(
            economy: _economy,
            news: _news,
            audio: _audio,
            isBusy: () => IsModalGateActive(),
            mascotSay: MascotSay,
            stateChanged: BroadcastState);

        _scheduleEvents = new ScheduleEventService(
            economy: _economy,
            news: _news,
            audio: _audio,
            isBusy: () => IsModalGateActive(),
            recordNotification: RecordNotification,
            mascotSay: MascotSay);

        _periodicExam = new PeriodicExamService(
            economy: _economy,
            isBusy: () => IsModalGateActive(),
            onLaunchPeriodicExam: (subject, questions, reasonBanner) =>
            {
                OpenExamWindow(
                    questionCount: questions.Count,
                    forcedSubject: subject,
                    isBootGate: false,
                    isRedemption: false,
                    skipSplash: true,
                    examReason: reasonBanner,
                    preselectedQuestions: questions);
            });

        _updatePrank = new SessionUpdatePrankService(
            economy: _economy,
            isBusy: () => IsModalGateActive(),
            onTriggerCoinFlip: doubleFlip => StartCoinFlipReboot(doubleFlip),
            onTriggerUpdatePrank: StartVeryImportantUpdateSequence);

        _windowTracker = new WindowTrackerService();
        _windowTracker.WindowsChanged += OnTrackedWindowsChanged;

        _networkMonitor = new NetworkMonitorService(
            getCloudHealthUrl: () => $"{GetCloudServerBaseUrl()}/health",
            getBillingBaseUrl: GetCloudServerBaseUrl);
        _networkMonitor.StatusChanged += snap => _taskbar?.UpdateNetworkStatus(snap);

        _usbShare = new UsbShareService(
            economy: _economy,
            isPaused: () => IsModalGateActive());
        _usbShare.UsbDriveDetected += OnUsbDriveDetected;

        _watchdog = new ShellWatchdogService(
            isShuttingDown: () => _isShuttingDown,
            isTvIntentionallyHidden: () => _tvIntentionallyHidden,
            getTaskbar: () => _taskbar,
            getTvWallpaper: () => _tvWallpaper,
            recreateTaskbar: RecreateTaskbarWindow,
            recreateTvWallpaper: RecreateTvWallpaperWindow,
            ensureWindowsTaskbarHidden: () => _customization.HideWindowsTaskbar());

        _freeWasteTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _freeWasteTimer.Tick += (_, _) =>
        {
            if (_isShuttingDown || _disposed) return;
            if (!_economy.GetSnapshot().IsPremium)
            {
                _economy.AddSecondsWastedOnFree(30);
            }
        };

        _sessionEnforcementTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        _sessionEnforcementTimer.Tick += (_, _) => EnforceSessionTimeouts();

        _otaCheckTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(15)
        };
        _otaCheckTimer.Tick += (_, _) =>
        {
            if (_isShuttingDown || _disposed) return;
            if (_economy.GetSnapshot().Settings.OtaAutoUpdateEnabled)
            {
                _ = CheckAndApplyOtaUpdateAsync(manualTrigger: false, isBootCheck: false);
            }
        };

        SystemEvents.SessionSwitch += OnWindowsSessionSwitch;
        SystemEvents.SessionEnding += OnWindowsSessionEnding;
    }

    public void Start(bool skipBootExam)
    {
        // Always register global hotkeys and low-level Admin Chord + Reversible Kiosk Guard first
        _hotkey.Start();
        _adminKioskHook.Start();
        _sessionEnforcementTimer.Start();

        // Start Fleet/Teacher channel early and immediately report exact ZSA OS boot timestamp
        _fleetVeyon.Start();
        _ = _fleetVeyon.SendBootEventAsync();

        // Report encrypted vault tampering silently to /teacher and log local security alert
        if (_store.TamperDetected && !_tamperAlertSent)
        {
            _tamperAlertSent = true;
            string tamperReason = string.IsNullOrWhiteSpace(_store.LastTamperReason)
                ? "Wykryto nieautoryzowaną modyfikację zaszyfrowanej bazy state.zsadb."
                : _store.LastTamperReason;
            _ = _fleetVeyon.SendSecurityTamperAlertAsync(tamperReason);
            RecordNotification(
                "BEZPIECZEŃSTWO",
                "Wykryto manipulację zaszyfrowaną bazą ZSA OS",
                tamperReason);
        }

        var snapshot = _economy.GetSnapshot();

        // Background consumer bloatware & working-set optimization on startup when enabled
        if (snapshot.Settings.AutoOptimizeWindowsBloat)
        {
            bool killOneDrive = snapshot.Settings.OptimizeKillOneDrive;
            _ = Task.Run(() =>
            {
                var report = _optimizer.OptimizeSystem(killWindowsBloat: true, killOneDrive: killOneDrive);
                ZsaLogger.LogInfo("Optimizer", $"Auto-optymalizacja startowa: {report.Summary}");
            });
        }

        if (!skipBootExam)
        {
            bool allowSkipToDesktop = _economy.ShouldSuppressAutoExams
                || ZsaEdition.IsDemoPresentation
                || !snapshot.Settings.BootExamEnabled;

            if (!allowSkipToDesktop && _economy.TryConsumeExamSkipToken())
            {
                allowSkipToDesktop = true;
                ZsaLogger.LogInfo("Shell", "Zużyto token Zwolnienia z 1 Egzaminu Startowego — odblokowano szybkie wejście na pulpit.");
                var skipNews = NewsBank.CreateLiveEventNews(
                    "ZWOLNIENIE",
                    $"ZWOLNIENIE Z EGZAMINU: {snapshot.UserName} wykorzystał bilet ze sklepu ZSA Market i ominął egzamin startowy INF.03!");
                _news.PushLiveEvent(skipNews);
                RecordNotification(
                    "EGZAMIN",
                    "Wykorzystano zwolnienie startowe",
                    "Bilet ze sklepu ZSA Market pozwolił ominąć dzisiejszą bramkę INF.03.");
            }

            OpenExamWindow(
                questionCount: snapshot.Settings.BootExamQuestionCount,
                forcedSubject: null,
                isBootGate: !allowSkipToDesktop,
                isRedemption: false,
                skipSplash: false,
                examKind: "boot_exam",
                allowSkipToDesktop: allowSkipToDesktop,
                onEnterOsRequested: () => RevealDesktopShell(playEntryCutscene: true),
                onPrepareDesktopBehind: PrepareDesktopBehindExam);

            if (snapshot.Settings.OtaAutoUpdateEnabled)
            {
                _ = CheckAndApplyOtaUpdateAsync(manualTrigger: false, isBootCheck: true);
            }
        }
        else
        {
            RevealDesktopShell(playEntryCutscene: false);
            if (snapshot.Settings.OtaAutoUpdateEnabled)
            {
                _ = CheckAndApplyOtaUpdateAsync(manualTrigger: false, isBootCheck: false);
            }
        }
    }

    private bool IsEffectiveWeakPc(ZsaStateSnapshot snapshot) =>
        snapshot.Settings.WeakPcPerformanceMode || _optimizer.IsWeakPc;

    private bool IsWindowOnActiveDesktop(IntPtr hwnd) =>
        _taskViewWindow is null || _taskViewWindow.IsWindowOnActiveDesktop(hwnd);

    private (string Name, bool IsIncognito) GetActiveDesktopInfo() =>
        (_taskViewWindow?.ActiveDesktopName ?? "Pulpit 1", _incognitoDesktop.IsIncognitoActive);

    private void OnActiveDesktopChanged(string desktopName, bool isIncognito)
    {
        _ = desktopName;
        _ = isIncognito;
        _taskbar?.RefreshFilteredWindows();
    }

    private void PrepareDesktopBehindExam()
    {
        if (_desktopRevealed || _desktopPreWarmed || _isShuttingDown) return;
        _desktopPreWarmed = true;

        try
        {
            _customization.HideWindowsTaskbar();
            _workAreaFullscreen.ReserveTaskbarWorkArea(48);
            RecreateTvWallpaperWindow();
            RecreateTaskbarWindow();

            if (_activeExamWindow is not null)
            {
                WebViewHostHelper.ForceBringToFront(_activeExamWindow);
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Shell", "Nie udało się wstępnie przygotować pulpitu w tle katsceny.", ex);
        }
    }

    private void ShowDesktopFromSwitcher()
    {
        try
        {
            foreach (var w in _lastTrackedWindows)
            {
                if (w.Handle == IntPtr.Zero || w.IsMinimized) continue;
                if (!IsWindowOnActiveDesktop(w.Handle)) continue;
                Win32Native.ShowWindow(w.Handle, Win32Native.SW_MINIMIZE);
            }
            _windowTracker.RequestRefresh();
            _startMenu?.HideAnimated();
            _trayFlyout?.Hide();
            _networkFlyout?.HideFlyout();
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Shell", "Nie udało się zminimalizować okien dla widoku pulpitu.", ex);
        }
    }

    private void RevealDesktopShell(bool playEntryCutscene = false)
    {
        if (_desktopRevealed || _isShuttingDown) return;
        _desktopRevealed = true;

        _economy.RegisterCurrentDevice(Environment.MachineName, Environment.MachineName);
        var snapshot = _economy.GetSnapshot();

        // Hide Windows taskbar cleanly, reserve 48px bottom work area for ZsaBar 9.4.1, and show Shell
        if (!_desktopPreWarmed)
        {
            _customization.HideWindowsTaskbar();
            _workAreaFullscreen.ReserveTaskbarWorkArea(48);

            RecreateTvWallpaperWindow();
            RecreateTaskbarWindow();
        }

        if (playEntryCutscene)
        {
            _entryTransitionOverlay ??= new DesktopTransitionOverlayWindow();
            _entryTransitionOverlay.PlayDesktopEntryReveal(
                userName: snapshot.UserName,
                isDemo: ZsaEdition.IsDemoPresentation,
                onRevealStarted: () =>
                {
                    _tvWallpaper?.PlayDesktopRevealAnimation();
                    _taskbar?.PlayEntryGlideUpAnimation();
                });
        }

        _startMenu = new StartMenuWindow(
            onOpenZsaApp: OpenApp,
            onLaunchWindowsApp: LaunchWindowsAppWithThrottle,
            onRestartZsa: RestartShellCleanly,
            onExitZsaUltra: ExitShellUltraMode,
            onSystemPowerAction: ExecuteSystemPowerAction);
        _startMenu.UpdateState(snapshot);

        _trayFlyout = new TrayFlyoutWindow(
            onToggleSound: ToggleSoundEnabled,
            onChangeWallpaperMode: SetWallpaperModeQuick,
            onToggleTvVisibility: ToggleTvWallpaper,
            onToggleGuardian: ToggleGuardianEnabled,
            onOpenAllSettings: () => OpenApp("ustawienia"),
            onClearNotifications: ClearNotifications,
            onNotificationsViewed: MarkNotificationsRead,
            networkMonitor: _networkMonitor,
            hardwareService: _hardwareService,
            onToggleDesktopPcInfo: ToggleDesktopPcInfo,
            onRequestGuardianTeacherAccess: RequestGuardianTeacherAccess,
            isAdminSession: () => _economy.GetSnapshot().IsAdminSessionActive,
            onPlaySound: sound => _audio.Play(sound),
            onRecordNotification: RecordNotification,
            onToggleWeakPcMode: ToggleWeakPcMode);
        _trayFlyout.AttachNetworkMonitor(_networkMonitor);
        _trayFlyout.UpdateState(snapshot, IsTvVisible);
        if (_notifications.Count > 0)
        {
            _trayFlyout.UpdateNotifications(_notifications);
        }

        _networkFlyout = new NetworkFlyoutWindow(
            monitor: _networkMonitor,
            onPlaySound: sound => _audio.Play(sound),
            onRecordNotification: RecordNotification);
        _networkFlyout.ApplyTheme(snapshot);

        _altTabSwitcher = new AltTabSwitcherWindow(
            getWindows: null,
            onActivateWindow: _windowTracker.ActivateWindow,
            onCloseWindow: _windowTracker.CloseWindow,
            onCancelled: () => _adminKioskHook.ResetAltTabState(),
            isWindowOnActiveDesktop: IsWindowOnActiveDesktop,
            getActiveDesktopInfo: GetActiveDesktopInfo,
            thumbnailCapture: _thumbnailCapture,
            onShowDesktop: ShowDesktopFromSwitcher);

        _taskViewWindow = new TaskViewWindow(
            incognitoService: _incognitoDesktop,
            getWindows: null,
            onActivateWindow: _windowTracker.ActivateWindow,
            onCloseWindow: _windowTracker.CloseWindow,
            onReleaseModifiers: () => _adminKioskHook.ForceReleaseStuckWinKeys(),
            thumbnailCapture: _thumbnailCapture);
        _taskViewWindow.ActiveDesktopChanged += OnActiveDesktopChanged;

        bool isDemo = ZsaEdition.IsDemoPresentation;

        _workAreaFullscreen.Start();
        _windowTracker.Start();
        _networkMonitor.Start();
        _guardian.Start();
        _downloadScanner.Start();
        _scheduleEvents.Start();
        _periodicExam.Start();
        _usbShare.Start();
        _watchdog.Start();
        _freeWasteTimer.Start();
        _fleetVeyon.Start();
        _otaCheckTimer.Start();

        if (!isDemo)
        {
            _news.Start();
            _adScheduler.Start();
            _trollDirector.Start();
            _randomEvents.Start();
            _updatePrank.Start();
        }

        string classHint = snapshot.Librus.IsConnected && !string.IsNullOrWhiteSpace(snapshot.Librus.ClassName)
            ? $"Plan klasy {snapshot.Librus.ClassName}"
            : "Zaloguj się przez Librus, aby podpiąć swój plan";

        string shellBrand = isDemo ? "ZSA OS 9.4.1 Demo" : "ZSA OS 9.4.1";
        RecordNotification(
            "SYSTEM",
            $"{shellBrand} gotowy do pracy",
            $"Witaj, {snapshot.UserName}. Powłoka ZsaBar 9.4.1, Przeglądarka ZSA Net, Skaner Pobranych, {classHint} i Guardian 9.4.1 są aktywne.");

        _audio.Play("startup");

        // Broadcast pending "Very Important Update" changelog immediately after real Windows reboot (suppressed in Demo)
        if (!isDemo)
        {
            var pendingChangelog = _economy.ConsumePendingUpdateChangelog();
            if (pendingChangelog is not null)
            {
                var changelogNews = NewsBank.CreateUpdateChangelogNews(pendingChangelog);
                _news.PushLiveEvent(changelogNews);
                RecordNotification(
                    "AKTUALIZACJA 9.4.1",
                    $"Zakończono aktualizację {pendingChangelog.Version}",
                    $"{pendingChangelog.Title}: {string.Join(" • ", pendingChangelog.Highlights.Take(2))}");
                MascotSay($"Witaj po Bardzo Ważnej Aktualizacji {pendingChangelog.Version}! ZSA 24 TV już nadaje raport zmian!", "happy");
            }
        }

        BroadcastState();

        ZsaLogger.LogInfo("Shell", $"Pulpit {shellBrand} uruchomiony (ZsaBar 9.4.1, Pulpit 9.4.1, ZSA Net, DownloadScanner, IncognitoDesktop 2.0, Guardian 9.4.1, WeakPc={IsEffectiveWeakPc(snapshot)}).");

        // Resume contract lockout if left pending (suppressed in Demo)
        if (!isDemo && snapshot.ContractLockActive)
        {
            OpenContractWindow(isPreviewMode: false, reason: "Aktywna blokada Kontraktu Lojalnościowego ZSA");
        }
    }

    private bool IsTvVisible => _tvWallpaper is not null && !_tvWallpaper.IsBrokenOrClosed && _tvWallpaper.IsVisible;

    private void RecreateTaskbarWindow()
    {
        if (_isShuttingDown) return;

        CloseWindowSafely(() => _taskbar?.ForceClose());
        _taskbar = new TaskbarWindow(
            onToggleStartMenu: ToggleStartMenu,
            onOpenApp: OpenApp,
            onToggleTrayFlyout: ToggleTrayFlyout,
            onToggleNetworkFlyout: () => ToggleTrayFlyout("network"),
            windowTracker: _windowTracker,
            onNetworkClick: () => ToggleTrayFlyout("network"),
            isWindowOnActiveDesktop: IsWindowOnActiveDesktop);
        _taskbar.UpdateState(GetCurrentSnapshot());
        _taskbar.UpdateUnreadNotifications(_unreadNotificationsCount);
        _taskbar.UpdateTvIndicator(IsTvVisible);
        _taskbar.UpdateNetworkStatus(_networkMonitor.LatestSnapshot);
        RefreshTaskbarPlugins();
        _taskbar.Show();
        _windowTracker.RequestRefresh();
    }

    private void RefreshTaskbarPlugins()
    {
        if (_taskbar is null) return;
        bool ztvInstalled = !ZsaEdition.IsDemoPresentation && !string.IsNullOrWhiteSpace(
            FindInstalledStoreExecutable(GetStoreAppDirectory(ZtvStoreSpec.InstallFolderName), ZtvStoreSpec));
        bool zasInstalled = !string.IsNullOrWhiteSpace(
            FindInstalledStoreExecutable(GetStoreAppDirectory(ZasStoreSpec.InstallFolderName), ZasStoreSpec));
        bool zcordInstalled = !string.IsNullOrWhiteSpace(
            FindInstalledStoreExecutable(GetStoreAppDirectory(ZcordStoreSpec.InstallFolderName), ZcordStoreSpec));
        _taskbar.UpdateInstalledPlugins(ztvInstalled, zasInstalled, zcordInstalled);
    }

    private void RecreateTvWallpaperWindow()
    {
        if (_isShuttingDown) return;

        CloseWindowSafely(() => _tvWallpaper?.ForceClose());
        _tvIntentionallyHidden = false;
        _tvWallpaper = new TvWallpaperWindow(HandleBridgeMessage, GetCurrentSnapshot);
        _tvWallpaper.AttachDesktopServices(_desktopIcons, _incognitoDesktop);
        _tvWallpaper.SetWeakPcMode(IsEffectiveWeakPc(GetCurrentSnapshot()));
        _tvWallpaper.Show();
        _taskbar?.UpdateTvIndicator(true);
    }

    private bool IsModalGateActive()
    {
        return _isShuttingDown
            || _isWindowsWallpaperMode
            || _activeExamWindow is not null
            || _activeContractWindow is not null
            || _activeAlarmWindow is not null
            || _activeBsodWindow is not null
            || _activeSecretEventWindow is not null
            || _activeUpdateCountdownWindow is not null
            || _activeCoinFlipWindow is not null
            || _activeThrottleWindow is not null
            || _trollDirector.IsOverlayActive;
    }

    public ZsaStateSnapshot GetCurrentSnapshot()
    {
        return _economy.GetSnapshot(_news.CurrentNews);
    }

    public void BroadcastState()
    {
        if (_isShuttingDown) return;

        var snapshot = GetCurrentSnapshot();
        bool tvVisible = IsTvVisible;

        _taskbar?.UpdateState(snapshot);
        _taskbar?.UpdateTvIndicator(tvVisible);
        _startMenu?.UpdateState(snapshot);
        _trayFlyout?.UpdateState(snapshot, tvVisible);
        _networkFlyout?.ApplyTheme(snapshot);
        _windowsModeControl?.ApplyTheme(snapshot);
        _tvWallpaper?.PushState(snapshot);
        _hubWindow?.PushState(snapshot);
        _browserWindow?.PushState(snapshot);
        _adminPanelWindow?.PushState(snapshot);
        _activeExamWindow?.PushState(snapshot);
        _activeSecretEventWindow?.PushState(snapshot);
    }

    public void RecordNotification(string category, string title, string body)
    {
        if (_isShuttingDown) return;

        var entry = new NotificationEntry(
            Id: Guid.NewGuid().ToString("N"),
            Timestamp: DateTimeOffset.Now,
            Category: category,
            Title: title,
            Body: body);

        _notifications.Insert(0, entry);
        if (_notifications.Count > MaxNotifications)
        {
            _notifications.RemoveRange(MaxNotifications, _notifications.Count - MaxNotifications);
        }

        bool viewingNotifications = _trayFlyout is not null
            && _trayFlyout.IsVisible
            && string.Equals(_trayFlyout.ActiveMode, "notifications", StringComparison.OrdinalIgnoreCase);

        if (!viewingNotifications)
        {
            _unreadNotificationsCount++;
        }

        _taskbar?.UpdateUnreadNotifications(_unreadNotificationsCount);
        _trayFlyout?.UpdateNotifications(_notifications);
    }

    private void ClearNotifications()
    {
        _notifications.Clear();
        _unreadNotificationsCount = 0;
        _taskbar?.UpdateUnreadNotifications(0);
        _trayFlyout?.UpdateNotifications(_notifications);
    }

    private void MarkNotificationsRead()
    {
        _unreadNotificationsCount = 0;
        _taskbar?.UpdateUnreadNotifications(0);
    }

    public void MascotSay(string text, string mood = "normal")
    {
        if (_isShuttingDown || string.IsNullOrWhiteSpace(text)) return;

        var icon = mood?.Trim().ToLowerInvariant() switch
        {
            "angry" or "shocked" or "alert" => "alert",
            "happy" or "pass" => "crown",
            _ => "info"
        };

        void Deliver()
        {
            if (_isShuttingDown) return;
            _hubWindow?.PushToast(text, icon);

            bool recentlyNotified = _notifications.Count > 0
                && (DateTimeOffset.Now - _notifications[0].Timestamp) < TimeSpan.FromSeconds(2);
            if (!recentlyNotified)
            {
                RecordNotification("ZSA OS", "Komunikat", text);
            }
        }

        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(Deliver);
        }
        else
        {
            Deliver();
        }
    }

    public void ToggleStartMenu()
    {
        if (_startMenu is null || _isWindowsWallpaperMode) return;

        _trayFlyout?.Hide();
        _networkFlyout?.HideFlyout();

        if (_startMenu.IsVisible && !_startMenu.IsHiding)
        {
            _startMenu.HideAnimated();
            return;
        }

        if ((DateTime.UtcNow - _startMenu.LastHiddenUtc).TotalMilliseconds < 220)
        {
            return;
        }

        _startMenu.UpdateState(GetCurrentSnapshot());
        _startMenu.PositionAboveStartButton();
        _startMenu.Show();
        _startMenu.Activate();
    }

    public void ToggleTrayFlyout(string mode)
    {
        if (_trayFlyout is null || _isWindowsWallpaperMode) return;

        _startMenu?.HideAnimated();
        _networkFlyout?.HideFlyout();

        string normalized = (mode ?? "calendar").Trim().ToLowerInvariant();
        bool sameMode = string.Equals(_trayFlyout.ActiveMode, normalized, StringComparison.OrdinalIgnoreCase);

        if (_trayFlyout.IsVisible && sameMode)
        {
            _trayFlyout.Hide();
            return;
        }

        if (sameMode && (DateTime.UtcNow - _trayFlyout.LastHiddenUtc).TotalMilliseconds < 220)
        {
            return;
        }

        _trayFlyout.ShowMode(normalized, GetCurrentSnapshot(), _notifications, IsTvVisible);
    }

    public void ToggleNetworkFlyout()
    {
        if (_networkFlyout is null || _isWindowsWallpaperMode) return;

        _startMenu?.HideAnimated();
        _trayFlyout?.Hide();

        if (_networkFlyout.IsVisible)
        {
            _networkFlyout.HideFlyout();
            return;
        }

        if ((DateTime.UtcNow - _networkFlyout.LastHiddenUtc).TotalMilliseconds < 220)
        {
            return;
        }

        _networkFlyout.ShowFlyout(GetCurrentSnapshot());
    }

    private void ToggleSoundEnabled()
    {
        var snapshot = _economy.GetSnapshot();
        snapshot.Settings.SoundEnabled = !snapshot.Settings.SoundEnabled;
        _economy.UpdateSettings(snapshot.Settings);
        if (snapshot.Settings.SoundEnabled)
        {
            _audio.Play("coin");
        }
        BroadcastState();
    }

    private void SetWallpaperModeQuick(string mode)
    {
        var snapshot = _economy.GetSnapshot();
        var normalized = (mode ?? "borderless").Trim().ToLowerInvariant();
        if (normalized is not ("borderless" or "workerw" or "window"))
        {
            normalized = "borderless";
        }

        snapshot.Settings.WallpaperMode = normalized;
        _economy.UpdateSettings(snapshot.Settings);

        if (_tvWallpaper is null || _tvWallpaper.IsBrokenOrClosed)
        {
            RecreateTvWallpaperWindow();
        }
        else
        {
            _tvIntentionallyHidden = false;
            if (!_tvWallpaper.IsVisible)
            {
                _tvWallpaper.Show();
            }
            _tvWallpaper.ApplyWallpaperMode(normalized);
        }

        BroadcastState();
    }

    private void ToggleGuardianEnabled()
    {
        var snapshot = _economy.GetSnapshot();
        snapshot.Settings.GuardianEnabled = !snapshot.Settings.GuardianEnabled;
        _economy.UpdateSettings(snapshot.Settings);
        RecordNotification(
            "GUARDIAN",
            snapshot.Settings.GuardianEnabled ? "ZSA Guardian 9.4.1 włączony" : "ZSA Guardian 9.4.1 wstrzymany",
            snapshot.Settings.GuardianEnabled
                ? "Ochrona przed AI, grami, instalatorami i klientami Torrent została aktywowana."
                : "Ochrona ZSA Guardian została tymczasowo wyłączona w szybkich ustawieniach.");
        BroadcastState();
    }

    private void ToggleDesktopPcInfo()
    {
        var snapshot = _economy.GetSnapshot();
        snapshot.Settings.ShowDesktopPcInfo = !snapshot.Settings.ShowDesktopPcInfo;
        _economy.UpdateSettings(snapshot.Settings);
        BroadcastState();
    }

    private void ToggleWeakPcMode()
    {
        var snapshot = _economy.GetSnapshot();
        snapshot.Settings.WeakPcPerformanceMode = !snapshot.Settings.WeakPcPerformanceMode;
        _economy.UpdateSettings(snapshot.Settings);

        bool effectiveWeakPc = IsEffectiveWeakPc(snapshot);
        _tvWallpaper?.SetWeakPcMode(effectiveWeakPc);

        // Lightweight working-set trim without interrupting user apps
        _ = Task.Run(() => _optimizer.OptimizeSystem(killWindowsBloat: false, killOneDrive: false));

        _audio.Play("coin");
        RecordNotification(
            "WYDAJNOŚĆ",
            snapshot.Settings.WeakPcPerformanceMode ? "Tryb Lekki PC włączony" : "Tryb Lekki PC wyłączony",
            snapshot.Settings.WeakPcPerformanceMode
                ? "Obniżono obciążenie animacji tapety i przycięto pamięć roboczą powłoki ZSA OS."
                : "Przywrócono standardową płynność animacji pulpitu ZSA OS.");
        BroadcastState();
    }

    private void RequestGuardianTeacherAccess()
    {
        if (_isShuttingDown) return;
        _ = SendGuardianUnlockRequestAsync();
        _audio.Play("bell");
        RecordNotification(
            "GUARDIAN",
            "Wysłano prośbę do nauczyciela",
            "Wysłano prośbę o 40-minutowy dostęp do ustawień ZSA Guardian.");
        MascotSay("Wysłano prośbę do nauczyciela o odblokowanie ZSA Guardian (40 min).", "info");
    }

    private async Task SendGuardianUnlockRequestAsync()
    {
        try
        {
            var serverUrl = GetCloudServerBaseUrl();
            if (string.IsNullOrWhiteSpace(serverUrl)) return;

            var snapshot = _economy.GetSnapshot();
            string stationDisplayName = !string.IsNullOrWhiteSpace(snapshot.StationDisplayName)
                ? snapshot.StationDisplayName
                : Environment.MachineName;

            var payload = new
            {
                deviceId = Environment.MachineName,
                hostName = stationDisplayName,
                stationDisplayName,
                roomNumber = snapshot.RoomNumber ?? string.Empty,
                studentName = snapshot.UserName,
                violationType = "GUARDIAN_UNLOCK_REQUEST",
                targetName = "Prośba o odblokowanie ZSA Guardian (40 min)",
                isUltra = snapshot.IsUltra,
                isMaxOrUltra = snapshot.IsMaxOrUltra,
                timestamp = DateTimeOffset.UtcNow
            };

            var json = JsonSerializer.Serialize(payload, ZsaJsonOptions.Default);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await SharedCloudHttp.PostAsync($"{serverUrl}/api/teacher/alert", content).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                ZsaLogger.LogWarn("Shell", $"Wysyłka GUARDIAN_UNLOCK_REQUEST zwróciła HTTP {(int)resp.StatusCode}.");
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Shell", $"Nie udało się wysłać prośby GUARDIAN_UNLOCK_REQUEST: {ex.Message}");
        }
    }

    private void HandleDownloadDecision(string decision, string fileName, string sha256)
    {
        if (_isShuttingDown) return;
        _ = sha256;
        string cleanName = string.IsNullOrWhiteSpace(fileName) ? "pobrany plik" : fileName.Trim();

        if (string.Equals(decision, "allow", StringComparison.OrdinalIgnoreCase))
        {
            var (ok, msg) = _downloadScanner.RestoreQuarantinedByName(cleanName);
            _audio.Play(ok ? "pass" : "bell");
            string toast = ok
                ? $"Nauczyciel zatwierdził plik „{cleanName}” — przywrócono z Kwarantanny ZSA."
                : $"Nauczyciel zatwierdził plik „{cleanName}” ({msg}).";
            _hubWindow?.PushToast(toast, "shield");
            MascotSay(toast, "happy");
            BroadcastState();
        }
        else
        {
            _audio.Play("fail");
            string toast = $"Nauczyciel odrzucił prośbę o pobranie pliku „{cleanName}”. Plik pozostaje zablokowany.";
            _hubWindow?.PushToast(toast, "alert");
            MascotSay(toast, "angry");
        }
    }

    private void HandleAltTabStep(bool reverse)
    {
        if (_isShuttingDown || _isWindowsWallpaperMode || IsModalGateActive()) return;
        _altTabSwitcher ??= new AltTabSwitcherWindow(
            getWindows: null,
            onActivateWindow: _windowTracker.ActivateWindow,
            onCloseWindow: _windowTracker.CloseWindow,
            onCancelled: () => _adminKioskHook.ResetAltTabState(),
            isWindowOnActiveDesktop: IsWindowOnActiveDesktop,
            getActiveDesktopInfo: GetActiveDesktopInfo,
            thumbnailCapture: _thumbnailCapture,
            onShowDesktop: ShowDesktopFromSwitcher);
        _altTabSwitcher.StepSelection(reverse);
    }

    private void HandleAltTabCommit()
    {
        if (_isShuttingDown) return;
        _altTabSwitcher?.CommitSelection();
    }

    private void ToggleTaskView()
    {
        if (_isShuttingDown || _isWindowsWallpaperMode || IsModalGateActive()) return;
        _adminKioskHook.ForceReleaseStuckWinKeys();
        _startMenu?.HideAnimated();
        _trayFlyout?.Hide();
        _networkFlyout?.HideFlyout();
        if (_taskViewWindow is null)
        {
            _taskViewWindow = new TaskViewWindow(
                incognitoService: _incognitoDesktop,
                getWindows: null,
                onActivateWindow: _windowTracker.ActivateWindow,
                onCloseWindow: _windowTracker.CloseWindow,
                onReleaseModifiers: () => _adminKioskHook.ForceReleaseStuckWinKeys(),
                thumbnailCapture: _thumbnailCapture);
            _taskViewWindow.ActiveDesktopChanged += OnActiveDesktopChanged;
        }
        _taskViewWindow.ToggleTaskView();
    }

    private void OnTrackedWindowsChanged(IReadOnlyList<TrackedWindowItem> windows)
    {
        if (_isShuttingDown) return;
        _lastTrackedWindows = windows;

        // While Incognito Desktop is active, never log activity history — instead auto-track any external app PID for wipe on exit
        if (_incognitoDesktop.IsIncognitoActive)
        {
            int ownPid = Environment.ProcessId;
            foreach (var w in windows)
            {
                if (w.Handle == IntPtr.Zero || _taskViewWindow?.IsWindowHiddenByVirtualDesktop(w.Handle) == true) continue;
                Win32Native.GetWindowThreadProcessId(w.Handle, out uint pid);
                if (pid != 0 && pid != (uint)ownPid)
                {
                    _incognitoDesktop.TrackLaunchedProcess((int)pid);
                }
            }
            return;
        }

        var active = windows.FirstOrDefault(w => w.IsActive && !w.IsMinimized);
        if (active is null) return;

        string key = $"{active.ProcessName}|{active.Title}";
        var now = DateTimeOffset.UtcNow;
        if (string.Equals(key, _lastRecordedAppKey, StringComparison.OrdinalIgnoreCase) &&
            (now - _lastRecordedAppUtc) < TimeSpan.FromSeconds(15))
        {
            return;
        }

        if ((now - _lastRecordedAppUtc) < TimeSpan.FromSeconds(4))
        {
            return;
        }

        _lastRecordedAppKey = key;
        _lastRecordedAppUtc = now;
        _fleetVeyon.RecordWindowActivity(active.ProcessName, active.Title);
    }

    private void OnIncognitoExiting()
    {
        try
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.HasShutdownStarted) return;

            void CloseIncognitoBrowser()
            {
                if (_browserWindow is not null && _browserWindow.IsIncognito)
                {
                    CloseWindowSafely(() => _browserWindow.ForceClose());
                    _browserWindow = null;
                }
            }

            if (dispatcher.CheckAccess())
            {
                CloseIncognitoBrowser();
            }
            else
            {
                dispatcher.Invoke(CloseIncognitoBrowser, DispatcherPriority.Send);
            }
        }
        catch
        {
            // Ignore shutdown races
        }
    }

    private void OnIncognitoStateChanged(bool active)
    {
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            if (_isShuttingDown) return;
            _adminKioskHook.ForceReleaseStuckWinKeys();
            _tvWallpaper?.PushIncognitoState(active);
            if (!active && _browserWindow is not null && _browserWindow.IsIncognito)
            {
                CloseWindowSafely(() => _browserWindow.ForceClose());
                _browserWindow = null;
            }
            if (active)
            {
                RecordNotification("INCOGNITO", "Pulpit Incognito aktywny", "Historia aktywności wstrzymana. Pliki i procesy zostaną nadpisane zerami po wyjściu.");
            }
        });
    }

    private void OnIncognitoWiped(int filesWiped, int processesClosed)
    {
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            if (_isShuttingDown) return;
            string msg = $"Pulpit Incognito wyczyszczony — nadpisano zerami: {filesWiped} plików, zamknięto procesów: {processesClosed}.";
            RecordNotification("INCOGNITO", "Wyczyszczono Pulpit Incognito", msg);
            _hubWindow?.PushToast(msg, "shield");
            MascotSay(msg, "happy");
        });
    }

    public void ShowEmergencyMenu()
    {
        // ZSA OS 9.4.1: Emergency Panel is strictly 2FA-protected inside AdminPanelWindow.
        // Students can NEVER open an unauthenticated EmergencyMenuWindow.
        OpenAdminPanelWindow();
    }

    public void OpenApp(string app)
    {
        if (_isShuttingDown || string.IsNullOrWhiteSpace(app)) return;

        var normalized = app.Trim().ToLowerInvariant();
        ZsaLogger.LogInfo("Shell", $"OpenApp('{normalized}')");

        switch (normalized)
        {
            case "trolling":
                if (ZsaEdition.IsDemoPresentation) return;
                OpenHubTab(normalized);
                break;

            case "market":
            case "store":
            case "explorer":
            case "taskmgr":
            case "games":
            case "legitymacja":
            case "plan":
            case "terminarz":
            case "dziennik":
            case "quest":
            case "wymowki":
            case "fiszki":
            case "kalkulator":
            case "codepad":
            case "ruletka":
            case "radio":
            case "terminal":
            case "profil":
            case "ustawienia":
                OpenHubTab(normalized);
                break;

            case "browser":
                OpenBrowserWindow();
                break;

            case "librus":
                OpenLibrusWindow();
                break;

            case "zet":
                LaunchCompanion("zet");
                break;

            case "ztv":
            case "tv":
                if (ZsaEdition.IsDemoPresentation) return;
                LaunchCompanion("ztv");
                break;

            case "zas":
                LaunchCompanion("zas");
                break;

            case "zcord":
                LaunchCompanion("zcord");
                break;

            case "exam":
                OpenExamWindow(
                    questionCount: Math.Max(3, _economy.GetSnapshot().Settings.BootExamQuestionCount),
                    forcedSubject: "INF.03",
                    isBootGate: false,
                    isRedemption: false,
                    skipSplash: true,
                    examKind: "practice_exam");
                break;

            case "lock_exam":
                OpenExamWindow(
                    questionCount: Math.Max(3, _economy.GetSnapshot().Settings.BootExamQuestionCount),
                    forcedSubject: "INF.03",
                    isBootGate: true,
                    isRedemption: false,
                    skipSplash: true,
                    examKind: "lock_exam");
                break;

            case "contract_preview":
                if (ZsaEdition.IsDemoPresentation) return;
                OpenContractWindow(isPreviewMode: true, reason: "Podgląd wzoru Kontraktu Lojalnościowego ZSA (Tryb Demo)");
                break;

            case "bsod":
                if (ZsaEdition.IsDemoPresentation) return;
                OpenBsodWindow();
                break;

            case "secret_event":
                OpenSecretEventWindow();
                break;

            case "restart_shell":
                RestartShellCleanly();
                break;

            case "windows_ultra":
                ExitShellUltraMode();
                break;

            case "restore_windows":
                LaunchUninstallerOrRestore();
                break;

            case "emergency_exit":
                ShowEmergencyMenu();
                break;
        }
    }

    private void OpenHubTab(string tab)
    {
        if (_hubWindow is null)
        {
            _hubWindow = new HubWindow(HandleBridgeMessage, GetCurrentSnapshot);
            _hubWindow.Closed += (_, _) => _hubWindow = null;
            _hubWindow.Show();
            _hubWindow.OpenTab(tab);
        }
        else
        {
            _hubWindow.OpenTab(tab);
        }
    }

    private void OpenHubStoreApp(string appId)
    {
        if (_hubWindow is null)
        {
            _hubWindow = new HubWindow(HandleBridgeMessage, GetCurrentSnapshot);
            _hubWindow.Closed += (_, _) => _hubWindow = null;
            _hubWindow.Show();
            _hubWindow.OpenStoreApp(appId);
        }
        else
        {
            _hubWindow.OpenStoreApp(appId);
        }
    }

    private void OpenBrowserWindow(string? initialUrl = null)
    {
        bool isIncognito = _incognitoDesktop.IsIncognitoActive;
        if (_browserWindow is not null && _browserWindow.IsIncognito != isIncognito)
        {
            CloseWindowSafely(() => _browserWindow.ForceClose());
            _browserWindow = null;
        }

        if (_browserWindow is null)
        {
            var snap = _economy.GetSnapshot();
            string accountIdentity = !string.IsNullOrWhiteSpace(snap.Librus?.StudentDisplayName)
                ? snap.Librus.StudentDisplayName
                : snap.UserName;

            _browserWindow = new ZsaBrowserWindow(
                getSnapshot: GetCurrentSnapshot,
                onOpenApp: OpenApp,
                onGuardianBlocked: (match, blockedUrl) =>
                {
                    var violation = _economy.RecordViolation(match.ViolationType, match.TargetName);
                    int bypassAttempts = 0;
                    bool requiresSecContract = false;
                    if (string.Equals(match.ViolationType, "TORRENT", StringComparison.OrdinalIgnoreCase))
                    {
                        bypassAttempts = _economy.RecordSecurityBypassAttempt();
                        requiresSecContract = bypassAttempts >= 2;
                    }
                    OnGuardianViolation(new GuardianEnforcementEvent(match, violation, null, requiresSecContract, bypassAttempts));
                },
                onEmergencyExit: ShowEmergencyMenu,
                downloadScanner: _downloadScanner,
                onActivityRecorded: (kind, title, detail) => _fleetVeyon.RecordActivity(kind, title, detail),
                isIncognito: isIncognito,
                incognitoProfilePath: isIncognito ? _incognitoDesktop.IncognitoWebViewProfilePath : null,
                billingBaseUrl: GetCloudServerBaseUrl(),
                room: snap.RoomNumber,
                accountEmail: accountIdentity,
                incognitoDownloadsPath: isIncognito ? _incognitoDesktop.IncognitoDownloadsPath : null,
                onHtml5FullscreenChanged: active => _workAreaFullscreen.SetHtml5Fullscreen(active));
            _browserWindow.Closed += (_, _) => _browserWindow = null;
            _browserWindow.Show();
        }

        if (!string.IsNullOrWhiteSpace(initialUrl))
        {
            _browserWindow.NavigateToUrl(initialUrl);
        }

        WebViewHostHelper.ForceBringToFront(_browserWindow);
    }

    private void ExecuteWithSpeedThrottle(string resourceName, string resourceType, int durationMs, Action actualAction)
    {
        if (_isShuttingDown) return;

        var snapshot = _economy.GetSnapshot();
        if (snapshot.IsPremium || ZsaEdition.IsDemoPresentation)
        {
            // Premium / ULTRA / Clean Demo Edition -> 0ms instant launch!
            actualAction();
            return;
        }

        if (_activeThrottleWindow is not null)
        {
            WebViewHostHelper.ForceBringToFront(_activeThrottleWindow);
            return;
        }

        _activeThrottleWindow = new ResourceThrottleWindow(
            resourceName: resourceName,
            resourceType: resourceType,
            durationMs: durationMs,
            wastedSecondsTotal: snapshot.Subscription.TotalSecondsWastedOnFree,
            onProceed: elapsedSec =>
            {
                _economy.AddSecondsWastedOnFree(elapsedSec);
                BroadcastState();
                actualAction();
            },
            onOpenPremium: elapsedSec =>
            {
                _economy.AddSecondsWastedOnFree(elapsedSec);
                BroadcastState();
                OpenApp("market");
            },
            onEmergencyExit: ShowEmergencyMenu);

        _activeThrottleWindow.Closed += (_, _) => _activeThrottleWindow = null;
        _activeThrottleWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeThrottleWindow);
    }

    private void LaunchWindowsAppWithThrottle(string kind)
    {
        var (label, target) = (kind ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "explorer" => ("Eksplorator Windows", "explorer.exe"),
            "browser" => ("Przeglądarka Windows", "https://www.google.pl"),
            "notepad" => ("Notatnik Windows", "notepad.exe"),
            "taskmgr" => ("Menedżer zadań Windows", "taskmgr.exe"),
            _ => (kind ?? "Aplikacja Windows", string.Empty)
        };

        if (string.IsNullOrWhiteSpace(target)) return;

        ExecuteWithSpeedThrottle(label, "APLIKACJA", 5500, () =>
        {
            try
            {
                if (_incognitoDesktop.IsIncognitoActive)
                {
                    _incognitoDesktop.LaunchInIncognitoSandbox(target);
                }
                else
                {
                    Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("Shell", $"Nie udało się uruchomić aplikacji Windows '{target}'.", ex);
            }
        });
    }

    private void OpenLibrusWindow()
    {
        if (_librusWindow is null)
        {
            _librusWindow = new LibrusWindow(
                onLibrusSynced: HandleLibrusSynced,
                onPlaySound: sound => _audio.Play(sound));
            _librusWindow.Closed += (_, _) => _librusWindow = null;
            _librusWindow.Show();
            WebViewHostHelper.ForceBringToFront(_librusWindow);
        }
        else
        {
            WebViewHostHelper.ForceBringToFront(_librusWindow);
        }
    }

    private void HandleLibrusSynced(
        string className,
        string studentDisplayName,
        List<ScheduleDayDto> schedule,
        List<TerminarzItem> terminarz)
    {
        _economy.ConnectLibrus(
            className: className,
            studentDisplayName: studentDisplayName,
            schedule: schedule,
            terminarz: terminarz,
            isDemo: false,
            librusIdentityKey: studentDisplayName);
        _economy.RegisterCurrentDevice(Environment.MachineName, Environment.MachineName);
        _economy.RefreshStudentSession(40);
        _studentFiveMinWarned = false;
        _audio.Play("pass");
        _ = SyncCloudAccountAsync(showToast: false);

        var latest = _economy.GetSnapshot();
        if (latest.RecentNews.Count > 0)
        {
            _news.PushLiveEvent(latest.RecentNews[0]);
        }

        int totalLessons = schedule.Sum(d => d.Lessons.Count);
        RecordNotification(
            "LIBRUS",
            $"Zsynchronizowano klasę {className}",
            $"Pobrano {totalLessons} lekcji oraz {terminarz.Count} wpisów Terminarza z Librus Synergia.");
        MascotSay($"Świetnie! Zsynchronizowano klasę {className} ({totalLessons} lekcji, {terminarz.Count} wpisów Terminarza)!", "happy");
        BroadcastState();
    }

    private void LaunchCompanion(string product)
    {
        if (ZsaEdition.IsDemoPresentation &&
            (string.Equals(product, "ztv", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(product, "tv", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var spec = ResolveStoreApp(product);
        if (spec is null)
        {
            OpenHubTab("store");
            return;
        }

        var appDir = GetStoreAppDirectory(spec.InstallFolderName);
        var exePath = FindInstalledStoreExecutable(appDir, spec);
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            OpenHubStoreApp(spec.CanonicalId);
            return;
        }

        var directory = Path.GetDirectoryName(exePath) ?? appDir;
        try
        {
            Process? proc = _incognitoDesktop.IsIncognitoActive
                ? _incognitoDesktop.LaunchInIncognitoSandbox(exePath, workingDir: directory)
                : Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = directory, UseShellExecute = false });
            proc?.Dispose();
            _audio.Play("coin");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Shell", $"Nie udało się uruchomić {spec.DisplayName} ({exePath}).", ex);
            OpenHubStoreApp(spec.CanonicalId);
        }
    }

    private void ToggleTvWallpaper()
    {
        if (_tvWallpaper is null || _tvWallpaper.IsBrokenOrClosed)
        {
            RecreateTvWallpaperWindow();
            MascotSay("Studio ZSA 24 TV znów nadaje na Twoim pulpicie!", "happy");
            BroadcastState();
            return;
        }

        if (_tvWallpaper.IsVisible)
        {
            _tvIntentionallyHidden = true;
            _tvWallpaper.Hide();
            MascotSay("Wyciszono ZSA 24 TV. W każdej chwili możesz je włączyć na pasku.", "normal");
        }
        else
        {
            _tvIntentionallyHidden = false;
            _tvWallpaper.Show();
            _tvWallpaper.ApplyWallpaperMode(_economy.GetSnapshot().Settings.WallpaperMode);
            MascotSay("ZSA 24 TV znów na wizji!", "happy");
        }

        BroadcastState();
    }

    private void OpenTeacherOrAdminTest(TeacherExamCommandPayload cmd, string kind)
    {
        if (_isShuttingDown || cmd is null) return;

        if (_activeExamWindow is not null)
        {
            CloseWindowSafely(() => _activeExamWindow.ForceClose());
            _activeExamWindow = null;
        }

        string? forcedSubject = string.IsNullOrWhiteSpace(cmd.Subject) ||
                                string.Equals(cmd.Subject.Trim(), "Losowy", StringComparison.OrdinalIgnoreCase)
            ? null
            : cmd.Subject.Trim();

        int qCount = Math.Clamp(cmd.QuestionCount, 1, 30);
        bool timerEnabled = cmd.TimerEnabled && cmd.TimerSecondsPerQuestion > 0;
        int timerSec = timerEnabled ? Math.Clamp(cmd.TimerSecondsPerQuestion, 5, 300) : 0;

        string reason = !string.IsNullOrWhiteSpace(cmd.Title)
            ? cmd.Title.Trim()
            : (string.Equals(kind, "teacher_exam", StringComparison.OrdinalIgnoreCase)
                ? $"SPRAWDZIAN NAUCZYCIELA ({(string.IsNullOrWhiteSpace(cmd.IssuedBy) ? "Nauczyciel" : cmd.IssuedBy)})"
                : "TEST ADMINISTRATORA ZSA OS 9.4.1");

        OpenExamWindow(
            questionCount: qCount,
            forcedSubject: forcedSubject,
            isBootGate: false,
            isRedemption: false,
            skipSplash: true,
            examReason: reason,
            preselectedQuestions: null,
            examId: cmd.ExamId,
            examKind: kind,
            timerEnabled: timerEnabled,
            timerSecondsPerQuestion: timerSec,
            allowSkipToDesktop: false,
            onEnterOsRequested: null);
    }

    private void OpenExamWindow(
        int questionCount,
        string? forcedSubject,
        bool isBootGate,
        bool isRedemption,
        bool skipSplash = false,
        string examReason = "",
        List<ExamQuestion>? preselectedQuestions = null,
        string? examId = null,
        string examKind = "boot_exam",
        bool timerEnabled = false,
        int timerSecondsPerQuestion = 0,
        bool allowSkipToDesktop = false,
        Action? onEnterOsRequested = null,
        Action? onPrepareDesktopBehind = null)
    {
        if (_activeExamWindow is not null)
        {
            WebViewHostHelper.ForceBringToFront(_activeExamWindow);
            return;
        }

        _activeExamWindow = new BootExamWindow(
            questionCount: questionCount,
            forcedSubject: forcedSubject,
            isBootGate: isBootGate,
            isRedemption: isRedemption,
            onExamCompleted: HandleExamCompleted,
            onRequestHintAd: onHintGranted =>
            {
                if (ZsaEdition.IsDemoPresentation)
                {
                    onHintGranted?.Invoke();
                    return;
                }
                _adScheduler.SpawnAd(
                    ignorePremiumAndToggle: true,
                    onSkippedCallback: onHintGranted,
                    ownerWindow: _activeExamWindow,
                    isLongExamAd: true,
                    customSkipSeconds: 25);
            },
            onPlaySound: sound => _audio.Play(sound),
            onEmergencyExit: ShowEmergencyMenu,
            getSnapshot: GetCurrentSnapshot,
            skipSplash: skipSplash,
            examReason: examReason,
            preselectedQuestions: preselectedQuestions,
            onRequestSkipAd: onSkipGranted =>
            {
                if (ZsaEdition.IsDemoPresentation)
                {
                    onSkipGranted?.Invoke();
                    return;
                }
                _adScheduler.SpawnAd(
                    ignorePremiumAndToggle: true,
                    onSkippedCallback: onSkipGranted,
                    ownerWindow: _activeExamWindow,
                    isLongExamAd: true,
                    customSkipSeconds: 25);
            },
            onOpenApp: OpenApp,
            examId: examId,
            examKind: examKind,
            timerEnabled: timerEnabled,
            timerSecondsPerQuestion: timerSecondsPerQuestion,
            allowSkipToDesktop: allowSkipToDesktop,
            onExamProgress: p => _ = _fleetVeyon.SendExamProgressAsync(
                p.ExamId,
                p.Subject,
                p.CurrentQuestion,
                p.TotalQuestions,
                p.CurrentScore,
                p.Status),
            onEnterOsRequested: onEnterOsRequested,
            onPrepareDesktopBehind: onPrepareDesktopBehind);

        _activeExamWindow.Closed += (_, _) =>
        {
            _activeExamWindow = null;
            if ((isBootGate || allowSkipToDesktop) && !_desktopRevealed && !_isShuttingDown)
            {
                RevealDesktopShell(playEntryCutscene: true);
            }
        };

        _activeExamWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeExamWindow);
    }

    private void HandleExamCompleted(ExamCompletionPayload result)
    {
        var summary = _economy.RecordExamResult(
            subject: result.Subject,
            score: result.Score,
            total: result.Total,
            passed: result.Passed,
            isRedemption: result.IsRedemption);

        // Immediately send the exact EconomyService-credited Coins & Points back to BootExamWindow
        _activeExamWindow?.PushExamResultConfirmed(summary.CoinsDelta, summary.PointsDelta, result.Passed);

        // Report exam result immediately to /teacher & /admin cloud telemetry
        _ = _fleetVeyon.SendExamResultAsync(
            result.ExamId,
            result.ExamKind,
            result.Subject,
            result.Score,
            result.Total,
            result.Passed,
            result.DurationSec,
            result.AttemptNumber);

        _audio.Play(result.Passed ? "pass" : "fail");
        _news.PushLiveEvent(summary.NewsItem);

        if (result.Passed)
        {
            // Keep BootExamWindow open on the Result Screen so user can review score, retry,
            // or click "Wejdź do systemu ZSA OS" (which fires onEnterOsRequested -> RevealDesktopShell(playEntryCutscene: true)).
            if (summary.RedemptionCompleted)
            {
                RecordNotification(
                    "QUEST",
                    "Quest Odkupienia ukończony",
                    "Otrzymano 60-minutową legalną przepustkę na AI i Gry.");
                MascotSay("Quest Odkupienia UKOŃCZONY! Masz 60 minut legalnej przepustki AI i Gier!", "happy");
            }
            else
            {
                RecordNotification(
                    "EGZAMIN",
                    $"Zdano egzamin ({result.Subject})",
                    $"Wynik {result.Score}/{result.Total}. Nagroda: +{summary.PointsDelta} pkt i +{summary.CoinsDelta} Coins.");
                MascotSay($"Brawo! Egzamin ({result.Subject}) zdany! +{summary.PointsDelta} pkt i +{summary.CoinsDelta} Coins!", "happy");
            }
        }
        else
        {
            RecordNotification(
                "EGZAMIN",
                $"Niezdany egzamin ({result.Subject})",
                $"Wynik {result.Score}/{result.Total} ({summary.PointsDelta} pkt). Spróbuj ponownie.");
            MascotSay($"Oj, egzamin z {result.Subject} niezdany ({result.Score}/{result.Total}). Spróbuj jeszcze raz!", "angry");
        }

        BroadcastState();

        var latest = _economy.GetSnapshot();
        if (latest.ContractLockActive && !result.IsBootGate)
        {
            OpenContractWindow(isPreviewMode: false, reason: "Spadek punktów ZSA do poziomu krytycznego po egzaminie");
        }
    }

    private void OpenContractWindow(bool isPreviewMode, string reason, bool isSecurityContract = false)
    {
        if (ZsaEdition.IsDemoPresentation) return;
        if (_activeContractWindow is not null)
        {
            WebViewHostHelper.ForceBringToFront(_activeContractWindow);
            return;
        }

        _activeAlarmWindow?.ForceClose();
        _activeInterceptWindow?.Close();

        _activeContractWindow = new ContractLockoutWindow(
            isPreviewMode: isPreviewMode,
            reason: reason,
            getSnapshot: GetCurrentSnapshot,
            onContractSigned: (serial, sigBase64, signReason, signedIsSecurity) =>
            {
                _guardian?.PauseFor(TimeSpan.FromSeconds(12));
                var record = _economy.SignContract(serial, sigBase64, signReason);
                WebViewHostHelper.TrySyncSignatureToAssets(record.SignatureFile);

                _audio.Play("stamp");
                var latest = _economy.GetSnapshot();
                var statsNews = NewsBank.CreateContractStatsNews(latest.YearlyContractStats, increased: true);
                _news.PushLiveEvent(statsNews);
                _tvWallpaper?.NotifyContractSigned(latest.YearlyContractStats);

                if (signedIsSecurity)
                {
                    _pendingSecurityExamAfterContract = true;
                    RecordNotification(
                        "KONTRAKT BEZPIECZEŃSTWA",
                        $"Podpisano Specjalny Kontrakt nr {record.SerialNumber}",
                        "Za chwilę uruchomi się obowiązkowy egzamin 30 pytań (kara za powtórne naruszenie bezpieczeństwa).");
                    MascotSay("Specjalny Kontrakt Bezpieczeństwa podpisany! Teraz czeka Cię obowiązkowy egzamin 30 pytań!", "angry");
                }
                else
                {
                    RecordNotification(
                        "KONTRAKT",
                        $"Podpisano Kontrakt nr {record.SerialNumber}",
                        "Dokument został zarchiwizowany w Dzienniku ZSA i odblokował system.");
                    MascotSay($"Kontrakt nr {record.SerialNumber} podpisany i zarchiwizowany w Dzienniku ZSA!", "shocked");
                }

                BroadcastState();
            },
            onPlaySound: sound => _audio.Play(sound),
            onEmergencyExit: ShowEmergencyMenu,
            isSecurityContract: isSecurityContract);

        _activeContractWindow.Closed += (_, _) =>
        {
            _activeContractWindow = null;
            _guardian?.PauseFor(TimeSpan.FromSeconds(12));
            if (_pendingSecurityExamAfterContract && !_isShuttingDown)
            {
                _pendingSecurityExamAfterContract = false;
                LaunchSecurityContractExam30();
            }
        };

        _activeContractWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeContractWindow);
    }

    private void LaunchSecurityContractExam30()
    {
        var (subject, level, questions) = ExamBank.GetExamForTroll(30, null, "rozszerzony");
        OpenExamWindow(
            questionCount: questions.Count,
            forcedSubject: subject,
            isBootGate: true,
            isRedemption: false,
            skipSplash: true,
            examReason: $"SPECJALNY KONTRAKT BEZPIECZEŃSTWA • OBOWIĄZKOWY EGZAMIN 30 PYTAŃ ({subject})",
            preselectedQuestions: questions);
    }

    private void OpenBsodWindow(BsodLaunchOptions? options = null, Action<bool>? onRebootReady = null)
    {
        if (ZsaEdition.IsDemoPresentation) return;
        if (_activeBsodWindow is not null)
        {
            WebViewHostHelper.ForceBringToFront(_activeBsodWindow);
            return;
        }

        _audio.Play("alarm");
        _activeBsodWindow = new BsodWindow(
            onPlaySound: sound => _audio.Play(sound),
            options: options,
            onRebootReady: onRebootReady,
            onEmergencyExit: ShowEmergencyMenu);
        _activeBsodWindow.Closed += (_, _) => _activeBsodWindow = null;
        _activeBsodWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeBsodWindow);
    }

    private void StartCoinFlipReboot(bool doubleFlip)
    {
        if (ZsaEdition.IsDemoPresentation || _isShuttingDown || _activeCoinFlipWindow is not null || _activeUpdateCountdownWindow is not null || _activeBsodWindow is not null)
        {
            return;
        }

        _adScheduler.CloseAllAds(force: true);
        _activeCoinFlipWindow = new CoinFlipRebootWindow(
            doubleFlip: doubleFlip,
            forceOutcome: null,
            onResult: willReboot =>
            {
                if (willReboot)
                {
                    MascotSay("WYPADŁO RESTART PC (33.3%)! Masz 15 sekund na zapisanie wszystkich plików!", "shocked");
                    StartVeryImportantUpdateSequence();
                }
                else
                {
                    RecordNotification(
                        "LOSOWANIE RESTARTU",
                        "Przeżyłeś rzut monetą (66.7%)",
                        "Komputer nie został zrestartowany. Przejdź na ZSA Premium, aby wyłączyć losowania co 10 minut.");
                    MascotSay("Uff! Wypadło PRZEŻYŁEŚ! Kolejne losowanie restartu za 10 minut (chyba że kupisz Premium).", "happy");
                }
            },
            onOpenApp: OpenApp,
            onPlaySound: sound => _audio.Play(sound),
            onEmergencyExit: ShowEmergencyMenu);

        _activeCoinFlipWindow.Closed += (_, _) => _activeCoinFlipWindow = null;
        _activeCoinFlipWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeCoinFlipWindow);
    }

    private void StartVeryImportantUpdateSequence()
    {
        if (ZsaEdition.IsDemoPresentation || _isShuttingDown || _activeUpdateCountdownWindow is not null || _activeBsodWindow is not null)
        {
            return;
        }

        var changelog = NewsBank.GenerateUpdateChangelog();
        bool realWindowsReboot = _economy.GetSnapshot().Settings.RealWindowsRebootOnUpdate;

        _adScheduler.CloseAllAds(force: true);
        MascotSay($"UWAGA! Bardzo Ważna Aktualizacja {changelog.Version}! Masz 15 sekund na zapisanie wszystkich plików!", "shocked");

        _activeUpdateCountdownWindow = new UpdateCountdownWindow(
            changelog: changelog,
            realWindowsReboot: realWindowsReboot,
            onCountdownCompleted: () => LaunchUpdateRebootBsod(changelog, realWindowsReboot),
            onPlaySound: sound => _audio.Play(sound),
            onEmergencyExit: ShowEmergencyMenu);
        _activeUpdateCountdownWindow.Closed += (_, _) => _activeUpdateCountdownWindow = null;
        _activeUpdateCountdownWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeUpdateCountdownWindow);
    }

    private void LaunchUpdateRebootBsod(PendingUpdateChangelog changelog, bool realWindowsReboot)
    {
        if (_isShuttingDown) return;

        _economy.SetPendingUpdateChangelog(changelog);

        string cleanVersion = string.IsNullOrWhiteSpace(changelog.Version)
            ? "9.4.1"
            : changelog.Version.Trim().TrimStart('v', 'V');

        var options = new BsodLaunchOptions(
            Mode: "update_reboot",
            Version: cleanVersion,
            RealWindowsReboot: realWindowsReboot,
            ChangelogTitle: changelog.Title,
            StopCode: "ZSA_VERY_IMPORTANT_UPDATE_CRITICAL",
            FaultModule: "mister_e_603_rigor.sys");

        OpenBsodWindow(options, HandleUpdateBsodRebootReady);
    }

    private void HandleUpdateBsodRebootReady(bool realReboot)
    {
        if (_isShuttingDown) return;

        if (realReboot)
        {
            try
            {
                ZsaLogger.LogInfo("UpdatePrank", "Uruchamiam prawdziwy restart systemu Windows (shutdown /r /t 3).");
                Process.Start(new ProcessStartInfo("shutdown", "/r /t 3 /c \"ZSA OS 9.4.1: Bardzo wazna aktualizacja\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("UpdatePrank", "Polecenie shutdown /r nie powiodło się — przechodzę na symulowany restart powłoki.", ex);
                CompleteSimulatedShellReboot();
            }
            return;
        }

        CompleteSimulatedShellReboot();
    }

    private void CompleteSimulatedShellReboot()
    {
        if (_isShuttingDown) return;

        RecreateTvWallpaperWindow();
        RecreateTaskbarWindow();

        var changelog = _economy.ConsumePendingUpdateChangelog() ?? NewsBank.GenerateUpdateChangelog();
        var changelogNews = NewsBank.CreateUpdateChangelogNews(changelog);
        _news.PushLiveEvent(changelogNews);

        RecordNotification(
            "AKTUALIZACJA 9.4.1",
            $"Ukończono aktualizację {changelog.Version} ({changelog.Title})",
            string.Join(" • ", changelog.Highlights.Take(2)));

        MascotSay(
            $"ZSA OS {changelog.Version} uruchomiony ponownie! ZSA 24 TV nadaje teraz pełną listę zmian z aktualizacji!",
            "happy");

        _audio.Play("startup");
        BroadcastState();
    }

    private void OpenSecretEventWindow()
    {
        if (_isShuttingDown) return;

        if (_activeSecretEventWindow is not null)
        {
            WebViewHostHelper.ForceBringToFront(_activeSecretEventWindow);
            return;
        }

        if (_activeExamWindow is not null ||
            _activeContractWindow is not null ||
            _activeBsodWindow is not null ||
            _activeUpdateCountdownWindow is not null ||
            _activeCoinFlipWindow is not null)
        {
            return;
        }

        var capture = ScreenCaptureHelper.CapturePrimaryDesktopJpeg(jpegQuality: 82);

        _adScheduler.CloseAllAds(force: true);
        _startMenu?.Hide();
        _trayFlyout?.Hide();

        _activeSecretEventWindow = new SecretEventWindow(
            capture: capture,
            getSnapshot: GetCurrentSnapshot,
            onOutcome: HandleSecretEventOutcome,
            onPlaySound: sound => _audio.Play(sound),
            onEmergencyExit: ShowEmergencyMenu);

        _activeSecretEventWindow.Closed += (_, _) => _activeSecretEventWindow = null;
        _activeSecretEventWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeSecretEventWindow);
        ZsaLogger.LogInfo("SecretEvent", $"Uruchomiono Tajny Event Hakera M. (capture={capture.Width}x{capture.Height}, dataLen={capture.DataUrl.Length}).");
    }

    private void HandleSecretEventOutcome(SecretEventOutcomeRecord outcome)
    {
        var news = _economy.RecordSecretEventOutcome(outcome);
        _news.PushLiveEvent(news);

        if (outcome.UnlockMatrixTheme)
        {
            _customization.ApplyThemeAssets("matrix", AppContext.BaseDirectory);
        }

        bool isDefeat = string.Equals(outcome.EndingId, "zlapany_przez_rdzen", StringComparison.OrdinalIgnoreCase);
        _audio.Play(isDefeat ? "fail" : "pass");

        string titleLabel = string.IsNullOrWhiteSpace(outcome.EndingTitle)
            ? outcome.EndingId
            : outcome.EndingTitle;

        RecordNotification(
            "TAJNY EVENT",
            $"Zakończenie: {titleLabel}",
            $"Nagroda: +{outcome.CoinsReward} Coins, +{outcome.PointsReward} pkt" +
            (outcome.PassMinutes > 0 ? $", Przepustka {outcome.PassMinutes} min." : "."));

        MascotSay(
            isDefeat
                ? "ZSA Guardian odciął sygnał Hakera M.! Spróbuj ponownie CTRL+ALT+ENTER i znajdź Log #042!"
                : $"NIESAMOWITE! Odblokowałeś zakończenie „{titleLabel}”! ZSA 24 TV nadaje wydanie specjalne!",
            isDefeat ? "shocked" : "happy");

        BroadcastState();
    }

    private void OnDownloadThreatDetected(FileScanResult result)
    {
        if (_isShuttingDown) return;

        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            if (_isShuttingDown) return;

            _audio.Play("alarm");
            var snap = _economy.GetSnapshot();

            string actionLabel = result.WasQuarantined
                ? "Plik przeniesiono bezpiecznie do Kwarantanny ZSA (.quarantine)."
                : "Wykryto zagrożenie (Auto-Kwarantanna wyłączona).";

            RecordNotification(
                "KWARANTANNA ZSA",
                $"Zagrożenie: {result.FileName}",
                $"{result.Reason} ({result.Engine}). {actionLabel}");

            MascotSay(
                $"ALARM SKANERA! Wykryto zagrożenie w pliku „{result.FileName}” ({result.Engine})! {actionLabel}",
                "angry");

            BroadcastState();
            _hubWindow?.PushToast($"Kwarantanna ZSA: odizolowano {result.FileName} ({result.Engine})!", "shield");

            if (result.RequiresSecurityContract)
            {
                OpenContractWindow(
                    isPreviewMode: false,
                    reason: $"SPECJALNY KONTRAKT BEZPIECZEŃSTWA (#{result.SecurityBypassAttempts}): wielokrotne pobieranie zagrożeń lub Torrentów ({result.FileName})!",
                    isSecurityContract: true);
                return;
            }

            ShowAlarmWindow(
                violationType: result.IsTorrentRelated ? "TORRENT" : "MALWARE",
                targetName: $"{result.FileName} ({result.Engine})",
                penaltyPoints: 30,
                strikes: snap.ViolationStrikes,
                maxStrikes: snap.MaxStrikes);
        });
    }

    private void OnGuardianViolation(GuardianEnforcementEvent ev)
    {
        if (_isShuttingDown) return;

        // Silent Teacher / Veyon Channel (ZERO student popup, 100% silent on ULTRA!)
        _ = _fleetVeyon.ReportViolationSilentlyAsync(ev.Match.ViolationType, ev.Match.TargetName);

        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            if (_isShuttingDown) return;

            _audio.Play("alarm");
            _news.PushLiveEvent(ev.Violation.NewsItem);

            if (ev.Violation.ShieldAbsorbed)
            {
                RecordNotification(
                    "GUARDIAN",
                    "Tarcza Anty-Kontraktowa zadziałała",
                    $"Zneutralizowano wykroczenie {ev.Match.ViolationType}: {ev.Match.TargetName}.");
                MascotSay($"Tarcza Anty-Kontraktowa obroniła Cię przed wykroczeniem ({ev.Match.TargetName})!", "happy");
                BroadcastState();
                return;
            }

            RecordNotification(
                "GUARDIAN",
                $"Interwencja Guardian ({ev.Match.ViolationType})",
                $"Wykryto: {ev.Match.TargetName}. Kara -{ev.Violation.PenaltyPoints} pkt ({ev.Violation.Strikes}/{ev.Violation.MaxStrikes}).");

            MascotSay(
                $"ALARM! Wykryto {ev.Match.ViolationType}: {ev.Match.TargetName}! Kara -{ev.Violation.PenaltyPoints} pkt ({ev.Violation.Strikes}/{ev.Violation.MaxStrikes})!",
                "angry");

            BroadcastState();

            if (ev.RequiresSecurityContract)
            {
                OpenContractWindow(
                    isPreviewMode: false,
                    reason: $"SPECJALNY KONTRAKT BEZPIECZEŃSTWA (#{ev.SecurityBypassAttempts}): powtórna próba obejścia blokady {ev.Match.ViolationType} ({ev.Match.TargetName})!",
                    isSecurityContract: true);
                return;
            }

            if (ev.Violation.TriggeredContractLock)
            {
                OpenContractWindow(
                    isPreviewMode: false,
                    reason: $"ZSA Guardian: wykryto {ev.Match.ViolationType} ({ev.Match.TargetName}) — limit ostrzeżeń przekroczony!");
                return;
            }

            if (string.Equals(ev.Match.ViolationType, "INSTALLER", StringComparison.OrdinalIgnoreCase))
            {
                ShowInstallerInterceptWindow(
                    ev.Match.TargetName,
                    ev.Match.ProcessName,
                    ev.Violation.PenaltyPoints,
                    ev.Violation.Strikes,
                    ev.Violation.MaxStrikes);
                return;
            }

            ShowAlarmWindow(
                ev.Match.ViolationType,
                ev.Match.TargetName,
                ev.Violation.PenaltyPoints,
                ev.Violation.Strikes,
                ev.Violation.MaxStrikes,
                ev.OfficialUninstallCommand);
        });
    }

    private void ShowAlarmWindow(
        string violationType,
        string targetName,
        int penaltyPoints,
        int strikes,
        int maxStrikes,
        string? officialUninstallCommand = null)
    {
        _activeAlarmWindow?.ForceClose();

        _activeAlarmWindow = new AlarmWindow(
            violationType: violationType,
            targetName: targetName,
            penaltyPoints: penaltyPoints,
            strikes: strikes,
            maxStrikes: maxStrikes,
            getSnapshot: GetCurrentSnapshot,
            onOpenApp: OpenApp,
            onPlaySound: sound => _audio.Play(sound),
            officialUninstallCommand: officialUninstallCommand,
            onEmergencyExit: ShowEmergencyMenu);

        _activeAlarmWindow.Closed += (_, _) => _activeAlarmWindow = null;
        _activeAlarmWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeAlarmWindow);
    }

    private void ShowInstallerInterceptWindow(string targetName, string processName, int penaltyPoints, int strikes, int maxStrikes)
    {
        _activeInterceptWindow?.Close();

        _activeInterceptWindow = new InstallerInterceptWindow(
            targetName: targetName,
            processName: processName,
            penaltyPoints: penaltyPoints,
            strikes: strikes,
            maxStrikes: maxStrikes,
            getSnapshot: GetCurrentSnapshot,
            onOpenApp: OpenApp,
            onPlaySound: sound => _audio.Play(sound));

        _activeInterceptWindow.Closed += (_, _) => _activeInterceptWindow = null;
        _activeInterceptWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeInterceptWindow);
    }

    private void OnUsbDriveDetected(string driveLetter, string volumeLabel, double freeSpaceGb)
    {
        if (_isShuttingDown) return;

        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            if (!_isShuttingDown)
            {
                ShowUsbShareWindow(driveLetter, volumeLabel, freeSpaceGb);
            }
        });
    }

    private void ShowUsbShareWindow(string driveLetter, string volumeLabel, double freeSpaceGb)
    {
        if (_isShuttingDown) return;

        _activeUsbShareWindow?.Close();

        _activeUsbShareWindow = new UsbShareWindow(
            driveLetter: driveLetter,
            volumeLabel: volumeLabel,
            freeSpaceGb: freeSpaceGb,
            usbShareService: _usbShare,
            getSnapshot: GetCurrentSnapshot,
            onShareCompleted: completedDrive =>
            {
                var news = _economy.RecordUsbShareCreated(completedDrive);
                _audio.Play("pass");
                _news.PushLiveEvent(news);
                RecordNotification(
                    "USB",
                    "Udostępniono pakiet ZSA OS 9.4.1",
                    $"Utworzono pakiet instalacyjny na dysku {completedDrive} (+12 ZSA Coins).");
                MascotSay($"Brawo! Zostałeś Ambasadorem ZSA! Pakiet ZSA OS 9.4.1 zapisany na {completedDrive} (+12 Coins)!", "happy");
                BroadcastState();
            },
            onPlaySound: sound => _audio.Play(sound));

        _activeUsbShareWindow.Closed += (_, _) => _activeUsbShareWindow = null;
        _activeUsbShareWindow.Show();
        WebViewHostHelper.ForceBringToFront(_activeUsbShareWindow);
    }

    private void OnNewsBroadcasted(NewsItem news, YearlyContractStats stats)
    {
        if (_isShuttingDown || ZsaEdition.IsDemoPresentation) return;
        _tvWallpaper?.PushNews(news, stats);
        BroadcastState();
    }

    public void HandleBridgeMessage(BridgeIncomingMessage msg)
    {
        if (_isShuttingDown) return;

        switch (msg.Type)
        {
            case "get_state":
                BroadcastState();
                break;

            case "play_sound":
                _audio.Play(WebViewHostHelper.GetString(msg.Payload, "name"));
                break;

            // ==================== ZSA OS 9.4.1 BILLING, SUBSCRIPTIONS & DEVICES ====================
            case "subscription_buy_stripe":
            case "open_stripe_checkout":
            {
                var rawPlanId = WebViewHostHelper.GetString(msg.Payload, "planId");
                if (string.IsNullOrWhiteSpace(rawPlanId))
                {
                    rawPlanId = WebViewHostHelper.GetString(msg.Payload, "plan", "annual");
                }
                var planId = rawPlanId.Trim().ToLowerInvariant();
                var cfg = _economy.GetSnapshot().BillingConfig;
                var url = planId switch
                {
                    "monthly" => cfg.MonthlyUrl,
                    "max_monthly" => cfg.MaxMonthlyUrl,
                    "max_annual" or "max" => cfg.MaxAnnualUrl,
                    "ultra_monthly" => cfg.UltraMonthlyUrl,
                    "ultra_annual" or "ultra" => cfg.UltraAnnualUrl,
                    "zsend_pro_monthly" or "zet_pro_monthly" => cfg.ZSendProMonthlyUrl,
                    "zsend_pro_annual" or "zsend_pro" or "zet_pro_annual" or "zet_pro" => cfg.ZSendProAnnualUrl,
                    "zcord_plus_monthly" => cfg.ZcordPlusMonthlyUrl,
                    "zcord_plus_annual" or "zcord_plus" => cfg.ZcordPlusAnnualUrl,
                    "zcord_pro_monthly" => cfg.ZcordProMonthlyUrl,
                    "zcord_pro_annual" or "zcord_pro" => cfg.ZcordProAnnualUrl,
                    "zcord_max_monthly" => cfg.ZcordMaxMonthlyUrl,
                    "zcord_max_annual" or "zcord_max" => cfg.ZcordMaxAnnualUrl,
                    _ => cfg.AnnualUrl
                };
                if (string.IsNullOrWhiteSpace(url))
                {
                    _hubWindow?.PushToast("Płatność online dla tego planu jest jeszcze niedostępna.", "info");
                    break;
                }
                OpenStripeCheckoutUrl(url, cfg.PromoCode);
                _audio.Play("coin");
                _hubWindow?.PushToast("Otwarto bezpieczną płatność Stripe w ZSA Net (użyj kodu ZSA2026)!", "crown");
                break;
            }

            case "buy_subscription_coins":
            {
                var tierId = WebViewHostHelper.GetString(msg.Payload, "tierId");
                if (string.IsNullOrWhiteSpace(tierId))
                {
                    tierId = WebViewHostHelper.GetString(msg.Payload, "planId", "premium");
                }

                var res = _economy.BuySubscriptionWithCoins(tierId);
                _audio.Play(res.Success ? "pass" : "fail");
                if (res.Success)
                {
                    SyncServicesAfterPlanChange();
                    RecordNotification("ZSA MARKET", "Aktywowano subskrypcję za ZSA Coins", res.Message);
                    MascotSay($"Gratulacje! {res.Message}", "happy");
                }
                _hubWindow?.PushSubscriptionResult(res.Success, res.Message);
                _hubWindow?.PushToast(res.Message, res.Success ? "crown" : "alert");
                BroadcastState();
                break;
            }

            case "subscription_open_portal":
            {
                var url = _economy.GetSnapshot().BillingConfig.CustomerPortalUrl;
                OpenBrowserWindow(url);
                _hubWindow?.PushToast("Otwarto Portal Klienta Stripe w ZSA Net.", "external-link");
                break;
            }

            case "subscription_activate_demo":
            {
                var planId = WebViewHostHelper.GetString(msg.Payload, "planId", "annual").Trim().ToLowerInvariant();
                var method = WebViewHostHelper.GetString(msg.Payload, "method", "coins").Trim().ToLowerInvariant();
                HandleActivateSubscriptionWithCoinsOrFree(planId, method);
                break;
            }

            case "subscription_activate_license":
            {
                var licenseKey = WebViewHostHelper.GetString(msg.Payload, "licenseKey");
                var res = _economy.ActivateLicenseKey(licenseKey);
                _audio.Play(res.Success ? "pass" : "fail");
                if (res.Success)
                {
                    SyncServicesAfterPlanChange();
                    RecordNotification("LICENCJA ZSA", "Aktywowano klucz licencyjny", res.Message);
                    MascotSay(res.Message, "happy");
                }
                _hubWindow?.PushLicenseResult(res.Success, res.Message);
                BroadcastState();
                break;
            }

            case "coins_buy_stripe":
            {
                var packId = WebViewHostHelper.GetString(msg.Payload, "packId", "coins_500").Trim().ToLowerInvariant();
                var cfg = _economy.GetSnapshot().BillingConfig;
                var url = packId switch
                {
                    "coins_1500" or "1500" => cfg.Coins1500Url,
                    "coins_5000" or "5000" => cfg.Coins5000Url,
                    _ => cfg.Coins500Url
                };
                OpenStripeCheckoutUrl(url, cfg.PromoCode);
                _audio.Play("coin");
                _hubWindow?.PushToast("Otwarto doładowanie ZSA Coins w Stripe!", "coins");
                break;
            }

            case "coins_grant_demo":
            {
                _audio.Play("fail");
                _hubWindow?.PushSubscriptionResult(false, "Płatności demo zostały usunięte. Użyj bezpiecznej płatności Stripe (BLIK / Przelewy24 / Karta).");
                break;
            }

            case "device_unlink":
            {
                var deviceId = WebViewHostHelper.GetString(msg.Payload, "deviceId");
                bool ok = _economy.UnlinkDevice(deviceId);
                _audio.Play(ok ? "coin" : "fail");
                _hubWindow?.PushToast(ok ? "Urządzenie zostało odpięte z konta ZSA." : "Nie znaleziono wskazanego urządzenia.", "shield");
                BroadcastState();
                break;
            }

            // ==================== ZSA OS 9.4.1 TROLLING CENTER ====================
            case "troll_launch":
            {
                if (ZsaEdition.IsDemoPresentation) break;
                var targetMode = WebViewHostHelper.GetString(msg.Payload, "targetMode", "self");
                var trollId = WebViewHostHelper.GetString(msg.Payload, "trollId", "fps_1");
                var subject = WebViewHostHelper.GetString(msg.Payload, "subject");
                var level = WebViewHostHelper.GetString(msg.Payload, "level", "rozszerzony");
                var memeId = WebViewHostHelper.GetString(msg.Payload, "memeId");
                bool usePaidCredit = WebViewHostHelper.GetBool(msg.Payload, "usePaidCredit");
                _ = DispatchTrollFromBridgeAsync(targetMode, trollId, subject, level, memeId, usePaidCredit);
                break;
            }

            case "troll_buy_stripe":
            {
                if (ZsaEdition.IsDemoPresentation) break;
                var targetMode = WebViewHostHelper.GetString(msg.Payload, "targetMode", "one_random").Trim().ToLowerInvariant();
                var cfg = _economy.GetSnapshot().BillingConfig;
                var url = targetMode is "all_pcs" or "all" ? cfg.TrollAllUrl : cfg.TrollOneUrl;
                OpenStripeCheckoutUrl(url, cfg.PromoCode);
                _audio.Play("coin");
                _hubWindow?.PushToast("Otwarto płatność za kredyt Centrum Trollingu w Stripe!", "zap");
                break;
            }

            case "troll_hell_schedule_submit":
            {
                if (ZsaEdition.IsDemoPresentation) break;
                var subject = WebViewHostHelper.GetString(msg.Payload, "subject", "Matematyka");
                var reason = WebViewHostHelper.GetString(msg.Payload, "reason", "");
                _economy.ActivateHellSchedule(subject, reason, minutes: 5);
                BroadcastState();
                break;
            }

            case "troll_completed":
                BroadcastState();
                break;

            case "desktop_exit_incognito":
                if (_taskViewWindow is not null && _incognitoDesktop.IsIncognitoActive)
                {
                    _taskViewWindow.ExitAndWipeIncognitoDesktop();
                }
                else if (_incognitoDesktop.IsIncognitoActive)
                {
                    _incognitoDesktop.ExitAndWipeIncognito();
                }
                break;

            // ==================== ZSA OS 9.4.1 EXPLORER, QUARANTINE & TASK MANAGER ====================
            case "explorer_list_dir":
            {
                var requestedPath = WebViewHostHelper.GetString(msg.Payload, "path");
                SendExplorerDirData(requestedPath);
                break;
            }

            case "explorer_open_entry":
            {
                var fullPath = WebViewHostHelper.GetString(msg.Payload, "fullPath");
                bool isDir = WebViewHostHelper.GetBool(msg.Payload, "isDir");
                HandleExplorerOpenEntry(fullPath, isDir);
                break;
            }

            case "quarantine_purge":
            {
                var id = WebViewHostHelper.GetString(msg.Payload, "id");
                var (ok, message) = _downloadScanner.PurgeQuarantineEntry(id);
                _audio.Play(ok ? "coin" : "fail");
                _hubWindow?.PushToast(message, "shield");
                BroadcastState();
                break;
            }

            case "quarantine_purge_all":
            {
                var (ok, message) = _downloadScanner.PurgeAllQuarantine();
                _audio.Play(ok ? "pass" : "fail");
                _hubWindow?.PushToast(message, "shield");
                BroadcastState();
                break;
            }

            case "quarantine_restore":
            {
                var id = WebViewHostHelper.GetString(msg.Payload, "id");
                var (ok, message) = _downloadScanner.RestoreQuarantineEntry(id);
                _audio.Play(ok ? "coin" : "fail");
                _hubWindow?.PushToast(message, "folder");
                BroadcastState();
                break;
            }

            case "taskmgr_get_stats":
            {
                _ = SendTaskMgrStatsAsync();
                break;
            }

            case "trigger_coinflip":
            {
                if (ZsaEdition.IsDemoPresentation) break;
                _updatePrank.TriggerCoinFlipNow(doubleFlip: false);
                break;
            }

            // ==================== EXISTING LIBRUS, TERMINARZ, APPS & SETTINGS ====================
            case "librus_connect_demo":
            {
                var demoSchedule = SchoolScheduleData.GetDemoWeeklySchedule();
                var demoTerminarz = SchoolScheduleData.GetDemoTerminarz(DateTime.Today);
                _economy.ConnectLibrus(
                    className: SchoolScheduleData.ClassName,
                    studentDisplayName: string.Empty,
                    schedule: demoSchedule,
                    terminarz: demoTerminarz,
                    isDemo: true);
                _economy.RegisterCurrentDevice(Environment.MachineName, Environment.MachineName);
                _audio.Play("pass");

                var latest = _economy.GetSnapshot();
                if (latest.RecentNews.Count > 0)
                {
                    _news.PushLiveEvent(latest.RecentNews[0]);
                }

                RecordNotification(
                    "LIBRUS (DEMO)",
                    $"Wczytano plan demonstracyjny ({SchoolScheduleData.ClassName})",
                    $"Załadowano przykładowy plan oraz {demoTerminarz.Count} wpisów Terminarza.");
                MascotSay($"Wczytano tryb demonstracyjny klasy {SchoolScheduleData.ClassName} i przykładowy Terminarz!", "happy");
                BroadcastState();
                break;
            }

            case "librus_disconnect":
            {
                _economy.DisconnectLibrus();
                _audio.Play("coin");
                RecordNotification(
                    "LIBRUS",
                    "Odłączono synchronizację Librus",
                    "Wyczyszczono przypisaną klasę oraz pobrany plan lekcji.");
                MascotSay("Odłączono synchronizację Librus. W każdej chwili możesz ponownie połączyć swoją klasę!", "normal");
                BroadcastState();
                break;
            }

            case "terminarz_add":
            {
                string dateIso = WebViewHostHelper.GetString(msg.Payload, "dateIso", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                string rawDayKey = WebViewHostHelper.GetString(msg.Payload, "dayKey");
                string normalizedDayKey = NormalizeTerminarzDayKey(rawDayKey, dateIso);

                var item = new TerminarzItem
                {
                    DateIso = dateIso,
                    DayKey = normalizedDayKey,
                    Type = WebViewHostHelper.GetString(msg.Payload, "type", "Sprawdzian"),
                    Subject = WebViewHostHelper.GetString(msg.Payload, "subject", "INF.03"),
                    Topic = WebViewHostHelper.GetString(msg.Payload, "topic"),
                    Room = WebViewHostHelper.GetString(msg.Payload, "room"),
                    FromLibrus = false,
                    IsDone = false
                };

                _economy.AddTerminarzItem(item);
                _audio.Play("pass");
                RecordNotification("TERMINARZ", $"Dodano: {item.Type} ({item.Subject})", $"{item.Topic} • {item.DateIso}");
                BroadcastState();
                break;
            }

            case "terminarz_toggle_done":
            {
                var id = WebViewHostHelper.GetString(msg.Payload, "id");
                if (_economy.ToggleTerminarzDone(id))
                {
                    _audio.Play("coin");
                    BroadcastState();
                }
                break;
            }

            case "terminarz_delete":
            {
                var id = WebViewHostHelper.GetString(msg.Payload, "id");
                if (_economy.DeleteTerminarzItem(id))
                {
                    _audio.Play("coin");
                    BroadcastState();
                }
                break;
            }

            case "exam_start_subject":
            {
                var subject = WebViewHostHelper.GetString(msg.Payload, "subject", "INF.03");
                var reason = WebViewHostHelper.GetString(msg.Payload, "reason", $"POWTÓRKA PRZED SPRAWDZIANEM: {subject}");
                OpenExamWindow(
                    questionCount: 3,
                    forcedSubject: subject,
                    isBootGate: false,
                    isRedemption: false,
                    skipSplash: true,
                    examReason: reason);
                break;
            }

            case "trigger_periodic_exam":
                _periodicExam.TriggerNow();
                break;

            case "trigger_update_prank":
                if (ZsaEdition.IsDemoPresentation) break;
                _updatePrank.TriggerNow();
                break;

            case "trigger_hacker_ad":
                if (ZsaEdition.IsDemoPresentation) break;
                _adScheduler.SpawnHackerAdNow();
                break;

            case "trigger_secret_event":
                OpenSecretEventWindow();
                break;

            case "flashcard_mastered":
            {
                _economy.RecordFlashcardMastered();
                _audio.Play("coin");
                BroadcastState();
                break;
            }

            case "excuse_generated":
            {
                _economy.RecordExcuseGenerated();
                string excuseText = WebViewHostHelper.GetString(msg.Payload, "excuseText");
                bool broadcastToTv = WebViewHostHelper.GetBool(msg.Payload, "broadcastToTv");
                if (broadcastToTv && !string.IsNullOrWhiteSpace(excuseText))
                {
                    var news = NewsBank.CreateLiveEventNews(
                        category: "WYMÓWKA DNIA",
                        title: $"PILNE Z KORYTARZA AT MANS: „{excuseText.Trim()}”",
                        sceneHint: "corridor",
                        locationTag: "ŁOMŻA • GENERATOR WYMÓWEK ZSA");
                    _news.PushLiveEvent(news);
                    _audio.Play("news_bumper");
                    RecordNotification("ZSA 24 TV", "Nadano wymówkę dnia!", excuseText.Trim());
                    MascotSay("Haha! Twoja wymówka właśnie leci na pasku pilnym ZSA 24 TV!", "happy");
                }
                else
                {
                    _audio.Play("coin");
                }
                BroadcastState();
                break;
            }

            case "wheel_spin":
            {
                bool payToSkip = WebViewHostHelper.GetBool(msg.Payload, "payToSkipCooldown");
                var res = _economy.SpinFortuneWheel(payToSkipCooldown: payToSkip);
                _hubWindow?.PushWheelResult(res);
                _audio.Play(res.Success ? "coin" : "fail");
                BroadcastState();

                if (res.Success)
                {
                    RecordNotification(
                        "KOŁO FORTUNY",
                        $"Wylosowano: {res.PrizeLabel}",
                        res.Message);

                    var latest = _economy.GetSnapshot();
                    if (latest.RecentNews.Count > 0)
                    {
                        _tvWallpaper?.PushNews(latest.RecentNews[0], latest.YearlyContractStats);
                    }

                    if (res.TriggerExam)
                    {
                        _ = ScheduleAfterWheelAnimationAsync(() =>
                        {
                            MascotSay("Koło Fortuny wylosowało Błyskawiczną Kartkówkę INF.03! Powodzenia!", "shocked");
                            OpenExamWindow(questionCount: 2, forcedSubject: "INF.03", isBootGate: false, isRedemption: false, skipSplash: true, examReason: "KOŁO FORTUNY • BŁYSKAWICZNA KARTKÓWKA");
                        });
                    }
                    else if (res.TriggerAd)
                    {
                        _ = ScheduleAfterWheelAnimationAsync(() =>
                        {
                            MascotSay("Koło Fortuny wylosowało Reklamę Bonusową 15s!", "happy");
                            _adScheduler.SpawnAd(ignorePremiumAndToggle: true);
                        });
                    }
                    else if (latest.ContractLockActive)
                    {
                        _ = ScheduleAfterWheelAnimationAsync(() =>
                        {
                            OpenContractWindow(isPreviewMode: false, reason: "Podatek Szkolny z Koła Fortuny obniżył punkty do poziomu krytycznego!");
                        });
                    }
                }
                break;
            }

            case "market_buy_premium":
            case "buy_premium":
            {
                bool isTrial = WebViewHostHelper.GetBool(msg.Payload, "isTrial");
                if (isTrial)
                {
                    _ = HandleBuyPremiumTrialAsync();
                    break;
                }

                var res = _economy.BuyPremium(isTrial: false);
                if (res.Success)
                {
                    _audio.Play("pass");
                    SyncServicesAfterPlanChange();
                    _news.PushLiveEvent(NewsBank.CreateLiveEventNews(
                        "ZSA PREMIUM",
                        $"VIP ALERT: {_economy.GetSnapshot().UserName} dołączył do elity ZSA Premium VIP!"));
                    RecordNotification(
                        "MARKET",
                        "Aktywowano ZSA Premium VIP",
                        "Reklamy zostały wyłączone, a motyw Gold Obsidian odblokowany.");
                    MascotSay("Witamy w elicie ZSA Premium VIP! Reklamy zostały wyłączone!", "happy");
                }
                else
                {
                    _audio.Play("fail");
                    _hubWindow?.PushToast(res.Message, "alert");
                }
                BroadcastState();
                break;
            }

            case "update_nickname":
            {
                var nickname = WebViewHostHelper.GetString(msg.Payload, "nickname");
                var nickRes = _economy.UpdateNickname(nickname);
                _audio.Play(nickRes.Success ? "pass" : "fail");
                _hubWindow?.PushToast(nickRes.Message, nickRes.Success ? "info" : "alert");
                BroadcastState();
                if (nickRes.Success)
                {
                    _ = SyncCloudAccountAsync(showToast: false);
                }
                break;
            }

            case "consume_trial_expired_prompt":
            {
                _economy.ConsumeTrialExpiredPrompt();
                _trialExpiredWindowOpened = false;
                BroadcastState();
                break;
            }

            case "power_action":
            {
                var action = WebViewHostHelper.GetString(msg.Payload, "action").Trim().ToLowerInvariant();
                if (action is "restart" or "reboot")
                {
                    ExecuteSystemPowerAction(restart: true);
                }
                else if (action is "shutdown" or "poweroff")
                {
                    ExecuteSystemPowerAction(restart: false);
                }
                break;
            }

            case "market_buy_merch":
            {
                var itemId = WebViewHostHelper.GetString(msg.Payload, "itemId");
                var res = _economy.BuyMerch(itemId);
                if (res.Success)
                {
                    _audio.Play("coin");
                    RecordNotification("MARKET", "Zakup w ZSA Market", res.Message);
                    var latest = _economy.GetSnapshot();
                    if (latest.RecentNews.Count > 0)
                    {
                        _tvWallpaper?.PushNews(latest.RecentNews[0], latest.YearlyContractStats);
                    }
                    MascotSay(res.Message, "happy");
                }
                else
                {
                    _audio.Play("fail");
                }
                BroadcastState();
                break;
            }

            case "market_buy_game":
            {
                var gameId = WebViewHostHelper.GetString(msg.Payload, "gameId");
                var res = _economy.BuyGame(gameId);
                _audio.Play(res.Success ? "pass" : "fail");
                if (res.Success)
                {
                    RecordNotification("GRY ZSA", "Odblokowano nową grę", res.Message);
                    MascotSay(res.Message, "happy");
                }
                BroadcastState();
                break;
            }

            case "game_reward":
            {
                var gameId = WebViewHostHelper.GetString(msg.Payload, "gameId", "runner");
                var score = WebViewHostHelper.GetInt(msg.Payload, "score");
                var coinsEarned = WebViewHostHelper.GetInt(msg.Payload, "coinsEarned");
                int awarded = _economy.GrantGameReward(gameId, score, coinsEarned);
                if (awarded > 0)
                {
                    _audio.Play("coin");
                }
                else if (coinsEarned > 0)
                {
                    _hubWindow?.PushToast($"Osiągnięto dzienny limit ZSA Coins z gier ({EconomyService.MaxDailyGameCoins} Coins/dzień).", "info");
                }
                var latestSnap = _economy.GetSnapshot();
                _hubWindow?.PushBridgeEvent("game_reward_confirmed", new
                {
                    gameId,
                    awardedCoins = awarded,
                    dailyGameCoinsEarned = latestSnap.DailyGameCoinsEarned,
                    maxDailyGameCoins = latestSnap.MaxDailyGameCoins
                });
                BroadcastState();
                break;
            }

            case "news_acknowledged":
            {
                var title = WebViewHostHelper.GetString(msg.Payload, "title", _news.CurrentNews.Title);
                var completion = _economy.RecordNewsViewed(title);
                _audio.Play(completion.Completed ? "pass" : "coin");
                if (completion.Completed)
                {
                    RecordNotification(
                        "QUEST",
                        "Quest Odkupienia ukończony",
                        "Otrzymano 60-minutową przepustkę na AI i Gry.");
                    MascotSay("Quest Odkupienia ukończony! Otrzymujesz 60-min przepustkę na AI i Gry!", "happy");
                }
                BroadcastState();
                break;
            }

            case "quest_action":
            {
                _economy.StartRedemptionQuest();
                var step = WebViewHostHelper.GetString(msg.Payload, "step");
                switch (step)
                {
                    case "watch_ad":
                        _adScheduler.SpawnAd(ignorePremiumAndToggle: true);
                        break;
                    case "read_news":
                        _ = _news.ForceNextAsync();
                        break;
                    case "take_exam":
                        OpenExamWindow(
                            questionCount: 3,
                            forcedSubject: null,
                            isBootGate: false,
                            isRedemption: true,
                            skipSplash: true);
                        break;
                }
                BroadcastState();
                break;
            }

            case "settings_update":
            case "settings_save":
            {
                try
                {
                    var previousSettings = _economy.GetSnapshot().Settings;
                    var previousWallpaperMode = previousSettings.WallpaperMode;

                    var updated = JsonSerializer.Deserialize<ZsaSettings>(msg.Payload.GetRawText(), ZsaJsonOptions.Default);
                    if (updated is not null)
                    {
                        updated.SettingsSchemaVersion = Math.Max(updated.SettingsSchemaVersion, previousSettings.SettingsSchemaVersion);
                        updated.BlockedAiKeywords ??= previousSettings.BlockedAiKeywords ?? new List<string>();
                        updated.BlockedGameProcesses ??= previousSettings.BlockedGameProcesses ?? new List<string>();
                        updated.BlockedGameSiteKeywords ??= previousSettings.BlockedGameSiteKeywords ?? new List<string>();
                        updated.BlockedInstallerKeywords ??= previousSettings.BlockedInstallerKeywords ?? new List<string>();
                        updated.BlockedTorrentProcesses ??= previousSettings.BlockedTorrentProcesses ?? new List<string>();
                        updated.BlockedTorrentKeywords ??= previousSettings.BlockedTorrentKeywords ?? new List<string>();
                        updated.PeriodicExamIntervalMinutes = Math.Clamp(
                            updated.PeriodicExamIntervalMinutes <= 0 ? previousSettings.PeriodicExamIntervalMinutes : updated.PeriodicExamIntervalMinutes,
                            2,
                            30);
                        updated.SessionUpdateDelayMinutes = Math.Clamp(
                            updated.SessionUpdateDelayMinutes <= 0 ? previousSettings.SessionUpdateDelayMinutes : updated.SessionUpdateDelayMinutes,
                            1,
                            60);
                        updated.CoinFlipIntervalMinutes = Math.Clamp(
                            updated.CoinFlipIntervalMinutes <= 0 ? previousSettings.CoinFlipIntervalMinutes : updated.CoinFlipIntervalMinutes,
                            1,
                            60);

                        if (string.IsNullOrWhiteSpace(updated.WallpaperMode))
                        {
                            updated.WallpaperMode = "borderless";
                        }

                        _economy.UpdateSettings(updated);
                        _adScheduler.SyncIntervalFromSettings();
                        _periodicExam.SyncFromSettings();
                        _updatePrank.SyncFromSettings();
                        _trollDirector.SyncFromSettings();
                        SyncAutostartRegistry(updated.AutostartEnabled);

                        if (!string.Equals(previousWallpaperMode, updated.WallpaperMode, StringComparison.OrdinalIgnoreCase))
                        {
                            _tvWallpaper?.ApplyWallpaperMode(updated.WallpaperMode);
                        }

                        _tvWallpaper?.SetWeakPcMode(IsEffectiveWeakPc(_economy.GetSnapshot()));
                        BroadcastState();
                    }
                }
                catch (Exception ex)
                {
                    ZsaLogger.LogWarn("Shell", "Nie udało się przetworzyć komunikatu settings_update.", ex);
                }
                break;
            }

            case "legitymacja_update":
            {
                try
                {
                    var profile = JsonSerializer.Deserialize<LegitymacjaProfile>(msg.Payload.GetRawText(), ZsaJsonOptions.Default);
                    if (profile is not null)
                    {
                        _economy.UpdateLegitymacjaProfile(profile);
                        BroadcastState();
                    }
                }
                catch (Exception ex)
                {
                    ZsaLogger.LogWarn("Shell", "Nie udało się przetworzyć komunikatu legitymacja_update.", ex);
                }
                break;
            }

            case "theme_select":
            {
                var theme = WebViewHostHelper.GetString(msg.Payload, "theme", "default");
                if (_economy.SetTheme(theme))
                {
                    _customization.ApplyThemeAssets(theme, AppContext.BaseDirectory);
                    _audio.Play("coin");
                }
                else
                {
                    _audio.Play("fail");
                    MascotSay("Motyw Gold Obsidian wymaga statusu ZSA Premium VIP!", "shocked");
                }
                BroadcastState();
                break;
            }

            case "trigger_demo":
            {
                HandleDemoAction(WebViewHostHelper.GetString(msg.Payload, "action"));
                break;
            }

            case "open_app":
            {
                OpenApp(WebViewHostHelper.GetString(msg.Payload, "app"));
                break;
            }

            case "open_librus_sync":
            {
                OpenLibrusWindow();
                break;
            }

            case "open_external_url":
            {
                var url = WebViewHostHelper.GetString(msg.Payload, "url");
                if (IsStripeOrBillingUrl(url))
                {
                    OpenBrowserWindow(url);
                }
                else
                {
                    OpenExternalUrlSafe(url);
                }
                break;
            }

            case "unlink_device":
            {
                var deviceId = WebViewHostHelper.GetString(msg.Payload, "deviceId");
                if (!string.IsNullOrWhiteSpace(deviceId))
                {
                    _economy.UnlinkDevice(deviceId);
                    BroadcastState();
                    _ = UnlinkDeviceInCloudAsync(deviceId);
                    _hubWindow?.PushToast("Odłączono urządzenie z konta ZSA OS.", "info");
                }
                break;
            }

            case "profile_set_avatar":
            {
                var avatarDataUrl = WebViewHostHelper.GetString(msg.Payload, "avatarDataUrl");
                _economy.SetProfileAvatar(avatarDataUrl);
                BroadcastState();
                _ = SaveProfileAvatarToCloudAsync(avatarDataUrl);
                _hubWindow?.PushToast("Zaktualizowano awatar profilu ZSA OS.", "info");
                break;
            }

            case "profile_logout_now":
            {
                _ = LogoutStudentAccountNowAsync();
                break;
            }

            case "profile_sync_now":
            {
                _ = SyncCloudAccountAsync(showToast: true);
                break;
            }

            case "profile_2fa_setup":
            {
                _ = HandleProfile2FaSetupAsync();
                break;
            }

            case "profile_2fa_confirm":
            {
                var code = WebViewHostHelper.GetString(msg.Payload, "code").Trim();
                _ = HandleProfile2FaActionAsync("confirm", code);
                break;
            }

            case "profile_2fa_verify":
            {
                var code = WebViewHostHelper.GetString(msg.Payload, "code").Trim();
                _ = HandleProfile2FaActionAsync("verify", code);
                break;
            }

            case "profile_2fa_disable":
            {
                var code = WebViewHostHelper.GetString(msg.Payload, "code").Trim();
                _ = HandleProfile2FaActionAsync("disable", code);
                break;
            }

            // ==================== ZSA OS 9.4.1 ZSA STORE 2.0 (APPS, REVIEWS & BLOCK REPORTS) ====================
            case "store_get_catalog":
            {
                PushStoreCatalog();
                break;
            }

            case "store_install_app":
            {
                var appId = WebViewHostHelper.GetString(msg.Payload, "appId", "zet").Trim().ToLowerInvariant();
                if (ZsaEdition.IsDemoPresentation && appId is "ztv" or "tv") break;
                _ = InstallStoreAppAsync(appId);
                break;
            }

            case "store_launch_app":
            {
                var appId = WebViewHostHelper.GetString(msg.Payload, "appId", "zet").Trim().ToLowerInvariant();
                if (ZsaEdition.IsDemoPresentation && appId is "ztv" or "tv") break;
                LaunchStoreApp(appId);
                break;
            }

            case "store_uninstall_app":
            {
                var appId = WebViewHostHelper.GetString(msg.Payload, "appId", "zet").Trim().ToLowerInvariant();
                UninstallStoreApp(appId);
                break;
            }

            case "store_get_reviews":
            {
                var appId = WebViewHostHelper.GetString(msg.Payload, "appId", "zet").Trim().ToLowerInvariant();
                _ = FetchStoreReviewsAsync(appId);
                break;
            }

            case "store_post_review":
            {
                var appId = WebViewHostHelper.GetString(msg.Payload, "appId", "zet").Trim().ToLowerInvariant();
                var rating = WebViewHostHelper.GetInt(msg.Payload, "rating", 5);
                var text = WebViewHostHelper.GetString(msg.Payload, "text");
                var isAnonymous = WebViewHostHelper.GetBool(msg.Payload, "isAnonymous");
                _ = PostStoreReviewAsync(appId, rating, text, isAnonymous);
                break;
            }

            case "store_delete_review":
            {
                var appId = WebViewHostHelper.GetString(msg.Payload, "appId", "zet").Trim().ToLowerInvariant();
                _ = DeleteStoreReviewAsync(appId);
                break;
            }

            case "report_blocked_service":
            {
                var serviceName = WebViewHostHelper.GetString(msg.Payload, "serviceName");
                var category = WebViewHostHelper.GetString(msg.Payload, "category", "OTHER");
                var reason = WebViewHostHelper.GetString(msg.Payload, "reason");
                _ = SubmitBlockReportAsync(serviceName, category, reason);
                break;
            }

            case "terminarz_prep_zas":
            {
                var subject = WebViewHostHelper.GetString(msg.Payload, "subject", "INF.03").Trim();
                var type = WebViewHostHelper.GetString(msg.Payload, "type", "Sprawdzian").Trim();
                var topic = WebViewHostHelper.GetString(msg.Payload, "topic").Trim();
                var dateIso = WebViewHostHelper.GetString(msg.Payload, "dateIso").Trim();
                var room = WebViewHostHelper.GetString(msg.Payload, "room").Trim();
                HandleTerminarzPrepWithZas(subject, type, topic, dateIso, room);
                break;
            }
        }
    }

    private void HandleTerminarzPrepWithZas(string subject, string type, string topic, string dateIso, string room)
    {
        var zasDir = GetStoreAppDirectory(ZasStoreSpec.InstallFolderName);
        var zasExe = FindInstalledStoreExecutable(zasDir, ZasStoreSpec);

        if (string.IsNullOrWhiteSpace(zasExe) || !File.Exists(zasExe))
        {
            _audio.Play("fail");
            _hubWindow?.PushBridgeEvent("terminarz_zas_missing", new
            {
                subject,
                type,
                topic,
                dateIso,
                room
            });
            return;
        }

        try
        {
            var zsaDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZSA_OS");
            Directory.CreateDirectory(zsaDataDir);

            var snap = _economy.GetSnapshot();
            var requestPath = Path.Combine(zsaDataDir, "zas_study_request.json");
            var payload = new
            {
                subject,
                type,
                topic,
                dateIso,
                room,
                className = snap.Librus?.ClassName ?? string.Empty,
                requestedAtUtc = DateTimeOffset.UtcNow.ToString("O")
            };
            File.WriteAllText(requestPath, JsonSerializer.Serialize(payload, ZsaJsonOptions.Default), Encoding.UTF8);

            Process.Start(new ProcessStartInfo(zasExe)
            {
                Arguments = "--study-prep",
                WorkingDirectory = Path.GetDirectoryName(zasExe) ?? zasDir,
                UseShellExecute = false
            })?.Dispose();

            _audio.Play("pass");
            _hubWindow?.PushToast($"Uruchomiono Asystenta ZAS — przygotowanie do: {subject} ({type}).", "info");
            ZsaLogger.LogInfo("TerminarzZas", $"Zapisano zas_study_request.json i uruchomiono ZAS.exe --study-prep ({subject} / {type}).");
        }
        catch (Exception ex)
        {
            _audio.Play("fail");
            ZsaLogger.LogWarn("TerminarzZas", "Nie udało się uruchomić ZAS w trybie nauki.", ex);
            _hubWindow?.PushToast($"Nie udało się uruchomić Asystenta ZAS: {ex.Message}", "alert");
        }
    }

    private void HandleActivateSubscriptionWithCoinsOrFree(string planId, string method)
    {
        var normPlan = (planId ?? "premium").Trim().ToLowerInvariant();
        if (normPlan == "free")
        {
            var freeRes = _economy.ActivateSubscription("free", "manual");
            _audio.Play("coin");
            SyncServicesAfterPlanChange();
            _hubWindow?.PushSubscriptionResult(freeRes.Success, freeRes.Message);
            BroadcastState();
            return;
        }

        if (method != "coins")
        {
            _audio.Play("fail");
            _hubWindow?.PushSubscriptionResult(false, "Płatności demo zostały usunięte. Wybierz bezpieczną płatność Stripe (BLIK / Przelewy24 / Karta) lub użyj ZSA Coins.");
            return;
        }

        string tierId = normPlan switch
        {
            "monthly" or "annual" or "premium" => "premium",
            "max_monthly" or "max_annual" or "max" => "max",
            "ultra_monthly" or "ultra_annual" or "ultra" => "ultra",
            "zsend_pro_monthly" or "zsend_pro_annual" or "zsend_pro" or "zet_pro" => "zet_pro",
            "zcord_plus_monthly" or "zcord_plus_annual" or "zcord_plus" => "zcord_plus",
            "zcord_pro_monthly" or "zcord_pro_annual" or "zcord_pro" => "zcord_pro",
            "zcord_max_monthly" or "zcord_max_annual" or "zcord_max" => "zcord_max",
            _ => normPlan
        };

        var res = _economy.BuySubscriptionWithCoins(tierId);
        _audio.Play(res.Success ? "pass" : "fail");
        if (res.Success)
        {
            SyncServicesAfterPlanChange();
            RecordNotification("ZSA PAY", "Aktywowano subskrypcję ZSA OS 9.4.1", res.Message);
            MascotSay($"Gratulacje! {res.Message}", "happy");
        }

        _hubWindow?.PushSubscriptionResult(res.Success, res.Message);
        BroadcastState();
    }

    private void SyncServicesAfterPlanChange()
    {
        var snap = _economy.GetSnapshot();
        if (snap.IsPremium)
        {
            _economy.SetTheme("gold");
            _customization.ApplyThemeAssets("gold", AppContext.BaseDirectory);
        }
        else
        {
            _economy.SetTheme("default");
            _customization.ApplyThemeAssets("default", AppContext.BaseDirectory);
        }

        _adScheduler.SyncIntervalFromSettings();
        _periodicExam.SyncFromSettings();
        _updatePrank.SyncFromSettings();
        _trollDirector.SyncFromSettings();
    }

    private async Task DispatchTrollFromBridgeAsync(
        string targetMode,
        string trollId,
        string? subject,
        string? level,
        string? memeId,
        bool usePaidCredit)
    {
        var result = await _trollDirector.LaunchTrollAsync(targetMode, trollId, subject, level, memeId, usePaidCredit);
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _audio.Play(result.Success ? "pass" : "fail");
            _hubWindow?.PushTrollResult(result.Success, result.Message);
            BroadcastState();
        });
    }

    private void SendExplorerDirData(string? rawPath)
    {
        try
        {
            string resolved = ResolveExplorerPath(rawPath);
            if (!Directory.Exists(resolved))
            {
                resolved = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }

            var dirInfo = new DirectoryInfo(resolved);
            string parentPath = dirInfo.Parent?.FullName ?? string.Empty;

            var entries = new List<object>();

            try
            {
                foreach (var sub in dirInfo.GetDirectories().OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).Take(120))
                {
                    if ((sub.Attributes & FileAttributes.Hidden) != 0 && (sub.Attributes & FileAttributes.System) != 0)
                    {
                        continue;
                    }

                    entries.Add(new
                    {
                        name = sub.Name,
                        fullPath = sub.FullName,
                        isDir = true,
                        type = "Folder",
                        sizeBytes = 0L,
                        modified = sub.LastWriteTime.ToString("dd.MM.yyyy HH:mm"),
                        scanStatus = "clean",
                        scanLabel = "Folder"
                    });
                }
            }
            catch
            {
                // Ignore restricted directory enumeration errors
            }

            try
            {
                foreach (var file in dirInfo.GetFiles().OrderByDescending(f => f.LastWriteTime).Take(180))
                {
                    var (scanStatus, scanLabel) = _downloadScanner.GetQuickFileStatus(file.FullName);
                    string ext = file.Extension.TrimStart('.').ToUpperInvariant();
                    entries.Add(new
                    {
                        name = file.Name,
                        fullPath = file.FullName,
                        isDir = false,
                        type = string.IsNullOrEmpty(ext) ? "Plik" : $"Plik {ext}",
                        sizeBytes = file.Length,
                        modified = file.LastWriteTime.ToString("dd.MM.yyyy HH:mm"),
                        scanStatus,
                        scanLabel
                    });
                }
            }
            catch
            {
                // Ignore restricted file enumeration errors
            }

            _hubWindow?.PushExplorerDirData(new
            {
                currentPath = resolved,
                parentPath,
                entries
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Explorer", $"Nie udało się odczytać katalogu '{rawPath}'.", ex);
            _hubWindow?.PushToast($"Brak dostępu do katalogu: {ex.Message}", "alert");
        }
    }

    private static string ResolveExplorerPath(string? rawPath)
    {
        var p = (rawPath ?? string.Empty).Trim();
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(p) || string.Equals(p, "downloads", StringComparison.OrdinalIgnoreCase))
        {
            var dl = Path.Combine(userProfile, "Downloads");
            return Directory.Exists(dl) ? dl : userProfile;
        }

        return p.ToLowerInvariant() switch
        {
            "desktop" or "pulpit" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "documents" or "dokumenty" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "pictures" or "obrazy" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            "home" or "user" => userProfile,
            "quarantine" or "kwarantanna" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZSA_OS", "quarantine"),
            _ => p
        };
    }

    private void HandleExplorerOpenEntry(string fullPath, bool isDir)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return;

        if (isDir)
        {
            var folderName = Path.GetFileName(fullPath.TrimEnd(Path.DirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(folderName)) folderName = fullPath;

            ExecuteWithSpeedThrottle(folderName, "FOLDER", 2500, () => SendExplorerDirData(fullPath));
            return;
        }

        if (!File.Exists(fullPath))
        {
            _hubWindow?.PushToast("Plik nie istnieje lub został przeniesiony do Kwarantanny.", "alert");
            SendExplorerDirData(Path.GetDirectoryName(fullPath));
            return;
        }

        var fileName = Path.GetFileName(fullPath);
        _ = Task.Run(async () =>
        {
            var scan = await _downloadScanner.ScanFileAsync(fullPath).ConfigureAwait(false);
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (_isShuttingDown) return;

                if (scan.IsThreat)
                {
                    OnDownloadThreatDetected(scan);
                    SendExplorerDirData(Path.GetDirectoryName(fullPath));
                    return;
                }

                ExecuteWithSpeedThrottle(fileName, "PLIK", 5500, () =>
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(fullPath) { UseShellExecute = true });
                    }
                    catch (Exception ex)
                    {
                        ZsaLogger.LogWarn("Explorer", $"Nie udało się otworzyć pliku '{fullPath}'.", ex);
                        _hubWindow?.PushToast($"Nie można otworzyć pliku: {ex.Message}", "alert");
                    }
                });
            });
        });
    }

    private async Task SendTaskMgrStatsAsync()
    {
        var payload = await Task.Run(() =>
        {
            double cpuPercent = SampleCpuPercent();

            double ramUsedGb = 0;
            double ramTotalGb = 0;
            int ramPercent = 0;
            var mem = new ShellWin32.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<ShellWin32.MEMORYSTATUSEX>() };
            if (ShellWin32.GlobalMemoryStatusEx(ref mem))
            {
                ramTotalGb = Math.Round(mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0), 1);
                ramUsedGb = Math.Round((mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0), 1);
                ramPercent = (int)mem.dwMemoryLoad;
            }

            double diskFreeGb = 0;
            double diskTotalGb = 0;
            int diskPercent = 0;
            try
            {
                var drive = new DriveInfo("C");
                if (drive.IsReady && drive.TotalSize > 0)
                {
                    diskTotalGb = Math.Round(drive.TotalSize / (1024.0 * 1024.0 * 1024.0), 1);
                    diskFreeGb = Math.Round(drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0), 1);
                    diskPercent = (int)Math.Round(((drive.TotalSize - drive.AvailableFreeSpace) / (double)drive.TotalSize) * 100.0);
                }
            }
            catch { }

            int batteryPercent = 100;
            string batteryStatus = "Zasilacz sieciowy AC";
            if (ShellWin32.GetSystemPowerStatus(out var pwr))
            {
                if (pwr.BatteryFlag != 128 && pwr.BatteryLifePercent <= 100)
                {
                    batteryPercent = pwr.BatteryLifePercent;
                    batteryStatus = pwr.ACLineStatus == 1 ? "Ładowanie (AC)" : "Praca na baterii";
                }
            }

            var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
            string uptimeText = $"{(int)uptime.TotalHours}h {uptime.Minutes:D2}m {uptime.Seconds:D2}s";

            var procList = new List<(int Pid, string Name, double RamMb, string WindowTitle)>();
            Process[] allProcs = Array.Empty<Process>();
            try
            {
                allProcs = Process.GetProcesses();
                foreach (var p in allProcs)
                {
                    try
                    {
                        double mb = Math.Round(p.WorkingSet64 / (1024.0 * 1024.0), 1);
                        string title = string.Empty;
                        try { title = p.MainWindowTitle ?? string.Empty; } catch { }
                        procList.Add((p.Id, p.ProcessName, mb, title));
                    }
                    catch { }
                }
            }
            finally
            {
                foreach (var p in allProcs)
                {
                    try { p.Dispose(); } catch { }
                }
            }

            var topProcesses = procList
                .OrderByDescending(p => p.RamMb)
                .Take(25)
                .Select(p => new
                {
                    pid = p.Pid,
                    name = p.Name,
                    ramMb = p.RamMb,
                    windowTitle = p.WindowTitle
                })
                .ToList();

            var snap = _economy.GetSnapshot();
            return new
            {
                cpuPercent = Math.Round(cpuPercent, 1),
                ramUsedGb,
                ramTotalGb,
                ramPercent,
                diskFreeGb,
                diskTotalGb,
                diskPercent,
                batteryPercent,
                batteryStatus,
                uptimeText,
                guardianActive = snap.Settings.GuardianEnabled && _guardian.IsActive,
                lastScannedTarget = _guardian.LastScannedSummary,
                totalGuardianScans = _guardian.TotalScans,
                processes = topProcesses
            };
        }).ConfigureAwait(false);

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (!_isShuttingDown)
            {
                _hubWindow?.PushTaskMgrStats(payload);
            }
        });
    }

    private double SampleCpuPercent()
    {
        if (!ShellWin32.GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
        {
            return 0.0;
        }

        ulong idle = idleFt.ToUInt64();
        ulong kernel = kernelFt.ToUInt64();
        ulong user = userFt.ToUInt64();

        if (!_hasCpuBaseline)
        {
            _prevCpuIdle = idle;
            _prevCpuKernel = kernel;
            _prevCpuUser = user;
            _hasCpuBaseline = true;
            return 8.0;
        }

        ulong idleDelta = idle >= _prevCpuIdle ? idle - _prevCpuIdle : 0;
        ulong kernelDelta = kernel >= _prevCpuKernel ? kernel - _prevCpuKernel : 0;
        ulong userDelta = user >= _prevCpuUser ? user - _prevCpuUser : 0;

        _prevCpuIdle = idle;
        _prevCpuKernel = kernel;
        _prevCpuUser = user;

        ulong total = kernelDelta + userDelta;
        if (total == 0) return 0.0;

        double busy = total > idleDelta ? (total - idleDelta) / (double)total * 100.0 : 0.0;
        return Math.Clamp(busy, 0.0, 100.0);
    }

    private static bool IsStripeOrBillingUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        var host = uri.Host;
        return host.EndsWith("stripe.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("zsa-os.workers.dev", StringComparison.OrdinalIgnoreCase);
    }

    private void OpenStripeCheckoutUrl(string baseUrl, string promoCode)
    {
        if (string.IsNullOrWhiteSpace(baseUrl)) return;
        string finalUrl = baseUrl.Trim();
        if (!string.IsNullOrWhiteSpace(promoCode) &&
            !finalUrl.Contains("prefilled_promo_code=", StringComparison.OrdinalIgnoreCase))
        {
            string sep = finalUrl.Contains('?') ? "&" : "?";
            finalUrl = $"{finalUrl}{sep}prefilled_promo_code={Uri.EscapeDataString(promoCode.Trim())}";
        }
        OpenBrowserWindow(finalUrl);
    }

    private void OpenExternalUrlSafe(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return;
        }

        if (IsStripeOrBillingUrl(uri.AbsoluteUri))
        {
            OpenBrowserWindow(uri.AbsoluteUri);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Shell", $"Nie udało się otworzyć adresu '{uri.AbsoluteUri}'.", ex);
        }
    }

    private static string NormalizeTerminarzDayKey(string rawDayKey, string dateIso)
    {
        if (DateTime.TryParseExact(dateIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ||
            DateTime.TryParse(dateIso, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
        {
            return SchoolScheduleData.GetDayKey(parsed.DayOfWeek);
        }

        return (rawDayKey ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "1" or "monday" => "monday",
            "2" or "tuesday" => "tuesday",
            "3" or "wednesday" => "wednesday",
            "4" or "thursday" => "thursday",
            "5" or "friday" => "friday",
            "6" or "saturday" => "saturday",
            "0" or "7" or "sunday" => "sunday",
            _ => SchoolScheduleData.GetDayKey(DateTime.Today.DayOfWeek)
        };
    }

    private async Task ScheduleAfterWheelAnimationAsync(Action action)
    {
        try
        {
            await Task.Delay(4500);
            if (_isShuttingDown) return;
            await Application.Current.Dispatcher.InvokeAsync(action);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Shell", "Błąd opóźnionej akcji po Kole Fortuny.", ex);
        }
    }

    private void HandleDemoAction(string action)
    {
        switch (action.Trim().ToLowerInvariant())
        {
            case "spawn_ad":
                _adScheduler.SpawnAd(ignorePremiumAndToggle: true);
                break;

            case "spawn_hacker_ad":
                _adScheduler.SpawnHackerAdNow();
                break;

            case "fake_ai":
                _guardian.TriggerSimulatedViolation("AI", "ChatGPT (Demo)");
                break;

            case "fake_game":
                _guardian.TriggerSimulatedViolation("GAME", "Counter-Strike 2 (Demo)");
                break;

            case "fake_gamesite":
                _guardian.TriggerSimulatedViolation("GAME_SITE", "Poki.com — Gry Online (Demo)");
                break;

            case "fake_torrent":
                _guardian.TriggerSimulatedViolation("TORRENT", "qBittorrent (Demo)");
                break;

            case "fake_coinflip":
                _updatePrank.TriggerCoinFlipNow(doubleFlip: false);
                break;

            case "fake_room603":
            {
                _audio.Play("alarm");
                var room603News = NewsBank.CreateLiveEventNews(
                    category: "SALA 603 • BREAKING",
                    title: "PILNE Z VI PIĘTRA: Mister E. wkroczył do s. 603 z dziennikiem! Kamery uchwyciły tajemniczy okrąg z kabli RJ-45 — podejrzenie aktywności Tajnego Kultu Agenta P.!",
                    sceneHint: "room603",
                    locationTag: "ŁOMŻA • SALA 603 • STREFA SPECJALNA");
                _news.PushLiveEvent(room603News);
                RecordNotification(
                    "SALA 603",
                    "Alarm Specjalny: Sala 603 (Mister E. & Agent P.)",
                    "Wykryto maksymalny poziom rygoru na VI piętrze AT MANS Łomża (0,0 dB).");
                MascotSay("ALARM SALA 603! Mister E. patrzy znad okularów, a w rogu sali miga router AGENT_P_MAINFRAME!", "shocked");
                BroadcastState();
                break;
            }

            case "fake_librus":
            {
                var cls = _economy.GetSnapshot().Librus.ClassName;
                string targetClass = string.IsNullOrWhiteSpace(cls) ? "AT MANS Łomża" : cls;
                _audio.Play("bell");
                var simNews = NewsBank.CreateLiveEventNews(
                    category: "SYMULACJA ZSA • LIBRUS",
                    title: $"SYMULACJA ZSA (Demo): Nowa wiadomość w Librusie ({targetClass}) — Zastępstwo przeniesione do sali 603 z Mister E.!",
                    sceneHint: "room603",
                    locationTag: "ŁOMŻA • SYMULACJA LIBRUS");
                _news.PushLiveEvent(simNews);
                RecordNotification(
                    "SYMULACJA ZSA",
                    "Librus (Symulacja): Zastępstwo w sali 603",
                    $"SYMULACJA ZSA: Przeniesienie zajęć ({targetClass}) do s. 603 (Mister E.). To jest wyłącznie demonstracja szkolna.");
                MascotSay("SYMULACJA ZSA: Przyszło próbne powiadomienie z Librusa — zastępstwo w sali 603 z Mister E.!", "shocked");
                BroadcastState();
                break;
            }

            case "fake_installer":
                _guardian.TriggerSimulatedViolation("INSTALLER", "SteamSetup_2026.exe (Demo)");
                break;

            case "fake_usb":
                ShowUsbShareWindow("Z:\\", "ZSA_PENDRIVE_DEMO", 14.8);
                break;

            case "contract":
                OpenContractWindow(isPreviewMode: true, reason: "Demonstracja 6-stronicowego Kontraktu Lojalnościowego ZSA");
                break;

            case "bsod":
                OpenBsodWindow();
                break;

            case "periodic_exam":
                _periodicExam.TriggerNow();
                break;

            case "update_prank":
                _updatePrank.TriggerNow();
                break;

            case "secret_event":
                OpenSecretEventWindow();
                break;

            case "refresh_news":
                _ = _news.ForceNextAsync();
                break;

            case "random_event":
                _randomEvents.TriggerRandomEventNow();
                break;

            case "reset_strikes":
                _economy.ResetStrikes();
                _audio.Play("pass");
                RecordNotification("GUARDIAN", "Ostrzeżenia wyzerowane", "Licznik ostrzeżeń ZSA Guardian został zresetowany do 0.");
                MascotSay("Ostrzeżenia ZSA Guardian wyzerowane! Czyste konto!", "happy");
                BroadcastState();
                break;
        }
    }

    private void ExecuteSystemPowerAction(bool restart)
    {
        if (_isShuttingDown) return;

        ZsaLogger.LogInfo("Shell", restart
            ? "Użytkownik uruchomił ponowne uruchomienie komputera z Menu Start."
            : "Użytkownik uruchomił wyłączenie komputera z Menu Start.");

        try
        {
            ForceAutoLogoutAllSessions(restart ? "Restart komputera" : "Wyłączenie komputera");
            RestoreTaskbarSafely();
            Process.Start(new ProcessStartInfo("shutdown.exe", restart ? "/r /t 0" : "/s /t 0")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Shell", "Nie udało się wykonać akcji zasilania shutdown.exe.", ex);
            _hubWindow?.PushToast($"Nie udało się wykonać akcji zasilania: {ex.Message}", "alert");
        }
    }

    private void SyncAutostartRegistry(bool enabled)
    {
        try
        {
            var exePath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "ZSA_OS.exe");
            _customization.ApplyAutostart(exePath, enabled);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Shell", "Nie udało się zaktualizować autostartu 2.0.", ex);
        }
    }

    public void RestartShellCleanly()
    {
        if (_isShuttingDown) return;

        try
        {
            var exePath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "ZSA_OS.exe");
            if (File.Exists(exePath))
            {
                Process.Start(new ProcessStartInfo(exePath)
                {
                    Arguments = "--skip-exam",
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Shell", "Nie udało się uruchomić nowej instancji ZSA_OS.exe podczas restartu.", ex);
        }

        ExitShellGracefully();
    }

    public void ExitShellUltraMode()
    {
        if (!_economy.IsMaxOrUltra())
        {
            _audio.Play("fail");
            MascotSay("Wyjście do Trybu Windows wymaga pakietu ZSA MAX lub ZSA ULTRA! Odwiedź ZSA Market.", "angry");
            OpenApp("market");
            return;
        }

        if (_isWindowsWallpaperMode)
        {
            _windowsModeControl?.Activate();
            return;
        }

        ZsaLogger.LogInfo("Shell", "Użytkownik ZSA MAX / ULTRA przechodzi do Trybu Windows (z aktywną interaktywną tapetą WorkerW).");
        _isWindowsWallpaperMode = true;

        var snap = _economy.GetSnapshot();
        _savedWallpaperModeBeforeWindows = string.IsNullOrWhiteSpace(snap.Settings.WallpaperMode)
            ? "borderless"
            : snap.Settings.WallpaperMode;

        // Hide ZSA Shell UI windows
        _startMenu?.Hide();
        _trayFlyout?.Hide();
        _networkFlyout?.HideFlyout();
        _taskbar?.Hide();
        _hubWindow?.Hide();
        _browserWindow?.Hide();

        // Pause enforcement, ads, trolls, exams, coin-flips, random events, watchdog & work area reservation
        _workAreaFullscreen.Stop();
        _workAreaFullscreen.RestoreOriginalWorkArea();
        _tvWallpaper?.SetCanvasPaused(false);
        _watchdog.Stop();
        _guardian.Stop();
        _adScheduler.Stop();
        _trollDirector.Stop();
        _periodicExam.Stop();
        _updatePrank.Stop();
        _randomEvents.Stop();
        _scheduleEvents.Stop();
        _usbShare.Stop();
        _downloadScanner.Stop();
        _windowTracker.Stop();
        _freeWasteTimer.Stop();

        // Restore native Windows Taskbar
        _customization.ShowWindowsTaskbar();

        // Keep interactive live Indeks wallpaper running behind Windows desktop icons (WorkerW)
        if (_tvWallpaper is null || _tvWallpaper.IsBrokenOrClosed)
        {
            RecreateTvWallpaperWindow();
        }
        _tvIntentionallyHidden = false;
        if (_tvWallpaper is not null)
        {
            if (!_tvWallpaper.IsVisible)
            {
                _tvWallpaper.Show();
            }
            _tvWallpaper.SetWindowsDesktopMode(true);
            _tvWallpaper.ApplyWallpaperMode("workerw");
        }

        // Show sleek minimal Indeks corner tab + Win32 tray icon to restore ZSA OS or disable live wallpaper
        CloseWindowSafely(() => _windowsModeControl?.Close());
        _windowsModeControl = new WindowsModeControlWindow(
            onRestoreZsaShell: RestoreZsaShellFromWindowsMode,
            onDisableWallpaperAndExit: ExitShellGracefully);
        _windowsModeControl.ApplyTheme(snap);
        _windowsModeControl.Show();

        _audio.Play("coin");
    }

    public void RestoreZsaShellFromWindowsMode()
    {
        if (!_isWindowsWallpaperMode || _isShuttingDown) return;

        ZsaLogger.LogInfo("Shell", "Powrót z Trybu Windows do pełnej powłoki ZSA OS 9.4.1.");
        _isWindowsWallpaperMode = false;

        CloseWindowSafely(() => _windowsModeControl?.Close());
        _windowsModeControl = null;

        // Hide Windows Taskbar cleanly again and re-reserve bottom work area for ZsaBar
        _customization.HideWindowsTaskbar();
        _workAreaFullscreen.ReserveTaskbarWorkArea(48);

        // Restore user's chosen wallpaper mode
        if (_tvWallpaper is null || _tvWallpaper.IsBrokenOrClosed)
        {
            RecreateTvWallpaperWindow();
        }
        if (_tvWallpaper is not null)
        {
            _tvWallpaper.SetWindowsDesktopMode(false);
            if (!_tvWallpaper.IsVisible)
            {
                _tvWallpaper.Show();
            }
            _tvWallpaper.ApplyWallpaperMode(_savedWallpaperModeBeforeWindows);
        }

        // Restore ZsaBar
        if (_taskbar is null || !_taskbar.IsLoaded)
        {
            RecreateTaskbarWindow();
        }
        else
        {
            _taskbar.DockToBottom();
            _taskbar.Show();
        }

        // Resume shell services
        _workAreaFullscreen.Start();
        _windowTracker.Start();
        _guardian.Start();
        _adScheduler.Start();
        _trollDirector.Start();
        _periodicExam.Start();
        _updatePrank.Start();
        _randomEvents.Start();
        _scheduleEvents.Start();
        _usbShare.Start();
        _downloadScanner.Start();
        _watchdog.Start();
        _freeWasteTimer.Start();

        _audio.Play("pass");
        RecordNotification("SYSTEM", "Powrót do ZSA OS 9.4.1", "Pełna powłoka ZsaBar 9.4.1 została przywrócona.");
        BroadcastState();
    }

    public void LaunchUninstallerOrRestore()
    {
        var uninstallerPath = FindUninstallerExecutable();
        if (!string.IsNullOrWhiteSpace(uninstallerPath))
        {
            try
            {
                RestoreTaskbarSafely();
                Process.Start(new ProcessStartInfo(uninstallerPath)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(uninstallerPath) ?? AppContext.BaseDirectory
                });
                ExitShellGracefully();
                return;
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("Shell", "Nie udało się uruchomić deinstalatora — używam wbudowanego przywracania.", ex);
            }
        }

        var confirm = MessageBox.Show(
            "Czy na pewno chcesz przywrócić standardowe ustawienia systemu Windows (tapetę, ikony, kursory, dźwięki, pasek zadań) i zamknąć ZSA OS 9.4.1?",
            "ZSA OS 9.4.1 — Przywróć zwykły Windows",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm == MessageBoxResult.Yes)
        {
            var backupDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZSA_OS",
                "backup");
            _customization.RestoreWindowsFromBackup(backupDir);
            MessageBox.Show(
                "Przywrócono standardowe ustawienia systemu Windows! Do zobaczenia na kolejnej lekcji INF.03!",
                "ZSA OS 9.4.1 — Przywrócono Windows",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            ExitShellGracefully();
        }
    }

    public static string? FindUninstallerExecutable()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "ZSA_OS_Uninstaller.exe"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "ZsaOs.Uninstaller", "bin", "Debug", "net10.0-windows", "ZSA_OS_Uninstaller.exe")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "ZsaOs.Uninstaller", "bin", "Release", "net10.0-windows", "ZSA_OS_Uninstaller.exe"))
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    public void RestoreTaskbarSafely()
    {
        try
        {
            _workAreaFullscreen.RestoreOriginalWorkArea();
        }
        catch
        {
            // Never throw during safety cleanup
        }

        try
        {
            _customization.ShowWindowsTaskbar();
        }
        catch
        {
            // Never throw during safety cleanup
        }
    }

    public void ExitShellGracefully()
    {
        if (_isShuttingDown) return;
        _isShuttingDown = true;

        Dispose();
        Application.Current.Shutdown(0);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _isShuttingDown = true;

        try { SystemEvents.SessionSwitch -= OnWindowsSessionSwitch; } catch { }
        try { SystemEvents.SessionEnding -= OnWindowsSessionEnding; } catch { }

        // Strictly wipe RAM-only admin session and auto-logout student account on shutdown
        _adminBearerToken = null;
        try { _economy.RevokeAdminSession(); } catch { }
        try
        {
            if (_economy.GetSnapshot().Librus.IsConnected)
            {
                _economy.LogoutStudentSessionToGuest();
            }
        }
        catch { }

        RestoreTaskbarSafely();

        _freeWasteTimer.Stop();
        _sessionEnforcementTimer.Stop();
        _otaCheckTimer.Stop();
        _workAreaFullscreen.Dispose();
        _watchdog.Dispose();
        _adminKioskHook.Dispose();
        _fleetVeyon.Dispose();
        _hotkey.Dispose();
        _windowTracker.WindowsChanged -= OnTrackedWindowsChanged;
        _windowTracker.Dispose();
        _networkMonitor.Dispose();
        _desktopIcons.Dispose();
        _incognitoDesktop.Dispose();
        _usbShare.Dispose();
        _trollDirector.Dispose();
        _downloadScanner.Dispose();
        _guardian.Dispose();
        _adScheduler.Dispose();
        _news.Dispose();
        _randomEvents.Dispose();
        _scheduleEvents.Dispose();
        _periodicExam.Dispose();
        _updatePrank.Dispose();

        if (_taskViewWindow is not null)
        {
            _taskViewWindow.ActiveDesktopChanged -= OnActiveDesktopChanged;
        }
        CloseWindowSafely(() => _altTabSwitcher?.ForceClose());
        CloseWindowSafely(() => _taskViewWindow?.ForceClose());
        CloseWindowSafely(() => _entryTransitionOverlay?.ForceClose());
        _thumbnailCapture.ClearCache();
        CloseWindowSafely(() => _adminPanelWindow?.Close());
        CloseWindowSafely(() => _activeThrottleWindow?.ForceClose());
        CloseWindowSafely(() => _activeCoinFlipWindow?.ForceClose());
        CloseWindowSafely(() => _activeUpdateCountdownWindow?.ForceClose());
        CloseWindowSafely(() => _activeSecretEventWindow?.ForceClose());
        CloseWindowSafely(() => _activeExamWindow?.ForceClose());
        CloseWindowSafely(() => _activeContractWindow?.ForceClose());
        CloseWindowSafely(() => _activeAlarmWindow?.ForceClose());
        CloseWindowSafely(() => _activeInterceptWindow?.Close());
        CloseWindowSafely(() => _activeUsbShareWindow?.Close());
        CloseWindowSafely(() => _activeBsodWindow?.ForceClose());
        CloseWindowSafely(() => _browserWindow?.ForceClose());
        CloseWindowSafely(() => _librusWindow?.Close());
        CloseWindowSafely(() => _hubWindow?.ForceClose());
        CloseWindowSafely(() => _networkFlyout?.Close());
        CloseWindowSafely(() => _windowsModeControl?.Close());
        CloseWindowSafely(() => _trayFlyout?.Close());
        CloseWindowSafely(() => _startMenu?.Close());
        CloseWindowSafely(() => _taskbar?.ForceClose());
        CloseWindowSafely(() => _tvWallpaper?.ForceClose());

        try { _store.ReleaseRuntimeLock(); } catch { }
        try { _store.Dispose(); } catch { }
    }

    public void OpenAdminPanelWindow()
    {
        if (_isShuttingDown) return;

        // Ensure Win modifiers are never left stuck when Admin Panel opens
        _adminKioskHook.ForceReleaseStuckWinKeys();

        // Immediately halt any active troll overlay when admin chord is entered
        _trollDirector.StopAllActiveTrolls();

        if (_adminPanelWindow is not null && _adminPanelWindow.IsVisible)
        {
            WebViewHostHelper.ForceBringToFront(_adminPanelWindow);
            return;
        }

        _adminPanelWindow = new AdminPanelWindow(
            economy: _economy,
            getSnapshot: GetCurrentSnapshot,
            getAdminToken: () => _adminBearerToken,
            setAdminToken: tok => _adminBearerToken = tok,
            onStateChanged: BroadcastState,
            onExitWindows: ExitShellGracefully,
            onLaunchUninstaller: LaunchUninstallerOrRestore,
            onCheckOta: () => _ = CheckAndApplyOtaUpdateAsync(manualTrigger: true),
            onOpenExternalUrl: OpenExternalUrlSafe,
            onSaveAdminSettings: SaveAdminSettings,
            onCloseAllAds: () => _adScheduler.CloseAllAds(force: true),
            onUnlockStuck: UnlockAllStuckOverlays,
            onRestartShell: RestartShellCleanly,
            onOpenBackupFolder: OpenBackupFolderInExplorer,
            onOpenLogs: OpenLogsFolderInExplorer,
            onTriggerDemo: HandleDemoAction,
            onStartAdminTest: cmd => OpenTeacherOrAdminTest(cmd, kind: "admin_test"),
            onInspectVault: () => _store.ExportDecryptedJsonForAdmin(),
            onOptimizePcNow: () => _optimizer.OptimizeSystem(true, _economy.GetSnapshot().Settings.OptimizeKillOneDrive).Summary);

        _adminPanelWindow.Closed += (_, _) => _adminPanelWindow = null;
        _adminPanelWindow.Show();
        WebViewHostHelper.ForceBringToFront(_adminPanelWindow);
    }

    private void UnlockAllStuckOverlays()
    {
        _trollDirector.StopAllActiveTrolls();
        _adScheduler.CloseAllAds(force: true);

        CloseWindowSafely(() => _activeContractWindow?.ForceClose());
        _activeContractWindow = null;
        CloseWindowSafely(() => _activeExamWindow?.ForceClose());
        _activeExamWindow = null;
        CloseWindowSafely(() => _activeAlarmWindow?.ForceClose());
        _activeAlarmWindow = null;
        CloseWindowSafely(() => _activeBsodWindow?.ForceClose());
        _activeBsodWindow = null;
        CloseWindowSafely(() => _activeUpdateCountdownWindow?.ForceClose());
        _activeUpdateCountdownWindow = null;
        CloseWindowSafely(() => _activeCoinFlipWindow?.ForceClose());
        _activeCoinFlipWindow = null;
        CloseWindowSafely(() => _activeThrottleWindow?.ForceClose());
        _activeThrottleWindow = null;
        CloseWindowSafely(() => _activeSecretEventWindow?.ForceClose());
        _activeSecretEventWindow = null;
        CloseWindowSafely(() => _activeInterceptWindow?.Close());
        _activeInterceptWindow = null;

        ZsaLogger.LogInfo("AdminPanel", "Administrator odblokował wszystkie aktywne nakładki (Kontrakt / Egzamin / Alarm / BSOD / Troll).");
    }

    private static void OpenBackupFolderInExplorer()
    {
        try
        {
            var backupDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZSA_OS",
                "backup");
            Directory.CreateDirectory(backupDir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{backupDir}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AdminPanel", "Nie udało się otworzyć folderu kopii zapasowej.", ex);
        }
    }

    private static void OpenLogsFolderInExplorer()
    {
        try
        {
            var logsDir = ZsaLogger.LogsDirectory;
            Directory.CreateDirectory(logsDir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{logsDir}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("AdminPanel", "Nie udało się otworzyć folderu logów diagnostycznych.", ex);
        }
    }

    // ==================== ZSA OS 9.4.1 ZSA STORE 2.0 (GITHUB APP STORE + REVIEWS + BLOCK REPORTS) ====================

    private sealed record StoreAppSpec(
        string CanonicalId,
        string InstallFolderName,
        string DisplayName,
        string Tagline,
        string Description,
        string Category,
        string[] ExactZipNames,
        string[] ZipContainsTokens,
        string[] ExeNames,
        string DevProjectDirName,
        string[] LegacyAppSubDirs);

    private static readonly StoreAppSpec ZetStoreSpec = new(
        CanonicalId: "zet",
        InstallFolderName: "zet",
        DisplayName: "ZET",
        Tagline: "Przesyłanie plików",
        Description: "Transfer plików PC ↔ PC i Telefon ↔ PC kodem 6-cyfrowym lub QR.",
        Category: "Narzędzia",
        ExactZipNames: ["ZET_Release.zip", "ZSendAnywhere_Release.zip"],
        ZipContainsTokens: ["ZET", "ZSendAnywhere"],
        ExeNames: ["ZET.exe", "ZSendAnywhere.exe"],
        DevProjectDirName: "ZsaOs.Zet",
        LegacyAppSubDirs: ["zet", "zsendanywhere"]);

    private static readonly StoreAppSpec ZtvStoreSpec = new(
        CanonicalId: "ztv",
        InstallFolderName: "ztv",
        DisplayName: "ZTV",
        Tagline: "Telewizja szkolna",
        Description: "Telewizja szkolna ZSA 24 — wiadomości, plan dnia, pogoda i komunikaty na żywo.",
        Category: "Rozrywka",
        ExactZipNames: ["ZTV_Release.zip"],
        ZipContainsTokens: ["ZTV"],
        ExeNames: ["ZTV.exe"],
        DevProjectDirName: "ZsaOs.Ztv",
        LegacyAppSubDirs: ["ztv"]);

    private static readonly StoreAppSpec ZasStoreSpec = new(
        CanonicalId: "zas",
        InstallFolderName: "zas",
        DisplayName: "ZAS",
        Tagline: "Asystent ZSA — Offline i AI",
        Description: "Osobisty asystent ZSA OS — pomoc z INF.03, planem lekcji i komputerem w trybie Offline lub AI.",
        Category: "AI / Asystent",
        ExactZipNames: ["ZAS_Release.zip"],
        ZipContainsTokens: ["ZAS"],
        ExeNames: ["ZAS.exe"],
        DevProjectDirName: "ZsaOs.Zas",
        LegacyAppSubDirs: ["zas"]);

    private static readonly StoreAppSpec ZcordStoreSpec = new(
        CanonicalId: "zcord",
        InstallFolderName: "zcord",
        DisplayName: "ZCord",
        Tagline: "Szkolny komunikator ZSA z E2EE i Tablicą Klasy",
        Description: "Bezpieczny komunikator uczniów AT MANS — kanały klasowe, E2EE AES-256-GCM, Tablica Klasy, /zas AI oraz Pomodoro.",
        Category: "Komunikator",
        ExactZipNames: ["ZCORD_Release.zip"],
        ZipContainsTokens: ["ZCORD"],
        ExeNames: ["ZCORD.exe"],
        DevProjectDirName: "ZsaOs.Zcord",
        LegacyAppSubDirs: ["zcord"]);

    private static StoreAppSpec? ResolveStoreApp(string? appId)
    {
        var normalized = (appId ?? string.Empty).Trim().ToLowerInvariant();
        return normalized switch
        {
            "zet" or "zsendanywhere" => ZetStoreSpec,
            "ztv" or "tv" => ZtvStoreSpec,
            "zas" or "assistant" => ZasStoreSpec,
            "zcord" or "chat" or "komunikator" => ZcordStoreSpec,
            _ => null
        };
    }

    private static string GetStoreAppDirectory(string folderName) =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZSA_OS",
            "apps",
            folderName);

    private static string? FindInstalledStoreExecutable(string appDir, StoreAppSpec spec)
    {
        if (!Directory.Exists(appDir)) return null;

        foreach (var exeName in spec.ExeNames)
        {
            var direct = Path.Combine(appDir, exeName);
            if (File.Exists(direct)) return direct;
        }

        try
        {
            foreach (var exeName in spec.ExeNames)
            {
                var nested = Directory.EnumerateFiles(appDir, exeName, SearchOption.AllDirectories).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(nested)) return nested;
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static string? FindLocalDevStoreDir(StoreAppSpec spec)
    {
        var candidates = new List<string>
        {
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", spec.DevProjectDirName, "bin", "Release", "net10.0-windows")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", spec.DevProjectDirName, "bin", "Debug", "net10.0-windows"))
        };

        foreach (var sub in spec.LegacyAppSubDirs)
        {
            candidates.Add(Path.Combine(AppContext.BaseDirectory, "apps", sub));
        }

        foreach (var dir in candidates)
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var exeName in spec.ExeNames)
            {
                if (File.Exists(Path.Combine(dir, exeName)))
                {
                    return dir;
                }
            }
        }

        return null;
    }

    private static string? FindLocalDevStoreExecutable(StoreAppSpec spec)
    {
        var dir = FindLocalDevStoreDir(spec);
        return string.IsNullOrWhiteSpace(dir) ? null : FindInstalledStoreExecutable(dir, spec);
    }

    private void PushStoreCatalog()
    {
        var snap = _economy.GetSnapshot();
        var zetDir = GetStoreAppDirectory(ZetStoreSpec.InstallFolderName);
        var zetExe = FindInstalledStoreExecutable(zetDir, ZetStoreSpec);
        bool zetInstalled = !string.IsNullOrWhiteSpace(zetExe);

        var ztvDir = GetStoreAppDirectory(ZtvStoreSpec.InstallFolderName);
        var ztvExe = FindInstalledStoreExecutable(ztvDir, ZtvStoreSpec);
        bool ztvInstalled = !string.IsNullOrWhiteSpace(ztvExe);

        var zasDir = GetStoreAppDirectory(ZasStoreSpec.InstallFolderName);
        var zasExe = FindInstalledStoreExecutable(zasDir, ZasStoreSpec);
        bool zasInstalled = !string.IsNullOrWhiteSpace(zasExe);

        var zcordDir = GetStoreAppDirectory(ZcordStoreSpec.InstallFolderName);
        var zcordExe = FindInstalledStoreExecutable(zcordDir, ZcordStoreSpec);
        bool zcordInstalled = !string.IsNullOrWhiteSpace(zcordExe);
        string zcordTier = string.IsNullOrWhiteSpace(snap.ZcordTier) ? "free" : snap.ZcordTier.Trim().ToLowerInvariant();

        var storeApps = new List<object>
        {
            new
            {
                id = ZetStoreSpec.CanonicalId,
                appId = ZetStoreSpec.CanonicalId,
                name = ZetStoreSpec.DisplayName,
                tagline = ZetStoreSpec.Tagline,
                description = ZetStoreSpec.Description,
                version = ZsaVersionInfo.AppVersion,
                category = ZetStoreSpec.Category,
                installed = zetInstalled,
                executablePath = zetExe ?? string.Empty,
                hasPro = snap.HasZSendAnywherePro,
                isUltra = snap.IsUltra,
                includedInUltra = true,
                freeBadge = "Free (150 KB/s, 10 min)",
                proBadge = snap.IsUltra ? "W CENIE ZSA ULTRA!" : (snap.HasZSendAnywherePro ? "PRO AKTYWNE" : "PRO (9,99 zł/m)")
            }
        };

        if (!ZsaEdition.IsDemoPresentation)
        {
            storeApps.Add(new
            {
                id = ZtvStoreSpec.CanonicalId,
                appId = ZtvStoreSpec.CanonicalId,
                name = ZtvStoreSpec.DisplayName,
                tagline = ZtvStoreSpec.Tagline,
                description = ZtvStoreSpec.Description,
                version = ZsaVersionInfo.AppVersion,
                category = ZtvStoreSpec.Category,
                installed = ztvInstalled,
                executablePath = ztvExe ?? string.Empty,
                hasPro = true,
                isUltra = snap.IsUltra,
                includedInUltra = true,
                freeBadge = "Bezpłatna",
                proBadge = "Opcjonalna aplikacja ZSA"
            });
        }

        storeApps.Add(new
        {
            id = ZasStoreSpec.CanonicalId,
            appId = ZasStoreSpec.CanonicalId,
            name = ZasStoreSpec.DisplayName,
            tagline = ZasStoreSpec.Tagline,
            description = ZasStoreSpec.Description,
            version = ZsaVersionInfo.AppVersion,
            category = ZasStoreSpec.Category,
            installed = zasInstalled,
            executablePath = zasExe ?? string.Empty,
            hasPro = true,
            isUltra = snap.IsUltra,
            includedInUltra = true,
            freeBadge = "Bezpłatna (Offline + AI)",
            proBadge = "Asystent ZSA OS 9.4.1"
        });

        storeApps.Add(new
        {
            id = ZcordStoreSpec.CanonicalId,
            appId = ZcordStoreSpec.CanonicalId,
            name = ZcordStoreSpec.DisplayName,
            tagline = ZcordStoreSpec.Tagline,
            description = ZcordStoreSpec.Description,
            version = ZsaVersionInfo.AppVersion,
            category = ZcordStoreSpec.Category,
            installed = zcordInstalled,
            executablePath = zcordExe ?? string.Empty,
            hasPro = snap.IsUltra || zcordTier != "free",
            zcordTier,
            isUltra = snap.IsUltra,
            includedInUltra = true,
            freeBadge = "Free (kanały szkolne + #zsa-oferty)",
            proBadge = snap.IsUltra
                ? "MAX W CENIE ZSA ULTRA!"
                : zcordTier switch
                {
                    "max" => "ZCORD MAX AKTYWNE",
                    "pro" => "ZCORD PRO AKTYWNE",
                    "plus" => "ZCORD PLUS AKTYWNE",
                    _ => "Plus 7,99 / Pro 14,99 / Max 24,99 zł"
                }
        });

        var catalogPayload = new
        {
            hasPro = snap.HasZSendAnywherePro,
            zcordTier,
            zcordExpiresAt = snap.ZcordExpiresAt?.ToUniversalTime().ToString("O"),
            isUltra = snap.IsUltra,
            isMaxOrUltra = snap.IsMaxOrUltra,
            includesAllStoreAppsPro = snap.IncludesAllStoreAppsPro,
            githubRepo = snap.Settings.GitHubRepo,
            isDemoPresentation = ZsaEdition.IsDemoPresentation,
            apps = storeApps.ToArray()
        };

        RefreshTaskbarPlugins();
        _hubWindow?.PushStoreCatalogData(catalogPayload);
    }

    private async Task InstallStoreAppAsync(string appId)
    {
        var spec = ResolveStoreApp(appId);
        if (spec is null)
        {
            _hubWindow?.PushStoreInstallResult(false, appId, "Ta aplikacja pojawi się wkrótce w ZSA Store.");
            return;
        }

        var snap = _economy.GetSnapshot();
        var repo = string.IsNullOrWhiteSpace(snap.Settings.GitHubRepo)
            ? "zsa-team/ZSA-OS"
            : snap.Settings.GitHubRepo.Trim();
        var targetDir = GetStoreAppDirectory(spec.InstallFolderName);
        Directory.CreateDirectory(targetDir);

        string? errorDetail = null;
        bool installedFromGitHub = false;

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"ZSA-OS-Store/{ZsaVersionInfo.AppVersion}");

            var apiUrl = $"https://api.github.com/repos/{repo}/releases/latest";
            using var releaseResp = await http.GetAsync(apiUrl).ConfigureAwait(false);
            if (releaseResp.IsSuccessStatusCode)
            {
                var releaseJson = await releaseResp.Content.ReadAsStringAsync().ConfigureAwait(false);
                using var doc = JsonDocument.Parse(releaseJson);
                string? assetUrl = null;

                if (doc.RootElement.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
                {
                    // Prefer exact asset name match first
                    foreach (var asset in assetsEl.EnumerateArray())
                    {
                        var name = asset.TryGetProperty("name", out var nProp) ? nProp.GetString() ?? string.Empty : string.Empty;
                        if (spec.ExactZipNames.Any(exact => string.Equals(name, exact, StringComparison.OrdinalIgnoreCase)))
                        {
                            assetUrl = asset.TryGetProperty("browser_download_url", out var uProp) ? uProp.GetString() : null;
                            break;
                        }
                    }

                    // Fallback to substring .zip match
                    if (string.IsNullOrWhiteSpace(assetUrl))
                    {
                        foreach (var asset in assetsEl.EnumerateArray())
                        {
                            var name = asset.TryGetProperty("name", out var nProp) ? nProp.GetString() ?? string.Empty : string.Empty;
                            if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                                spec.ZipContainsTokens.Any(tok => name.Contains(tok, StringComparison.OrdinalIgnoreCase)))
                            {
                                assetUrl = asset.TryGetProperty("browser_download_url", out var uProp) ? uProp.GetString() : null;
                                break;
                            }
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(assetUrl))
                {
                    var tempZip = Path.Combine(Path.GetTempPath(), $"{spec.DisplayName}_Release_{Guid.NewGuid():N}.zip");
                    try
                    {
                        var zipBytes = await http.GetByteArrayAsync(assetUrl).ConfigureAwait(false);
                        await File.WriteAllBytesAsync(tempZip, zipBytes).ConfigureAwait(false);
                        ZipFile.ExtractToDirectory(tempZip, targetDir, overwriteFiles: true);
                        installedFromGitHub = FindInstalledStoreExecutable(targetDir, spec) is not null;
                    }
                    finally
                    {
                        try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                    }
                }
                else
                {
                    errorDetail = $"Brak pliku {spec.ExactZipNames[0]} w najnowszym wydaniu GitHub.";
                }
            }
            else
            {
                errorDetail = $"GitHub API zwróciło HTTP {(int)releaseResp.StatusCode}.";
            }
        }
        catch (Exception ex)
        {
            errorDetail = ex.Message;
            ZsaLogger.LogWarn("ZsaStore", $"Pobieranie {spec.DisplayName} z GitHub ({repo}) nie powiodło się — próbuję kopii lokalnej.", ex);
        }

        if (installedFromGitHub)
        {
            ZsaLogger.LogInfo("ZsaStore", $"Zainstalowano {spec.DisplayName} z GitHub ({repo}) do '{targetDir}'.");
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                _audio.Play("pass");
                _hubWindow?.PushStoreInstallResult(true, spec.CanonicalId, $"Zainstalowano {spec.DisplayName} {ZsaVersionInfo.AppVersion} z GitHub Releases.");
                PushStoreCatalog();
            });
            return;
        }

        // Offline / local dev fallback: copy from sibling build output
        var localDevDir = FindLocalDevStoreDir(spec);
        if (!string.IsNullOrWhiteSpace(localDevDir))
        {
            try
            {
                await Task.Run(() => CopyDirectoryRecursive(localDevDir, targetDir)).ConfigureAwait(false);
                if (FindInstalledStoreExecutable(targetDir, spec) is not null)
                {
                    ZsaLogger.LogInfo("ZsaStore", $"Zainstalowano {spec.DisplayName} z lokalnej paczki '{localDevDir}' do '{targetDir}'.");
                    Application.Current?.Dispatcher.BeginInvoke(() =>
                    {
                        _audio.Play("pass");
                        _hubWindow?.PushStoreInstallResult(true, spec.CanonicalId, $"Zainstalowano {spec.DisplayName} {ZsaVersionInfo.AppVersion} (lokalny pakiet offline).");
                        PushStoreCatalog();
                    });
                    return;
                }
            }
            catch (Exception ex)
            {
                errorDetail = $"Błąd lokalnej instalacji fallback: {ex.Message}";
                ZsaLogger.LogWarn("ZsaStore", $"Lokalna instalacja fallback {spec.DisplayName} nie powiodła się.", ex);
            }
        }

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _audio.Play("fail");
            _hubWindow?.PushStoreInstallResult(
                false,
                spec.CanonicalId,
                $"Nie udało się zainstalować {spec.DisplayName} ({errorDetail ?? "brak połączenia z GitHub i lokalnej paczki"}).");
            PushStoreCatalog();
        });
    }

    private void LaunchStoreApp(string appId)
    {
        var spec = ResolveStoreApp(appId);
        if (spec is null)
        {
            _hubWindow?.PushToast("Nieznana aplikacja ZSA Store.", "info");
            return;
        }

        var appDir = GetStoreAppDirectory(spec.InstallFolderName);
        var exePath = FindInstalledStoreExecutable(appDir, spec);

        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            _audio.Play("fail");
            _hubWindow?.PushStoreInstallResult(false, spec.CanonicalId, $"Aplikacja {spec.DisplayName} nie jest zainstalowana. Kliknij „Zainstaluj”.");
            PushStoreCatalog();
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(exePath)
            {
                WorkingDirectory = Path.GetDirectoryName(exePath) ?? appDir,
                UseShellExecute = true
            })?.Dispose();
            _audio.Play("coin");
            _hubWindow?.PushToast($"Uruchomiono {spec.DisplayName}.", "info");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("ZsaStore", $"Nie udało się uruchomić '{exePath}'.", ex);
            _audio.Play("fail");
            _hubWindow?.PushToast($"Błąd uruchamiania {spec.DisplayName}: {ex.Message}", "alert");
        }
    }

    private void UninstallStoreApp(string appId)
    {
        var spec = ResolveStoreApp(appId);
        if (spec is null)
        {
            _hubWindow?.PushStoreInstallResult(false, appId, "Nieznana aplikacja ZSA Store.");
            return;
        }

        var appDir = GetStoreAppDirectory(spec.InstallFolderName);
        try
        {
            if (Directory.Exists(appDir))
            {
                Directory.Delete(appDir, recursive: true);
            }

            ZsaLogger.LogInfo("ZsaStore", $"Odinstalowano {spec.DisplayName} z '{appDir}'.");
            _audio.Play("coin");
            _hubWindow?.PushStoreInstallResult(true, spec.CanonicalId, $"Odinstalowano {spec.DisplayName}.");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("ZsaStore", $"Nie udało się usunąć '{appDir}'.", ex);
            _audio.Play("fail");
            _hubWindow?.PushStoreInstallResult(false, spec.CanonicalId, $"Nie udało się odinstalować {spec.DisplayName} (zamknij aplikację przed usunięciem): {ex.Message}");
        }

        PushStoreCatalog();
    }

    private async Task FetchStoreReviewsAsync(string appId)
    {
        var spec = ResolveStoreApp(appId);
        var canonical = spec?.CanonicalId ?? "zet";

        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var viewerHash = _economy.GetSnapshot().LibrusAccountHash ?? string.Empty;
            var query = $"appId={Uri.EscapeDataString(canonical)}";
            if (!string.IsNullOrWhiteSpace(viewerHash))
            {
                query += $"&viewerHash={Uri.EscapeDataString(viewerHash)}";
            }

            using var resp = await SharedCloudHttp.GetAsync($"{baseUrl}/api/store/reviews?{query}").ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                _hubWindow?.PushStoreReviewsData(new
                {
                    ok = false,
                    appId = canonical,
                    averageRating = 0.0,
                    count = 0,
                    reviews = Array.Empty<object>()
                });
                return;
            }

            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            _hubWindow?.PushStoreReviewsData(doc.RootElement.Clone());
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("ZsaStore", $"Nie udało się pobrać opinii dla '{canonical}'.", ex);
            _hubWindow?.PushStoreReviewsData(new
            {
                ok = false,
                appId = canonical,
                averageRating = 0.0,
                count = 0,
                reviews = Array.Empty<object>()
            });
        }
    }

    private async Task PostStoreReviewAsync(string appId, int rating, string text, bool isAnonymous = false)
    {
        var spec = ResolveStoreApp(appId);
        var canonical = spec?.CanonicalId ?? "zet";
        var snap = _economy.GetSnapshot();

        if (!snap.Librus.IsConnected || string.IsNullOrWhiteSpace(snap.LibrusAccountHash))
        {
            _hubWindow?.PushStoreReviewResult(false, canonical, "Zaloguj się przez Librus w zakładce Profil, aby dodać opinię.");
            return;
        }

        string cleanText = (text ?? string.Empty).Trim();
        if (cleanText.Length < 3 || cleanText.Length > 500)
        {
            _hubWindow?.PushStoreReviewResult(false, canonical, "Treść opinii musi mieć od 3 do 500 znaków.");
            return;
        }

        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var payload = new
            {
                appId = canonical,
                librusHash = snap.LibrusAccountHash,
                authorName = string.IsNullOrWhiteSpace(snap.UserName) ? "Uczeń ZSA" : snap.UserName,
                authorClass = snap.Librus.ClassName ?? string.Empty,
                avatarDataUrl = snap.ProfileAvatarDataUrl ?? string.Empty,
                isAnonymous = isAnonymous && (snap.IsPremium || snap.IsMax || snap.IsUltra),
                rating = Math.Clamp(rating, 1, 5),
                text = cleanText
            };

            var json = JsonSerializer.Serialize(payload, ZsaJsonOptions.Default);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await SharedCloudHttp.PostAsync($"{baseUrl}/api/store/reviews", content).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                _hubWindow?.PushStoreReviewResult(false, canonical, $"Nie udało się zapisać opinii (HTTP {(int)resp.StatusCode}).");
                return;
            }

            Application.Current?.Dispatcher?.BeginInvoke(() => _audio.Play("pass"));
            _hubWindow?.PushStoreReviewResult(true, canonical, "Dziękujemy! Twoja opinia została zapisana.");
            await FetchStoreReviewsAsync(canonical).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("ZsaStore", $"Błąd publikowania opinii dla '{canonical}'.", ex);
            _hubWindow?.PushStoreReviewResult(false, canonical, $"Błąd sieci: {ex.Message}");
        }
    }

    private async Task DeleteStoreReviewAsync(string appId)
    {
        var spec = ResolveStoreApp(appId);
        var canonical = spec?.CanonicalId ?? "zet";
        var snap = _economy.GetSnapshot();

        if (!snap.Librus.IsConnected || string.IsNullOrWhiteSpace(snap.LibrusAccountHash))
        {
            _hubWindow?.PushStoreReviewResult(false, canonical, "Zaloguj się przez Librus, aby usunąć swoją opinię.");
            return;
        }

        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var json = JsonSerializer.Serialize(new
            {
                appId = canonical,
                librusHash = snap.LibrusAccountHash
            }, ZsaJsonOptions.Default);

            using var req = new HttpRequestMessage(HttpMethod.Delete, $"{baseUrl}/api/store/reviews")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            using var resp = await SharedCloudHttp.SendAsync(req).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                _hubWindow?.PushStoreReviewResult(false, canonical, $"Nie udało się usunąć opinii (HTTP {(int)resp.StatusCode}).");
                return;
            }

            Application.Current?.Dispatcher?.BeginInvoke(() => _audio.Play("coin"));
            _hubWindow?.PushStoreReviewResult(true, canonical, "Usunięto Twoją opinię.");
            await FetchStoreReviewsAsync(canonical).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("ZsaStore", $"Błąd usuwania opinii dla '{canonical}'.", ex);
            _hubWindow?.PushStoreReviewResult(false, canonical, $"Błąd sieci: {ex.Message}");
        }
    }

    private async Task SubmitBlockReportAsync(string serviceName, string category, string reason)
    {
        string cleanService = (serviceName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanService))
        {
            _hubWindow?.PushBlockReportResult(false, "Podaj nazwę serwisu lub aplikacji do zgłoszenia.");
            return;
        }

        string normCategory = (category ?? "OTHER").Trim().ToUpperInvariant() switch
        {
            "AI" => "AI",
            "GAME" or "GRA" => "GAME",
            "TORRENT" => "TORRENT",
            "BYPASS" or "OBEJSĆIE" or "OBEJŚCIE" or "OBEJSCIE" => "BYPASS",
            _ => "OTHER"
        };

        var snap = _economy.GetSnapshot();
        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var payload = new
            {
                serviceName = cleanService,
                category = normCategory,
                reason = (reason ?? string.Empty).Trim(),
                reporterStation = string.IsNullOrWhiteSpace(snap.StationDisplayName) ? Environment.MachineName : snap.StationDisplayName,
                librusHash = snap.LibrusAccountHash ?? string.Empty
            };

            var json = JsonSerializer.Serialize(payload, ZsaJsonOptions.Default);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await SharedCloudHttp.PostAsync($"{baseUrl}/api/reports/block", content).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                _hubWindow?.PushBlockReportResult(false, $"Nie udało się wysłać zgłoszenia (HTTP {(int)resp.StatusCode}).");
                return;
            }

            string? reportId = null;
            try
            {
                using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                if (doc.RootElement.TryGetProperty("reportId", out var idProp) && idProp.ValueKind == JsonValueKind.String)
                {
                    reportId = idProp.GetString();
                }
            }
            catch { }

            Application.Current?.Dispatcher?.BeginInvoke(() =>
            {
                _audio.Play("pass");
                RecordNotification("GUARDIAN", "Wysłano zgłoszenie blokady", $"Zgłoszono: {cleanService} ({normCategory}).");
            });
            _hubWindow?.PushBlockReportResult(true, $"Zgłoszenie „{cleanService}” zostało przekazane do administratora ZSA OS.", reportId);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("BlockReport", "Błąd wysyłania zgłoszenia blokady.", ex);
            _hubWindow?.PushBlockReportResult(false, $"Błąd sieci podczas wysyłania zgłoszenia: {ex.Message}");
        }
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var destFile = Path.Combine(destDir, Path.GetFileName(file));
            File.Copy(file, destFile, overwrite: true);
        }

        foreach (var subDir in Directory.GetDirectories(sourceDir))
        {
            var dirName = Path.GetFileName(subDir);
            if (string.Equals(dirName, "ref", StringComparison.OrdinalIgnoreCase)) continue;
            CopyDirectoryRecursive(subDir, Path.Combine(destDir, dirName));
        }
    }

    private void SaveAdminSettings(JsonElement payload)
    {
        var current = _economy.GetSnapshot().Settings;
        var gitHubRepo = WebViewHostHelper.GetString(payload, "gitHubRepo", current.GitHubRepo);
        var veyonKeyword = WebViewHostHelper.GetString(payload, "veyonApprovalKeyword", current.VeyonApprovalKeyword);
        var teacherWebhook = WebViewHostHelper.GetString(payload, "teacherWebhookUrl", current.TeacherWebhookUrl);

        current.GitHubRepo = string.IsNullOrWhiteSpace(gitHubRepo) ? current.GitHubRepo : gitHubRepo.Trim();
        current.VeyonApprovalKeyword = string.IsNullOrWhiteSpace(veyonKeyword) ? "ZSA-OK" : veyonKeyword.Trim();
        current.TeacherWebhookUrl = (teacherWebhook ?? string.Empty).Trim();
        current.WeakPcPerformanceMode = WebViewHostHelper.GetBool(payload, "weakPcPerformanceMode", current.WeakPcPerformanceMode);
        current.AutoOptimizeWindowsBloat = WebViewHostHelper.GetBool(payload, "autoOptimizeWindowsBloat", current.AutoOptimizeWindowsBloat);
        current.OptimizeKillOneDrive = WebViewHostHelper.GetBool(payload, "optimizeKillOneDrive", current.OptimizeKillOneDrive);
        current.AllowSystemProxyForCloud = WebViewHostHelper.GetBool(payload, "allowSystemProxyForCloud", current.AllowSystemProxyForCloud);

        _economy.UpdateSettings(current);
        _tvWallpaper?.SetWeakPcMode(IsEffectiveWeakPc(_economy.GetSnapshot()));
        BroadcastState();
        ZsaLogger.LogInfo(
            "AdminPanel",
            $"Zapisano ustawienia administratora (GitHubRepo='{current.GitHubRepo}', VeyonKeyword='{current.VeyonApprovalKeyword}', WeakPc={current.WeakPcPerformanceMode}, AutoOpt={current.AutoOptimizeWindowsBloat}, KillOneDrive={current.OptimizeKillOneDrive}, CloudProxy={current.AllowSystemProxyForCloud}).");
    }

    private void OnWindowsSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock
            or SessionSwitchReason.ConsoleDisconnect
            or SessionSwitchReason.RemoteDisconnect
            or SessionSwitchReason.SessionLogoff)
        {
            Application.Current?.Dispatcher?.BeginInvoke(() =>
                ForceAutoLogoutAllSessions($"Zdarzenie Windows: {e.Reason}"));
        }
    }

    private void OnWindowsSessionEnding(object? sender, SessionEndingEventArgs e)
    {
        ForceAutoLogoutAllSessions($"Zamykanie sesji Windows: {e.Reason}");
    }

    private void ForceAutoLogoutAllSessions(string reason)
    {
        bool changed = false;

        if (_adminBearerToken is not null || _economy.IsAdminSessionActive)
        {
            _adminBearerToken = null;
            _economy.RevokeAdminSession();
            CloseWindowSafely(() => _adminPanelWindow?.Close());
            _adminPanelWindow = null;
            changed = true;
            ZsaLogger.LogInfo("Security", $"Natychmiastowo unieważniono sesję RAM administratora ({reason}).");
        }

        if (_economy.GetSnapshot().Librus.IsConnected)
        {
            _ = SyncCloudAccountAsync(showToast: false);
            _economy.LogoutStudentSessionToGuest();
            _studentFiveMinWarned = false;
            changed = true;
            ZsaLogger.LogInfo("Security", $"Automatycznie wylogowano konto ucznia ZSA OS do trybu gościa ({reason}).");
        }

        if (changed && !_isShuttingDown)
        {
            BroadcastState();
        }
    }

    private void EnforceSessionTimeouts()
    {
        if (_isShuttingDown || _disposed) return;

        // 1. Strict 15-minute Admin RAM session hard auto-logout
        if (_adminBearerToken is not null || _economy.IsAdminSessionActive)
        {
            var adminExp = _economy.AdminSessionExpiresAt;
            if (!_economy.IsAdminSessionActive || !adminExp.HasValue || adminExp.Value <= DateTimeOffset.Now)
            {
                _adminBearerToken = null;
                _economy.RevokeAdminSession();
                CloseWindowSafely(() => _adminPanelWindow?.Close());
                _adminPanelWindow = null;
                RecordNotification("BEZPIECZEŃSTWO", "Sesja Administratora wygasła (15 min)", "Automatycznie wylogowano tryb Administratora i wyczyszczono token z pamięci RAM.");
                BroadcastState();
            }
        }

        // 2. Strict 40-minute Student account auto-logout (with 5-minute warning toast)
        var snapshot = _economy.GetSnapshot();
        if (snapshot.Librus.IsConnected)
        {
            if (_economy.IsStudentSessionExpired())
            {
                _ = LogoutStudentAccountNowAsync("Automatyczne wylogowanie konta ZSA OS po 40 minutach (ochrona komputera szkolnego).");
            }
            else if (snapshot.AccountSessionExpiresAt.HasValue && !_studentFiveMinWarned)
            {
                var remaining = snapshot.AccountSessionExpiresAt.Value - DateTimeOffset.Now;
                if (remaining <= TimeSpan.FromMinutes(5) && remaining > TimeSpan.Zero)
                {
                    _studentFiveMinWarned = true;
                    string warn = "Uwaga! Za mniej niż 5 minut nastąpi automatyczne wylogowanie konta ZSA OS (limit 40 min na stanowisku szkolnym).";
                    RecordNotification("KONTO ZSA OS", "Auto-wylogowanie za < 5 min", warn);
                    MascotSay(warn, "normal");
                    _hubWindow?.PushToast(warn, "info");
                }
            }
        }

        // 3. 10-minute Trial expiration -> open/focus HubWindow so Trial-Ended Modal is immediately visible
        if (snapshot.TrialExpiredPromptPending)
        {
            if (!_trialExpiredWindowOpened)
            {
                _trialExpiredWindowOpened = true;
                RecordNotification(
                    "ZSA PREMIUM",
                    "Okres próbny 10 min dobiegł końca",
                    "Twoje 10 minut z ZSA Premium właśnie się zakończyło. Wybierz plan w ZSA Market.");
                OpenHubTab("market");
                BroadcastState();
            }
        }
        else
        {
            _trialExpiredWindowOpened = false;
        }
    }

    private async Task HandleBuyPremiumTrialAsync()
    {
        var snap = _economy.GetSnapshot();
        if (!snap.Librus.IsConnected || string.IsNullOrWhiteSpace(snap.LibrusAccountHash))
        {
            var localRes = _economy.BuyPremium(isTrial: true);
            _audio.Play("fail");
            _hubWindow?.PushToast(localRes.Message, "alert");
            BroadcastState();
            return;
        }

        if (snap.TrialUsed)
        {
            var localRes = _economy.BuyPremium(isTrial: true);
            _audio.Play("fail");
            _hubWindow?.PushToast(localRes.Message, "alert");
            BroadcastState();
            return;
        }

        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var json = JsonSerializer.Serialize(new { librusHash = snap.LibrusAccountHash }, ZsaJsonOptions.Default);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await SharedCloudHttp.PostAsync($"{baseUrl}/api/account/trial", content).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (resp.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                string serverErr = "Jednorazowy okres próbny ZSA Premium (10 min) został już wykorzystany na tym koncie.";
                try
                {
                    using var errDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                    if (errDoc.RootElement.TryGetProperty("error", out var errProp) && errProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(errProp.GetString()))
                    {
                        serverErr = errProp.GetString()!;
                    }
                }
                catch { }

                Application.Current?.Dispatcher?.BeginInvoke(() =>
                {
                    _economy.MarkTrialUsedFromCloud(true);
                    _audio.Play("fail");
                    _hubWindow?.PushToast(serverErr, "alert");
                    BroadcastState();
                });
                return;
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("CloudTrial", $"Nie udało się zweryfikować /api/account/trial online — używam lokalnej weryfikacji: {ex.Message}");
        }

        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            if (_isShuttingDown) return;
            var res = _economy.BuyPremium(isTrial: true);
            if (res.Success)
            {
                _audio.Play("pass");
                SyncServicesAfterPlanChange();
                _news.PushLiveEvent(NewsBank.CreateLiveEventNews(
                    "ZSA PREMIUM",
                    $"TRIAL VIP: {_economy.GetSnapshot().UserName} testuje ZSA Premium Gold przez 10 minut!"));
                RecordNotification(
                    "MARKET",
                    "Aktywowano Trial ZSA Premium (10 min)",
                    "Reklamy zostały wyłączone na 10 minut. Okres próbny można wykorzystać raz na konto.");
                MascotSay("Aktywowano jednorazowy okres próbny ZSA Premium (10 min)!", "happy");
            }
            else
            {
                _audio.Play("fail");
                _hubWindow?.PushToast(res.Message, "alert");
            }
            BroadcastState();
        });
    }

    private string GetCloudServerBaseUrl()
    {
        var url = _economy.GetSnapshot().Settings.BillingServerUrl;
        return string.IsNullOrWhiteSpace(url)
            ? "https://zsa-os-billing-v8.zsa-os.workers.dev"
            : url.Trim().TrimEnd('/');
    }

    private async Task LogoutStudentAccountNowAsync(string? reasonMessage = null)
    {
        await SyncCloudAccountAsync(showToast: false).ConfigureAwait(false);
        Application.Current?.Dispatcher?.BeginInvoke(() =>
        {
            _economy.LogoutStudentSessionToGuest();
            _studentFiveMinWarned = false;
            var msg = reasonMessage ?? "Wylogowano konto ZSA OS. Stanowisko wróciło do trybu gościa.";
            RecordNotification("KONTO ZSA OS", "Wylogowano konto", msg);
            MascotSay(msg, "normal");
            _hubWindow?.PushToast(msg, "info");
            BroadcastState();
        });
    }

    private async Task SyncCloudAccountAsync(bool showToast)
    {
        var snap = _economy.GetSnapshot();
        if (!snap.Librus.IsConnected || string.IsNullOrWhiteSpace(snap.LibrusAccountHash))
        {
            if (showToast)
            {
                _hubWindow?.PushProfileSyncResult(false, "Najpierw połącz konto z Librus Synergia.");
            }
            return;
        }

        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var payload = new
            {
                librusHash = snap.LibrusAccountHash,
                deviceId = Environment.MachineName,
                deviceName = Environment.MachineName,
                nickname = snap.UserName,
                userName = snap.UserName,
                className = snap.Librus.ClassName,
                coins = snap.Coins,
                points = snap.Points,
                ownedMerch = snap.OwnedMerch,
                ownedGames = snap.OwnedGames,
                plan = snap.Subscription.PlanId,
                avatarDataUrl = snap.ProfileAvatarDataUrl ?? string.Empty
            };

            var json = JsonSerializer.Serialize(payload, ZsaJsonOptions.Default);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await SharedCloudHttp.PostAsync($"{baseUrl}/api/account/sync", content).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                if (showToast)
                {
                    _hubWindow?.PushProfileSyncResult(false, $"Synchronizacja Cloud nie powiodła się (HTTP {(int)resp.StatusCode}).");
                }
                return;
            }

            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            var root = doc.RootElement;

            string? serverAvatar = root.TryGetProperty("avatarDataUrl", out var avProp) && avProp.ValueKind == JsonValueKind.String
                ? avProp.GetString()
                : null;
            bool? server2Fa = root.TryGetProperty("twoFactorEnabled", out var tfaProp) && (tfaProp.ValueKind == JsonValueKind.True || tfaProp.ValueKind == JsonValueKind.False)
                ? tfaProp.GetBoolean()
                : null;
            string? serverNickname = root.TryGetProperty("nickname", out var nickProp) && nickProp.ValueKind == JsonValueKind.String
                ? nickProp.GetString()
                : null;
            bool? serverTrialUsed = root.TryGetProperty("trialUsed", out var trialUsedProp) && (trialUsedProp.ValueKind == JsonValueKind.True || trialUsedProp.ValueKind == JsonValueKind.False)
                ? trialUsedProp.GetBoolean()
                : null;
            DateTimeOffset? serverTrialExpiresAt = null;
            if (root.TryGetProperty("trialExpiresAt", out var trialExpProp))
            {
                if (trialExpProp.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(trialExpProp.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedExp))
                {
                    serverTrialExpiresAt = parsedExp;
                }
                else if (trialExpProp.ValueKind == JsonValueKind.Number && trialExpProp.TryGetInt64(out var expMs) && expMs > 0)
                {
                    serverTrialExpiresAt = DateTimeOffset.FromUnixTimeMilliseconds(expMs);
                }
            }

            string? serverZcordTier = root.TryGetProperty("zcordTier", out var zcTierProp) && zcTierProp.ValueKind == JsonValueKind.String
                ? zcTierProp.GetString()
                : null;
            DateTimeOffset? serverZcordExpiresAt = null;
            if (root.TryGetProperty("zcordExpiresAt", out var zcExpProp))
            {
                if (zcExpProp.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(zcExpProp.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedZcExp))
                {
                    serverZcordExpiresAt = parsedZcExp;
                }
                else if (zcExpProp.ValueKind == JsonValueKind.Number && zcExpProp.TryGetInt64(out var zcExpMs) && zcExpMs > 0)
                {
                    serverZcordExpiresAt = DateTimeOffset.FromUnixTimeMilliseconds(zcExpMs);
                }
            }

            Application.Current?.Dispatcher?.BeginInvoke(() =>
            {
                if (!string.IsNullOrWhiteSpace(serverAvatar) && string.IsNullOrWhiteSpace(_economy.GetSnapshot().ProfileAvatarDataUrl))
                {
                    _economy.SetProfileAvatar(serverAvatar);
                }

                if (server2Fa.HasValue)
                {
                    _economy.SetAccountTwoFactorEnabled(server2Fa.Value);
                }

                _economy.ApplyCloudAccountSync(
                    nickname: serverNickname,
                    trialUsed: serverTrialUsed,
                    trialExpiresAt: serverTrialExpiresAt,
                    zcordTier: serverZcordTier,
                    zcordExpiresAt: serverZcordExpiresAt);

                BroadcastState();
                if (showToast)
                {
                    _hubWindow?.PushProfileSyncResult(true, "Zsynchronizowano Konto ZSA OS (ZSA Synchronizacja).");
                }
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("CloudAccount", $"Synchronizacja /api/account/sync nie powiodła się: {ex.Message}");
            if (showToast)
            {
                _hubWindow?.PushProfileSyncResult(false, $"Błąd sieci podczas synchronizacji: {ex.Message}");
            }
        }
    }

    private async Task SaveProfileAvatarToCloudAsync(string? avatarDataUrl)
    {
        var snap = _economy.GetSnapshot();
        if (!snap.Librus.IsConnected || string.IsNullOrWhiteSpace(snap.LibrusAccountHash)) return;

        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var json = JsonSerializer.Serialize(new
            {
                librusHash = snap.LibrusAccountHash,
                avatarDataUrl = avatarDataUrl ?? string.Empty
            }, ZsaJsonOptions.Default);

            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var _ = await SharedCloudHttp.PostAsync($"{baseUrl}/api/account/avatar", content).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("CloudAccount", $"Nie udało się wysłać awatara do chmury: {ex.Message}");
        }
    }

    private async Task UnlinkDeviceInCloudAsync(string deviceId)
    {
        var snap = _economy.GetSnapshot();
        if (!snap.Librus.IsConnected || string.IsNullOrWhiteSpace(snap.LibrusAccountHash)) return;

        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var json = JsonSerializer.Serialize(new
            {
                librusHash = snap.LibrusAccountHash,
                deviceId
            }, ZsaJsonOptions.Default);

            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var _ = await SharedCloudHttp.PostAsync($"{baseUrl}/api/account/unlink-device", content).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("CloudAccount", $"Nie udało się odłączyć urządzenia w chmurze: {ex.Message}");
        }
    }

    private async Task HandleProfile2FaSetupAsync()
    {
        var snap = _economy.GetSnapshot();
        if (!snap.Librus.IsConnected || string.IsNullOrWhiteSpace(snap.LibrusAccountHash))
        {
            _hubWindow?.PushProfile2FaSetupResult(false, null, null, null, "Zaloguj się przez Librus, aby skonfigurować 2FA.");
            return;
        }

        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var json = JsonSerializer.Serialize(new
            {
                librusHash = snap.LibrusAccountHash,
                accountLabel = string.IsNullOrWhiteSpace(snap.UserName) ? "UczenZSA" : snap.UserName
            }, ZsaJsonOptions.Default);

            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await SharedCloudHttp.PostAsync($"{baseUrl}/api/account/2fa/setup", content).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            var root = doc.RootElement;

            if (!resp.IsSuccessStatusCode)
            {
                string err = root.TryGetProperty("error", out var errP) && errP.ValueKind == JsonValueKind.String
                    ? errP.GetString() ?? "Błąd konfiguracji 2FA."
                    : $"Błąd serwera 2FA (HTTP {(int)resp.StatusCode}).";
                _hubWindow?.PushProfile2FaSetupResult(false, null, null, null, err);
                return;
            }

            string otpAuthUri = string.Empty;
            if (root.TryGetProperty("otpAuthUri", out var uProp) && uProp.ValueKind == JsonValueKind.String)
            {
                otpAuthUri = uProp.GetString() ?? string.Empty;
            }
            if (string.IsNullOrWhiteSpace(otpAuthUri) &&
                root.TryGetProperty("otpauthUrl", out var uAltProp) &&
                uAltProp.ValueKind == JsonValueKind.String)
            {
                otpAuthUri = uAltProp.GetString() ?? string.Empty;
            }
            string secret = root.TryGetProperty("secret", out var sProp) && sProp.ValueKind == JsonValueKind.String
                ? sProp.GetString() ?? string.Empty
                : string.Empty;

            var recovery = new List<string>();
            if (root.TryGetProperty("recoveryCodes", out var rcProp) && rcProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in rcProp.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                    {
                        recovery.Add(item.GetString()!);
                    }
                }
            }

            _hubWindow?.PushProfile2FaSetupResult(
                true,
                otpAuthUri,
                secret,
                recovery,
                "Zeskanuj kod QR w Google Authenticator i wpisz 6-cyfrowy kod potwierdzający.");
        }
        catch (Exception ex)
        {
            _hubWindow?.PushProfile2FaSetupResult(false, null, null, null, $"Błąd połączenia 2FA: {ex.Message}");
        }
    }

    private async Task HandleProfile2FaActionAsync(string action, string code)
    {
        var snap = _economy.GetSnapshot();
        if (!snap.Librus.IsConnected || string.IsNullOrWhiteSpace(snap.LibrusAccountHash))
        {
            _hubWindow?.PushProfile2FaResult(false, snap.AccountTwoFactorEnabled, "Brak aktywnego konta Librus.");
            return;
        }

        try
        {
            var baseUrl = GetCloudServerBaseUrl();
            var json = JsonSerializer.Serialize(new
            {
                librusHash = snap.LibrusAccountHash,
                code
            }, ZsaJsonOptions.Default);

            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await SharedCloudHttp.PostAsync($"{baseUrl}/api/account/2fa/{action}", content).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            var root = doc.RootElement;

            if (!resp.IsSuccessStatusCode)
            {
                string err = root.TryGetProperty("error", out var errP) && errP.ValueKind == JsonValueKind.String
                    ? errP.GetString() ?? "Nieprawidłowy kod 2FA."
                    : $"Błąd 2FA (HTTP {(int)resp.StatusCode}).";
                _hubWindow?.PushProfile2FaResult(false, snap.AccountTwoFactorEnabled, err);
                return;
            }

            bool nowEnabled = action switch
            {
                "confirm" => true,
                "disable" => false,
                _ => snap.AccountTwoFactorEnabled
            };

            string okMsg = action switch
            {
                "confirm" => "Włączono uwierzytelnianie dwuskładnikowe 2FA (Google Authenticator)!",
                "disable" => "Wyłączono 2FA na Twoim koncie ZSA OS.",
                _ => "Kod 2FA został poprawnie zweryfikowany."
            };

            Application.Current?.Dispatcher?.BeginInvoke(() =>
            {
                if (action is "confirm" or "disable")
                {
                    _economy.SetAccountTwoFactorEnabled(nowEnabled);
                    BroadcastState();
                }
                _hubWindow?.PushProfile2FaResult(true, nowEnabled, okMsg);
            });
        }
        catch (Exception ex)
        {
            _hubWindow?.PushProfile2FaResult(false, snap.AccountTwoFactorEnabled, $"Błąd sieci 2FA: {ex.Message}");
        }
    }

    private async Task CheckAndApplyOtaUpdateAsync(bool manualTrigger, bool isBootCheck = false)
    {
        if (_otaInFlight || _isShuttingDown || _disposed) return;
        _otaInFlight = true;

        void PushBootStatus(string stage, string message, int percent = -1)
        {
            if (!isBootCheck) return;
            _activeExamWindow?.PushBootOtaStatus(stage, message, percent);
        }

        try
        {
            PushBootStatus("checking", "Sprawdzanie aktualizacji ZSA OS...", -1);

            var settings = _economy.GetSnapshot().Settings;
            var info = await _otaService.CheckForUpdateAsync(settings.GitHubRepo, ZsaVersionInfo.AppVersion).ConfigureAwait(false);

            if (!info.UpdateAvailable)
            {
                if (string.IsNullOrWhiteSpace(info.ErrorMessage))
                {
                    PushBootStatus("up_to_date", $"System aktualny ({ZsaVersionInfo.AppVersion})", 100);
                }
                else
                {
                    PushBootStatus("offline", $"Pominięto sprawdzanie aktualizacji ({ZsaVersionInfo.AppVersion}) — tryb offline.", 100);
                }

                if (manualTrigger)
                {
                    string msg = string.IsNullOrWhiteSpace(info.ErrorMessage)
                        ? $"Posiadasz najnowszą wersję ZSA OS {ZsaVersionInfo.AppVersion}."
                        : info.ErrorMessage;
                    _adminPanelWindow?.PushToast(msg, !string.IsNullOrWhiteSpace(info.ErrorMessage));
                    _hubWindow?.PushToast(msg, "info");
                }
                return;
            }

            string targetVersion = string.IsNullOrWhiteSpace(info.LatestVersion)
                ? "nowa wersja"
                : info.LatestVersion.Trim().TrimStart('v', 'V');

            PushBootStatus("downloading", $"Wykryto aktualizację ZSA OS {targetVersion} — pobieranie (0%)...", 0);

            if (manualTrigger)
            {
                _adminPanelWindow?.PushToast($"Znaleziono ZSA OS {targetVersion}! Pobieranie i weryfikacja SHA-256...", false);
            }
            else if (_desktopRevealed)
            {
                _hubWindow?.PushToast($"Wykryto aktualizację ZSA OS {targetVersion} — pobieranie w tle...", "info");
            }

            var otaDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZSA_OS",
                "ota");

            int lastBootReportedPct = -1;
            int lastToastMilestone = 0;
            var downloadProgress = new Progress<int>(pct =>
            {
                int clamped = Math.Clamp(pct, 0, 100);
                if (isBootCheck && clamped != lastBootReportedPct)
                {
                    lastBootReportedPct = clamped;
                    PushBootStatus(
                        "downloading",
                        $"Wykryto aktualizację ZSA OS {targetVersion} — pobieranie ({clamped}%)...",
                        clamped);
                }

                if (manualTrigger && clamped >= lastToastMilestone + 25 && clamped < 100)
                {
                    lastToastMilestone = (clamped / 25) * 25;
                    _adminPanelWindow?.PushToast($"Pobieranie ZSA OS {targetVersion}: {clamped}%...", false);
                }
            });

            var download = await _otaService.DownloadAndVerifyAsync(info, otaDir, downloadProgress).ConfigureAwait(false);
            if (!download.Success)
            {
                ZsaLogger.LogWarn("OTA", $"Nie udało się pobrać aktualizacji OTA {targetVersion}: {download.Message}");
                PushBootStatus("error", $"Błąd pobierania aktualizacji: {download.Message}", 100);
                if (manualTrigger)
                {
                    _adminPanelWindow?.PushToast(download.Message, true);
                }
                return;
            }

            ZsaLogger.LogInfo("OTA", $"Pobrano i zweryfikowano OTA {targetVersion} ({download.FilePath}, shaVerified={download.Sha256Verified}).");

            var changelog = new PendingUpdateChangelog
            {
                Version = targetVersion,
                Title = string.IsNullOrWhiteSpace(info.ReleaseName) ? $"Aktualizacja OTA ZSA OS {targetVersion}" : info.ReleaseName,
                Highlights = string.IsNullOrWhiteSpace(info.ReleaseNotes)
                    ? new List<string> { "Zainstalowano nową zweryfikowaną wersję z GitHub Releases (SHA-256 OK)." }
                    : info.ReleaseNotes.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(5).ToList()
            };

            Application.Current?.Dispatcher?.BeginInvoke(async () =>
            {
                if (_isShuttingDown) return;

                _economy.SetPendingUpdateChangelog(changelog);

                // Boot-time OTA update during Boot Splash (before exam questions start):
                // install & restart seamlessly without interrupting the exam or rebooting Windows!
                if (isBootCheck && !_desktopRevealed && _activeExamWindow is { IsBootSplashActive: true })
                {
                    _activeExamWindow.PushBootOtaStatus(
                        "installing",
                        $"Aktualizacja ZSA OS {targetVersion} zweryfikowana (SHA-256 OK) — instalowanie i ponowne uruchomienie...",
                        100);
                    await Task.Delay(1200);
                    if (!_isShuttingDown)
                    {
                        LaunchDetachedSelfUpdater(download.FilePath, skipBootExamOnRelaunch: false);
                    }
                    return;
                }

                // Runtime / desktop-unlocked OTA update: 15-second clean ZSA OS restart countdown (no Windows reboot!)
                _activeUpdateCountdownWindow?.ForceClose();
                _activeUpdateCountdownWindow = new UpdateCountdownWindow(
                    changelog: changelog,
                    realWindowsReboot: false,
                    onCountdownCompleted: () => LaunchDetachedSelfUpdater(download.FilePath, skipBootExamOnRelaunch: _desktopRevealed),
                    onPlaySound: sound => _audio.Play(sound),
                    onEmergencyExit: OpenAdminPanelWindow);
                _activeUpdateCountdownWindow.Closed += (_, _) => _activeUpdateCountdownWindow = null;
                _activeUpdateCountdownWindow.Show();
                WebViewHostHelper.ForceBringToFront(_activeUpdateCountdownWindow);
            });
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("OTA", "Nieoczekiwany błąd procesu aktualizacji OTA.", ex);
            PushBootStatus("error", $"Pominięto aktualizację OTA: {ex.Message}", 100);
            if (manualTrigger)
            {
                _adminPanelWindow?.PushToast($"Błąd OTA: {ex.Message}", true);
            }
        }
        finally
        {
            _otaInFlight = false;
        }
    }

    private void LaunchDetachedSelfUpdater(string zipFilePath, bool skipBootExamOnRelaunch)
    {
        try
        {
            var targetDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
            var currentProcessPath = Environment.ProcessPath;
            var exePath = (!string.IsNullOrWhiteSpace(currentProcessPath) &&
                           File.Exists(currentProcessPath) &&
                           string.Equals(Path.GetExtension(currentProcessPath), ".exe", StringComparison.OrdinalIgnoreCase) &&
                           !string.Equals(Path.GetFileName(currentProcessPath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
                ? currentProcessPath
                : Path.Combine(targetDir, "ZSA_OS.exe");

            var parentPid = Environment.ProcessId;
            var otaDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZSA_OS",
                "ota");
            Directory.CreateDirectory(otaDir);

            var scriptPath = Path.Combine(otaDir, "apply_ota_update.ps1");
            var escapedZip = zipFilePath.Replace("'", "''");
            var escapedTarget = targetDir.Replace("'", "''");
            var escapedOtaDir = otaDir.Replace("'", "''");
            var escapedExePath = exePath.Replace("'", "''");
            var skipBootFlag = skipBootExamOnRelaunch ? "$true" : "$false";

            var script = $$"""
                $ErrorActionPreference = 'Stop'
                $parentPid = {{parentPid}}
                $zipPath = '{{escapedZip}}'
                $targetDir = '{{escapedTarget}}'
                $otaDir = '{{escapedOtaDir}}'
                $exePath = '{{escapedExePath}}'
                $skipBootExam = {{skipBootFlag}}
                $stagingDir = Join-Path $otaDir 'staging'
                $logPath = Join-Path $otaDir 'ota_error.log'

                try {
                    # 1. Wait up to 20s for parent ZSA_OS process to exit cleanly
                    for ($i = 0; $i -lt 40; $i++) {
                        $proc = Get-Process -Id $parentPid -ErrorAction SilentlyContinue
                        if (-not $proc) { break }
                        Start-Sleep -Milliseconds 500
                    }

                    $stillAlive = Get-Process -Id $parentPid -ErrorAction SilentlyContinue
                    if ($stillAlive) {
                        Stop-Process -Id $parentPid -Force -ErrorAction SilentlyContinue
                    }

                    # Stop any remaining ZSA_OS processes running inside $targetDir so no DLL/WebView2 lock blocks overwrite
                    $normalizedTarget = [System.IO.Path]::GetFullPath($targetDir).TrimEnd('\') + '\'
                    Get-Process -Name 'ZSA_OS' -ErrorAction SilentlyContinue | ForEach-Object {
                        try {
                            $pPath = $_.Path
                            if ($pPath -and $pPath.StartsWith($normalizedTarget, [System.StringComparison]::OrdinalIgnoreCase)) {
                                Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
                            }
                        } catch { }
                    }
                    Start-Sleep -Milliseconds 500

                    # 2. Extract zip to clean staging folder
                    if (Test-Path -LiteralPath $stagingDir) {
                        Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
                    }
                    New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null
                    Expand-Archive -LiteralPath $zipPath -DestinationPath $stagingDir -Force

                    # Support both flat ZIP layout and single top-level wrapper folder
                    $sourceRoot = $stagingDir
                    $topItems = @(Get-ChildItem -LiteralPath $stagingDir -Force)
                    if ($topItems.Count -eq 1 -and $topItems[0].PSIsContainer -and -not (Test-Path -LiteralPath (Join-Path $stagingDir 'ZSA_OS.exe'))) {
                        if (Test-Path -LiteralPath (Join-Path $topItems[0].FullName 'ZSA_OS.exe')) {
                            $sourceRoot = $topItems[0].FullName
                        }
                    }

                    # 3. Copy all staged files into $targetDir with a 5-attempt retry loop (never touch user state.json)
                    $sourcePrefix = [System.IO.Path]::GetFullPath($sourceRoot).TrimEnd('\') + '\'
                    $allFiles = [System.IO.Directory]::GetFiles($sourceRoot, '*', [System.IO.SearchOption]::AllDirectories)
                    $copied = $false
                    $lastErr = $null

                    for ($attempt = 1; $attempt -le 5; $attempt++) {
                        try {
                            foreach ($srcFile in $allFiles) {
                                $fullSrc = [System.IO.Path]::GetFullPath($srcFile)
                                $relPath = $fullSrc.Substring($sourcePrefix.Length)
                                if ($relPath -ieq 'state.json') { continue }

                                $destFile = Join-Path $targetDir $relPath
                                $destParent = [System.IO.Path]::GetDirectoryName($destFile)
                                if ($destParent -and -not (Test-Path -LiteralPath $destParent)) {
                                    [System.IO.Directory]::CreateDirectory($destParent) | Out-Null
                                }
                                [System.IO.File]::Copy($fullSrc, $destFile, $true)
                            }
                            $copied = $true
                            break
                        } catch {
                            $lastErr = $_
                            Start-Sleep -Milliseconds 1000
                        }
                    }

                    if (-not $copied -and $lastErr) {
                        throw $lastErr
                    }

                    # 4. Clean up staging folder and zip package
                    try {
                        if (Test-Path -LiteralPath $stagingDir) {
                            Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
                        }
                        if (Test-Path -LiteralPath $zipPath) {
                            Remove-Item -LiteralPath $zipPath -Force -ErrorAction SilentlyContinue
                        }
                    } catch { }
                } catch {
                    try {
                        $stamp = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
                        Add-Content -LiteralPath $logPath -Value "[$stamp] OTA apply failed: $($_.ToString())"
                    } catch { }
                } finally {
                    # 5. Immediately relaunch updated ZSA_OS.exe in its real working directory
                    if (Test-Path -LiteralPath $exePath) {
                        if ($skipBootExam) {
                            Start-Process -FilePath $exePath -ArgumentList '--skip-boot-exam' -WorkingDirectory $targetDir
                        } else {
                            Start-Process -FilePath $exePath -WorkingDirectory $targetDir
                        }
                    }
                }
                """;

            File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            Process.Start(new ProcessStartInfo("powershell.exe")
            {
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });

            ZsaLogger.LogInfo("OTA", $"Uruchomiono detached self-updater '{scriptPath}' (targetDir='{targetDir}', pid={parentPid}, skipBootExam={skipBootExamOnRelaunch}).");
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("OTA", "Nie udało się uruchomić detached skryptu aktualizacji OTA.", ex);
        }

        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(ExitShellGracefully);
        }
        else
        {
            ExitShellGracefully();
        }
    }

    private static void CloseWindowSafely(Action closeAction)
    {
        try
        {
            closeAction();
        }
        catch
        {
            // Ignore shutdown window disposal errors
        }
    }
}
