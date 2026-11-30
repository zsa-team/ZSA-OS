using System.Windows;
using System.Windows.Threading;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Windows;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Lightweight 5-second shell health watchdog ensuring TaskbarWindow stays visible & docked,
/// Windows Shell_TrayWnd stays hidden if Explorer restarts, and TvWallpaperWindow remains alive.
/// </summary>
public sealed class ShellWatchdogService : IDisposable
{
    private readonly DispatcherTimer _timer;
    private readonly Func<bool> _isShuttingDown;
    private readonly Func<bool> _isTvIntentionallyHidden;
    private readonly Func<TaskbarWindow?> _getTaskbar;
    private readonly Func<TvWallpaperWindow?> _getTvWallpaper;
    private readonly Action _recreateTaskbar;
    private readonly Action _recreateTvWallpaper;
    private readonly Action _ensureWindowsTaskbarHidden;

    private bool _disposed;

    public ShellWatchdogService(
        Func<bool> isShuttingDown,
        Func<bool> isTvIntentionallyHidden,
        Func<TaskbarWindow?> getTaskbar,
        Func<TvWallpaperWindow?> getTvWallpaper,
        Action recreateTaskbar,
        Action recreateTvWallpaper,
        Action ensureWindowsTaskbarHidden)
    {
        _isShuttingDown = isShuttingDown;
        _isTvIntentionallyHidden = isTvIntentionallyHidden;
        _getTaskbar = getTaskbar;
        _getTvWallpaper = getTvWallpaper;
        _recreateTaskbar = recreateTaskbar;
        _recreateTvWallpaper = recreateTvWallpaper;
        _ensureWindowsTaskbarHidden = ensureWindowsTaskbarHidden;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        _timer.Tick += (_, _) => CheckHealth();
    }

    public void Start()
    {
        if (_disposed) return;
        _timer.Start();
        ZsaLogger.LogInfo("Watchdog", "ShellWatchdogService uruchomiony (interwał 5s + strażnik Shell_TrayWnd).");
    }

    public void Stop()
    {
        _timer.Stop();
    }

    private void CheckHealth()
    {
        if (_disposed || _isShuttingDown()) return;

        try
        {
            EnsureNativeTaskbarStaysHidden();
            CheckTaskbarHealth();
            CheckTvWallpaperHealth();
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Watchdog", "Błąd podczas okresowej kontroli kondycji powłoki.", ex);
        }
    }

    private void EnsureNativeTaskbarStaysHidden()
    {
        IntPtr tray = Win32Native.FindWindow("Shell_TrayWnd", null);
        if (tray != IntPtr.Zero && Win32Native.IsWindowVisible(tray))
        {
            ZsaLogger.LogInfo("Watchdog", "Wykryto widoczny pasek zadań Windows (po restarcie Explorer) — ukrywam ponownie.");
            _ensureWindowsTaskbarHidden();
        }
    }

    private void CheckTaskbarHealth()
    {
        var taskbar = _getTaskbar();
        if (taskbar is null || !taskbar.IsLoaded)
        {
            ZsaLogger.LogWarn("Watchdog", "Wykryto brak lub zamknięcie TaskbarWindow — odtwarzam pasek ZsaBar.");
            _recreateTaskbar();
            return;
        }

        if (!taskbar.IsVisible)
        {
            ZsaLogger.LogWarn("Watchdog", "TaskbarWindow było ukryte — przywracam widoczność paska ZsaBar.");
            taskbar.Show();
        }

        if (taskbar.WindowState == WindowState.Minimized)
        {
            taskbar.WindowState = WindowState.Normal;
        }

        double expectedTop = SystemParameters.PrimaryScreenHeight - taskbar.Height;
        double expectedWidth = SystemParameters.PrimaryScreenWidth;
        if (Math.Abs(taskbar.Top - expectedTop) > 2 ||
            Math.Abs(taskbar.Left) > 2 ||
            Math.Abs(taskbar.Width - expectedWidth) > 2)
        {
            ZsaLogger.LogInfo("Watchdog", "Skorygowano dokowanie paska ZsaBar po zmianie rozdzielczości lub pozycji.");
            taskbar.DockToBottom();
        }
    }

    private void CheckTvWallpaperHealth()
    {
        if (_isTvIntentionallyHidden()) return;

        var tv = _getTvWallpaper();
        if (tv is null || tv.IsBrokenOrClosed)
        {
            ZsaLogger.LogWarn("Watchdog", "Wykryto brak lub uszkodzenie TvWallpaperWindow — odtwarzam ZSA 24 TV.");
            _recreateTvWallpaper();
            return;
        }

        if (!tv.IsVisible)
        {
            ZsaLogger.LogWarn("Watchdog", "TvWallpaperWindow było niespodziewanie ukryte — przywracam widoczność.");
            tv.Show();
            tv.ReassertCurrentMode();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
    }
}
