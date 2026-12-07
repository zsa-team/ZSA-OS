using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public sealed record NotificationViewItem(
    string Id,
    string Category,
    string Title,
    string Body,
    string FormattedTime);

public partial class TrayFlyoutWindow : Window
{
    private static readonly CultureInfo PolishCulture = new("pl-PL");
    private static readonly SolidColorBrush AmberBrush = new(Color.FromRgb(0xD9, 0x77, 0x06));
    private static readonly SolidColorBrush AmberBgBrush = new(Color.FromRgb(0xFE, 0xF3, 0xC7));

    private Brush AccentBrush => (Brush)FindResource("IndeksBlue");
    private Brush ActiveSurfaceBrush => (Brush)FindResource("IndeksTint");
    private Brush Room603BgBrush => (Brush)FindResource("IndeksTint");
    private Brush Room603BorderBrush => (Brush)FindResource("IndeksBlue");
    private Brush Room603TextBrush => (Brush)FindResource("IndeksInk");
    private Brush BaseSurfaceBrush => (Brush)FindResource("IndeksPaper");
    private Brush SheetSurfaceBrush => (Brush)FindResource("IndeksSheet");
    private Brush HairlineBrush => (Brush)FindResource("IndeksRule");
    private Brush ToggleOffBrush => (Brush)FindResource("IndeksMuted");
    private Brush TextPrimaryBrush => (Brush)FindResource("IndeksInk");
    private Brush TextSecondaryBrush => (Brush)FindResource("IndeksMuted");
    private Brush TextMutedBrush => (Brush)FindResource("IndeksMuted");
    private Brush RoomBadgeBgBrush => (Brush)FindResource("IndeksSheet");
    private Brush AccentTextBrush => (Brush)FindResource("IndeksAccentText");

    private Brush SprawdzianBgBrush => (Brush)FindResource("IndeksTint");
    private Brush SprawdzianFgBrush => (Brush)FindResource("IndeksInk");
    private Brush KartkowkaBgBrush => (Brush)FindResource("IndeksTint");
    private Brush KartkowkaFgBrush => (Brush)FindResource("IndeksInk");
    private Brush ZadanieBgBrush => (Brush)FindResource("IndeksTint");
    private Brush ZadanieFgBrush => (Brush)FindResource("IndeksInk");

    private readonly Action _onToggleSound;
    private readonly Action _onToggleGuardian;
    private readonly Action _onOpenAllSettings;
    private readonly Action _onClearNotifications;
    private readonly Action _onNotificationsViewed;
    private readonly Action? _onToggleDesktopPcInfo;
    private readonly Action? _onRequestGuardianTeacherAccess;
    private readonly Func<bool>? _isAdminSession;
    private readonly Action<string>? _onPlaySound;
    private readonly Action<string, string, string>? _onRecordNotification;
    private readonly Action? _onToggleWeakPcMode;
    private readonly SystemHardwareService _hardware;
    private readonly DispatcherTimer _liveTimer;
    private readonly DispatcherTimer _brightnessDebounceTimer;
    private int _pendingBrightnessValue = -1;

    private NetworkMonitorService? _networkMonitor;
    private NetworkStatusSnapshot? _latestNetworkSnapshot;
    private ZsaStateSnapshot? _latestSnapshot;

    private string _activeMode = "network";
    private bool _suppressSliderEvents;
    private bool _suppressAutoClose;
    private bool _netActionBusy;
    private bool _isMasterMuted;
    private bool _brightnessProbed;
    private int _animGen;
    private bool _isHiding;
    private volatile bool _isClosed;
    private volatile bool _isFlyoutVisible;

    private int _renderedCalendarDay = -1;
    private int _renderedCalendarMonth = -1;
    private int _lastActiveLessonNumber = -2;
    private DayOfWeek _lastRenderedDayOfWeek = (DayOfWeek)(-1);
    private string _lastScheduleSignature = string.Empty;

    public string ActiveMode => _activeMode;
    public DateTime LastHiddenUtc { get; private set; } = DateTime.MinValue;
    public bool IsHiding => _isHiding;

    public TrayFlyoutWindow(
        Action onToggleSound,
        Action<string>? onChangeWallpaperMode = null,
        Action? onToggleTvVisibility = null,
        Action? onToggleGuardian = null,
        Action? onOpenAllSettings = null,
        Action? onClearNotifications = null,
        Action? onNotificationsViewed = null,
        NetworkMonitorService? networkMonitor = null,
        SystemHardwareService? hardwareService = null,
        Action? onToggleDesktopPcInfo = null,
        Action? onRequestGuardianTeacherAccess = null,
        Func<bool>? isAdminSession = null,
        Action<string>? onPlaySound = null,
        Action<string, string, string>? onRecordNotification = null,
        Action? onToggleWeakPcMode = null)
    {
        InitializeComponent();

        _onToggleSound = onToggleSound;
        _ = onChangeWallpaperMode; // Legacy param kept for constructor compatibility (ZSA 24 TV removed from Quick Settings)
        _ = onToggleTvVisibility;
        _onToggleGuardian = onToggleGuardian ?? (() => { });
        _onOpenAllSettings = onOpenAllSettings ?? (() => { });
        _onClearNotifications = onClearNotifications ?? (() => { });
        _onNotificationsViewed = onNotificationsViewed ?? (() => { });
        _onToggleDesktopPcInfo = onToggleDesktopPcInfo;
        _onRequestGuardianTeacherAccess = onRequestGuardianTeacherAccess;
        _isAdminSession = isAdminSession;
        _onPlaySound = onPlaySound;
        _onRecordNotification = onRecordNotification;
        _onToggleWeakPcMode = onToggleWeakPcMode;
        _hardware = hardwareService ?? new SystemHardwareService();

        if (networkMonitor is not null)
        {
            AttachNetworkMonitor(networkMonitor);
        }

        _liveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _brightnessDebounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(120)
        };
        _brightnessDebounceTimer.Tick += (_, _) =>
        {
            _brightnessDebounceTimer.Stop();
            int target = _pendingBrightnessValue;
            if (target >= 0)
            {
                _pendingBrightnessValue = -1;
                _ = _hardware.SetBrightnessAsync(target);
            }
        };
        _liveTimer.Tick += (_, _) =>
        {
            if (!IsVisible) return;
            if (string.Equals(_activeMode, "calendar", StringComparison.OrdinalIgnoreCase))
            {
                RefreshCalendarAndBells();
            }
            else if (string.Equals(_activeMode, "quick", StringComparison.OrdinalIgnoreCase) && _latestSnapshot is not null)
            {
                UpdateGuardianCardVisual(_latestSnapshot);
            }
        };

        SizeChanged += (_, _) =>
        {
            if (IsVisible)
            {
                if (_activeMode == "network" && _latestNetworkSnapshot is not null)
                {
                    RenderNetworkSparkline(_latestNetworkSnapshot);
                }
                PositionBottomRight();
            }
        };

        Deactivated += (_, _) =>
        {
            if (_suppressAutoClose) return;
            HideAnimated();
        };

        Closed += (_, _) =>
        {
            _isClosed = true;
            _isFlyoutVisible = false;
            _animGen++;
            _liveTimer.Stop();
            _brightnessDebounceTimer.Stop();
            if (_networkMonitor is not null)
            {
                _networkMonitor.StatusChanged -= OnNetworkStatusChanged;
                _networkMonitor.SetFlyoutVisible(false);
            }
        };

