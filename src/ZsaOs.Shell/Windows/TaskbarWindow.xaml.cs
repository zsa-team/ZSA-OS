using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
    private readonly WindowTrackerService _windowTracker;
    private readonly DispatcherTimer _clockTimer;

    private int _aiPassRemainingSec;
    private int _gamesPassRemainingSec;
    private bool _isPremium;
    private bool _allowClose;

    public TaskbarWindow(
        Action onToggleStartMenu,
        Action<string> onOpenApp,
        Action<string> onToggleTrayFlyout,
        WindowTrackerService windowTracker)
    {
        InitializeComponent();
        _onToggleStartMenu = onToggleStartMenu;
        _onOpenApp = onOpenApp;
        _onToggleTrayFlyout = onToggleTrayFlyout;
        _windowTracker = windowTracker;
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

        Closed += (_, _) =>
        {
            ZsaOs.Indeks.WindowMotion.TaskbarButton = null;
            _clockTimer.Stop();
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
        Width = SystemParameters.PrimaryScreenWidth;
        Height = 48;
        Left = 0;
        Top = SystemParameters.PrimaryScreenHeight - Height;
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

    public void UpdateInstalledPlugins(bool ztvInstalled, bool zasInstalled)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => UpdateInstalledPlugins(ztvInstalled, zasInstalled));
            return;
        }

        BtnPluginZtv.Visibility = ztvInstalled ? Visibility.Visible : Visibility.Collapsed;
        BtnPluginZas.Visibility = zasInstalled ? Visibility.Visible : Visibility.Collapsed;
        BtnPluginZtv.Margin = (ztvInstalled && zasInstalled) ? new Thickness(0, 0, 0, 4) : new Thickness(0);

        bool anyInstalled = ztvInstalled || zasInstalled;
        PluginsHost.Visibility = anyInstalled ? Visibility.Visible : Visibility.Collapsed;
        BtnPlugins.Visibility = anyInstalled ? Visibility.Visible : Visibility.Collapsed;
        if (!anyInstalled)
        {
            PluginsPopup.IsOpen = false;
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
            Dispatcher.BeginInvoke(() => OpenWindowsItems.ItemsSource = windows);
            return;
        }

        OpenWindowsItems.ItemsSource = windows;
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
