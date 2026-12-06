using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Manages Windows primary monitor WorkArea reservation (reserving bottom 48px DPI-scaled for ZsaBar)
/// and real-time fullscreen / wallpaper occlusion detection for ZSA OS 9.4.0.
/// </summary>
public sealed class WorkAreaAndFullscreenService : IDisposable
{
    private const uint SPI_SETWORKAREA = 0x002F;
    private const uint SPI_GETWORKAREA = 0x0030;
    private const uint SPIF_SENDCHANGE = 0x0002;
    private const uint MONITOR_DEFAULTTOPRIMARY = 0x00000001;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const uint MONITORINFOF_PRIMARY = 0x00000001;
    private const int FullscreenTolerancePx = 2;

    private static readonly HashSet<string> ExcludedClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "ApplicationManager_ImmersiveShellWindow",
        "EdgeUiInputTopWndClass"
    };

    private static readonly HashSet<string> ExcludedTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "ZsaBar",
        "ZSA NEWS TV",
        "TvWallpaperWindow",
        "TaskViewWindow",
        "Widok zadań ZSA OS",
        "AltTabSwitcherWindow",
        "Przełącznik okien ZSA OS",
        "DesktopTransitionOverlayWindow",
        "Przejście pulpitu ZSA OS",
        "BootExamWindow",
        "Egzamin Startowy ZSA OS",
        "Program Manager",
        "Menu Start ZSA OS",
        "StartMenuWindow",
        "TrayFlyoutWindow",
        "Panel Zasobnika ZSA OS"
    };

    private readonly DispatcherTimer _pollTimer;
    private RECT _originalWorkArea;
    private bool _hasOriginalWorkArea;
    private bool _workAreaReserved;
    private bool _html5FullscreenActive;
    private bool _windowFullscreenActive;
    private bool _isFullscreenActive;
    private bool _isWallpaperOccluded;
    private bool _disposed;

    public bool IsFullscreenActive => _isFullscreenActive;
    public bool IsWallpaperOccluded => _isWallpaperOccluded;

    public event Action<bool>? FullscreenStateChanged;
    public event Action<bool>? WallpaperOccludedChanged;

    public WorkAreaAndFullscreenService()
    {
        _pollTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _pollTimer.Tick += (_, _) => PollForegroundState();
    }

    public void Start()
    {
        if (_disposed) return;
        if (!_pollTimer.IsEnabled)
        {
            _pollTimer.Start();
            PollForegroundState();
        }
    }

    public void Stop()
    {
        if (_pollTimer.IsEnabled)
        {
            _pollTimer.Stop();
        }
    }

    /// <summary>
    /// Saves the original Windows SPI_GETWORKAREA and reserves the bottom taskbarLogicalHeight (DPI-scaled)
    /// on the primary monitor so maximized apps never hide beneath ZsaBar.
    /// </summary>
    public void ReserveTaskbarWorkArea(int taskbarLogicalHeight = 48)
    {
        if (_disposed) return;
        if (taskbarLogicalHeight < 0) taskbarLogicalHeight = 48;

        try
        {
            if (!_hasOriginalWorkArea)
            {
                var current = new RECT();
                if (SystemParametersInfoRect(SPI_GETWORKAREA, 0, ref current, 0) && current.IsNonEmpty)
                {
                    _originalWorkArea = current;
                    _hasOriginalWorkArea = true;
                }
            }

            RECT monitorRect = GetPrimaryMonitorRect();
            if (!monitorRect.IsNonEmpty) return;

            double dpiScale = GetPrimaryDpiScale(monitorRect);
            int physicalTaskbarPx = (int)Math.Round(taskbarLogicalHeight * dpiScale);

            var reserved = new RECT
            {
                Left = monitorRect.Left,
                Top = monitorRect.Top,
                Right = monitorRect.Right,
                Bottom = Math.Max(monitorRect.Top + 240, monitorRect.Bottom - physicalTaskbarPx)
            };

            if (SystemParametersInfoRect(SPI_SETWORKAREA, 0, ref reserved, SPIF_SENDCHANGE))
            {
                _workAreaReserved = true;
                ZsaLogger.LogInfo(
                    "WorkArea",
                    $"Zarezerwowano obszar roboczy dla ZsaBar: {reserved.Width}x{reserved.Height}px (pasek={physicalTaskbarPx}px, DPI={dpiScale:0.00}x).");
            }
            else
            {
                ZsaLogger.LogWarn("WorkArea", $"SystemParametersInfo(SPI_SETWORKAREA) nie powiodło się (Win32={Marshal.GetLastWin32Error()}).");
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WorkArea", "Błąd podczas rezerwacji obszaru roboczego (SPI_SETWORKAREA).", ex);
        }
    }

    /// <summary>
    /// Restores the original Windows WorkArea captured before ZsaBar reserved the bottom strip.
    /// </summary>
    public void RestoreOriginalWorkArea()
    {
        if (!_workAreaReserved && !_hasOriginalWorkArea) return;

        try
        {
            RECT target = _hasOriginalWorkArea && _originalWorkArea.IsNonEmpty
                ? _originalWorkArea
                : GetPrimaryMonitorRect();

            if (target.IsNonEmpty)
            {
                SystemParametersInfoRect(SPI_SETWORKAREA, 0, ref target, SPIF_SENDCHANGE);
                ZsaLogger.LogInfo("WorkArea", $"Przywrócono oryginalny obszar roboczy Windows ({target.Width}x{target.Height}px).");
            }
            _workAreaReserved = false;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WorkArea", "Nie udało się przywrócić oryginalnego obszaru roboczego.", ex);
        }
    }

    /// <summary>
    /// Static emergency restoration of full primary monitor WorkArea (safe to call from crash/exit handlers).
    /// </summary>
    public static void RestoreFullWorkAreaEmergency()
    {
        try
        {
            RECT fullRect = GetPrimaryMonitorRect();
            if (fullRect.IsNonEmpty)
            {
                SystemParametersInfoRect(SPI_SETWORKAREA, 0, ref fullRect, SPIF_SENDCHANGE);
            }
        }
        catch
        {
            // Never throw in emergency exit handlers
        }
    }

    /// <summary>
    /// Called by ZsaBrowserWindow when HTML5 fullscreen (e.g., YouTube video fullscreen) toggles.
    /// </summary>
    public void SetHtml5Fullscreen(bool active)
    {
        if (_disposed) return;
        if (_html5FullscreenActive == active) return;

        _html5FullscreenActive = active;
        UpdateCombinedStates(_windowFullscreenActive || _html5FullscreenActive, _isWallpaperOccluded || active);
    }

    private void PollForegroundState()
    {
        if (_disposed) return;

        try
        {
            IntPtr fg = Win32Native.GetForegroundWindow();
            bool fgFullscreen = false;
            bool occluded = false;

            if (fg != IntPtr.Zero &&
                Win32Native.IsWindowVisible(fg) &&
                !Win32Native.IsIconic(fg) &&
                !IsExcludedShellOrDesktopWindow(fg))
            {
                if (TryGetMonitorInfoForWindow(fg, out var monInfo) &&
                    (monInfo.dwFlags & MONITORINFOF_PRIMARY) != 0 &&
                    Win32Native.GetWindowRect(fg, out var winRect) &&
                    winRect.IsNonEmpty)
                {
                    var rcMon = monInfo.rcMonitor;
                    var rcWork = monInfo.rcWork;

                    // Fullscreen: covers entire primary monitor bounds within tolerance
                    bool coversFullMonitor =
                        winRect.Left <= rcMon.Left + FullscreenTolerancePx &&
                        winRect.Top <= rcMon.Top + FullscreenTolerancePx &&
                        winRect.Right >= rcMon.Right - FullscreenTolerancePx &&
                        winRect.Bottom >= rcMon.Bottom - FullscreenTolerancePx;

                    if (coversFullMonitor)
                    {
                        fgFullscreen = true;
                        occluded = true;
                    }
                    else
                    {
                        // Occluded: non-ZSA maximized or covering >= 94% of primary work area
                        bool isOwnProcess = IsOwnProcessWindow(fg);
                        if (!isOwnProcess)
                        {
                            bool isZoomed = IsZoomed(fg);
                            bool coversWorkArea =
                                winRect.Left <= rcWork.Left + 12 &&
                                winRect.Top <= rcWork.Top + 12 &&
                                winRect.Right >= rcWork.Right - 12 &&
                                winRect.Bottom >= rcWork.Bottom - 12;

                            if (isZoomed || coversWorkArea)
                            {
                                occluded = true;
                            }
                        }
                    }
                }
            }

            // If foreground is ZsaBar or another small ZSA window, still check if a non-ZSA maximized window covers primary monitor
            if (!occluded && fg != IntPtr.Zero && IsOwnProcessWindow(fg))
            {
                occluded = HasVisibleMaximizedNonZsaWindowOnPrimary();
            }

            _windowFullscreenActive = fgFullscreen;
            bool combinedFullscreen = _windowFullscreenActive || _html5FullscreenActive;
            bool combinedOccluded = occluded || combinedFullscreen;

            UpdateCombinedStates(combinedFullscreen, combinedOccluded);
        }
        catch
        {
            // Keep polling resilient against transient window destruction
        }
    }

    private void UpdateCombinedStates(bool fullscreen, bool occluded)
    {
        if (_isFullscreenActive != fullscreen)
        {
            _isFullscreenActive = fullscreen;
            FullscreenStateChanged?.Invoke(fullscreen);
        }

        if (_isWallpaperOccluded != occluded)
        {
            _isWallpaperOccluded = occluded;
            WallpaperOccludedChanged?.Invoke(occluded);
        }
    }

    private static bool HasVisibleMaximizedNonZsaWindowOnPrimary()
    {
        bool found = false;
        int ownPid = Environment.ProcessId;

        Win32Native.EnumWindows((hwnd, _) =>
        {
            if (found || hwnd == IntPtr.Zero) return false;
            if (!Win32Native.IsWindowVisible(hwnd) || Win32Native.IsIconic(hwnd)) return true;

            Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0 || pid == (uint)ownPid) return true;

            long exStyle = Win32Native.GetWindowLongPtrSafe(hwnd, Win32Native.GWL_EXSTYLE).ToInt64();
            if ((exStyle & Win32Native.WS_EX_TOOLWINDOW) != 0) return true;

            if (Win32Native.DwmGetWindowAttribute(hwnd, Win32Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 &&
                cloaked != 0)
            {
                return true;
            }

            if (IsExcludedShellOrDesktopWindow(hwnd)) return true;

            if (!TryGetMonitorInfoForWindow(hwnd, out var monInfo) ||
                (monInfo.dwFlags & MONITORINFOF_PRIMARY) == 0)
            {
                return true;
            }

            if (IsZoomed(hwnd))
            {
                found = true;
                return false;
            }

            if (Win32Native.GetWindowRect(hwnd, out var wr) && wr.IsNonEmpty)
            {
                var rcWork = monInfo.rcWork;
                if (wr.Left <= rcWork.Left + 12 &&
                    wr.Top <= rcWork.Top + 12 &&
                    wr.Right >= rcWork.Right - 12 &&
                    wr.Bottom >= rcWork.Bottom - 12)
                {
                    found = true;
                    return false;
                }
            }

            return true;
        }, IntPtr.Zero);

        return found;
    }

    private static bool IsOwnProcessWindow(IntPtr hwnd)
    {
        Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
        return pid == (uint)Environment.ProcessId;
    }

    private static bool IsExcludedShellOrDesktopWindow(IntPtr hwnd)
    {
        string className = Win32Native.GetWindowClassName(hwnd);
        if (!string.IsNullOrWhiteSpace(className) && ExcludedClassNames.Contains(className))
        {
            return true;
        }

        string title = Win32Native.SafeGetWindowTitle(hwnd, 35).Trim();
        if (!string.IsNullOrWhiteSpace(title) && ExcludedTitles.Contains(title))
        {
            return true;
        }

        // Also check WPF window type names for our own shell/overlay windows
        if (IsOwnProcessWindow(hwnd) && Application.Current is not null)
        {
            foreach (Window w in Application.Current.Windows)
            {
                try
                {
                    var wHandle = new System.Windows.Interop.WindowInteropHelper(w).Handle;
                    if (wHandle == hwnd)
                    {
                        string typeName = w.GetType().Name;
                        if (ExcludedTitles.Contains(typeName))
                        {
                            return true;
                        }
                        break;
                    }
                }
                catch
                {
                    // Ignore closing windows
                }
            }
        }

        return false;
    }

    private static RECT GetPrimaryMonitorRect()
    {
        IntPtr hMon = MonitorFromPoint(new POINT { X = 0, Y = 0 }, MONITOR_DEFAULTTOPRIMARY);
        if (hMon != IntPtr.Zero)
        {
            var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfoW(hMon, ref mi) && mi.rcMonitor.IsNonEmpty)
            {
                return mi.rcMonitor;
            }
        }

        int cx = ShellWin32.GetSystemMetrics(ShellWin32.SM_CXSCREEN);
        int cy = ShellWin32.GetSystemMetrics(ShellWin32.SM_CYSCREEN);
        return new RECT { Left = 0, Top = 0, Right = cx, Bottom = cy };
    }

    private static bool TryGetMonitorInfoForWindow(IntPtr hwnd, out MONITORINFO info)
    {
        info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        IntPtr hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        return hMon != IntPtr.Zero && GetMonitorInfoW(hMon, ref info);
    }

    private static double GetPrimaryDpiScale(RECT primaryMonitorRect)
    {
        try
        {
            uint dpi = GetDpiForSystem();
            if (dpi >= 72 && dpi <= 480)
            {
                return dpi / 96.0;
            }
        }
        catch
        {
            // Older OS fallback
        }

        double logicalH = SystemParameters.PrimaryScreenHeight;
        if (logicalH > 100 && primaryMonitorRect.Height > 100)
        {
            return Math.Clamp(primaryMonitorRect.Height / logicalH, 1.0, 4.0);
        }

        return 1.0;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        RestoreOriginalWorkArea();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public uint cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoRect(uint uiAction, uint uiParam, ref RECT pvParam, uint fWinIni);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();
}
