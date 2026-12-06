using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public sealed class TaskViewWindowCard
{
    public IntPtr Handle { get; init; }
    public string Title { get; init; } = string.Empty;
    public string ProcessName { get; init; } = string.Empty;
    public string ProcessTag => string.IsNullOrWhiteSpace(ProcessName) ? "OKNO" : ProcessName.ToUpperInvariant();
    public bool IsActive { get; init; }
    public bool IsMinimized { get; init; }
    public string StateLabel => IsMinimized ? "ZMINIMALIZOWANE" : (IsActive ? "AKTYWNE" : "OTWARTE");
    public ImageSource? Icon { get; init; }
    public bool HasIcon => Icon is not null;
    public string FallbackGlyph => string.IsNullOrWhiteSpace(Title) ? "A" : char.ToUpperInvariant(Title[0]).ToString();
}

public sealed class VirtualDesktopEntry : INotifyPropertyChanged
{
    private bool _isActive;
    private int _windowCount;

    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public bool IsIncognito { get; init; }
    public bool CanClose => Id != 1 && !IsIncognito;
    public HashSet<IntPtr> WindowHandles { get; } = new();

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value) return;
            _isActive = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsActive)));
        }
    }

    public int WindowCount
    {
        get => _windowCount;
        set
        {
            if (_windowCount == value) return;
            _windowCount = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WindowCount)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Subtitle)));
        }
    }

    public string Subtitle => IsIncognito
        ? $"ZERO ŚLADÓW • {WindowCount}"
        : (WindowCount == 1 ? "1 okno" : $"{WindowCount} okien");

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class TaskViewWindow : Window
{
    private const int IncognitoDesktopId = -1;

    private readonly IncognitoDesktopService? _incognitoService;
    private readonly Func<IReadOnlyList<TrackedWindowItem>>? _externalWindowsProvider;
    private readonly Action<IntPtr>? _onActivateWindow;
    private readonly Action<IntPtr>? _onCloseWindow;
    private readonly Action? _onReleaseModifiers;

    private readonly ObservableCollection<TaskViewWindowCard> _windowCards = new();
    private readonly ObservableCollection<VirtualDesktopEntry> _desktops = new();
    private readonly HashSet<IntPtr> _hiddenByVirtualDesktop = new();

    private DesktopTransitionOverlayWindow? _transitionOverlay;
    private int _activeDesktopId = 1;
    private int _nextDesktopNumber = 2;
    private bool _allowClose;

    public event Action<bool>? IncognitoStateChanged;
    public event Action<int, int>? IncognitoWiped;
    public event Action<string, bool>? ActiveDesktopChanged;

    public bool IsIncognitoDesktopActive => _activeDesktopId == IncognitoDesktopId;
    public string ActiveDesktopName => GetActiveDesktop().Name;
    public bool IsWindowHiddenByVirtualDesktop(IntPtr hwnd) => _hiddenByVirtualDesktop.Contains(hwnd);

    public bool IsWindowOnActiveDesktop(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        if (_hiddenByVirtualDesktop.Contains(hwnd)) return false;

        foreach (var d in _desktops)
        {
            if (d.Id != _activeDesktopId && d.WindowHandles.Contains(hwnd))
            {
                return false;
            }
        }

        return true;
    }

    public TaskViewWindow(
        IncognitoDesktopService? incognitoService = null,
        Func<IReadOnlyList<TrackedWindowItem>>? getWindows = null,
        Action<IntPtr>? onActivateWindow = null,
        Action<IntPtr>? onCloseWindow = null,
        Action? onReleaseModifiers = null)
    {
        InitializeComponent();
        _incognitoService = incognitoService;
        _externalWindowsProvider = getWindows;
        _onActivateWindow = onActivateWindow;
        _onCloseWindow = onCloseWindow;
        _onReleaseModifiers = onReleaseModifiers;

        WindowCardsItems.ItemsSource = _windowCards;
        DesktopsItems.ItemsSource = _desktops;

        _desktops.Add(new VirtualDesktopEntry
        {
            Id = 1,
            Name = "Pulpit 1",
            IsIncognito = false,
            IsActive = true
        });

        if (_incognitoService is not null)
        {
            _incognitoService.IncognitoStateChanged += OnExternalIncognitoStateChanged;
        }

        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                CloseTaskView();
            }
            else
            {
                RestoreAllHiddenDesktopWindows();
            }
        };

        Closed += (_, _) =>
        {
            if (_incognitoService is not null)
            {
                _incognitoService.IncognitoStateChanged -= OnExternalIncognitoStateChanged;
            }
            if (_transitionOverlay is not null)
            {
                try { _transitionOverlay.ForceClose(); } catch { }
                _transitionOverlay = null;
            }
            RestoreAllHiddenDesktopWindows();
        };
    }

    public void ForceClose()
    {
        _allowClose = true;
        if (_transitionOverlay is not null)
        {
            try { _transitionOverlay.ForceClose(); } catch { }
            _transitionOverlay = null;
        }
        RestoreAllHiddenDesktopWindows();
        Close();
    }

    private DesktopTransitionOverlayWindow EnsureTransitionOverlay()
    {
        _transitionOverlay ??= new DesktopTransitionOverlayWindow();
        return _transitionOverlay;
    }

    public void ToggleTaskView()
    {
        if (IsVisible)
        {
            CloseTaskView();
        }
        else
        {
            OpenTaskView();
        }
    }

    public void OpenTaskView()
    {
        _onReleaseModifiers?.Invoke();

        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;

        SyncAndRefreshView();

        RootOverlay.BeginAnimation(OpacityProperty, null);
        OverlayScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        OverlayScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        OverlayTranslate.BeginAnimation(TranslateTransform.YProperty, null);

        RootOverlay.Opacity = 0;
        OverlayScale.ScaleX = 0.98;
        OverlayScale.ScaleY = 0.98;
        OverlayTranslate.Y = 14;

        Show();
        WebViewHostHelper.ForceBringToFront(this);

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        RootOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(165)) { EasingFunction = ease });
        OverlayScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.98, 1.0, TimeSpan.FromMilliseconds(175)) { EasingFunction = ease });
        OverlayScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.98, 1.0, TimeSpan.FromMilliseconds(175)) { EasingFunction = ease });
        OverlayTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(185)) { EasingFunction = ease });
    }

    public void CloseTaskView()
    {
        _onReleaseModifiers?.Invoke();
        if (!IsVisible) return;
        Hide();
    }

    public void RestoreAllHiddenDesktopWindows()
    {
        foreach (var hwnd in _hiddenByVirtualDesktop.ToList())
        {
            try
            {
                if (ShellWin32.IsWindow(hwnd))
                {
                    Win32Native.ShowWindow(hwnd, Win32Native.SW_SHOW);
                }
            }
            catch
            {
                // Ignore restoration errors
            }
        }
        _hiddenByVirtualDesktop.Clear();
    }

    private void SyncAndRefreshView()
    {
        PruneClosedHandles();

        var liveWindows = _externalWindowsProvider is not null
            ? _externalWindowsProvider()
            : AltTabSwitcherWindow.EnumerateUserWindowsLive();

        var activeDesktop = GetActiveDesktop();

        // Assign any visible user window not yet owned by another desktop to the active desktop
        var knownElsewhere = new HashSet<IntPtr>();
        foreach (var d in _desktops)
        {
            if (d.Id == activeDesktop.Id) continue;
            foreach (var h in d.WindowHandles) knownElsewhere.Add(h);
        }

        _windowCards.Clear();
        foreach (var w in liveWindows)
        {
            if (w.Handle == IntPtr.Zero || !ShellWin32.IsWindow(w.Handle)) continue;
            if (!knownElsewhere.Contains(w.Handle))
            {
                activeDesktop.WindowHandles.Add(w.Handle);

                // If we are on Incognito Desktop, automatically track the window's process for wipe on exit
                if (activeDesktop.IsIncognito && _incognitoService is not null)
                {
                    Win32Native.GetWindowThreadProcessId(w.Handle, out uint pid);
                    if (pid != 0 && pid != (uint)Environment.ProcessId)
                    {
                        _incognitoService.TrackLaunchedProcess((int)pid);
                    }
                }
            }

            if (activeDesktop.WindowHandles.Contains(w.Handle))
            {
                _windowCards.Add(new TaskViewWindowCard
                {
                    Handle = w.Handle,
                    Title = w.Title,
                    ProcessName = w.ProcessName,
                    IsActive = w.IsActive,
                    IsMinimized = w.IsMinimized,
                    Icon = w.Icon
                });
            }
        }

        foreach (var d in _desktops)
        {
            d.IsActive = d.Id == _activeDesktopId;
            d.WindowCount = d.WindowHandles.Count;
        }

        bool isIncognito = activeDesktop.IsIncognito;
        TxtActiveDesktopBadge.Text = isIncognito ? "PULPIT INCOGNITO • ZERO ŚLADÓW" : activeDesktop.Name.ToUpperInvariant();
        ActiveDesktopBadge.Background = new SolidColorBrush(isIncognito ? Color.FromRgb(0x22, 0x24, 0x21) : Color.FromRgb(0xE6, 0xEA, 0xF7));
        TxtActiveDesktopBadge.Foreground = new SolidColorBrush(isIncognito ? Color.FromRgb(0xFC, 0xFA, 0xF3) : Color.FromRgb(0x26, 0x48, 0xC7));

        bool hasIncognito = _desktops.Any(d => d.IsIncognito);
        BtnNewIncognitoDesktop.Visibility = hasIncognito ? Visibility.Collapsed : Visibility.Visible;
        BtnTopExitIncognito.Visibility = hasIncognito ? Visibility.Visible : Visibility.Collapsed;
        BtnBottomExitIncognito.Visibility = hasIncognito ? Visibility.Visible : Visibility.Collapsed;

        TxtWindowSummary.Text = _windowCards.Count == 1
            ? "1 otwarte okno"
            : $"{_windowCards.Count} otwartych okien";
        EmptyDesktopNotice.Visibility = _windowCards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SwitchToDesktop(int targetDesktopId, bool playTransition = false, bool closeTaskViewFirst = false, Action? afterSwitch = null)
    {
        var incoming = _desktops.FirstOrDefault(d => d.Id == targetDesktopId);
        if (incoming is null) return;

        int currentIdx = IndexOfDesktop(_activeDesktopId);
        int targetIdx = IndexOfDesktop(targetDesktopId);
        int direction = targetIdx >= currentIdx ? 1 : -1;

        if (closeTaskViewFirst)
        {
            CloseTaskView();
        }

        if (targetDesktopId == _activeDesktopId)
        {
            if (playTransition)
            {
                EnsureTransitionOverlay().PlayTransition(incoming.Name, incoming.IsIncognito, direction, onMidpoint: () =>
                {
                    afterSwitch?.Invoke();
                });
            }
            else
            {
                afterSwitch?.Invoke();
            }
            return;
        }

        if (playTransition)
        {
            EnsureTransitionOverlay().PlayTransition(incoming.Name, incoming.IsIncognito, direction, onMidpoint: () =>
            {
                PerformDesktopSwitchCore(targetDesktopId);
                afterSwitch?.Invoke();
            });
        }
        else
        {
            PerformDesktopSwitchCore(targetDesktopId);
            afterSwitch?.Invoke();
        }
    }

    private int IndexOfDesktop(int desktopId)
    {
        for (int i = 0; i < _desktops.Count; i++)
        {
            if (_desktops[i].Id == desktopId) return i;
        }
        return 0;
    }

    private void PerformDesktopSwitchCore(int targetDesktopId)
    {
        if (targetDesktopId == _activeDesktopId) return;

        var outgoing = GetActiveDesktop();
        var incoming = _desktops.FirstOrDefault(d => d.Id == targetDesktopId);
        if (incoming is null) return;

        // Capture any newly opened visible windows onto the outgoing desktop before hiding
        var liveWindows = AltTabSwitcherWindow.EnumerateUserWindowsLive();
        foreach (var w in liveWindows)
        {
            if (w.Handle == IntPtr.Zero || !ShellWin32.IsWindow(w.Handle)) continue;
            bool ownedByOther = _desktops.Any(d => d.Id != outgoing.Id && d.WindowHandles.Contains(w.Handle));
            if (!ownedByOther)
            {
                outgoing.WindowHandles.Add(w.Handle);
            }
        }

        // Hide outgoing windows cleanly
        foreach (var hwnd in outgoing.WindowHandles.ToList())
        {
            if (!ShellWin32.IsWindow(hwnd))
            {
                outgoing.WindowHandles.Remove(hwnd);
                continue;
            }

            if (!incoming.WindowHandles.Contains(hwnd))
            {
                Win32Native.ShowWindow(hwnd, Win32Native.SW_HIDE);
                _hiddenByVirtualDesktop.Add(hwnd);
            }
        }

        // Show incoming windows cleanly
        foreach (var hwnd in incoming.WindowHandles.ToList())
        {
            if (!ShellWin32.IsWindow(hwnd))
            {
                incoming.WindowHandles.Remove(hwnd);
                continue;
            }

            Win32Native.ShowWindow(hwnd, Win32Native.SW_SHOW);
            _hiddenByVirtualDesktop.Remove(hwnd);
        }

        _activeDesktopId = incoming.Id;
        foreach (var d in _desktops)
        {
            d.IsActive = d.Id == _activeDesktopId;
            d.WindowCount = d.WindowHandles.Count;
        }

        if (IsVisible)
        {
            SyncAndRefreshView();
        }

        ActiveDesktopChanged?.Invoke(incoming.Name, incoming.IsIncognito);
    }

    private void EnterIncognitoDesktop()
    {
        _onReleaseModifiers?.Invoke();

        if (_incognitoService is not null && !_incognitoService.IsIncognitoActive)
        {
            if (!_incognitoService.EnterIncognito())
            {
                ShowStatusBanner("Nie udało się utworzyć środowiska Pulpitu Incognito.");
                return;
            }
        }

        var existingIncognito = _desktops.FirstOrDefault(d => d.IsIncognito);
        if (existingIncognito is null)
        {
            existingIncognito = new VirtualDesktopEntry
            {
                Id = IncognitoDesktopId,
                Name = "Pulpit Incognito",
                IsIncognito = true
            };
            _desktops.Add(existingIncognito);
        }

        // Immediately close TaskView and play obsidian-cobalt Incognito transition cutscene
        SwitchToDesktop(
            IncognitoDesktopId,
            playTransition: true,
            closeTaskViewFirst: true,
            afterSwitch: () => IncognitoStateChanged?.Invoke(true));
    }

    public void ExitAndWipeIncognitoDesktop()
    {
        _onReleaseModifiers?.Invoke();
        var incognitoDesktop = _desktops.FirstOrDefault(d => d.IsIncognito);
        if (incognitoDesktop is not null)
        {
            // Also capture any currently visible windows opened on the Incognito desktop
            if (_activeDesktopId == IncognitoDesktopId)
            {
                foreach (var w in AltTabSwitcherWindow.EnumerateUserWindowsLive())
                {
                    if (w.Handle == IntPtr.Zero || !ShellWin32.IsWindow(w.Handle)) continue;
                    bool ownedByOther = _desktops.Any(d => d.Id != IncognitoDesktopId && d.WindowHandles.Contains(w.Handle));
                    if (!ownedByOther)
                    {
                        incognitoDesktop.WindowHandles.Add(w.Handle);
                    }
                }
            }

            // Track and close any remaining windows created on the Incognito desktop
            foreach (var hwnd in incognitoDesktop.WindowHandles.ToList())
            {
                if (!ShellWin32.IsWindow(hwnd)) continue;
                Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid != 0 && pid != (uint)Environment.ProcessId)
                {
                    _incognitoService?.TrackLaunchedProcess((int)pid);
                }
                Win32Native.PostMessage(hwnd, Win32Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                _hiddenByVirtualDesktop.Remove(hwnd);
            }

            if (_activeDesktopId == IncognitoDesktopId)
            {
                SwitchToDesktop(1);
            }

            _desktops.Remove(incognitoDesktop);
        }

        int filesWiped = 0;
        int processesClosed = 0;
        if (_incognitoService is not null && _incognitoService.IsIncognitoActive)
        {
            (filesWiped, processesClosed) = _incognitoService.ExitAndWipeIncognito();
        }

        IncognitoWiped?.Invoke(filesWiped, processesClosed);
        IncognitoStateChanged?.Invoke(false);

        if (IsVisible)
        {
            SyncAndRefreshView();
            ShowStatusBanner($"Pulpit Incognito zamknięty i wyczyszczony — nadpisano zerami: {filesWiped} plików, zamknięto procesów: {processesClosed}.");
        }
    }

    private void OnExternalIncognitoStateChanged(bool active)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (!active)
            {
                var inc = _desktops.FirstOrDefault(d => d.IsIncognito);
                if (inc is not null)
                {
                    if (_activeDesktopId == IncognitoDesktopId)
                    {
                        SwitchToDesktop(1);
                    }
                    _desktops.Remove(inc);
                    if (IsVisible) SyncAndRefreshView();
                }
            }
        });
    }

    private void ShowStatusBanner(string text)
    {
        TxtStatusBanner.Text = text;
        StatusBanner.Visibility = Visibility.Visible;
    }

    private void PruneClosedHandles()
    {
        foreach (var d in _desktops)
        {
            d.WindowHandles.RemoveWhere(h => !ShellWin32.IsWindow(h));
        }
        _hiddenByVirtualDesktop.RemoveWhere(h => !ShellWin32.IsWindow(h));
    }

    private VirtualDesktopEntry GetActiveDesktop()
    {
        return _desktops.FirstOrDefault(d => d.Id == _activeDesktopId) ?? _desktops[0];
    }

    private void OnNewDesktopClick(object sender, RoutedEventArgs e)
    {
        int id = _nextDesktopNumber++;
        var desktop = new VirtualDesktopEntry
        {
            Id = id,
            Name = $"Pulpit {id}",
            IsIncognito = false
        };
        _desktops.Add(desktop);
        SwitchToDesktop(id, playTransition: true, closeTaskViewFirst: true);
    }

    private void OnEnterIncognitoClick(object sender, RoutedEventArgs e)
    {
        EnterIncognitoDesktop();
    }

    private void OnExitAndWipeIncognitoClick(object sender, RoutedEventArgs e)
    {
        ExitAndWipeIncognitoDesktop();
    }

    private void OnDesktopTileClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep && FindAncestor<Button>(dep) is not null) return;
        if (sender is FrameworkElement { DataContext: VirtualDesktopEntry desktop })
        {
            SwitchToDesktop(desktop.Id, playTransition: true, closeTaskViewFirst: true);
        }
    }

    private void OnRemoveDesktopClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not Button { Tag: int desktopId } || desktopId == 1 || desktopId == IncognitoDesktopId) return;

        var target = _desktops.FirstOrDefault(d => d.Id == desktopId);
        var primary = _desktops.FirstOrDefault(d => d.Id == 1);
        if (target is null || primary is null) return;

        // Migrate any windows back to Pulpit 1 so nothing is ever lost
        foreach (var hwnd in target.WindowHandles)
        {
            if (ShellWin32.IsWindow(hwnd))
            {
                primary.WindowHandles.Add(hwnd);
                if (_activeDesktopId == 1)
                {
                    Win32Native.ShowWindow(hwnd, Win32Native.SW_SHOW);
                    _hiddenByVirtualDesktop.Remove(hwnd);
                }
            }
        }

        if (_activeDesktopId == desktopId)
        {
            SwitchToDesktop(1);
        }

        _desktops.Remove(target);
        SyncAndRefreshView();
    }

    private void OnWindowCardClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep && FindAncestor<Button>(dep) is not null) return;
        if (sender is FrameworkElement { DataContext: TaskViewWindowCard card })
        {
            CloseTaskView();
            ActivateTargetWindow(card.Handle);
        }
    }

    private void OnWindowCardCloseClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { Tag: IntPtr hwnd })
        {
            if (_onCloseWindow is not null)
            {
                _onCloseWindow(hwnd);
            }
            else if (ShellWin32.IsWindow(hwnd))
            {
                Win32Native.PostMessage(hwnd, Win32Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }

            foreach (var d in _desktops)
            {
                d.WindowHandles.Remove(hwnd);
            }
            _hiddenByVirtualDesktop.Remove(hwnd);

            var card = _windowCards.FirstOrDefault(c => c.Handle == hwnd);
            if (card is not null)
            {
                _windowCards.Remove(card);
            }

            GetActiveDesktop().WindowCount = GetActiveDesktop().WindowHandles.Count;
            TxtWindowSummary.Text = _windowCards.Count == 1 ? "1 otwarte okno" : $"{_windowCards.Count} otwartych okien";
            EmptyDesktopNotice.Visibility = _windowCards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void ActivateTargetWindow(IntPtr hwnd)
    {
        if (_onActivateWindow is not null)
        {
            _onActivateWindow(hwnd);
            return;
        }

        if (!ShellWin32.IsWindow(hwnd)) return;
        try
        {
            if (Win32Native.IsIconic(hwnd))
            {
                Win32Native.ShowWindow(hwnd, Win32Native.SW_RESTORE);
            }
            Win32Native.AllowSetForegroundWindow(Win32Native.ASFW_ANY);
            Win32Native.BringWindowToTop(hwnd);
            Win32Native.SetForegroundWindow(hwnd);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("TaskView", $"Nie udało się aktywować okna 0x{hwnd:X}.", ex);
        }
    }

    private void OnCloseTaskViewClick(object sender, RoutedEventArgs e)
    {
        CloseTaskView();
    }

    private void OnDismissStatusBannerClick(object sender, RoutedEventArgs e)
    {
        StatusBanner.Visibility = Visibility.Collapsed;
    }

    private void OnBackdropMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, RootOverlay))
        {
            CloseTaskView();
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseTaskView();
        }
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match) return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}
