using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell.Windows;

public sealed class SwitcherWindowTile : INotifyPropertyChanged
{
    private bool _isSelected;

    public IntPtr Handle { get; init; }
    public string Title { get; init; } = string.Empty;
    public string ProcessName { get; init; } = string.Empty;
    public string ProcessTag => string.IsNullOrWhiteSpace(ProcessName) ? "OKNO" : ProcessName.ToUpperInvariant();
    public bool IsMinimized { get; init; }
    public bool IsActive { get; init; }
    public string StateTag => IsMinimized ? "MIN" : (IsActive ? "AKTYWNE" : string.Empty);
    public ImageSource? Icon { get; init; }
    public bool HasIcon => Icon is not null;
    public string FallbackGlyph => string.IsNullOrWhiteSpace(Title) ? "A" : char.ToUpperInvariant(Title[0]).ToString();

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class AltTabSwitcherWindow : Window
{
    private const uint QueryTimeoutMs = 40;

    private static readonly HashSet<string> ExcludedClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "ApplicationManager_ImmersiveShellWindow",
        "Windows.UI.Core.CoreWindow",
        "EdgeUiInputTopWndClass",
        "NativeHWNDHost",
        "NotifyIconOverflowWindow"
    };

    private static readonly HashSet<string> ExcludedTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "ZsaBar",
        "ZSA NEWS TV",
        "TvWallpaperWindow",
        "Pan ZSA",
        "MascotWindow",
        "Menu Start ZSA OS",
        "StartMenuWindow",
        "TrayFlyoutWindow",
        "Panel Zasobnika ZSA OS",
        "Przełącznik okien ZSA OS",
        "Widok zadań ZSA OS",
        "Przejście pulpitu ZSA OS",
        "DesktopTransitionOverlayWindow",
        "Program Manager",
        "Microsoft Text Input Application"
    };

    private static readonly SolidColorBrush NormalPillBg = Freeze(new SolidColorBrush(Color.FromRgb(0xE6, 0xEA, 0xF7)));
    private static readonly SolidColorBrush NormalPillFg = Freeze(new SolidColorBrush(Color.FromRgb(0x26, 0x48, 0xC7)));
    private static readonly SolidColorBrush IncognitoPillBg = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0x24, 0x21)));
    private static readonly SolidColorBrush IncognitoPillFg = Freeze(new SolidColorBrush(Color.FromRgb(0xFC, 0xFA, 0xF3)));

    private readonly Func<IReadOnlyList<TrackedWindowItem>>? _externalWindowsProvider;
    private readonly Action<IntPtr>? _onActivateWindow;
    private readonly Action<IntPtr>? _onCloseWindow;
    private readonly Action? _onCancelled;
    private readonly Func<IntPtr, bool>? _isWindowOnActiveDesktop;
    private readonly Func<(string Name, bool IsIncognito)>? _getActiveDesktopInfo;
    private readonly ObservableCollection<SwitcherWindowTile> _tiles = new();

    private int _selectedIndex = -1;
    private bool _allowClose;

    public bool IsSwitcherActive => IsVisible;

    public AltTabSwitcherWindow(
        Func<IReadOnlyList<TrackedWindowItem>>? getWindows = null,
        Action<IntPtr>? onActivateWindow = null,
        Action<IntPtr>? onCloseWindow = null,
        Action? onCancelled = null,
        Func<IntPtr, bool>? isWindowOnActiveDesktop = null,
        Func<(string Name, bool IsIncognito)>? getActiveDesktopInfo = null)
    {
        InitializeComponent();
        _externalWindowsProvider = getWindows;
        _onActivateWindow = onActivateWindow;
        _onCloseWindow = onCloseWindow;
        _onCancelled = onCancelled;
        _isWindowOnActiveDesktop = isWindowOnActiveDesktop;
        _getActiveDesktopInfo = getActiveDesktopInfo;

        WindowsItems.ItemsSource = _tiles;
        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                CancelSelection();
            }
        };
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    public void StepSelection(bool reverse)
    {
        if (!IsVisible)
        {
            RefreshWindows();
            if (_tiles.Count == 0)
            {
                TxtEmptyState.Visibility = Visibility.Visible;
                ShowAnimated();
                return;
            }

            TxtEmptyState.Visibility = Visibility.Collapsed;
            int initialIndex = _tiles.Count > 1
                ? (reverse ? _tiles.Count - 1 : 1)
                : 0;
            SetSelectedIndex(initialIndex);
            ShowAnimated();
            return;
        }

        if (_tiles.Count == 0) return;

        int next = reverse
            ? (_selectedIndex <= 0 ? _tiles.Count - 1 : _selectedIndex - 1)
            : (_selectedIndex + 1) % _tiles.Count;
        SetSelectedIndex(next);
    }

    public void CommitSelection()
    {
        if (!IsVisible) return;

        IntPtr targetHwnd = (_selectedIndex >= 0 && _selectedIndex < _tiles.Count)
            ? _tiles[_selectedIndex].Handle
            : IntPtr.Zero;

        Hide();
        _onCancelled?.Invoke();

        if (targetHwnd != IntPtr.Zero)
        {
            ActivateTargetWindow(targetHwnd);
        }
    }

    public void CancelSelection()
    {
        if (IsVisible)
        {
            Hide();
        }
        _onCancelled?.Invoke();
    }

    private void ShowAnimated()
    {
        RootCard.BeginAnimation(OpacityProperty, null);
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        CardTranslate.BeginAnimation(TranslateTransform.YProperty, null);

        RootCard.Opacity = 0;
        CardScale.ScaleX = 0.96;
        CardScale.ScaleY = 0.96;
        CardTranslate.Y = 12;

        Show();
        CenterOnPrimaryScreen();
        Activate();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fadeAnim = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(145)) { EasingFunction = ease };
        var scaleXAnim = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(155)) { EasingFunction = ease };
        var scaleYAnim = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(155)) { EasingFunction = ease };
        var slideYAnim = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease };

        RootCard.BeginAnimation(OpacityProperty, fadeAnim);
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);
        CardTranslate.BeginAnimation(TranslateTransform.YProperty, slideYAnim);
    }

    private void CenterOnPrimaryScreen()
    {
        UpdateLayout();
        double w = ActualWidth > 0 ? ActualWidth : 640;
        double h = ActualHeight > 0 ? ActualHeight : 240;
        Left = Math.Max(16, (SystemParameters.PrimaryScreenWidth - w) / 2);
        Top = Math.Max(16, (SystemParameters.PrimaryScreenHeight - h - 48) / 2);
    }

    private void RefreshWindows()
    {
        _tiles.Clear();
        _selectedIndex = -1;

        UpdateDesktopBadge();

        var items = _externalWindowsProvider is not null
            ? _externalWindowsProvider()
            : EnumerateUserWindowsLive();

        // Filter strictly to windows belonging to the active virtual desktop,
        // and put currently active window first so Alt+Tab naturally jumps to index 1
        var ordered = items
            .Where(w => w.Handle != IntPtr.Zero &&
                        ShellWin32.IsWindow(w.Handle) &&
                        (_isWindowOnActiveDesktop is null || _isWindowOnActiveDesktop(w.Handle)))
            .OrderByDescending(w => w.IsActive)
            .ThenBy(w => w.IsMinimized)
            .ToList();

        foreach (var item in ordered)
        {
            _tiles.Add(new SwitcherWindowTile
            {
                Handle = item.Handle,
                Title = item.Title,
                ProcessName = item.ProcessName,
                IsActive = item.IsActive,
                IsMinimized = item.IsMinimized,
                Icon = item.Icon
            });
        }

        TxtWindowCount.Text = _tiles.Count.ToString();
        TxtSelectedTitle.Text = _tiles.Count == 0 ? "Brak otwartych okien na aktywnym pulpicie" : _tiles[0].Title;
    }

    private void UpdateDesktopBadge()
    {
        var (name, isIncognito) = _getActiveDesktopInfo is not null
            ? _getActiveDesktopInfo()
            : ("Pulpit 1", false);

        if (isIncognito)
        {
            TxtActiveDesktopPill.Text = "PULPIT INCOGNITO";
            TxtActiveDesktopPill.Foreground = IncognitoPillFg;
            ActiveDesktopPill.Background = IncognitoPillBg;
            IncognitoPillShield.Visibility = Visibility.Visible;
        }
        else
        {
            TxtActiveDesktopPill.Text = string.IsNullOrWhiteSpace(name) ? "PULPIT 1" : name.Trim().ToUpperInvariant();
            TxtActiveDesktopPill.Foreground = NormalPillFg;
            ActiveDesktopPill.Background = NormalPillBg;
            IncognitoPillShield.Visibility = Visibility.Collapsed;
        }
    }

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    private void SetSelectedIndex(int index)
    {
        if (_tiles.Count == 0)
        {
            _selectedIndex = -1;
            TxtSelectedTitle.Text = "Brak otwartych okien";
            return;
        }

        index = Math.Clamp(index, 0, _tiles.Count - 1);
        for (int i = 0; i < _tiles.Count; i++)
        {
            _tiles[i].IsSelected = i == index;
        }

        _selectedIndex = index;
        TxtSelectedTitle.Text = $"{_tiles[index].Title}  [{_tiles[index].ProcessTag}]";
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
            ZsaLogger.LogWarn("AltTab", $"Nie udało się aktywować okna 0x{hwnd:X}.", ex);
        }
    }

    private void CloseTargetWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        if (_onCloseWindow is not null)
        {
            _onCloseWindow(hwnd);
        }
        else if (ShellWin32.IsWindow(hwnd))
        {
            Win32Native.PostMessage(hwnd, Win32Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }

        var existing = _tiles.FirstOrDefault(t => t.Handle == hwnd);
        if (existing is not null)
        {
            int removedIdx = _tiles.IndexOf(existing);
            _tiles.RemoveAt(removedIdx);
            TxtWindowCount.Text = _tiles.Count.ToString();
            if (_tiles.Count == 0)
            {
                TxtEmptyState.Visibility = Visibility.Visible;
                _selectedIndex = -1;
                TxtSelectedTitle.Text = "Brak otwartych okien";
            }
            else
            {
                SetSelectedIndex(Math.Min(removedIdx, _tiles.Count - 1));
            }
        }
    }

    private void OnTileMouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SwitcherWindowTile tile })
        {
            int idx = _tiles.IndexOf(tile);
            if (idx >= 0) SetSelectedIndex(idx);
        }
    }

    private void OnTileMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep && FindAncestor<Button>(dep) is not null)
        {
            return;
        }

        if (sender is FrameworkElement { DataContext: SwitcherWindowTile tile })
        {
            int idx = _tiles.IndexOf(tile);
            if (idx >= 0) SetSelectedIndex(idx);
            CommitSelection();
        }
    }

    private void OnTileCloseClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is Button { Tag: IntPtr hwnd })
        {
            CloseTargetWindow(hwnd);
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                CancelSelection();
                break;
            case Key.Enter:
                e.Handled = true;
                CommitSelection();
                break;
            case Key.Tab:
                e.Handled = true;
                StepSelection((Keyboard.Modifiers & ModifierKeys.Shift) != 0);
                break;
            case Key.Right:
            case Key.Down:
                e.Handled = true;
                StepSelection(reverse: false);
                break;
            case Key.Left:
            case Key.Up:
                e.Handled = true;
                StepSelection(reverse: true);
                break;
            case Key.Delete:
                e.Handled = true;
                if (_selectedIndex >= 0 && _selectedIndex < _tiles.Count)
                {
                    CloseTargetWindow(_tiles[_selectedIndex].Handle);
                }
                break;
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

    internal static List<TrackedWindowItem> EnumerateUserWindowsLive()
    {
        var results = new List<TrackedWindowItem>();
        IntPtr foreground = Win32Native.GetForegroundWindow();
        int ownPid = Environment.ProcessId;

        Win32Native.EnumWindows((hwnd, _) =>
        {
            if (hwnd == IntPtr.Zero || !Win32Native.IsWindowVisible(hwnd)) return true;

            long exStyle = Win32Native.GetWindowLongPtrSafe(hwnd, Win32Native.GWL_EXSTYLE).ToInt64();
            if ((exStyle & Win32Native.WS_EX_TOOLWINDOW) != 0) return true;

            bool isAppWindow = (exStyle & Win32Native.WS_EX_APPWINDOW) != 0;
            IntPtr owner = Win32Native.GetWindow(hwnd, Win32Native.GW_OWNER);
            if (owner != IntPtr.Zero && !isAppWindow) return true;

            if (Win32Native.DwmGetWindowAttribute(hwnd, Win32Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 &&
                cloaked != 0)
            {
                return true;
            }

            string title = Win32Native.SafeGetWindowTitle(hwnd, QueryTimeoutMs).Trim();
            if (string.IsNullOrWhiteSpace(title) || ExcludedTitles.Contains(title)) return true;

            string className = Win32Native.GetWindowClassName(hwnd);
            if (ExcludedClassNames.Contains(className)) return true;

            Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
            string processName = pid == (uint)ownPid ? "ZSA_OS" : string.Empty;
            string? exePath = null;

            if (pid != 0 && pid != (uint)ownPid)
            {
                try
                {
                    using var proc = Process.GetProcessById((int)pid);
                    processName = proc.ProcessName;
                    try { exePath = proc.MainModule?.FileName; } catch { }
                }
                catch { }
            }

            bool isMinimized = Win32Native.IsIconic(hwnd);
            bool isActive = hwnd == foreground && !isMinimized;
            ImageSource? icon = ExtractWindowIcon(hwnd, exePath);

            results.Add(new TrackedWindowItem
            {
                Handle = hwnd,
                Title = title,
                ProcessName = processName,
                IsActive = isActive,
                IsMinimized = isMinimized,
                Icon = icon
            });

            return true;
        }, IntPtr.Zero);

        return results;
    }

    internal static ImageSource? ExtractWindowIcon(IntPtr hwnd, string? exePath)
    {
        IntPtr hIcon = QueryWindowIcon(hwnd, ShellWin32.ICON_BIG);
        if (hIcon == IntPtr.Zero) hIcon = QueryWindowIcon(hwnd, ShellWin32.ICON_SMALL2);
        if (hIcon == IntPtr.Zero) hIcon = QueryWindowIcon(hwnd, ShellWin32.ICON_SMALL);
        if (hIcon == IntPtr.Zero) hIcon = ShellWin32.GetClassLongPtrSafe(hwnd, ShellWin32.GCLP_HICON);
        if (hIcon == IntPtr.Zero) hIcon = ShellWin32.GetClassLongPtrSafe(hwnd, ShellWin32.GCLP_HICONSM);

        if (hIcon != IntPtr.Zero)
        {
            var bmp = CreateBitmapFromHIcon(hIcon);
            if (bmp is not null) return bmp;
        }

        if (!string.IsNullOrWhiteSpace(exePath))
        {
            IntPtr[] large = new IntPtr[1];
            IntPtr[] small = new IntPtr[1];
            try
            {
                if (ShellWin32.ExtractIconEx(exePath, 0, large, small, 1) > 0)
                {
                    IntPtr chosen = large[0] != IntPtr.Zero ? large[0] : small[0];
                    if (chosen != IntPtr.Zero) return CreateBitmapFromHIcon(chosen);
                }
            }
            catch { }
            finally
            {
                if (large[0] != IntPtr.Zero) ShellWin32.DestroyIcon(large[0]);
                if (small[0] != IntPtr.Zero) ShellWin32.DestroyIcon(small[0]);
            }
        }

        return null;
    }

    private static IntPtr QueryWindowIcon(IntPtr hwnd, int iconType)
    {
        try
        {
            IntPtr ok = Win32Native.SendMessageTimeout(
                hwnd,
                ShellWin32.WM_GETICON,
                new UIntPtr((uint)iconType),
                IntPtr.Zero,
                ShellWin32.SMTO_ABORTIFHUNG | ShellWin32.SMTO_BLOCK,
                QueryTimeoutMs,
                out UIntPtr result);
            return ok != IntPtr.Zero ? unchecked((IntPtr)(long)result.ToUInt64()) : IntPtr.Zero;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    private static ImageSource? CreateBitmapFromHIcon(IntPtr hIcon)
    {
        try
        {
            var bmp = Imaging.CreateBitmapSourceFromHIcon(
                hIcon,
                Int32Rect.Empty,
                BitmapSizeOptions.FromWidthAndHeight(32, 32));
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}
