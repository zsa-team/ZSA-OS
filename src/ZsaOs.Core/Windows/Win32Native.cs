using System.Runtime.InteropServices;
using System.Text;

namespace ZsaOs.Core.Windows;

public sealed record DesktopWallpaperHostInfo(
    IntPtr HostHwnd,
    IntPtr ShellDefViewHwnd,
    bool IsWin11RaisedMode,
    string DiagnosticInfo);

[StructLayout(LayoutKind.Sequential)]
public struct RECT
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public bool IsNonEmpty => Width > 0 && Height > 0;
}

[StructLayout(LayoutKind.Sequential)]
public struct POINT
{
    public int X;
    public int Y;
}

public static class Win32Native
{
    public const uint SPI_GETDESKWALLPAPER = 0x0073;
    public const uint SPI_SETDESKWALLPAPER = 0x0014;
    public const uint SPI_SETCURSORS = 0x0057;
    public const uint SPIF_UPDATEINIFILE = 0x01;
    public const uint SPIF_SENDCHANGE = 0x02;

    public const int SW_HIDE = 0;
    public const int SW_SHOW = 5;
    public const int SW_MINIMIZE = 6;
    public const int SW_RESTORE = 9;

    public const uint SMTO_NORMAL = 0x0000;
    public const uint SMTO_BLOCK = 0x0001;
    public const uint SMTO_ABORTIFHUNG = 0x0002;
    public const uint WM_GETTEXT = 0x000D;
    public const uint WM_GETTEXTLENGTH = 0x000E;
    public const uint WM_SPAWN_WORKER = 0x052C;
    public const uint WM_CLOSE = 0x0010;

    public const int SHCNE_ASSOCCHANGED = 0x08000000;
    public const uint SHCNF_IDLIST = 0x0000;

    public const int COLOR_DESKTOP = 1;

    public const int GWL_STYLE = -16;
    public const int GWL_EXSTYLE = -20;
    public const uint WS_EX_TRANSPARENT = 0x00000020;
    public const uint WS_EX_TOOLWINDOW = 0x00000080;
    public const uint WS_EX_APPWINDOW = 0x00040000;
    public const uint WS_EX_LAYERED = 0x00080000;
    public const uint WS_EX_NOACTIVATE = 0x08000000;

    public const uint GW_OWNER = 4;
    public const int DWMWA_CLOAKED = 14;
    public const int ASFW_ANY = -1;

    public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    public const uint EVENT_OBJECT_NAMECHANGE = 0x800C;
    public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    public const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

