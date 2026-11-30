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
    private static readonly SolidColorBrush PointsGoodBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)));
    private static readonly SolidColorBrush PointsMidBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16)));
    private static readonly SolidColorBrush PointsLowBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71)));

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
            _clockTimer.Stop();
            _windowTracker.WindowsChanged -= OnTrackedWindowsChanged;
        };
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
        TvLiveDot.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    public void UpdateMascotIndicator(bool isVisible)
    {
        MascotActiveDot.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    public void UpdateState(ZsaStateSnapshot snapshot)
    {
        _isPremium = snapshot.IsPremium;
        _aiPassRemainingSec = snapshot.AiPassRemainingSec;
        _gamesPassRemainingSec = snapshot.GamesPassRemainingSec;

        TxtPoints.Text = $"{snapshot.Points} pkt";
        if (snapshot.Points >= 100)
        {
            PointsIcon.Stroke = PointsGoodBrush;
            TxtPoints.Foreground = PointsGoodBrush;
        }
        else if (snapshot.Points >= 0)
        {
            PointsIcon.Stroke = PointsMidBrush;
            TxtPoints.Foreground = Brushes.White;
        }
        else
        {
            PointsIcon.Stroke = PointsLowBrush;
            TxtPoints.Foreground = PointsLowBrush;
        }

        TxtCoins.Text = snapshot.Coins.ToString();
        PremiumPill.Visibility = snapshot.IsPremium ? Visibility.Visible : Visibility.Collapsed;
        TxtPremiumPill.Text = snapshot.IsUltra ? "ULTRA" : "VIP";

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

        // Restrained modern OS theme accents (Default Obsidian/Orange vs VIP Gold vs Matrix)
        if (string.Equals(snapshot.ActiveTheme, "gold", StringComparison.OrdinalIgnoreCase) && snapshot.IsPremium)
        {
            var gold = Freeze(new SolidColorBrush(Color.FromRgb(0xF5, 0xC5, 0x42)));
            RootBar.Background = Freeze(new SolidColorBrush(Color.FromArgb(0xF4, 0x10, 0x0E, 0x08)));
            RootBar.BorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x4A, 0x3C, 0x1A)));
            Resources["TabActiveAccentBrush"] = gold;
        }
        else if (string.Equals(snapshot.ActiveTheme, "matrix", StringComparison.OrdinalIgnoreCase))
        {
            var green = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)));
            RootBar.Background = Freeze(new SolidColorBrush(Color.FromArgb(0xF4, 0x06, 0x10, 0x0A)));
            RootBar.BorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x16, 0x3D, 0x24)));
            Resources["TabActiveAccentBrush"] = green;
        }
        else
        {
            var orange = Freeze(new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16)));
            RootBar.Background = Freeze(new SolidColorBrush(Color.FromArgb(0xF2, 0x0A, 0x0D, 0x14)));
            RootBar.BorderBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0x2B, 0x3E)));
            Resources["TabActiveAccentBrush"] = orange;
        }

        RefreshPassBadge();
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

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    private void OnStartClick(object sender, RoutedEventArgs e) => _onToggleStartMenu();

    private void OnQuickAppClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string app)
        {
            _onOpenApp(app);
        }
    }

    private void OnQuickControlsClick(object sender, RoutedEventArgs e) => _onToggleTrayFlyout("quick");

    private void OnNotificationsClick(object sender, RoutedEventArgs e) => _onToggleTrayFlyout("notifications");

    private void OnClockClick(object sender, RoutedEventArgs e) => _onToggleTrayFlyout("calendar");

    private void OnPointsBadgeClick(object sender, MouseButtonEventArgs e) => _onOpenApp("dziennik");

    private void OnCoinsBadgeClick(object sender, MouseButtonEventArgs e) => _onOpenApp("market");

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