        var now = DateTime.Now;
        BuildCalendarGrid(now);
        BuildBellScheduleList(now.DayOfWeek, -1);
        BuildTerminarzList();
    }

    public void AttachNetworkMonitor(NetworkMonitorService monitor)
    {
        if (_networkMonitor is not null)
        {
            _networkMonitor.StatusChanged -= OnNetworkStatusChanged;
        }

        _networkMonitor = monitor;
        _latestNetworkSnapshot = monitor.LatestSnapshot;
        _networkMonitor.StatusChanged += OnNetworkStatusChanged;
        RenderNetworkSnapshot(_latestNetworkSnapshot);
    }

    public void ShowMode(
        string mode,
        ZsaStateSnapshot snapshot,
        IReadOnlyList<NotificationEntry> notifications,
        bool isTvVisible = false)
    {
        _ = isTvVisible;
        _latestSnapshot = snapshot;

        SetActiveMode(mode, animate: false);
        UpdateState(snapshot, isTvVisible);
        UpdateNotifications(notifications);

        if (_activeMode == "network")
        {
            _networkMonitor?.SetFlyoutVisible(true);
            if (_networkMonitor is not null)
            {
                _latestNetworkSnapshot = _networkMonitor.LatestSnapshot;
                RenderNetworkSnapshot(_latestNetworkSnapshot);
            }
            _liveTimer.Stop();
        }
        else if (_activeMode == "calendar")
        {
            _networkMonitor?.SetFlyoutVisible(false);
            RefreshCalendarAndBells(forceRebuild: true);
            _liveTimer.Start();
        }
        else if (_activeMode == "notifications")
        {
            _networkMonitor?.SetFlyoutVisible(false);
            _liveTimer.Stop();
            _onNotificationsViewed();
        }
        else
        {
            _networkMonitor?.SetFlyoutVisible(false);
            RefreshHardwareControls();
            _liveTimer.Start();
        }

        UpdateLayout();
        PositionBottomRight();

        bool wasHiding = _isHiding;
        _isHiding = false;
        _animGen++;
        BeginAnimation(OpacityProperty, null);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
        Opacity = 1;
        FlyoutSlideTransform.Y = 0;

        if (!IsVisible || wasHiding)
        {
            if (!IsVisible)
            {
                Show();
            }
            PlayShowAnimation();
        }
        else
        {
            PositionBottomRight();
        }

        _isFlyoutVisible = true;
        Activate();
        if (_activeMode == "network" && _latestNetworkSnapshot is not null)
        {
            RenderNetworkSparkline(_latestNetworkSnapshot);
        }
    }

    public void UpdateState(ZsaStateSnapshot snapshot, bool isTvVisible = false)
    {
        _ = isTvVisible;
        ZsaOs.Indeks.IndeksPalette.Apply(this, snapshot.ActiveTheme, snapshot.IsPremium);
        _latestSnapshot = snapshot;
        var settings = snapshot.Settings;

        // Dźwięki ZSA toggle (rectangular switch inside Audio & Brightness)
        ApplyRectangularSwitch(SwitchSoundTrack, SwitchSoundX, settings.SoundEnabled, animate: IsVisible);
        TxtQuickSoundSub.Text = settings.SoundEnabled
            ? "Efekty dźwiękowe interfejsu włączone"
            : "Dźwięki ZSA OS są wyciszone";

        // Informacje o PC na pulpicie toggle
        ApplyRectangularSwitch(SwitchPcInfoTrack, SwitchPcInfoX, settings.ShowDesktopPcInfo, animate: IsVisible);
        TxtQuickPcInfoSub.Text = settings.ShowDesktopPcInfo
            ? "Widżet informacji o komputerze widoczny na pulpicie"
            : "Widżet informacji o komputerze ukryty";

        // Tryb Wydajności (Słabe PC) toggle
        ApplyRectangularSwitch(SwitchWeakPcTrack, SwitchWeakPcX, settings.WeakPcPerformanceMode, animate: IsVisible);
        TxtQuickWeakPcSub.Text = settings.WeakPcPerformanceMode
            ? "Aktywny • Ograniczone animacje i oszczędzanie RAM"
            : "Wyłączony • Pełne animacje interfejsu Indeks";

        // ZSA Guardian card (locked with Indeks padlock unless Admin 2FA or Teacher 40-min access)
        UpdateGuardianCardVisual(snapshot);

        if (_activeMode == "calendar" && IsVisible)
        {
            RefreshCalendarAndBells(forceRebuild: true);
        }
        else if (_activeMode == "network" && _latestNetworkSnapshot is not null)
        {
            RenderNetworkSnapshot(_latestNetworkSnapshot);
        }
    }

    private void UpdateGuardianCardVisual(ZsaStateSnapshot snapshot)
    {
        bool isAdmin = snapshot.IsAdminSessionActive || (_isAdminSession?.Invoke() == true);
        int teacherSec = Math.Max(0, snapshot.TeacherExemptionRemainingSec);
        bool hasTeacherAccess = teacherSec > 0;
        bool isUnlocked = isAdmin || hasTeacherAccess;

        GuardianLockBadge.Visibility = isUnlocked ? Visibility.Collapsed : Visibility.Visible;
        SwitchGuardianTrack.Visibility = isUnlocked ? Visibility.Visible : Visibility.Collapsed;

        if (!isUnlocked)
        {
            TxtQuickGuardianSub.Text = "Zablokowane • Poproś nauczyciela o dostęp (40 min)";
            QuickGuardianIcon.Data = (Geometry)FindResource("IconLock");
        }
        else if (isAdmin)
        {
            QuickGuardianIcon.Data = (Geometry)FindResource("IconShield");
            ApplyRectangularSwitch(SwitchGuardianTrack, SwitchGuardianX, snapshot.Settings.GuardianEnabled, animate: IsVisible);
            TxtQuickGuardianSub.Text = snapshot.Settings.GuardianEnabled
                ? "Sesja Admin 2FA • Ochrona Guardian aktywna"
                : "Sesja Admin 2FA • Ochrona Guardian wstrzymana";
        }
        else
        {
            int minsLeft = Math.Max(1, (int)Math.Ceiling(teacherSec / 60.0));
            QuickGuardianIcon.Data = (Geometry)FindResource("IconUnlock");
            ApplyRectangularSwitch(SwitchGuardianTrack, SwitchGuardianX, snapshot.Settings.GuardianEnabled, animate: IsVisible);
            TxtQuickGuardianSub.Text = $"Dostęp nauczyciela: {minsLeft} min • kliknij, aby przełączyć";
        }
    }

    public void UpdateNotifications(IReadOnlyList<NotificationEntry> notifications)
    {
        var list = notifications
            .Select(n => new NotificationViewItem(
                n.Id,
                string.IsNullOrWhiteSpace(n.Category) ? "SYSTEM" : n.Category.ToUpperInvariant(),
                n.Title,
                n.Body,
                n.Timestamp.ToLocalTime().ToString("HH:mm")))
            .ToList();

        NotificationsItems.ItemsSource = list;
        bool isEmpty = list.Count == 0;
        EmptyNotificationsState.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        BtnClearNotifications.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
        TxtNotificationsCount.Text = isEmpty
            ? "Brak aktywnych powiadomień"
            : list.Count == 1
                ? "1 zapisane zdarzenie"
                : $"{list.Count} zapisanych zdarzeń";
    }

    private static int GetTabIndex(string mode) => mode switch
    {
        "network" => 0,
        "calendar" => 1,
        "notifications" => 2,
        "quick" => 3,
        _ => 0
    };

    private void SetActiveMode(string rawMode, bool animate)
    {
        string prevMode = _activeMode;
        int prevIdx = GetTabIndex(prevMode);

        _activeMode = (rawMode ?? "network").Trim().ToLowerInvariant() switch
        {
            "network" or "net" or "wifi" => "network",
            "calendar" => "calendar",
            "notifications" => "notifications",
            "quick" or "settings" => "quick",
            _ => "network"
        };

        int nextIdx = GetTabIndex(_activeMode);

        NetworkPanel.Visibility = _activeMode == "network" ? Visibility.Visible : Visibility.Collapsed;
        CalendarPanel.Visibility = _activeMode == "calendar" ? Visibility.Visible : Visibility.Collapsed;
        NotificationsPanel.Visibility = _activeMode == "notifications" ? Visibility.Visible : Visibility.Collapsed;
        QuickSettingsPanel.Visibility = _activeMode == "quick" ? Visibility.Visible : Visibility.Collapsed;
        DevicesSubViewPanel.Visibility = Visibility.Collapsed;

        ApplyModeTabHighlight(BtnTabNetwork, _activeMode == "network");
        ApplyModeTabHighlight(BtnTabCalendar, _activeMode == "calendar");
        ApplyModeTabHighlight(BtnTabNotifications, _activeMode == "notifications");
        ApplyModeTabHighlight(BtnTabQuick, _activeMode == "quick");

        // Clean Polish titles — ZERO version numbers!
        switch (_activeMode)
        {
            case "network":
                TxtFlyoutTitle.Text = "Sieć i Internet";
                HeaderIcon.Data = (Geometry)FindResource("IconActivity");
                break;
            case "calendar":
                TxtFlyoutTitle.Text = "Kalendarz";
                HeaderIcon.Data = (Geometry)FindResource("IconCalendar");
                break;
            case "notifications":
                TxtFlyoutTitle.Text = "Powiadomienia";
                HeaderIcon.Data = (Geometry)FindResource("IconBell");
                break;
            default:
                TxtFlyoutTitle.Text = "Szybkie Ustawienia";
                HeaderIcon.Data = (Geometry)FindResource("IconSliders");
                break;
        }

        if (animate && prevIdx != nextIdx)
        {
            PlayViewTransitionAnimation(fromRight: nextIdx > prevIdx);
        }
    }

    private void PlayViewTransitionAnimation(bool fromRight)
    {
        ViewStage.BeginAnimation(OpacityProperty, null);
        ViewStageTransform.BeginAnimation(TranslateTransform.XProperty, null);
        if (!ZsaOs.Indeks.WindowMotion.Enabled)
        {
            ViewStage.Opacity = 1;
            ViewStageTransform.X = 0;
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var slide = new DoubleAnimation(fromRight ? 22 : -22, 0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = ease
        };
        var fade = new DoubleAnimation(0.25, 1.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = ease
        };

        ViewStageTransform.BeginAnimation(TranslateTransform.XProperty, slide);
        ViewStage.BeginAnimation(OpacityProperty, fade);
    }

    private void PositionBottomRight()
    {
        UpdateLayout();
        var wa = SystemParameters.WorkArea;
        double safeBottom = Math.Min(wa.Bottom, SystemParameters.PrimaryScreenHeight - 48.0);
        double actualH = ActualHeight > 20 ? ActualHeight : 480;
        Left = Math.Max(wa.Left + 8, Math.Min(wa.Right, SystemParameters.PrimaryScreenWidth) - Width - 10);
        Top = Math.Max(wa.Top + 8, safeBottom - actualH - 12);
        Topmost = true;
    }

    public void HideAnimated()
    {
        if (_isClosed || !IsVisible || _isHiding) return;
        _isFlyoutVisible = false;
        LastHiddenUtc = DateTime.UtcNow;
        _liveTimer.Stop();
        _networkMonitor?.SetFlyoutVisible(false);

        int gen = ++_animGen;
        if (!ZsaOs.Indeks.WindowMotion.Enabled)
        {
            BeginAnimation(OpacityProperty, null);
            FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
            Opacity = 1;
            FlyoutSlideTransform.Y = 0;
            Hide();
            return;
        }

        _isHiding = true;
        BeginAnimation(OpacityProperty, null);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);

        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var duration = TimeSpan.FromMilliseconds(130);
        var fadeOut = new DoubleAnimation(Opacity, 0, duration) { EasingFunction = ease };
        var slideDown = new DoubleAnimation(FlyoutSlideTransform.Y, 10, duration) { EasingFunction = ease };

        fadeOut.Completed += (_, _) =>
        {
            if (_isClosed || gen != _animGen) return;
            _isHiding = false;
            BeginAnimation(OpacityProperty, null);
            FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
            Opacity = 1;
            FlyoutSlideTransform.Y = 0;
            Hide();
        };

        BeginAnimation(OpacityProperty, fadeOut);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, slideDown);
    }

    private void PlayShowAnimation()
    {
        _isHiding = false;
        _animGen++;
        BeginAnimation(OpacityProperty, null);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, null);
        Opacity = 1;
        FlyoutSlideTransform.Y = 0;
        if (!ZsaOs.Indeks.WindowMotion.Enabled) return;

        var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(190);

        var fade = new DoubleAnimation(0, 1, duration) { EasingFunction = ease };
        var slide = new DoubleAnimation(12, 0, duration) { EasingFunction = ease };

        BeginAnimation(OpacityProperty, fade);
        FlyoutSlideTransform.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    // -------------------------------------------------------------------------
    // TAB 1: NETWORK TELEMETRY & WI-FI
    // -------------------------------------------------------------------------

    private void OnNetworkStatusChanged(NetworkStatusSnapshot snapshot)
    {
        _latestNetworkSnapshot = snapshot;
        if (_isClosed || !_isFlyoutVisible || _activeMode != "network" || Dispatcher.HasShutdownStarted) return;

        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed || !IsVisible || _activeMode != "network") return;
            RenderNetworkSnapshot(snapshot);
        });
    }

    private void RenderNetworkSnapshot(NetworkStatusSnapshot snap)
    {
        switch (snap.State)
        {
            case "Ethernet":
            case "WiFi":
            case "Vpn":
                TxtNetStatusBadge.Text = snap.State == "Vpn" ? "VPN ONLINE" : "ONLINE";
                TxtNetStatusBadge.Foreground = AccentBrush;
                NetStatusPill.Background = ActiveSurfaceBrush;
                NetStatusPill.BorderBrush = AccentBrush;
                NetActiveAccentBar.Background = AccentBrush;
                break;

            case "Connecting":
                TxtNetStatusBadge.Text = "ŁĄCZENIE...";
                TxtNetStatusBadge.Foreground = AccentBrush;
                NetStatusPill.Background = ActiveSurfaceBrush;
                NetStatusPill.BorderBrush = AccentBrush;
                NetActiveAccentBar.Background = AccentBrush;
                break;

            case "Limited":
                TxtNetStatusBadge.Text = "OGRANICZONA";
                TxtNetStatusBadge.Foreground = AmberBrush;
                NetStatusPill.Background = AmberBgBrush;
                NetStatusPill.BorderBrush = AmberBrush;
                NetActiveAccentBar.Background = AmberBrush;
                break;

            default:
                TxtNetStatusBadge.Text = "OFFLINE";
                TxtNetStatusBadge.Foreground = TextMutedBrush;
                NetStatusPill.Background = BaseSurfaceBrush;
                NetStatusPill.BorderBrush = HairlineBrush;
                NetActiveAccentBar.Background = TextMutedBrush;
                break;
        }

        string ispText = string.IsNullOrWhiteSpace(snap.IspName) ? "—" : snap.IspName;
        TxtNetIspInline.Text = $"ISP: {ispText}";
        TxtNetIspInline.ToolTip = $"Dostawca internetu (ISP): {ispText}";

        TxtNetActiveTitle.Text = snap.State switch
        {
            "WiFi" => string.IsNullOrWhiteSpace(snap.Ssid) ? "Wi-Fi" : $"Wi-Fi • {snap.Ssid}",
            "Ethernet" => "Ethernet (Połączenie kablowe)",
            "Vpn" => string.IsNullOrWhiteSpace(snap.InterfaceName) ? "Tunel VPN" : $"VPN • {snap.InterfaceName}",
            "Connecting" => string.IsNullOrWhiteSpace(snap.Ssid) ? "Łączenie z siecią..." : $"Łączenie • {snap.Ssid}",
            "Limited" => $"{snap.ConnectionType} • Brak dostępu do Internetu",
            _ => "Brak połączenia z siecią"
        };

        if (snap.State == "Vpn" && !string.IsNullOrWhiteSpace(snap.UnderlyingConnection))
        {
            TxtNetActiveSubtitle.Text = $"Łącze bazowe: {snap.UnderlyingConnection}";
        }
        else if (string.IsNullOrWhiteSpace(snap.InterfaceName))
        {
            TxtNetActiveSubtitle.Text = "Sprawdź kabel sieciowy lub kartę Wi-Fi";
        }
        else if (snap.State == "Ethernet" && !string.IsNullOrWhiteSpace(snap.Ssid))
        {
            TxtNetActiveSubtitle.Text = $"{snap.InterfaceName} • {snap.Ssid}";
        }
        else
        {
            TxtNetActiveSubtitle.Text = snap.InterfaceName;
        }

        bool canDisconnectWifi = snap.HasWifiAdapter &&
                                 (snap.State == "WiFi" || (snap.State == "Limited" && snap.ConnectionType == "Wi-Fi"));
        BtnNetDisconnectWifi.Visibility = canDisconnectWifi ? Visibility.Visible : Visibility.Collapsed;

        TxtNetMetricSignal.Text = snap.State == "Offline" ? "0%" : snap.State == "Ethernet" ? "100%" : $"{snap.SignalPercent}%";
        TxtNetMetricPing.Text = snap.PingMs >= 0 ? $"{snap.PingMs} ms" : "—";
        TxtNetMetricLink.Text = NetworkMonitorService.FormatLinkSpeed(snap.LinkSpeedMbps);
        TxtNetMetricBand.Text = snap.State switch
        {
            "WiFi" => string.IsNullOrWhiteSpace(snap.WifiBand) ? "Wi-Fi" : snap.WifiBand,
            "Ethernet" => "RJ-45",
            "Vpn" => "Tunel",
            "Connecting" => "Skany",
            "Limited" => "LAN",
            _ => "Brak"
        };

        TxtNetLiveDown.Text = $"↓ {NetworkMonitorService.FormatSpeed(snap.DownloadKbps)}";
        TxtNetLiveUp.Text = $"↑ {NetworkMonitorService.FormatSpeed(snap.UploadKbps)}";
        RenderNetworkSparkline(snap);

        TxtNetIpv4.Text = string.IsNullOrWhiteSpace(snap.Ipv4Address) ? "—" : snap.Ipv4Address;
        TxtNetGateway.Text = string.IsNullOrWhiteSpace(snap.Gateway) ? "—" : snap.Gateway;
        TxtNetDns.Text = string.IsNullOrWhiteSpace(snap.DnsServer) ? "—" : snap.DnsServer;

        BuildWifiList(snap);
    }

    private void RenderNetworkSparkline(NetworkStatusSnapshot snap)
    {
        double w = NetSparklineCanvas.ActualWidth > 40 ? NetSparklineCanvas.ActualWidth : 340;
        double h = NetSparklineCanvas.ActualHeight > 20 ? NetSparklineCanvas.ActualHeight : 54;

        NetGridTop.X2 = NetGridMid.X2 = NetGridBot.X2 = w;
        NetGridTop.Y1 = NetGridTop.Y2 = h * 0.25;
        NetGridMid.Y1 = NetGridMid.Y2 = h * 0.50;
        NetGridBot.Y1 = NetGridBot.Y2 = h * 0.75;

        var down = snap.DownHistory;
        var up = snap.UpHistory;
        int count = Math.Max(down.Count, up.Count);
        if (count < 2)
        {
            NetDownLine.Points.Clear();
            NetUpLine.Points.Clear();
            NetDownArea.Points.Clear();
            return;
        }

        double peak = 64.0;
        for (int i = 0; i < down.Count; i++) if (down[i] > peak) peak = down[i];
        for (int i = 0; i < up.Count; i++) if (up[i] > peak) peak = up[i];
        double maxScale = peak * 1.18;
        TxtNetGraphScale.Text = $"• skala {NetworkMonitorService.FormatSpeed(maxScale)}";

        var downPts = new PointCollection(count);
        var upPts = new PointCollection(count);
        var areaPts = new PointCollection(count + 2);

        double padTop = 4;
        double padBot = 3;
        double usableH = Math.Max(10, h - padTop - padBot);

        areaPts.Add(new Point(0, h));
        for (int i = 0; i < count; i++)
        {
            double x = (i / (double)(count - 1)) * w;
            double dv = i < down.Count ? down[i] : 0;
            double uv = i < up.Count ? up[i] : 0;
            double dy = padTop + usableH * (1.0 - Math.Clamp(dv / maxScale, 0, 1));
            double uy = padTop + usableH * (1.0 - Math.Clamp(uv / maxScale, 0, 1));
            downPts.Add(new Point(x, dy));
            upPts.Add(new Point(x, uy));
            areaPts.Add(new Point(x, dy));
        }
        areaPts.Add(new Point(w, h));

        NetDownLine.Points = downPts;
        NetUpLine.Points = upPts;
        NetDownArea.Points = areaPts;
    }

    private void BuildWifiList(NetworkStatusSnapshot snap)
    {
        NetWifiListPanel.Children.Clear();
        if (!snap.HasWifiAdapter)
        {
            NetWifiSection.Visibility = Visibility.Collapsed;
            return;
        }

        NetWifiSection.Visibility = Visibility.Visible;
        var nets = snap.NearbyWifiNetworks;
        TxtNetWifiCount.Text = nets.Count == 1 ? "1 sieć" : $"{nets.Count} sieci";

        if (nets.Count == 0)
        {
            NetWifiListPanel.Children.Add(new TextBlock
            {
                Text = "Brak wykrytych sieci Wi-Fi — kliknij Odśwież.",
                Foreground = TextMutedBrush,
                FontSize = 10.2,
                Padding = new Thickness(6, 5, 6, 5)
            });
            return;
        }

        foreach (var net in nets)
        {
            var row = new Border
            {
                Background = net.IsConnected ? ActiveSurfaceBrush : BaseSurfaceBrush,
                BorderBrush = net.IsConnected ? AccentBrush : HairlineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(7, 5, 7, 5),
                Margin = new Thickness(1, 1.5, 1, 1.5)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            infoStack.Children.Add(new TextBlock
            {
                Text = net.Ssid,
                Foreground = TextPrimaryBrush,
                FontSize = 11,
                FontWeight = net.IsConnected ? FontWeights.Bold : FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            var metaParts = new List<string> { $"{net.SignalPercent}%", net.Authentication };
            if (!string.IsNullOrWhiteSpace(net.Band)) metaParts.Add(net.Band);
            infoStack.Children.Add(new TextBlock
            {
                Text = string.Join(" • ", metaParts),
                Foreground = TextMutedBrush,
                FontSize = 9.5
            });
            Grid.SetColumn(infoStack, 0);

            var actionBtn = new Button
            {
                Content = net.IsConnected ? "Rozłącz" : "Połącz",
                Style = (Style)FindResource(net.IsConnected ? "IndeksSmallButton" : "IndeksPrimarySmallButton"),
                Tag = net.Ssid,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            actionBtn.Click += net.IsConnected ? OnNetDisconnectWifiClick : OnNetConnectWifiItemClick;
            Grid.SetColumn(actionBtn, 1);

            grid.Children.Add(infoStack);
            grid.Children.Add(actionBtn);
            row.Child = grid;
            NetWifiListPanel.Children.Add(row);
        }
    }

    private async void OnNetRefreshClick(object sender, RoutedEventArgs e)
    {
        if (_networkMonitor is null || _netActionBusy) return;
        _netActionBusy = true;
        BtnNetRefresh.IsEnabled = false;
        try
        {
            var snap = await _networkMonitor.RefreshNowAsync(scanNearbyWifi: true);
            if (_isClosed) return;
            _latestNetworkSnapshot = snap;
            RenderNetworkSnapshot(snap);
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowNetDiagText($"Błąd odświeżania sieci: {ex.Message}");
        }
        finally
        {
            if (!_isClosed) BtnNetRefresh.IsEnabled = true;
            _netActionBusy = false;
        }
    }

    private async void OnNetConnectWifiItemClick(object sender, RoutedEventArgs e)
    {
        if (_networkMonitor is null || _netActionBusy || sender is not Button btn || btn.Tag is not string ssid) return;
        _netActionBusy = true;
        _suppressAutoClose = true;
        try
        {
            var (ok, msg) = await _networkMonitor.ConnectWifiAsync(ssid);
            if (_isClosed) return;
            ShowNetDiagText(msg);
            _onPlaySound?.Invoke(ok ? "notify" : "error");
            _onRecordNotification?.Invoke("SIEĆ", ok ? "Połączono z Wi-Fi" : "Błąd Wi-Fi", msg);
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowNetDiagText($"Błąd połączenia Wi-Fi: {ex.Message}");
        }
        finally
        {
            _suppressAutoClose = false;
            _netActionBusy = false;
        }
    }

    private async void OnNetDisconnectWifiClick(object sender, RoutedEventArgs e)
    {
        if (_networkMonitor is null || _netActionBusy) return;
        _netActionBusy = true;
        try
        {
            var (_, msg) = await _networkMonitor.DisconnectWifiAsync();
            if (!_isClosed) ShowNetDiagText(msg);
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowNetDiagText($"Błąd rozłączania Wi-Fi: {ex.Message}");
        }
        finally
        {
            _netActionBusy = false;
        }
    }

    private async void OnNetDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        if (_networkMonitor is null || _netActionBusy) return;
        _netActionBusy = true;
        BtnNetDiag.IsEnabled = false;
        ShowNetDiagText("Uruchamianie diagnostyki połączenia...");
        try
        {
            var res = await _networkMonitor.RunDiagnosticsAsync();
            if (!_isClosed) ShowNetDiagText($"{res.Summary}\n{string.Join("\n", res.Steps)}");
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowNetDiagText($"Błąd diagnostyki sieci: {ex.Message}");
        }
        finally
        {
            if (!_isClosed) BtnNetDiag.IsEnabled = true;
            _netActionBusy = false;
        }
    }

    private async void OnNetFlushDnsClick(object sender, RoutedEventArgs e)
    {
        if (_networkMonitor is null || _netActionBusy) return;
        _netActionBusy = true;
        BtnNetFlushDns.IsEnabled = false;
        try
        {
            var (_, msg) = await _networkMonitor.FlushDnsAsync();
            if (!_isClosed) ShowNetDiagText(msg);
        }
        catch (Exception ex)
        {
            if (!_isClosed) ShowNetDiagText($"Błąd czyszczenia DNS: {ex.Message}");
        }
        finally
        {
            if (!_isClosed) BtnNetFlushDns.IsEnabled = true;
            _netActionBusy = false;
        }
    }

    private void ShowNetDiagText(string text)
    {
        TxtNetDiagOutput.Text = text;
        NetDiagBox.Visibility = Visibility.Visible;
        PositionBottomRight();
    }

    // -------------------------------------------------------------------------
    // TAB 4: HARDWARE CONTROLS & BLUETOOTH SUB-VIEW
    // -------------------------------------------------------------------------

    private void RefreshHardwareControls()
    {
        _suppressSliderEvents = true;
        try
        {
            var (vol, muted, avail) = _hardware.GetMasterVolume();
            _isMasterMuted = muted;
            MasterVolumeSlider.IsEnabled = avail;
            BtnMasterMute.IsEnabled = avail;
            MasterVolumeSlider.Value = vol;
            TxtMasterVolumeVal.Text = muted ? "0%" : $"{vol}%";
            MasterVolumeIcon.Data = (Geometry)FindResource(muted || vol == 0 ? "IconVolumeOff" : "IconVolumeOn");
        }
        finally
        {
            _suppressSliderEvents = false;
        }

        if (!_brightnessProbed)
        {
            _brightnessProbed = true;
            _ = ProbeBrightnessAsync();
        }
    }

    private async Task ProbeBrightnessAsync()
    {
        try
        {
            var status = await _hardware.GetBrightnessAsync();
            if (_isClosed || Dispatcher.HasShutdownStarted) return;

            await Dispatcher.InvokeAsync(() =>
            {
                if (_isClosed) return;
                if (!status.IsSupported)
                {
                    BrightnessRow.Visibility = Visibility.Collapsed;
                    return;
                }

                _suppressSliderEvents = true;
                try
                {
                    BrightnessRow.Visibility = Visibility.Visible;
                    BrightnessSlider.Value = status.LevelPercent;
                    TxtBrightnessVal.Text = $"{status.LevelPercent}%";
                }
                finally
                {
                    _suppressSliderEvents = false;
                }
                PositionBottomRight();
            });
        }
        catch
        {
            // Non-fatal: WMI brightness unavailable or window shutting down
        }
    }

    private void OnMasterVolumeSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSliderEvents) return;
        int val = Math.Clamp((int)Math.Round(e.NewValue), 0, 100);
        TxtMasterVolumeVal.Text = $"{val}%";
        _isMasterMuted = val == 0;
        MasterVolumeIcon.Data = (Geometry)FindResource(val == 0 ? "IconVolumeOff" : "IconVolumeOn");
        _hardware.SetMasterVolume(val);
    }

    private void OnMasterMuteClick(object sender, RoutedEventArgs e)
    {
        _isMasterMuted = !_isMasterMuted;
        _hardware.SetMasterMute(_isMasterMuted);
        int vol = (int)Math.Round(MasterVolumeSlider.Value);
        TxtMasterVolumeVal.Text = _isMasterMuted ? "0%" : $"{vol}%";
        MasterVolumeIcon.Data = (Geometry)FindResource(_isMasterMuted || vol == 0 ? "IconVolumeOff" : "IconVolumeOn");
    }

    private void OnBrightnessSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSliderEvents) return;
        int val = Math.Clamp((int)Math.Round(e.NewValue), 0, 100);
        TxtBrightnessVal.Text = $"{val}%";
        _pendingBrightnessValue = val;
        _brightnessDebounceTimer.Stop();
        _brightnessDebounceTimer.Start();
    }

    private void OnOpenDevicesSubViewClick(object sender, RoutedEventArgs e)
    {
        QuickSettingsPanel.Visibility = Visibility.Collapsed;
        DevicesSubViewPanel.Visibility = Visibility.Visible;
        TxtFlyoutTitle.Text = "Urządzenia i Bluetooth";
        HeaderIcon.Data = (Geometry)FindResource("IconPlugins");
        PopulateDevicesSubView();
        PlayViewTransitionAnimation(fromRight: true);
        PositionBottomRight();
    }

    private void OnBackFromDevicesSubViewClick(object sender, RoutedEventArgs e)
    {
        DevicesSubViewPanel.Visibility = Visibility.Collapsed;
        QuickSettingsPanel.Visibility = Visibility.Visible;
        TxtFlyoutTitle.Text = "Szybkie Ustawienia";
        HeaderIcon.Data = (Geometry)FindResource("IconSliders");
        PlayViewTransitionAnimation(fromRight: false);
        PositionBottomRight();
    }

    private void OnRefreshDevicesClick(object sender, RoutedEventArgs e) => PopulateDevicesSubView();

    private void PopulateDevicesSubView()
    {
        BluetoothDevicesListPanel.Children.Clear();
        AudioDevicesListPanel.Children.Clear();

        var btDevices = _hardware.GetPairedBluetoothDevices();
        if (btDevices.Count == 0)
        {
            BluetoothDevicesListPanel.Children.Add(new TextBlock
            {
                Text = "Brak sparowanych urządzeń Bluetooth.",
                Foreground = TextMutedBrush,
                FontSize = 10.4,
                Padding = new Thickness(6, 6, 6, 6)
            });
        }
        else
        {
            foreach (var dev in btDevices)
            {
                BluetoothDevicesListPanel.Children.Add(BuildDeviceRow(dev.Name, dev.Address, dev.StatusLabel, highlight: false));
            }
        }

        var audioDevices = _hardware.GetAudioOutputDevices();
        if (audioDevices.Count == 0)
        {
            AudioDevicesListPanel.Children.Add(new TextBlock
            {
                Text = "Brak aktywnych wyjść audio.",
                Foreground = TextMutedBrush,
                FontSize = 10.4,
                Padding = new Thickness(6, 6, 6, 6)
            });
        }
        else
        {
            foreach (var dev in audioDevices)
            {
                AudioDevicesListPanel.Children.Add(BuildDeviceRow(dev.Name, dev.IsDefault ? "Domyślne wyjście audio" : "Aktywne urządzenie", dev.IsDefault ? "AKTYWNE" : "GOTOWE", highlight: dev.IsDefault));
            }
        }

        TxtQuickDevicesSub.Text = $"Bluetooth: {btDevices.Count} • Audio: {audioDevices.Count}";
    }

    private Border BuildDeviceRow(string title, string subtitle, string badge, bool highlight)
    {
        var row = new Border
        {
            Background = highlight ? ActiveSurfaceBrush : BaseSurfaceBrush,
            BorderBrush = highlight ? AccentBrush : HairlineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(7, 5, 7, 5),
            Margin = new Thickness(1, 1.5, 1, 1.5)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = title,
            Foreground = TextPrimaryBrush,
            FontSize = 10.8,
            FontWeight = highlight ? FontWeights.Bold : FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        stack.Children.Add(new TextBlock
        {
            Text = subtitle,
            Foreground = TextMutedBrush,
            FontSize = 9.4,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        Grid.SetColumn(stack, 0);

        var pill = new Border
        {
            Background = highlight ? AccentBrush : SheetSurfaceBrush,
            BorderBrush = highlight ? AccentBrush : HairlineBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(5, 1, 5, 1),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = badge,
                Foreground = highlight ? AccentTextBrush : TextSecondaryBrush,
                FontSize = 8.8,
                FontWeight = FontWeights.Bold
            }
        };
        Grid.SetColumn(pill, 1);

        grid.Children.Add(stack);
        grid.Children.Add(pill);
        row.Child = grid;
        return row;
    }

    private void OnOpenWindowsBluetoothSettingsClick(object sender, RoutedEventArgs e)
    {
        SystemHardwareService.OpenBluetoothSettings();
    }

    private void OnOpenWindowsSoundSettingsClick(object sender, RoutedEventArgs e)
    {
        SystemHardwareService.OpenSoundSettings();
    }

    // -------------------------------------------------------------------------
    // TAB 2: CALENDAR & BELLS
    // -------------------------------------------------------------------------

    private void RefreshCalendarAndBells(bool forceRebuild = false)
    {
        var now = DateTime.Now;
        if (now.Day != _renderedCalendarDay || now.Month != _renderedCalendarMonth)
        {
            BuildCalendarGrid(now);
        }

        string monthTitle = now.ToString("MMMM yyyy", PolishCulture);
        TxtMonthYear.Text = char.ToUpper(monthTitle[0], PolishCulture) + monthTitle[1..];
        string dayHeader = now.ToString("dddd, dd.MM", PolishCulture);
        TxtTodayFull.Text = char.ToUpper(dayHeader[0], PolishCulture) + dayHeader[1..];

        bool isLinked = _latestSnapshot?.Librus?.IsConnected == true &&
                        _latestSnapshot.WeeklySchedule is { Count: > 0 };

        int activeLessonNumber = -1;
        if (!isLinked)
        {
            TxtBellCountdown.Text = "Klasa nieprzypisana — zaloguj się przez Librus";
        }
        else
        {
            var status = SchoolScheduleData.GetCurrentStatus(
                now,
                _latestSnapshot!.WeeklySchedule,
                _latestSnapshot.Librus.ClassName);
            TxtBellCountdown.Text = FreeAiClient.StripEmojis(status.BannerText);
            activeLessonNumber = status.CurrentLesson?.LessonNumber ?? -1;
        }

        string sig = $"{isLinked}|{_latestSnapshot?.Librus?.ClassName}|{_latestSnapshot?.Terminarz?.Count ?? 0}";
        if (forceRebuild ||
            activeLessonNumber != _lastActiveLessonNumber ||
            now.DayOfWeek != _lastRenderedDayOfWeek ||
            !string.Equals(sig, _lastScheduleSignature, StringComparison.Ordinal))
        {
            _lastScheduleSignature = sig;
            BuildBellScheduleList(now.DayOfWeek, activeLessonNumber);
            BuildTerminarzList();
        }
    }

    private void BuildCalendarGrid(DateTime now)
    {
        _renderedCalendarDay = now.Day;
        _renderedCalendarMonth = now.Month;
        CalendarDaysGrid.Children.Clear();

        var firstDayOfMonth = new DateTime(now.Year, now.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(now.Year, now.Month);
        int startOffset = ((int)firstDayOfMonth.DayOfWeek + 6) % 7;

        var prevMonth = firstDayOfMonth.AddMonths(-1);
        int daysInPrevMonth = DateTime.DaysInMonth(prevMonth.Year, prevMonth.Month);

        for (int i = 0; i < startOffset; i++)
        {
            CalendarDaysGrid.Children.Add(CreateDayCell(daysInPrevMonth - startOffset + 1 + i, false, false));
        }
        for (int d = 1; d <= daysInMonth; d++)
        {
            CalendarDaysGrid.Children.Add(CreateDayCell(d, true, d == now.Day));
        }
        int totalCells = startOffset + daysInMonth;
        int trailing = (7 - (totalCells % 7)) % 7;
        for (int d = 1; d <= trailing; d++)
        {
            CalendarDaysGrid.Children.Add(CreateDayCell(d, false, false));
        }
    }

    private Border CreateDayCell(int dayNumber, bool isCurrentMonth, bool isToday)
    {
        return new Border
        {
            Height = 24,
            Margin = new Thickness(1.5),
            CornerRadius = new CornerRadius(0),
            Background = isToday ? AccentBrush : Brushes.Transparent,
            Child = new TextBlock
            {
                Text = dayNumber.ToString(CultureInfo.InvariantCulture),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 11,
                FontWeight = isToday ? FontWeights.Bold : FontWeights.Medium,
                Foreground = isToday ? AccentTextBrush : isCurrentMonth ? TextPrimaryBrush : TextMutedBrush
            }
        };
    }

    private void BuildBellScheduleList(DayOfWeek dayOfWeek, int activeLessonNumber)
    {
        _lastActiveLessonNumber = activeLessonNumber;
        _lastRenderedDayOfWeek = dayOfWeek;
        BellSchedulePanel.Children.Clear();

        bool isLinked = _latestSnapshot?.Librus?.IsConnected == true &&
                        _latestSnapshot.WeeklySchedule is { Count: > 0 };

        if (!isLinked)
        {
            TxtScheduleHeader.Text = "PLAN LEKCJI • NIEPRZYPISANA KLASA";
            BellSchedulePanel.Children.Add(new Border
            {
                Background = ActiveSurfaceBrush,
                BorderBrush = HairlineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(2),
                Child = new TextBlock
                {
                    Text = "Klasa nieprzypisana — otwórz Librus Synergia lub Plan Lekcji w ZSA Hub, aby podpiąć swój plan zajęć.",
                    Foreground = TextSecondaryBrush,
                    FontSize = 10.6,
                    TextWrapping = TextWrapping.Wrap
                }
            });
            return;
        }

        var bellSlots = SchoolScheduleData.GetBellSlots();
        var dayKey = SchoolScheduleData.GetDayKey(dayOfWeek);
        var dayDto = _latestSnapshot!.WeeklySchedule.FirstOrDefault(d =>
            d.DayOfWeek == dayOfWeek || string.Equals(d.DayKey, dayKey, StringComparison.OrdinalIgnoreCase));

        var dayLessons = (dayDto?.Lessons ?? new List<ScheduleLessonEntry>())
            .GroupBy(l => l.LessonNumber)
            .ToDictionary(g => g.Key, g => g.First());

        string classUpper = string.IsNullOrWhiteSpace(_latestSnapshot.Librus.ClassName)
            ? "TWOJA KLASA"
            : _latestSnapshot.Librus.ClassName.Trim().ToUpperInvariant();

        bool isWeekend = dayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        TxtScheduleHeader.Text = isWeekend
            ? $"DZWONKI ZSA OS ({classUpper} • WEEKEND)"
            : $"PLAN {classUpper} • DZIŚ ({dayLessons.Count} LEKCJI)";

        foreach (var slot in bellSlots)
        {
            dayLessons.TryGetValue(slot.Number, out var lesson);
            bool isActive = slot.Number == activeLessonNumber;
            bool isRoom603 = lesson is not null && (lesson.IsSubstitution || lesson.Room?.Contains("603", StringComparison.OrdinalIgnoreCase) == true);

            var rowBorder = new Border
            {
                Background = isRoom603 ? Room603BgBrush : isActive ? ActiveSurfaceBrush : Brushes.Transparent,
                BorderBrush = isRoom603 ? Room603BorderBrush : isActive ? AccentBrush : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(7, 4, 7, 4),
                Margin = new Thickness(1, 1.5, 1, 1.5)
            };

            var rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(74) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var timeText = new TextBlock
            {
                Text = $"{slot.Number}. {slot.StartTime}-{slot.EndTime}",
                Foreground = isActive ? AccentBrush : (isRoom603 ? Room603TextBrush : TextSecondaryBrush),
                FontSize = 9.8,
                FontWeight = isActive ? FontWeights.Bold : FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(timeText, 0);

            string subjectLabel = lesson is not null
                ? (lesson.IsSubstitution ? $"{lesson.Subject} (Zastępstwo)" : lesson.Subject)
                : (isWeekend ? "Dzień wolny (Weekend)" : "Okienko / Wolne");

            var subjectText = new TextBlock
            {
                Text = subjectLabel,
                Foreground = lesson is not null ? (isRoom603 ? Room603TextBrush : TextPrimaryBrush) : TextMutedBrush,
                FontSize = 10.4,
                FontWeight = isActive || isRoom603 ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(4, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(subjectText, 1);

            rowGrid.Children.Add(timeText);
            rowGrid.Children.Add(subjectText);

            if (lesson is not null && !string.IsNullOrWhiteSpace(lesson.Room))
            {
                var roomPill = new Border
                {
                    Background = isRoom603 ? Room603BorderBrush : RoomBadgeBgBrush,
                    CornerRadius = new CornerRadius(0),
                    Padding = new Thickness(5, 1, 5, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = lesson.Room,
                        Foreground = isRoom603 ? AccentTextBrush : (isActive ? AccentBrush : TextSecondaryBrush),
                        FontSize = 9.5,
                        FontWeight = FontWeights.Bold
                    }
                };
                Grid.SetColumn(roomPill, 2);
                rowGrid.Children.Add(roomPill);
            }

            rowBorder.Child = rowGrid;
            BellSchedulePanel.Children.Add(rowBorder);
        }
    }

    private void BuildTerminarzList()
    {
        TerminarzSchedulePanel.Children.Clear();

        var today = DateTime.Today;
        var upcoming = (_latestSnapshot?.Terminarz ?? new List<TerminarzItem>())
            .Where(t => !t.IsDone)
            .Select(t =>
            {
                bool ok = DateTime.TryParseExact(t.DateIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                          || DateTime.TryParse(t.DateIso, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt);
                int days = ok ? (dt.Date - today).Days : 999;
                return (Item: t, Parsed: ok, Date: dt, Days: days);
            })
            .Where(x => !x.Parsed || x.Days >= -1)
            .OrderBy(x => x.Days)
            .Take(4)
            .ToList();

        TxtTerminarzCount.Text = upcoming.Count == 1 ? "1 nadchodzący" : $"{upcoming.Count} nadchodzące";

        if (upcoming.Count == 0)
        {
            TerminarzSchedulePanel.Children.Add(new TextBlock
            {
                Text = "Brak nadchodzących sprawdzianów i kartkówek w Terminarzu.",
                Foreground = TextMutedBrush,
                FontSize = 10.4,
                Padding = new Thickness(7, 6, 7, 6),
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var entry in upcoming)
        {
            var item = entry.Item;
            string typeUpper = (item.Type ?? "SPRAWDZIAN").Trim().ToUpperInvariant();
            bool isSprawdzian = typeUpper.Contains("SPRAWDZIAN");
            bool isKartkowka = typeUpper.Contains("KARTK");

            var badgeBg = isSprawdzian ? SprawdzianBgBrush : (isKartkowka ? KartkowkaBgBrush : ZadanieBgBrush);
            var badgeFg = isSprawdzian ? SprawdzianFgBrush : (isKartkowka ? KartkowkaFgBrush : ZadanieFgBrush);

            string whenLabel = entry.Parsed
                ? entry.Days switch
                {
                    < 0 => "Wczoraj",
                    0 => "DZIŚ!",
                    1 => "Jutro",
                    <= 7 => $"Za {entry.Days} dni",
                    _ => entry.Date.ToString("dd.MM", CultureInfo.InvariantCulture)
                }
                : item.DateIso;

            var row = new Border
            {
                Background = BaseSurfaceBrush,
                BorderBrush = HairlineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(7, 5, 7, 5),
                Margin = new Thickness(1, 2, 1, 2)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var typePill = new Border
            {
                Background = badgeBg,
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(5, 1.5, 5, 1.5),
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = isSprawdzian ? "SPR" : (isKartkowka ? "KART" : typeUpper[..Math.Min(4, typeUpper.Length)]),
                    Foreground = badgeFg,
                    FontSize = 8.8,
                    FontWeight = FontWeights.Bold
                }
            };
            Grid.SetColumn(typePill, 0);

            var titleBlock = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(item.Topic) ? item.Subject : $"{item.Subject} • {item.Topic}",
                Foreground = TextPrimaryBrush,
                FontSize = 10.4,
                FontWeight = FontWeights.Medium,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            Grid.SetColumn(titleBlock, 1);

            var whenBlock = new TextBlock
            {
                Text = whenLabel,
                Foreground = entry.Days == 0 ? Room603TextBrush : TextSecondaryBrush,
                FontSize = 9.8,
                FontWeight = entry.Days <= 1 ? FontWeights.Bold : FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(whenBlock, 2);

            grid.Children.Add(typePill);
            grid.Children.Add(titleBlock);
            grid.Children.Add(whenBlock);

            row.Child = grid;
            TerminarzSchedulePanel.Children.Add(row);
        }
    }

    // -------------------------------------------------------------------------
    // ARCHITECTURAL INDEKS HELPERS & EVENT HANDLERS
    // -------------------------------------------------------------------------

    private void ApplyModeTabHighlight(Button button, bool isActive)
    {
        button.Background = isActive ? ActiveSurfaceBrush : Brushes.Transparent;
        button.Foreground = isActive ? AccentBrush : TextSecondaryBrush;
    }

    private void ApplyRectangularSwitch(Border track, TranslateTransform thumbTransform, bool enabled, bool animate)
    {
        track.Background = enabled ? AccentBrush : ToggleOffBrush;
        track.BorderBrush = enabled ? AccentBrush : HairlineBrush;
        double targetX = enabled ? 18.0 : 0.0;

        if (animate && ZsaOs.Indeks.WindowMotion.Enabled)
        {
            var anim = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(160))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            thumbTransform.BeginAnimation(TranslateTransform.XProperty, anim);
        }
        else
        {
            thumbTransform.BeginAnimation(TranslateTransform.XProperty, null);
            thumbTransform.X = targetX;
        }
    }

    private void OnTabNetworkClick(object sender, RoutedEventArgs e)
    {
        SetActiveMode("network", animate: true);
        _liveTimer.Stop();
        _networkMonitor?.SetFlyoutVisible(true);
        if (_networkMonitor is not null)
        {
            _latestNetworkSnapshot = _networkMonitor.LatestSnapshot;
            RenderNetworkSnapshot(_latestNetworkSnapshot);
        }
        PositionBottomRight();
    }

    private void OnTabCalendarClick(object sender, RoutedEventArgs e)
    {
        SetActiveMode("calendar", animate: true);
        _networkMonitor?.SetFlyoutVisible(false);
        RefreshCalendarAndBells(forceRebuild: true);
        _liveTimer.Start();
        PositionBottomRight();
    }

    private void OnTabNotificationsClick(object sender, RoutedEventArgs e)
    {
        SetActiveMode("notifications", animate: true);
        _networkMonitor?.SetFlyoutVisible(false);
        _liveTimer.Stop();
        _onNotificationsViewed();
        PositionBottomRight();
    }

    private void OnTabQuickClick(object sender, RoutedEventArgs e)
    {
        SetActiveMode("quick", animate: true);
        _networkMonitor?.SetFlyoutVisible(false);
        RefreshHardwareControls();
        _liveTimer.Start();
        PositionBottomRight();
    }

    private void OnClearNotificationsClick(object sender, RoutedEventArgs e) => _onClearNotifications();

    private void OnToggleSoundClick(object sender, RoutedEventArgs e) => _onToggleSound();

    private void OnToggleDesktopPcInfoClick(object sender, RoutedEventArgs e) => _onToggleDesktopPcInfo?.Invoke();

    private void OnToggleWeakPcModeClick(object sender, RoutedEventArgs e) => _onToggleWeakPcMode?.Invoke();

    private void OnToggleGuardianClick(object sender, RoutedEventArgs e)
    {
        var snap = _latestSnapshot;
        bool isAdmin = snap?.IsAdminSessionActive == true || (_isAdminSession?.Invoke() == true);
        bool hasTeacherAccess = (snap?.TeacherExemptionRemainingSec ?? 0) > 0;

        if (!isAdmin && !hasTeacherAccess)
        {
            if (_onRequestGuardianTeacherAccess is not null)
            {
                HideAnimated();
                _onRequestGuardianTeacherAccess();
            }
            else
            {
                _onToggleGuardian();
            }
            return;
        }

        _onToggleGuardian();
    }

    private void OnOpenAllSettingsClick(object sender, RoutedEventArgs e)
    {
        HideAnimated();
        _onOpenAllSettings();
    }
}