    public static readonly IntPtr HWND_BOTTOM = new(1);
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    public delegate void WinEventDelegate(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string? pvParam, uint fWinIni);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, StringBuilder pvParam, uint fWinIni);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SendMessageTimeout(
        IntPtr hWnd,
        uint msg,
        UIntPtr wParam,
        IntPtr lParam,
        uint fuFlags,
        uint uTimeout,
        out UIntPtr lpdwResult);

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr SendMessageTimeout(
        IntPtr hWnd,
        uint msg,
        IntPtr wParam,
        StringBuilder lParam,
        uint fuFlags,
        uint uTimeout,
        out IntPtr lpdwResult);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetSysColors(int cElements, int[] lpaElements, uint[] lpaRgbValues);

    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)]
    public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr", SetLastError = true)]
    public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool AllowSetForegroundWindow(int dwProcessId);

    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    public static extern IntPtr SetWinEventHook(
        uint eventMin,
        uint eventMax,
        IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [DllImport("user32.dll")]
    public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    public static IntPtr GetWindowLongPtrSafe(IntPtr hWnd, int nIndex)
    {
        return IntPtr.Size == 8 ? GetWindowLongPtr(hWnd, nIndex) : new IntPtr(GetWindowLong(hWnd, nIndex));
    }

    public static string GetWindowClassName(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero) return string.Empty;
        var sb = new StringBuilder(256);
        int len = GetClassName(hWnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString() : string.Empty;
    }

    public static bool IsWindowVisibleWithNonZeroRect(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero || !IsWindowVisible(hWnd))
        {
            return false;
        }

        return GetWindowRect(hWnd, out var rect) && rect.IsNonEmpty;
    }

    public static string GetCurrentWallpaperPath()
    {
        var sb = new StringBuilder(512);
        SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0);
        return sb.ToString().TrimEnd('\0');
    }

    public static bool SetWallpaper(string imagePath)
    {
        if (imagePath is null)
        {
            return false;
        }

        var trimmed = imagePath.Trim();
        if (trimmed.Length == 0)
        {
            return SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, string.Empty, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }

        if (!File.Exists(trimmed))
        {
            return false;
        }

        return SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, trimmed, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
    }

    public static bool SetDesktopBackgroundColor(string? rgbSpaceSeparated)
    {
        if (string.IsNullOrWhiteSpace(rgbSpaceSeparated))
        {
            return false;
        }

        var parts = rgbSpaceSeparated.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 3 ||
            !byte.TryParse(parts[0], out byte r) ||
            !byte.TryParse(parts[1], out byte g) ||
            !byte.TryParse(parts[2], out byte b))
        {
            return false;
        }

        uint colorRef = (uint)(r | (g << 8) | (b << 16));
        return SetSysColors(1, new[] { COLOR_DESKTOP }, new[] { colorRef });
    }

    public static void RefreshCursors()
    {
        SystemParametersInfo(SPI_SETCURSORS, 0, (string?)null, SPIF_SENDCHANGE);
    }

    public static void RefreshShellIcons()
    {
        SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>
    /// Queries a window's title safely without blocking or failing UIPI on elevated processes.
    /// First reads directly from Win32k kernel memory via GetWindowText (0ms, UIPI-safe on foreign HWNDs),
    /// and falls back to SendMessageTimeout(WM_GETTEXT, SMTO_ABORTIFHUNG, timeoutMs) only if empty.
    /// </summary>
    public static string SafeGetWindowTitle(IntPtr hWnd, uint timeoutMs = 80)
    {
        if (hWnd == IntPtr.Zero) return string.Empty;
        try
        {
            const int maxChars = 512;
            var sb = new StringBuilder(maxChars);
            int directLen = GetWindowText(hWnd, sb, maxChars);
            if (directLen > 0)
            {
                var directTitle = sb.ToString();
                if (!string.IsNullOrWhiteSpace(directTitle))
                {
                    return directTitle;
                }
            }

            sb.Clear();
            IntPtr ok = SendMessageTimeout(
                hWnd,
                WM_GETTEXT,
                new IntPtr(maxChars),
                sb,
                SMTO_ABORTIFHUNG,
                timeoutMs,
                out IntPtr charsCopied);

            if (ok == IntPtr.Zero || charsCopied == IntPtr.Zero)
            {
                return string.Empty;
            }

            return sb.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string GetWindowTitle(IntPtr hWnd) => SafeGetWindowTitle(hWnd);

    /// <summary>
    /// Locates the desktop wallpaper host window behind SHELLDLL_DefView.
    /// Fixes the Windows 11 23H2/24H2/25H2 invisible WorkerW bug by detecting Win11 raised desktop mode
    /// (where Progman directly owns SHELLDLL_DefView) and validating visibility + non-zero bounds on classic WorkerW.
    /// </summary>
    public static DesktopWallpaperHostInfo FindDesktopWallpaperHost()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
        {
            return new DesktopWallpaperHostInfo(IntPtr.Zero, IntPtr.Zero, false, "Progman window not found.");
        }

        // 1. Ask Progman to spawn desktop wallpaper WorkerW (Win10 + Win11 raised desktop)
        SendMessageTimeout(progman, WM_SPAWN_WORKER, new UIntPtr(0xD), new IntPtr(0x1), SMTO_NORMAL, 1000, out _);

        // 2. Check if Progman itself directly owns SHELLDLL_DefView (Windows 11 24H2+ raised desktop mode)
        IntPtr directDefView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (directDefView != IntPtr.Zero)
        {
            IntPtr childWorker = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            bool childWorkerVisible = IsWindowVisibleWithNonZeroRect(childWorker);
            string diag = $"Win11 raised mode: Progman=0x{progman:X}, DefView=0x{directDefView:X}, ChildWorkerW=0x{childWorker:X} (visibleNonZero={childWorkerVisible}).";

            // Return Progman so TvWallpaperWindow can SetParent(hwnd, Progman) and SetWindowPos(hwnd, ShellDefViewHwnd, ...)
            return new DesktopWallpaperHostInfo(
                HostHwnd: progman,
                ShellDefViewHwnd: directDefView,
                IsWin11RaisedMode: true,
                DiagnosticInfo: diag);
        }

        // 3. Windows 10 / Win11 <=23H2 classic hierarchy: also send 0x052C(0, 0)
        SendMessageTimeout(progman, WM_SPAWN_WORKER, UIntPtr.Zero, IntPtr.Zero, SMTO_NORMAL, 1000, out _);

        IntPtr defViewOwner = IntPtr.Zero;
        IntPtr shellDefView = IntPtr.Zero;
        IntPtr workerW = IntPtr.Zero;

        EnumWindows((topHandle, _) =>
        {
            IntPtr sv = FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (sv != IntPtr.Zero)
            {
                defViewOwner = topHandle;
                shellDefView = sv;
                workerW = FindWindowEx(IntPtr.Zero, topHandle, "WorkerW", null);
                return false;
            }
            return true;
        }, IntPtr.Zero);

        if (workerW != IntPtr.Zero && IsWindowVisibleWithNonZeroRect(workerW))
        {
            GetWindowRect(workerW, out var rect);
            return new DesktopWallpaperHostInfo(
                HostHwnd: workerW,
                ShellDefViewHwnd: shellDefView,
                IsWin11RaisedMode: false,
                DiagnosticInfo: $"Classic WorkerW mode: WorkerW=0x{workerW:X} ({rect.Width}x{rect.Height}), DefViewOwner=0x{defViewOwner:X}, DefView=0x{shellDefView:X}.");
        }

        // Never return an invisible or 0x0 WorkerW — signal fallback to borderless bottom-most desktop mode
        string fallbackDiag = workerW == IntPtr.Zero
            ? $"Classic WorkerW not found (Progman=0x{progman:X}, DefViewOwner=0x{defViewOwner:X}); falling back to borderless desktop mode."
            : $"Classic WorkerW=0x{workerW:X} is invisible or 0x0; falling back to borderless desktop mode.";

        return new DesktopWallpaperHostInfo(
            HostHwnd: IntPtr.Zero,
            ShellDefViewHwnd: shellDefView,
            IsWin11RaisedMode: false,
            DiagnosticInfo: fallbackDiag);
    }

    /// <summary>
    /// Locates the desktop WorkerW handle behind SHELLDLL_DefView for live wallpaper hosting.
    /// Delegates to <see cref="FindDesktopWallpaperHost"/> for backward compatibility.
    /// </summary>
    public static IntPtr FindWorkerW() => FindDesktopWallpaperHost().HostHwnd;
}
