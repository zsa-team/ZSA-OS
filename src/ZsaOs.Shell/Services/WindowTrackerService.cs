using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed class TrackedWindowItem
{
    public IntPtr Handle { get; init; }
    public string Title { get; init; } = string.Empty;
    public string ProcessName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public bool IsMinimized { get; init; }
    public ImageSource? Icon { get; init; }
    public bool HasIcon => Icon is not null;
    public string FallbackGlyph => string.IsNullOrWhiteSpace(Title) ? "A" : char.ToUpperInvariant(Title[0]).ToString();
}

public sealed class WindowTrackerService : IDisposable
{
    private const int PollIntervalMs = 800;
    private const int DirtyCheckStepMs = 100;
    private const uint WindowTitleTimeoutMs = 40;
    private const uint WindowIconTimeoutMs = 40;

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
        "Program Manager",
        "Microsoft Text Input Application"
    };

    private readonly Dictionary<string, ImageSource?> _exeIconCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<IntPtr, ImageSource?> _hwndIconCache = new();
    private readonly Win32Native.WinEventDelegate _foregroundDelegate;

    private CancellationTokenSource? _cts;
    private Task? _workerTask;
    private IntPtr _foregroundHook = IntPtr.Zero;
    private ImageSource? _ownProcessIcon;
    private bool _ownProcessIconLoaded;
    private string _lastSignature = string.Empty;
    private int _dirtyFlag;
    private int _scanInProgress;
    private bool _disposed;

    public event Action<IReadOnlyList<TrackedWindowItem>>? WindowsChanged;

    public WindowTrackerService()
    {
        _foregroundDelegate = OnForegroundWinEvent;
    }

    public void Start()
    {
        if (_disposed) return;

        if (_foregroundHook == IntPtr.Zero)
        {
            _foregroundHook = Win32Native.SetWinEventHook(
                Win32Native.EVENT_SYSTEM_FOREGROUND,
                Win32Native.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _foregroundDelegate,
                0,
                0,
                Win32Native.WINEVENT_OUTOFCONTEXT);
        }

        if (_workerTask is null || _workerTask.IsCompleted)
        {
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            Volatile.Write(ref _dirtyFlag, 1);
            var token = _cts.Token;
            _workerTask = Task.Run(() => WorkerLoopAsync(token), token);
        }
    }

    public void Stop()
    {
        UnhookEvents();
        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // Ignore cancellation race
        }
    }

    /// <summary>
    /// Marks window list dirty for immediate asynchronous background refresh (never blocks UI thread).
    /// </summary>
    public void RequestRefresh()
    {
        if (_disposed) return;
        Volatile.Write(ref _dirtyFlag, 1);
    }

    public void ActivateOrMinimizeWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !ShellWin32.IsWindow(hwnd)) return;

        try
        {
            IntPtr foreground = Win32Native.GetForegroundWindow();
            bool isMinimized = Win32Native.IsIconic(hwnd);

            if (hwnd == foreground && !isMinimized)
            {
                Win32Native.ShowWindow(hwnd, Win32Native.SW_MINIMIZE);
            }
            else
            {
                ActivateWindow(hwnd);
                return;
            }

            RequestRefresh();
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WindowTracker", $"Nie udało się przełączyć okna 0x{hwnd:X}.", ex);
        }
    }

    public void ActivateWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !ShellWin32.IsWindow(hwnd)) return;

        try
        {
            if (Win32Native.IsIconic(hwnd))
            {
                Win32Native.ShowWindow(hwnd, Win32Native.SW_RESTORE);
            }

            Win32Native.AllowSetForegroundWindow(Win32Native.ASFW_ANY);
            Win32Native.BringWindowToTop(hwnd);
            Win32Native.SetForegroundWindow(hwnd);
            RequestRefresh();
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WindowTracker", $"Nie udało się aktywować okna 0x{hwnd:X}.", ex);
        }
    }

    public void MinimizeWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !ShellWin32.IsWindow(hwnd)) return;

        try
        {
            Win32Native.ShowWindow(hwnd, Win32Native.SW_MINIMIZE);
            RequestRefresh();
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WindowTracker", $"Nie udało się zminimalizować okna 0x{hwnd:X}.", ex);
        }
    }

    public void CloseWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !ShellWin32.IsWindow(hwnd)) return;

        try
        {
            Win32Native.PostMessage(hwnd, Win32Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            RequestRefresh();
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WindowTracker", $"Nie udało się wysłać WM_CLOSE do okna 0x{hwnd:X}.", ex);
        }
    }

    private void OnForegroundWinEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        // NEVER run EnumWindows or SendMessageTimeout inside a WinEventHook callback!
        if (_disposed) return;
        Volatile.Write(ref _dirtyFlag, 1);
    }

    private async Task WorkerLoopAsync(CancellationToken token)
    {
        int elapsedMs = PollIntervalMs;

        while (!token.IsCancellationRequested && !_disposed)
        {
            try
            {
                bool dirty = Interlocked.Exchange(ref _dirtyFlag, 0) != 0;
                if (dirty || elapsedMs >= PollIntervalMs)
                {
                    elapsedMs = 0;
                    RunNonReentrantScan();
                }

                await Task.Delay(DirtyCheckStepMs, token).ConfigureAwait(false);
                elapsedMs += DirtyCheckStepMs;
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("WindowTracker", "Błąd w wątku roboczym WindowTrackerService.", ex);
                try
                {
                    await Task.Delay(PollIntervalMs, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private void RunNonReentrantScan()
    {
        if (_disposed) return;
        if (Interlocked.CompareExchange(ref _scanInProgress, 1, 0) != 0)
        {
            return;
        }

        try
        {
            var items = EnumerateTaskbarWindows();
            var signature = BuildSignature(items);
            if (string.Equals(signature, _lastSignature, StringComparison.Ordinal))
            {
                return;
            }

            _lastSignature = signature;
            PruneDeadHwndIconCache(items);

            IReadOnlyList<TrackedWindowItem> snapshot = items.AsReadOnly();
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.HasShutdownStarted)
            {
                dispatcher.BeginInvoke(() =>
                {
                    if (!_disposed)
                    {
                        WindowsChanged?.Invoke(snapshot);
                    }
                });
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("WindowTracker", "Błąd podczas skanowania otwartych okien w tle.", ex);
        }
        finally
        {
            Volatile.Write(ref _scanInProgress, 0);
        }
    }

    private List<TrackedWindowItem> EnumerateTaskbarWindows()
    {
        var results = new List<TrackedWindowItem>();
        IntPtr foreground = Win32Native.GetForegroundWindow();
        int ownPid = Environment.ProcessId;

        Win32Native.EnumWindows((hwnd, _) =>
        {
            if (_disposed) return false;
            if (hwnd == IntPtr.Zero) return true;
            if (!Win32Native.IsWindowVisible(hwnd)) return true;

            long exStyle = Win32Native.GetWindowLongPtrSafe(hwnd, Win32Native.GWL_EXSTYLE).ToInt64();
            bool isToolWindow = (exStyle & Win32Native.WS_EX_TOOLWINDOW) != 0;
            bool isAppWindow = (exStyle & Win32Native.WS_EX_APPWINDOW) != 0;

            if (isToolWindow) return true;

            IntPtr owner = Win32Native.GetWindow(hwnd, Win32Native.GW_OWNER);
            if (owner != IntPtr.Zero && !isAppWindow) return true;

            if (Win32Native.DwmGetWindowAttribute(hwnd, Win32Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 &&
                cloaked != 0)
            {
                return true;
            }

            string title = Win32Native.SafeGetWindowTitle(hwnd, WindowTitleTimeoutMs).Trim();
            if (string.IsNullOrWhiteSpace(title)) return true;
            if (ExcludedTitles.Contains(title)) return true;

            string className = Win32Native.GetWindowClassName(hwnd);
            if (ExcludedClassNames.Contains(className)) return true;

            Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
            bool isOwnProcess = pid == (uint)ownPid;
            string processName = isOwnProcess ? "ZSA_OS" : string.Empty;
            string? exePath = null;

            if (pid != 0 && !isOwnProcess)
            {
                try
                {
                    using var proc = Process.GetProcessById((int)pid);
                    processName = proc.ProcessName;
                    try
                    {
                        exePath = proc.MainModule?.FileName;
                    }
                    catch
                    {
                        // Protected or elevated process; fall back to WM_GETICON / class icon
                    }
                }
                catch
                {
                    // Process may have exited mid-enumeration
                }
            }

            bool isMinimized = Win32Native.IsIconic(hwnd);
            bool isActive = hwnd == foreground && !isMinimized;
            ImageSource? icon = isOwnProcess
                ? GetOwnProcessIcon()
                : ResolveWindowIcon(hwnd, exePath);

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

        // Stable order by HWND handle so tabs do not jump around when focus changes
        results.Sort((a, b) => a.Handle.ToInt64().CompareTo(b.Handle.ToInt64()));
        return results;
    }

    private ImageSource? GetOwnProcessIcon()
    {
        if (!_ownProcessIconLoaded)
        {
            _ownProcessIconLoaded = true;
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(exe))
            {
                _ownProcessIcon = ExtractIconFromExePath(exe);
            }
        }
        return _ownProcessIcon;
    }

    private ImageSource? ResolveWindowIcon(IntPtr hwnd, string? exePath)
    {
        if (!string.IsNullOrWhiteSpace(exePath) && _exeIconCache.TryGetValue(exePath, out var cachedByExe))
        {
            return cachedByExe;
        }

        if (_hwndIconCache.TryGetValue(hwnd, out var cachedByHwnd))
        {
            return cachedByHwnd;
        }

        ImageSource? resolved = null;

        // 1. WM_GETICON (ICON_SMALL2 -> ICON_SMALL -> ICON_BIG) with strict 40ms timeout
        IntPtr hIcon = QueryWindowIconMessage(hwnd, ShellWin32.ICON_SMALL2);
        if (hIcon == IntPtr.Zero) hIcon = QueryWindowIconMessage(hwnd, ShellWin32.ICON_SMALL);
        if (hIcon == IntPtr.Zero) hIcon = QueryWindowIconMessage(hwnd, ShellWin32.ICON_BIG);

        // 2. Class icon (GCLP_HICONSM -> GCLP_HICON)
        if (hIcon == IntPtr.Zero) hIcon = ShellWin32.GetClassLongPtrSafe(hwnd, ShellWin32.GCLP_HICONSM);
        if (hIcon == IntPtr.Zero) hIcon = ShellWin32.GetClassLongPtrSafe(hwnd, ShellWin32.GCLP_HICON);

        if (hIcon != IntPtr.Zero)
        {
            resolved = CreateFrozenBitmapFromHIcon(hIcon);
        }

        // 3. Extract associated icon from executable path
        if (resolved is null && !string.IsNullOrWhiteSpace(exePath))
        {
            resolved = ExtractIconFromExePath(exePath);
        }

        if (!string.IsNullOrWhiteSpace(exePath))
        {
            _exeIconCache[exePath] = resolved;
        }
        else
        {
            _hwndIconCache[hwnd] = resolved;
        }

        return resolved;
    }

    private static IntPtr QueryWindowIconMessage(IntPtr hwnd, int iconType)
    {
        try
        {
            IntPtr ok = Win32Native.SendMessageTimeout(
                hwnd,
                ShellWin32.WM_GETICON,
                new UIntPtr((uint)iconType),
                IntPtr.Zero,
                ShellWin32.SMTO_ABORTIFHUNG | ShellWin32.SMTO_BLOCK,
                WindowIconTimeoutMs,
                out UIntPtr result);

            return ok != IntPtr.Zero ? unchecked((IntPtr)(long)result.ToUInt64()) : IntPtr.Zero;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    private static ImageSource? ExtractIconFromExePath(string exePath)
    {
        IntPtr[] smallIcons = new IntPtr[1];
        IntPtr[] largeIcons = new IntPtr[1];
        try
        {
            uint extracted = ShellWin32.ExtractIconEx(exePath, 0, largeIcons, smallIcons, 1);
            if (extracted == 0) return null;

            IntPtr chosen = smallIcons[0] != IntPtr.Zero ? smallIcons[0] : largeIcons[0];
            if (chosen == IntPtr.Zero) return null;

            return CreateFrozenBitmapFromHIcon(chosen);
        }
        catch
        {
            return null;
        }
        finally
        {
            if (smallIcons[0] != IntPtr.Zero) ShellWin32.DestroyIcon(smallIcons[0]);
            if (largeIcons[0] != IntPtr.Zero) ShellWin32.DestroyIcon(largeIcons[0]);
        }
    }

    private static ImageSource? CreateFrozenBitmapFromHIcon(IntPtr hIcon)
    {
        if (hIcon == IntPtr.Zero) return null;

        try
        {
            var bmp = Imaging.CreateBitmapSourceFromHIcon(
                hIcon,
                Int32Rect.Empty,
                BitmapSizeOptions.FromWidthAndHeight(16, 16));
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private void PruneDeadHwndIconCache(List<TrackedWindowItem> activeItems)
    {
        if (_hwndIconCache.Count <= 32) return;

        var live = new HashSet<IntPtr>(activeItems.Select(x => x.Handle));
        var stale = _hwndIconCache.Keys.Where(k => !live.Contains(k)).ToList();
        foreach (var k in stale)
        {
            _hwndIconCache.Remove(k);
        }
    }

    private static string BuildSignature(List<TrackedWindowItem> items)
    {
        if (items.Count == 0) return string.Empty;
        return string.Join("|", items.Select(i => $"{i.Handle.ToInt64()}:{i.Title}:{(i.IsActive ? 1 : 0)}:{(i.IsMinimized ? 1 : 0)}"));
    }

    private void UnhookEvents()
    {
        if (_foregroundHook != IntPtr.Zero)
        {
            try
            {
                Win32Native.UnhookWinEvent(_foregroundHook);
            }
            catch
            {
                // Ignore unhook errors on shutdown
            }
            _foregroundHook = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        _cts?.Dispose();
        _cts = null;
    }
}
