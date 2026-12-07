using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using ZsaOs.Core.Models;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Windows;

/// <summary>
/// Minimal floating Indeks corner tab + native Win32 system-tray icon shown while
/// ZSA OS 9.4.2 is running in persistent Interactive Live Wallpaper Windows Mode.
/// Offers 1-click return to ZSA OS 9.4.2 or clean shutdown of the live wallpaper.
/// </summary>
public partial class WindowsModeControlWindow : Window
{
    private const uint TrayIconUid = 0x5A5A0920;

    private readonly Action _onRestoreZsaShell;
    private readonly Action _onDisableWallpaperAndExit;

    private HwndSource? _hwndSource;
    private IntPtr _trayIconHandle = IntPtr.Zero;
    private bool _trayIconAdded;

    public WindowsModeControlWindow(
        Action onRestoreZsaShell,
        Action onDisableWallpaperAndExit)
    {
        InitializeComponent();
        _onRestoreZsaShell = onRestoreZsaShell;
        _onDisableWallpaperAndExit = onDisableWallpaperAndExit;

        SourceInitialized += OnSourceInitialized;
        Loaded += (_, _) => PositionCornerTab();
        Closed += (_, _) => CleanupTrayIcon();
    }

    public void ApplyTheme(ZsaStateSnapshot snapshot)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => ApplyTheme(snapshot));
            return;
        }

        ZsaOs.Indeks.IndeksPalette.Apply(this, snapshot.ActiveTheme, snapshot.IsPremium);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            var exStyle = ShellWin32.GetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE);
            ShellWin32.SetWindowLong(hwnd, ShellWin32.GWL_EXSTYLE, exStyle | ShellWin32.WS_EX_TOOLWINDOW);

            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WndProc);

            RegisterWin32TrayIcon(hwnd);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WindowsModeControl", "Błąd inicjalizacji kontrolki trybu Windows.", ex);
        }
    }

    private void RegisterWin32TrayIcon(IntPtr hwnd)
    {
        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "icons", "app.ico");
            if (File.Exists(iconPath))
            {
                _trayIconHandle = ShellWin32.LoadImage(
                    IntPtr.Zero,
                    iconPath,
                    ShellWin32.IMAGE_ICON,
                    16,
                    16,
                    ShellWin32.LR_LOADFROMFILE);
            }

            if (_trayIconHandle == IntPtr.Zero)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
                {
                    var small = new IntPtr[1];
                    if (ShellWin32.ExtractIconEx(exePath, 0, null, small, 1) > 0)
                    {
                        _trayIconHandle = small[0];
                    }
                }
            }

            var nid = new ShellWin32.NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<ShellWin32.NOTIFYICONDATA>(),
                hWnd = hwnd,
                uID = TrayIconUid,
                uFlags = ShellWin32.NIF_MESSAGE | ShellWin32.NIF_TIP | (_trayIconHandle != IntPtr.Zero ? ShellWin32.NIF_ICON : 0u),
                uCallbackMessage = ShellWin32.WM_ZSA_TRAY_CALLBACK,
                hIcon = _trayIconHandle,
                szTip = "ZSA OS 9.4.2 — Żywa tapeta aktywna (kliknij, aby wrócić)"
            };

            _trayIconAdded = ShellWin32.Shell_NotifyIcon(ShellWin32.NIM_ADD, ref nid);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WindowsModeControl", "Nie udało się dodać ikony zasobnika Windows (pozostaje zakładka Indeks).", ex);
        }
    }

    private void CleanupTrayIcon()
    {
        if (_hwndSource is not null)
        {
            _hwndSource.RemoveHook(WndProc);
            _hwndSource = null;
        }

        if (_trayIconAdded)
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                var nid = new ShellWin32.NOTIFYICONDATA
                {
                    cbSize = (uint)Marshal.SizeOf<ShellWin32.NOTIFYICONDATA>(),
                    hWnd = hwnd,
                    uID = TrayIconUid
                };
                ShellWin32.Shell_NotifyIcon(ShellWin32.NIM_DELETE, ref nid);
            }
            catch
            {
                // Ignore cleanup failure
            }
            _trayIconAdded = false;
        }

        if (_trayIconHandle != IntPtr.Zero)
        {
            try { ShellWin32.DestroyIcon(_trayIconHandle); } catch { }
            _trayIconHandle = IntPtr.Zero;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if ((uint)msg == ShellWin32.WM_ZSA_TRAY_CALLBACK)
        {
            uint mouseMsg = (uint)(lParam.ToInt64() & 0xFFFF);
            if (mouseMsg == ShellWin32.WM_LBUTTONDBLCLK)
            {
                handled = true;
                Dispatcher.BeginInvoke(() =>
                {
                    ActionPopup.IsOpen = false;
                    _onRestoreZsaShell();
                });
                return IntPtr.Zero;
            }

            if (mouseMsg is ShellWin32.WM_LBUTTONUP or ShellWin32.WM_RBUTTONUP or ShellWin32.WM_CONTEXTMENU)
            {
                handled = true;
                Dispatcher.BeginInvoke(() =>
                {
                    PositionCornerTab();
                    Activate();
                    ActionPopup.IsOpen = true;
                });
                return IntPtr.Zero;
            }
        }

        return IntPtr.Zero;
    }

    private void PositionCornerTab()
    {
        UpdateLayout();
        var wa = SystemParameters.WorkArea;
        double w = ActualWidth > 10 ? ActualWidth : 96;
        double h = ActualHeight > 10 ? ActualHeight : 28;
        Left = Math.Max(wa.Left + 8, wa.Right - w - 12);
        Top = Math.Max(wa.Top + 8, wa.Bottom - h - 10);
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        ActionPopup.IsOpen = !ActionPopup.IsOpen;
    }

    private void OnRestoreZsaClick(object sender, RoutedEventArgs e)
    {
        ActionPopup.IsOpen = false;
        _onRestoreZsaShell();
    }

    private void OnDisableAndCloseClick(object sender, RoutedEventArgs e)
    {
        ActionPopup.IsOpen = false;
        _onDisableWallpaperAndExit();
    }
}
