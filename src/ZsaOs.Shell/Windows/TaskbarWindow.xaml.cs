using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public partial class TaskbarWindow : Window
{

    private readonly Action _onToggleStartMenu;
    private readonly Action<string> _onOpenApp;
    private readonly Action<string> _onToggleTrayFlyout;
    private readonly Action _onNetworkClick;
    private readonly WindowTrackerService _windowTracker;
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _netAnimTimer;

    private Func<IntPtr, bool>? _isWindowOnActiveDesktop;
    private IReadOnlyList<TrackedWindowItem> _lastTrackedWindows = Array.Empty<TrackedWindowItem>();
    private int _aiPassRemainingSec;
    private int _gamesPassRemainingSec;
    private bool _isPremium;
    private bool _allowClose;
    private bool _isFullscreenHidden;
    private NetworkStatusSnapshot? _latestNetwork;
    private int _netAnimStep;
    private bool _limitedPulseRunning;

    public TaskbarWindow(
        Action onToggleStartMenu,
        Action<string> onOpenApp,
        Action<string> onToggleTrayFlyout,
        Action? onToggleNetworkFlyout = null,
        WindowTrackerService? windowTracker = null,
        Action? onNetworkClick = null,
        Func<IntPtr, bool>? isWindowOnActiveDesktop = null)
    {
        InitializeComponent();
        _onToggleStartMenu = onToggleStartMenu;
        _onOpenApp = onOpenApp;
        _onToggleTrayFlyout = onToggleTrayFlyout;
        _onNetworkClick = onNetworkClick ?? onToggleNetworkFlyout ?? (() => _onToggleTrayFlyout("network"));
        _windowTracker = windowTracker ?? throw new ArgumentNullException(nameof(windowTracker));
        _isWindowOnActiveDesktop = isWindowOnActiveDesktop;
        ZsaOs.Indeks.WindowMotion.TaskbarButton = TaskbarAnchor;

        _windowTracker.WindowsChanged += OnTrackedWindowsChanged;

        DockToBottom();
        UpdateClock();

        WindowLockHelper.AttachAltF4Blocker(this, () => _allowClose);
        Closing += OnWindowClosing;

        _clockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clockTimer.Tick += (_, _) => OnSecondTick();
        _clockTimer.Start();

        _netAnimTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(600)
        };
        _netAnimTimer.Tick += (_, _) => OnNetworkAnimTick();
        _netAnimTimer.Start();

        Closed += (_, _) =>
        {
            ZsaOs.Indeks.WindowMotion.TaskbarButton = null;
            _clockTimer.Stop();
            _netAnimTimer.Stop();
            _windowTracker.WindowsChanged -= OnTrackedWindowsChanged;
        };
    }

    private Rect? TaskbarAnchor(IntPtr handle)
    {
        var item = OpenWindowsItems.Items.OfType<TrackedWindowItem>().FirstOrDefault(entry => entry.Handle == handle);
        if (item == null || OpenWindowsItems.ItemContainerGenerator.ContainerFromItem(item) is not FrameworkElement element) return null;
        var rect = ZsaOs.Indeks.WindowMotion.ScreenBounds(element);
        rect.Intersect(ZsaOs.Indeks.WindowMotion.ScreenBounds(TabsScrollViewer));
        return rect.IsEmpty ? null : rect;
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
        }
    }

    public void DockToBottom()
    {
        BeginAnimation(TopProperty, null);
        BeginAnimation(OpacityProperty, null);
        Width = SystemParameters.PrimaryScreenWidth;
        Height = 48;
        Left = 0;
        Top = _isFullscreenHidden
            ? SystemParameters.PrimaryScreenHeight + 4
            : SystemParameters.PrimaryScreenHeight - Height;
    }

    public void SetActiveDesktopFilter(Func<IntPtr, bool>? isWindowOnActiveDesktop)
    {
        _isWindowOnActiveDesktop = isWindowOnActiveDesktop;
        RefreshFilteredWindows();
    }

    public void RefreshFilteredWindows()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(RefreshFilteredWindows);
            return;
        }

        if (_isWindowOnActiveDesktop is null)
        {
            OpenWindowsItems.ItemsSource = _lastTrackedWindows;
        }
        else
        {
            OpenWindowsItems.ItemsSource = _lastTrackedWindows
                .Where(w => _isWindowOnActiveDesktop(w.Handle))
                .ToList();
        }
    }

    /// <summary>
    /// Smoothly hides ZsaBar off-screen when a fullscreen app or HTML5 fullscreen video is active,
    /// and glides it back up on exit. Pauses the network animation timer while hidden.
    /// </summary>
    public void SetFullscreenHidden(bool hidden)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => SetFullscreenHidden(hidden));
            return;
        }

        if (_isFullscreenHidden == hidden) return;
        _isFullscreenHidden = hidden;

        double visibleTop = SystemParameters.PrimaryScreenHeight - Height;
        double hiddenTop = SystemParameters.PrimaryScreenHeight + 4;
        var duration = TimeSpan.FromMilliseconds(220);

        if (hidden)
        {
            _netAnimTimer.Stop();
            PluginsPopup.IsOpen = false;
            Topmost = false;

            var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
            var slideDown = new DoubleAnimation(Top, hiddenTop, duration) { EasingFunction = easeIn };
            var fadeOut = new DoubleAnimation(Opacity, 0.0, duration) { EasingFunction = easeIn };
            fadeOut.Completed += (_, _) =>
            {
                if (_isFullscreenHidden)
                {
                    IsHitTestVisible = false;
                }
            };

            BeginAnimation(TopProperty, slideDown);
            BeginAnimation(OpacityProperty, fadeOut);
        }
        else
        {
            IsHitTestVisible = true;
            Topmost = true;

            var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
            var slideUp = new DoubleAnimation(Top, visibleTop, duration) { EasingFunction = easeOut };
            var fadeIn = new DoubleAnimation(Opacity, 1.0, duration) { EasingFunction = easeOut };

            BeginAnimation(TopProperty, slideUp);
            BeginAnimation(OpacityProperty, fadeIn);

            if (_latestNetwork?.State != "Offline" && !_netAnimTimer.IsEnabled)
            {
                UpdateNetworkAnimInterval(_latestNetwork);
                _netAnimTimer.Start();
            }
        }
    }

    /// <summary>
    /// Plays the signature ZSA OS 9.4.3 desktop reveal glide-up animation for ZsaBar.
    /// Safe to replay even when TaskbarWindow was pre-warmed behind BootExamWindow.
    /// </summary>
    public void PlayEntryGlideUpAnimation()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(PlayEntryGlideUpAnimation);
            return;
        }

        if (_isFullscreenHidden) return;

        double barHeight = Height > 0 ? Height : 48.0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = barHeight;
        Left = 0;

        double targetTop = SystemParameters.PrimaryScreenHeight - barHeight;
        double startTop = targetTop + 48.0;

        BeginAnimation(TopProperty, null);
        BeginAnimation(OpacityProperty, null);
        IsHitTestVisible = true;
        Topmost = true;
        Top = startTop;
        Opacity = 0.0;

        if (!IsVisible)
        {
            Show();
        }

        var easeOut = new QuarticEase { EasingMode = EasingMode.EaseOut };
        var slideUp = new DoubleAnimation(startTop, targetTop, TimeSpan.FromMilliseconds(420))
        {
            EasingFunction = easeOut
        };
        var fadeIn = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(340))
        {
            EasingFunction = easeOut
        };

        slideUp.Completed += (_, _) =>
        {
            if (!_isFullscreenHidden)
            {
                BeginAnimation(TopProperty, null);
                Top = targetTop;
            }
        };
        fadeIn.Completed += (_, _) =>
        {
            if (!_isFullscreenHidden)
            {
                BeginAnimation(OpacityProperty, null);
                Opacity = 1.0;
            }
        };

        BeginAnimation(TopProperty, slideUp);
        BeginAnimation(OpacityProperty, fadeIn);
    }

    public void UpdateUnreadNotifications(int unreadCount)
    {
        NotificationUnreadDot.Visibility = unreadCount > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void UpdateTvIndicator(bool isVisible)
    {
        // ZTV is now an optional ZSA Store plugin launched from the Wtyczki flyout.
        _ = isVisible;
    }

    public void UpdateInstalledPlugins(bool ztvInstalled, bool zasInstalled, bool zcordInstalled = false)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => UpdateInstalledPlugins(ztvInstalled, zasInstalled, zcordInstalled));
            return;
        }

        BtnPluginZtv.Visibility = ztvInstalled ? Visibility.Visible : Visibility.Collapsed;
        BtnPluginZas.Visibility = zasInstalled ? Visibility.Visible : Visibility.Collapsed;
        BtnPluginZcord.Visibility = zcordInstalled ? Visibility.Visible : Visibility.Collapsed;

        BtnPluginZtv.Margin = (ztvInstalled && (zasInstalled || zcordInstalled)) ? new Thickness(0, 0, 0, 4) : new Thickness(0);
        BtnPluginZas.Margin = (zasInstalled && zcordInstalled) ? new Thickness(0, 0, 0, 4) : new Thickness(0);
        BtnPluginZcord.Margin = new Thickness(0);

        bool anyInstalled = ztvInstalled || zasInstalled || zcordInstalled;
        PluginsHost.Visibility = anyInstalled ? Visibility.Visible : Visibility.Collapsed;
        BtnPlugins.Visibility = anyInstalled ? Visibility.Visible : Visibility.Collapsed;
        if (!anyInstalled)
        {
            PluginsPopup.IsOpen = false;
        }
    }

    public void UpdateNetworkStatus(NetworkStatusSnapshot snapshot)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => UpdateNetworkStatus(snapshot));
            return;
        }

        _latestNetwork = snapshot;
        BtnNetwork.ToolTip = NetworkMonitorService.BuildTooltip(snapshot);
        RenderNetworkIndicator(snapshot);
    }

    private void RenderNetworkIndicator(NetworkStatusSnapshot snap)
    {
        string state = snap.State;
        bool isWifiLike = state == "WiFi" ||
                          (state is "Limited" or "Vpn" &&
                           (string.Equals(snap.ConnectionType, "Wi-Fi", StringComparison.OrdinalIgnoreCase) ||
                            snap.UnderlyingConnection.StartsWith("Wi-Fi", StringComparison.OrdinalIgnoreCase)));
        bool isEthernetLike = state == "Ethernet" ||
                              (state is "Limited" or "Vpn" && !isWifiLike);

        NetEthernetLayer.Visibility = isEthernetLike ? Visibility.Visible : Visibility.Collapsed;
        NetWifiLayer.Visibility = isWifiLike ? Visibility.Visible : Visibility.Collapsed;
        NetConnectingLayer.Visibility = state == "Connecting" ? Visibility.Visible : Visibility.Collapsed;
        NetOfflineLayer.Visibility = state == "Offline" ? Visibility.Visible : Visibility.Collapsed;

        NetVpnBadge.Visibility = state == "Vpn" ? Visibility.Visible : Visibility.Collapsed;
        bool isLimited = state == "Limited";
        NetLimitedBadge.Visibility = isLimited ? Visibility.Visible : Visibility.Collapsed;

        if (isLimited && !_limitedPulseRunning)
        {
            _limitedPulseRunning = true;
            var pulse = new DoubleAnimation(1.0, 0.3, TimeSpan.FromMilliseconds(680))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever
            };
            NetLimitedBadge.BeginAnimation(OpacityProperty, pulse);
        }
        else if (!isLimited && _limitedPulseRunning)
        {
            _limitedPulseRunning = false;
            NetLimitedBadge.BeginAnimation(OpacityProperty, null);
            NetLimitedBadge.Opacity = 1.0;
        }

        if (isWifiLike)
        {
            ApplyWifiSignalBars(snap.SignalPercent, trafficActive: snap.DownloadKbps + snap.UploadKbps >= 1.5, waveStep: _netAnimStep);
        }

        UpdateNetworkAnimInterval(snap);

        if (state == "Offline" || _isFullscreenHidden)
        {
            _netAnimTimer.Stop();
        }
        else if (!_netAnimTimer.IsEnabled)
        {
            _netAnimTimer.Start();
        }
    }

    private void UpdateNetworkAnimInterval(NetworkStatusSnapshot? snap)
    {
        bool active = snap is not null &&
                      (snap.State == "Connecting" || (snap.DownloadKbps + snap.UploadKbps) >= 1.5);
        var desired = TimeSpan.FromMilliseconds(active ? 180 : 600);
        if (_netAnimTimer.Interval != desired)
        {
            _netAnimTimer.Interval = desired;
        }
    }

    private void OnNetworkAnimTick()
    {
        _netAnimStep = (_netAnimStep + 1) % 24;
        var snap = _latestNetwork;
        string state = snap?.State ?? "Connecting";

        if (state == "Connecting")
        {
            int activeBar = _netAnimStep % 4;
            Rectangle[] bars = [ConnBar1, ConnBar2, ConnBar3, ConnBar4];
            for (int i = 0; i < bars.Length; i++)
            {
                int dist = (activeBar - i + 4) % 4;
                bars[i].Opacity = dist == 0 ? 1.0 : (dist == 1 ? 0.55 : 0.2);
            }
            return;
        }

        if (snap is null || state == "Offline") return;

        bool hasTraffic = (snap.DownloadKbps + snap.UploadKbps) >= 1.5;

        if (NetEthernetLayer.Visibility == Visibility.Visible)
        {
            // Packet pulse dot sweeps briskly along conduit when traffic flows, or pulses gently at idle
            if (hasTraffic)
            {
                (double x, double y)[] track =
                [
                    (7.4, 2.2), (10.6, 2.2), (12.4, 5.2),
                    (7.4, 10.7), (4.2, 10.7), (2.4, 7.6)
                ];
                var pt = track[_netAnimStep % track.Length];
                Canvas.SetLeft(EthPulseDot, pt.x);
                Canvas.SetTop(EthPulseDot, pt.y);
                EthPulseDot.Opacity = 1.0;
            }
            else
            {
                Canvas.SetLeft(EthPulseDot, 7.4);
                Canvas.SetTop(EthPulseDot, 2.2);
                double phase = (_netAnimStep % 12) / 12.0;
                EthPulseDot.Opacity = 0.35 + 0.55 * (0.5 - 0.5 * Math.Cos(phase * Math.PI * 2));
            }
        }
        else if (NetWifiLayer.Visibility == Visibility.Visible)
        {
            ApplyWifiSignalBars(snap.SignalPercent, hasTraffic, _netAnimStep);
        }
    }

    private void ApplyWifiSignalBars(int signalPercent, bool trafficActive, int waveStep)
    {
        int litBars = signalPercent >= 75 ? 4
            : signalPercent >= 50 ? 3
            : signalPercent >= 25 ? 2
            : signalPercent > 0 ? 1 : 0;

        var inkBrush = (TryFindResource("IndeksInk") as Brush) ?? Brushes.Black;
        var blueBrush = (TryFindResource("IndeksBlue") as Brush) ?? Brushes.RoyalBlue;
        var mutedBrush = (TryFindResource("IndeksMuted") as Brush) ?? Brushes.Gray;

        Rectangle[] bars = [WifiBar1, WifiBar2, WifiBar3, WifiBar4];
        int waveIdx = litBars > 0 ? waveStep % litBars : -1;

        for (int i = 0; i < bars.Length; i++)
        {
            bool isLit = i < litBars;
            if (!isLit)
            {
                bars[i].Fill = mutedBrush;
                bars[i].Opacity = 0.24;
            }
            else if (trafficActive && i == waveIdx)
            {
                bars[i].Fill = blueBrush;
                bars[i].Opacity = 1.0;
            }
            else
            {
                bars[i].Fill = inkBrush;
                bars[i].Opacity = 0.92;
            }
        }

        if (trafficActive && litBars > 0)
        {
            var targetBar = bars[litBars - 1];
            Canvas.SetLeft(WifiWaveDot, Canvas.GetLeft(targetBar));
            Canvas.SetTop(WifiWaveDot, Math.Max(0, Canvas.GetTop(targetBar) - 2.6));
            WifiWaveDot.Opacity = (waveStep % 2 == 0) ? 0.95 : 0.35;
        }
        else
        {
            WifiWaveDot.Opacity = 0;
        }
    }

    public void UpdateState(ZsaStateSnapshot snapshot)
    {
        _isPremium = snapshot.IsPremium;
        _aiPassRemainingSec = snapshot.AiPassRemainingSec;
        _gamesPassRemainingSec = snapshot.GamesPassRemainingSec;

        if (snapshot.ViolationStrikes > 0)
        {
            StrikesBadge.Visibility = Visibility.Visible;
            TxtStrikes.Text = $"{snapshot.ViolationStrikes}/{snapshot.MaxStrikes}";
        }
        else
        {
            StrikesBadge.Visibility = Visibility.Collapsed;
        }

        bool soundEnabled = snapshot.Settings.SoundEnabled;
        SoundTrayIcon.Data = (Geometry)FindResource(soundEnabled ? "IconVolumeOn" : "IconVolumeOff");
        BtnQuickControls.ToolTip = soundEnabled
            ? "Szybkie ustawienia ZSA OS (dźwięki włączone)"
            : "Szybkie ustawienia ZSA OS (dźwięki wyciszone)";

        ZsaOs.Indeks.IndeksPalette.Apply(this, snapshot.ActiveTheme, snapshot.IsPremium);
        Resources["TabActiveAccentBrush"] = FindResource("IndeksBlue");
        SyncTabFadeBrushes();
        if (_latestNetwork is not null)
        {
            RenderNetworkIndicator(_latestNetwork);
        }

        RefreshPassBadge();
    }

    private void SyncTabFadeBrushes()
    {
        var paperColor = (TryFindResource("IndeksPaper") as SolidColorBrush)?.Color
                         ?? Color.FromRgb(0xF5, 0xF2, 0xE8);
        var transparentPaper = Color.FromArgb(0, paperColor.R, paperColor.G, paperColor.B);
        FadeLeftStop0.Color = paperColor;
        FadeLeftStop1.Color = transparentPaper;
        FadeRightStop0.Color = transparentPaper;
        FadeRightStop1.Color = paperColor;
    }

    private void UpdateTabEdgeFades()
    {
        double scrollable = TabsScrollViewer.ScrollableWidth;
        double offset = TabsScrollViewer.HorizontalOffset;
        TabsFadeLeft.Visibility = scrollable > 1.0 && offset > 1.0 ? Visibility.Visible : Visibility.Collapsed;
        TabsFadeRight.Visibility = scrollable > 1.0 && offset < scrollable - 1.0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnTabsScrollChanged(object sender, ScrollChangedEventArgs e) => UpdateTabEdgeFades();

    private void OnPluginsButtonClick(object sender, RoutedEventArgs e)
    {
        PluginsPopup.IsOpen = !PluginsPopup.IsOpen;
    }

    private void OnPluginItemClick(object sender, RoutedEventArgs e)
    {
        PluginsPopup.IsOpen = false;
        if (sender is Button btn && btn.Tag is string appId)
        {
            ZsaOs.Indeks.WindowMotion.RememberLauncher(btn);
            _onOpenApp(appId);
        }
    }

    private void OnTrackedWindowsChanged(IReadOnlyList<TrackedWindowItem> windows)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnTrackedWindowsChanged(windows));
            return;
        }

        _lastTrackedWindows = windows;
        RefreshFilteredWindows();
    }

    private void OnSecondTick()
    {
        UpdateClock();

        if (!_isPremium)
        {
            if (_aiPassRemainingSec > 0) _aiPassRemainingSec--;
            if (_gamesPassRemainingSec > 0) _gamesPassRemainingSec--;
            RefreshPassBadge();
        }
    }

    private void RefreshPassBadge()
    {
        int remaining = Math.Max(_aiPassRemainingSec, _gamesPassRemainingSec);
        if (!_isPremium && remaining > 0)
        {
            PassPill.Visibility = Visibility.Visible;
            int min = remaining / 60;
            int sec = remaining % 60;
            TxtPass.Text = $"{min:D2}:{sec:D2}";
        }
        else
        {
            PassPill.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        TxtClock.Text = now.ToString("HH:mm");
        TxtDate.Text = now.ToString("dd.MM.yyyy");
    }

    private void OnStartClick(object sender, RoutedEventArgs e) => _onToggleStartMenu();

    private void OnQuickAppClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string app)
        {
            ZsaOs.Indeks.WindowMotion.RememberLauncher(btn);
            _onOpenApp(app);
        }
    }

    private void OnNetworkClick(object sender, RoutedEventArgs e) => _onNetworkClick();

    private void OnQuickControlsClick(object sender, RoutedEventArgs e) => _onToggleTrayFlyout("quick");

    private void OnNotificationsClick(object sender, RoutedEventArgs e) => _onToggleTrayFlyout("notifications");

    private void OnClockClick(object sender, RoutedEventArgs e) => _onToggleTrayFlyout("calendar");

    private void OnStrikesBadgeClick(object sender, MouseButtonEventArgs e) => _onOpenApp("quest");

    private void OnTabsMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta < 0)
        {
            TabsScrollViewer.ScrollToHorizontalOffset(TabsScrollViewer.HorizontalOffset + 48);
        }
        else
        {
            TabsScrollViewer.ScrollToHorizontalOffset(Math.Max(0, TabsScrollViewer.HorizontalOffset - 48));
        }
        e.Handled = true;
    }

    private void OnWindowTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is TrackedWindowItem item)
        {
            _windowTracker.ActivateOrMinimizeWindow(item.Handle);
        }
    }

    private void OnContextActivateClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.Tag is TrackedWindowItem item)
        {
            _windowTracker.ActivateWindow(item.Handle);
        }
    }

    private void OnContextMinimizeClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.Tag is TrackedWindowItem item)
        {
            _windowTracker.MinimizeWindow(item.Handle);
        }
    }

    private void OnContextCloseClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.Tag is TrackedWindowItem item)
        {
            _windowTracker.CloseWindow(item.Handle);
        }
    }
}
