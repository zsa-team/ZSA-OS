using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed record GuardianEnforcementEvent(
    GuardianMatch Match,
    ViolationResult Violation,
    string? OfficialUninstallCommand = null,
    bool RequiresSecurityContract = false,
    int SecurityBypassAttempts = 0);

/// <summary>
/// Guardian 4.3 (ZSA OS 9.4.1) — UIPI-safe, off-UI-thread window &amp; process monitor.
/// Combines WinEventHook (50ms debounce), 350ms window scan (even when title is empty),
/// and optimized 2.5s background Process.GetProcesses() scan to catch Games, AI (browser &amp; desktop),
/// Installers, and Torrent clients (blocked on Free/Monthly/Annual; exempt ONLY on ZSA MAX/ULTRA).
/// </summary>
public sealed class GuardianService : IDisposable
{
    private const int OBJID_WINDOW = 0;
    private const int FullScanIntervalMs = 350;
    private const int ProcessScanIntervalMs = 2500;
    private const int EventDebounceMs = 50;
    private const int WorkerTickMs = 20;
    private const uint WindowTitleTimeoutMs = 35;

    private static readonly TimeSpan TabCloseCooldown = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan StubbornRetryCloseCooldown = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan PenaltyCooldown = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan StubbornPenaltyBackoff = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan StubbornAttemptResetWindow = TimeSpan.FromMinutes(2);

    private sealed class StubbornWindowState
    {
        public int ConsecutiveSurvivals { get; set; }
        public DateTimeOffset LastAttemptUtc { get; set; }
        public DateTimeOffset PenaltyBackoffUntilUtc { get; set; }
    }

    private static readonly HashSet<string> BrowserProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "arc",
        "waterfox", "yandex", "iexplore"
    };

    private static readonly HashSet<string> NeverKillProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "arc",
        "waterfox", "yandex", "iexplore", "explorer", "zsa_os", "zsaos.shell",
        "zsa_os_setup", "zsa_os_uninstaller", "devenv", "code",
        "cmd", "powershell", "pwsh", "windowsterminal", "dwm", "csrss", "wininit",
        "svchost", "services", "lsass", "system", "shellexperiencehost", "searchhost",
        "msedgewebview2", "mswebview2", "applicationframehost",
        "zas", "zet", "ztv", "zcord", "zsaos.zas", "zsaos.zet", "zsaos.ztv", "zsaos.zcord"
    };

    private readonly EconomyService _economy;
    private readonly Dictionary<string, DateTimeOffset> _closeCooldowns = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _penaltyCooldowns = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, StubbornWindowState> _stubbornAttempts = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _cooldownLock = new();
    private readonly Func<bool> _isPaused;
    private readonly Win32Native.WinEventDelegate _winEventCallback;

    private CancellationTokenSource? _cts;
    private Task? _workerTask;
    private IntPtr _foregroundHook = IntPtr.Zero;
    private IntPtr _nameChangeHook = IntPtr.Zero;

    private long _pendingEventHwndRaw;
    private long _lastEventTickMs;
    private int _eventDirty;
    private int _scanInProgress;
    private long _totalScans;
    private long _lastScanUtcTicks;
    private long _pausedUntilUtcTicks;
    private string _lastScannedSummary = "Oczekiwanie na skan...";
    private bool _disposed;

    public event Action<GuardianEnforcementEvent>? ViolationDetected;
    public event Action? CustomTaskManagerRequested;

    public string LastScannedSummary => Volatile.Read(ref _lastScannedSummary);
    public DateTimeOffset LastScanUtc => new(Interlocked.Read(ref _lastScanUtcTicks), TimeSpan.Zero);
    public long TotalScans => Interlocked.Read(ref _totalScans);
    public bool IsActive => !_disposed && _workerTask is { IsCompleted: false };

    public GuardianService(EconomyService economy, Func<bool> isPaused)
    {
        _economy = economy;
        _isPaused = isPaused;
        _winEventCallback = OnWinEvent;
        _lastScanUtcTicks = DateTimeOffset.UtcNow.Ticks;
    }

    public void Start()
    {
        if (_disposed) return;

        InstallWinEventHooks();

        if (_workerTask is null || _workerTask.IsCompleted)
        {
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _workerTask = Task.Run(() => WorkerLoopAsync(token), token);
        }

        ZsaLogger.LogInfo("Guardian", $"ZSA Guardian {ZsaVersionInfo.AppVersion} uruchomiony w tle (WinEventHook 50ms + skan okien 350ms + skan procesów 2.5s + ochrona AI/Gry/Torrent/Anti-Loop).");
    }

    public void Stop()
    {
        RemoveWinEventHooks();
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
    /// Temporarily pauses Guardian scans (e.g., right after signing a Contract)
    /// so an already-closing window cannot immediately re-trigger a contract loop.
    /// </summary>
    public void PauseFor(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) return;
        var until = DateTimeOffset.UtcNow.Add(duration).Ticks;
        Interlocked.Exchange(ref _pausedUntilUtcTicks, until);
        lock (_cooldownLock)
        {
            _closeCooldowns.Clear();
            _penaltyCooldowns.Clear();
        }
        ZsaLogger.LogInfo("Guardian", $"Wstrzymano skanowanie Guardian na {duration.TotalSeconds:0.0}s (okres ochronny po kontrakcie).");
    }

    private bool IsTemporarilyPaused()
    {
        var until = Interlocked.Read(ref _pausedUntilUtcTicks);
        return until > 0 && DateTimeOffset.UtcNow.Ticks < until;
    }

    public GuardianEnforcementEvent TriggerSimulatedViolation(string violationType, string targetName)
    {
        bool isAi = string.Equals(violationType, "AI", StringComparison.OrdinalIgnoreCase);
        bool isGameSite = string.Equals(violationType, "GAME_SITE", StringComparison.OrdinalIgnoreCase);
        bool isInstaller = string.Equals(violationType, "INSTALLER", StringComparison.OrdinalIgnoreCase);
        bool isTorrent = string.Equals(violationType, "TORRENT", StringComparison.OrdinalIgnoreCase);

        string procName = (isAi || isGameSite)
            ? "chrome"
            : isTorrent
                ? "qbittorrent"
                : isInstaller
                    ? "steamsetup"
                    : "steam";

        int penalty = isTorrent ? 60 : (isInstaller ? 40 : (isGameSite ? 45 : 50));

        var match = new GuardianMatch(
            ViolationType: violationType.ToUpperInvariant(),
            TargetName: targetName,
            IsBrowserWindow: isAi || isGameSite,
            ProcessName: procName);

        var violation = _economy.RecordViolation(match.ViolationType, match.TargetName, penaltyPoints: penalty);
        int bypassAttempts = 0;
        bool requiresSecurityContract = false;
        string? uninstallCmd = null;

        if (isTorrent)
        {
            uninstallCmd = FindOfficialUninstallCommand(targetName);
            bypassAttempts = _economy.RecordSecurityBypassAttempt();
            requiresSecurityContract = bypassAttempts >= 2;
        }

        var ev = new GuardianEnforcementEvent(match, violation, uninstallCmd, requiresSecurityContract, bypassAttempts);
        ZsaLogger.LogInfo("Guardian", $"Symulowane wykroczenie: {match.ViolationType} ({match.TargetName}), kara={violation.PenaltyPoints}, secContract={requiresSecurityContract}.");
        DispatchViolation(ev);
        return ev;
    }

    private void InstallWinEventHooks()
    {
        try
        {
            if (_foregroundHook == IntPtr.Zero)
            {
                _foregroundHook = Win32Native.SetWinEventHook(
                    Win32Native.EVENT_SYSTEM_FOREGROUND,
                    Win32Native.EVENT_SYSTEM_FOREGROUND,
                    IntPtr.Zero,
                    _winEventCallback,
                    0,
                    0,
                    Win32Native.WINEVENT_OUTOFCONTEXT | Win32Native.WINEVENT_SKIPOWNPROCESS);
            }

            if (_nameChangeHook == IntPtr.Zero)
            {
                _nameChangeHook = Win32Native.SetWinEventHook(
                    Win32Native.EVENT_OBJECT_NAMECHANGE,
                    Win32Native.EVENT_OBJECT_NAMECHANGE,
                    IntPtr.Zero,
                    _winEventCallback,
                    0,
                    0,
                    Win32Native.WINEVENT_OUTOFCONTEXT | Win32Native.WINEVENT_SKIPOWNPROCESS);
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Guardian", "Nie udało się zainstalować WinEventHook — działa szybki skan okien 350ms + procesów 2.5s.", ex);
        }
    }

    private void RemoveWinEventHooks()
    {
        if (_foregroundHook != IntPtr.Zero)
        {
            try { Win32Native.UnhookWinEvent(_foregroundHook); } catch { }
            _foregroundHook = IntPtr.Zero;
        }

        if (_nameChangeHook != IntPtr.Zero)
        {
            try { Win32Native.UnhookWinEvent(_nameChangeHook); } catch { }
            _nameChangeHook = IntPtr.Zero;
        }
    }

    private void OnWinEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (_disposed || hwnd == IntPtr.Zero) return;

        if (eventType == Win32Native.EVENT_OBJECT_NAMECHANGE && idObject != OBJID_WINDOW)
        {
            return;
        }

        Interlocked.Exchange(ref _pendingEventHwndRaw, hwnd.ToInt64());
        Interlocked.Exchange(ref _lastEventTickMs, Environment.TickCount64);
        Volatile.Write(ref _eventDirty, 1);
    }

    private async Task WorkerLoopAsync(CancellationToken token)
    {
        long lastFullScanTick = Environment.TickCount64;
        long lastProcessScanTick = Environment.TickCount64;

        while (!token.IsCancellationRequested && !_disposed)
        {
            try
            {
                long now = Environment.TickCount64;

                if (Volatile.Read(ref _eventDirty) != 0)
                {
                    long eventTick = Interlocked.Read(ref _lastEventTickMs);
                    if (now - eventTick >= EventDebounceMs)
                    {
                        Volatile.Write(ref _eventDirty, 0);
                        long rawHwnd = Interlocked.Exchange(ref _pendingEventHwndRaw, 0);
                        RunNonReentrantScan(ScanMode.EventDriven, new IntPtr(rawHwnd));
                    }
                }

                if (now - lastFullScanTick >= FullScanIntervalMs)
                {
                    lastFullScanTick = now;
                    RunNonReentrantScan(ScanMode.AllWindows, IntPtr.Zero);
                }

                if (now - lastProcessScanTick >= ProcessScanIntervalMs)
                {
                    lastProcessScanTick = now;
                    RunNonReentrantScan(ScanMode.RunningProcesses, IntPtr.Zero);
                }

                await Task.Delay(WorkerTickMs, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("Guardian", "Błąd w wątku roboczym GuardianService.", ex);
                try
                {
                    await Task.Delay(FullScanIntervalMs, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private enum ScanMode
    {
        EventDriven,
        AllWindows,
        RunningProcesses
    }

    private void RunNonReentrantScan(ScanMode mode, IntPtr eventHwnd)
    {
        if (_disposed || _isPaused() || IsTemporarilyPaused()) return;

        if (Interlocked.CompareExchange(ref _scanInProgress, 1, 0) != 0)
        {
            return;
        }

        try
        {
            switch (mode)
            {
                case ScanMode.EventDriven:
                    ScanFromEvent(eventHwnd);
                    break;
                case ScanMode.AllWindows:
                    ScanWindows();
                    break;
                case ScanMode.RunningProcesses:
                    ScanRunningProcesses();
                    break;
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Guardian", "Błąd podczas skanowania w tle GuardianService.", ex);
        }
        finally
        {
            Volatile.Write(ref _scanInProgress, 0);
        }
    }

    private void RecordScanTelemetry(string summary)
    {
        Interlocked.Increment(ref _totalScans);
        Interlocked.Exchange(ref _lastScanUtcTicks, DateTimeOffset.UtcNow.Ticks);
        if (!string.IsNullOrWhiteSpace(summary))
        {
            Volatile.Write(ref _lastScannedSummary, summary);
        }
    }

    private void ScanFromEvent(IntPtr targetHwnd)
    {
        if (_disposed || _isPaused() || IsTemporarilyPaused()) return;

        var snapshot = _economy.GetSnapshot();
        var settings = snapshot.Settings;
        if (!settings.GuardianEnabled) return;

        bool isPremium = snapshot.IsPremium;
        bool isMaxOrUltra = snapshot.IsMaxOrUltra;
        bool hasAiPass = _economy.HasActiveAiPass();
        bool hasGamesPass = _economy.HasActiveGamesPass();

        // ONLY MAX / ULTRA / Admin or active Teacher/Veyon exemption bypasses Guardian
        if (isMaxOrUltra || _economy.HasActiveTeacherExemption()) return;

        IntPtr foregroundHwnd = Win32Native.GetForegroundWindow();

        if (targetHwnd != IntPtr.Zero &&
            ShellWin32.IsWindow(targetHwnd) &&
            Win32Native.IsWindowVisible(targetHwnd))
        {
            if (TryEvaluateWindow(targetHwnd, isForeground: targetHwnd == foregroundHwnd, settings, isPremium, hasAiPass, hasGamesPass, isMaxOrUltra))
            {
                return;
            }
        }

        if (foregroundHwnd != IntPtr.Zero && foregroundHwnd != targetHwnd)
        {
            TryEvaluateWindow(foregroundHwnd, isForeground: true, settings, isPremium, hasAiPass, hasGamesPass, isMaxOrUltra);
        }
    }

    private void ScanWindows()
    {
        if (_disposed || _isPaused() || IsTemporarilyPaused()) return;

        var snapshot = _economy.GetSnapshot();
        var settings = snapshot.Settings;
        if (!settings.GuardianEnabled) return;

        bool isPremium = snapshot.IsPremium;
        bool isMaxOrUltra = snapshot.IsMaxOrUltra;
        bool hasAiPass = _economy.HasActiveAiPass();
        bool hasGamesPass = _economy.HasActiveGamesPass();

        if (isMaxOrUltra)
        {
            RecordScanTelemetry(snapshot.IsUltra ? "ZSA ULTRA — tryb pełnego immunitetu" : "ZSA MAX — tryb pełnego immunitetu");
            return;
        }

        if (_economy.HasActiveTeacherExemption())
        {
            RecordScanTelemetry("Zwolnienie nauczyciela (Veyon) — Guardian wstrzymany");
            return;
        }

        IntPtr foregroundHwnd = Win32Native.GetForegroundWindow();

        if (foregroundHwnd != IntPtr.Zero &&
            TryEvaluateWindow(foregroundHwnd, isForeground: true, settings, isPremium, hasAiPass, hasGamesPass, isMaxOrUltra))
        {
            return;
        }

        bool detected = false;
        Win32Native.EnumWindows((hwnd, _) =>
        {
            if (_disposed || detected) return false;
            if (hwnd == IntPtr.Zero || hwnd == foregroundHwnd) return true;
            if (!Win32Native.IsWindowVisible(hwnd)) return true;

            if (TryEvaluateWindow(hwnd, isForeground: false, settings, isPremium, hasAiPass, hasGamesPass, isMaxOrUltra))
            {
                detected = true;
                return false;
            }

            return true;
        }, IntPtr.Zero);
    }

    /// <summary>
    /// Background 2.5s process scan: catches blocked games, torrent clients (except MAX/ULTRA),
    /// and blocked installers even before they open a titled window or when elevated.
    /// </summary>
    private void ScanRunningProcesses()
    {
        if (_disposed || _isPaused() || IsTemporarilyPaused()) return;

        var snapshot = _economy.GetSnapshot();
        var settings = snapshot.Settings;
        if (!settings.GuardianEnabled) return;

        bool isPremium = snapshot.IsPremium;
        bool isMaxOrUltra = snapshot.IsMaxOrUltra;
        bool hasAiPass = _economy.HasActiveAiPass();
        bool hasGamesPass = _economy.HasActiveGamesPass();

        if (isMaxOrUltra || _economy.HasActiveTeacherExemption()) return;

        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return;
        }

        int ownPid = Environment.ProcessId;
        int scannedCount = 0;

        try
        {
            foreach (var proc in processes)
            {
                if (_disposed) break;

                try
                {
                    if (proc.Id == 0 || proc.Id == ownPid) continue;

                    string procName = proc.ProcessName;
                    if (string.IsNullOrWhiteSpace(procName)) continue;

                    // Browser tabs are handled accurately by ScanWindows() with their real HWND.
                    // Skipping browsers here prevents penalty-without-closing on background helper processes!
                    if (BrowserProcesses.Contains(procName)) continue;

                    string mainTitle = string.Empty;
                    IntPtr mainHwnd = IntPtr.Zero;
                    try
                    {
                        mainHwnd = proc.MainWindowHandle;
                        mainTitle = proc.MainWindowTitle ?? string.Empty;
                    }
                    catch
                    {
                        // Elevated or exiting process — evaluate by process name alone!
                    }

                    scannedCount++;
                    var match = GuardianRules.EvaluateWindow(
                        procName,
                        mainTitle,
                        settings,
                        isPremium,
                        hasAiPass,
                        hasGamesPass,
                        isMaxOrUltra,
                        isMaxOrUltra);

                    if (match is not null)
                    {
                        HandleGuardianMatch(
                            match,
                            proc,
                            proc.Id,
                            procName,
                            mainHwnd,
                            mainTitle,
                            isForeground: mainHwnd != IntPtr.Zero && mainHwnd == Win32Native.GetForegroundWindow(),
                            settings,
                            isPremium,
                            hasAiPass,
                            hasGamesPass,
                            isMaxOrUltra);
                        break;
                    }
                }
                catch
                {
                    // Safely ignore transient/protected process read failures
                }
            }
        }
        finally
        {
            foreach (var proc in processes)
            {
                try { proc.Dispose(); } catch { }
            }
        }

        if (scannedCount > 0)
        {
            RecordScanTelemetry($"Przeskanowano {scannedCount} procesów (okna + procesy w tle)");
        }
    }

    private bool TryEvaluateWindow(
        IntPtr hwnd,
        bool isForeground,
        ZsaSettings settings,
        bool isPremium,
        bool hasAiPass,
        bool hasGamesPass,
        bool isMaxOrUltra)
    {
        Win32Native.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == (uint)Environment.ProcessId) return false;

        // NEVER return early when title is empty — games, torrents & installers must still be caught!
        var title = Win32Native.SafeGetWindowTitle(hwnd, WindowTitleTimeoutMs) ?? string.Empty;

        string processName;
        Process? process = null;
        try
        {
            process = Process.GetProcessById((int)pid);
            processName = process.ProcessName;
        }
        catch
        {
            return false;
        }

        try
        {
            if (isForeground)
            {
                var summary = string.IsNullOrWhiteSpace(title)
                    ? $"{processName}.exe"
                    : $"{processName}.exe — {(title.Length > 48 ? title[..48] + "..." : title)}";
                RecordScanTelemetry(summary);
            }

            var match = GuardianRules.EvaluateWindow(
                processName,
                title,
                settings,
                isPremium,
                hasAiPass,
                hasGamesPass,
                isMaxOrUltra,
                isMaxOrUltra);

            if (match is null) return false;

            return HandleGuardianMatch(
                match,
                process,
                (int)pid,
                processName,
                hwnd,
                title,
                isForeground,
                settings,
                isPremium,
                hasAiPass,
                hasGamesPass,
                isMaxOrUltra);
        }
        finally
        {
            process?.Dispose();
        }
    }

    private bool HandleGuardianMatch(
        GuardianMatch match,
        Process process,
        int pid,
        string processName,
        IntPtr hwnd,
        string title,
        bool isForeground,
        ZsaSettings settings,
        bool isPremium,
        bool hasAiPass,
        bool hasGamesPass,
        bool isMaxOrUltra)
    {
        bool isAi = string.Equals(match.ViolationType, "AI", StringComparison.OrdinalIgnoreCase);
        bool isGameSite = string.Equals(match.ViolationType, "GAME_SITE", StringComparison.OrdinalIgnoreCase);
        bool isInstaller = string.Equals(match.ViolationType, "INSTALLER", StringComparison.OrdinalIgnoreCase);
        bool isGame = string.Equals(match.ViolationType, "GAME", StringComparison.OrdinalIgnoreCase);
        bool isTorrent = string.Equals(match.ViolationType, "TORRENT", StringComparison.OrdinalIgnoreCase);
        bool isBypassTool = string.Equals(match.ViolationType, "BYPASS_TOOL", StringComparison.OrdinalIgnoreCase);
        bool isTaskMgrRedirect = isBypassTool &&
                                 string.Equals(processName, "taskmgr", StringComparison.OrdinalIgnoreCase);

        var cooldownKey = $"{match.ViolationType}:{match.ProcessName}:{match.TargetName}";
        var windowKey = $"{pid}:{hwnd.ToInt64()}";
        var now = DateTimeOffset.UtcNow;

        bool allowClose;
        bool allowPenalty;
        bool inStubbornBackoff = false;

        lock (_cooldownLock)
        {
            PruneStaleStubbornEntriesLocked(now);

            if (_stubbornAttempts.TryGetValue(windowKey, out var existingStubborn) &&
                existingStubborn.PenaltyBackoffUntilUtc > now)
            {
                inStubbornBackoff = true;
            }
            else if (hwnd == IntPtr.Zero)
            {
                var pidPrefix = $"{pid}:";
                foreach (var kv in _stubbornAttempts)
                {
                    if (kv.Key.StartsWith(pidPrefix, StringComparison.Ordinal) &&
                        kv.Value.PenaltyBackoffUntilUtc > now)
                    {
                        inStubbornBackoff = true;
                        break;
                    }
                }
            }

            var effectiveCloseCooldown = inStubbornBackoff ? StubbornRetryCloseCooldown : TabCloseCooldown;
            allowClose = !_closeCooldowns.TryGetValue(cooldownKey, out var lastClose) ||
                         (now - lastClose >= effectiveCloseCooldown);
            allowPenalty = !inStubbornBackoff &&
                           (!_penaltyCooldowns.TryGetValue(cooldownKey, out var lastPenalty) ||
                            (now - lastPenalty >= PenaltyCooldown));

            // NEVER issue penalties without also attempting closure first!
            if (allowPenalty && !allowClose)
            {
                allowClose = true;
            }

            if (allowClose)
            {
                _closeCooldowns[cooldownKey] = now;
            }
        }

        if (!allowClose && !allowPenalty)
        {
            return false;
        }

        // Special case: Task Manager on non-ULTRA -> cleanly close taskmgr and open ZSA Custom Task Manager!
        if (isTaskMgrRedirect)
        {
            if (allowClose)
            {
                if (hwnd != IntPtr.Zero)
                {
                    Win32Native.ShowWindow(hwnd, Win32Native.SW_MINIMIZE);
                    ShellWin32.PostMessage(hwnd, ShellWin32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
                try { process.CloseMainWindow(); } catch { }
                ScheduleSafeAggressiveKill(pid, processName, delayMs: 250);
                ZsaLogger.LogInfo("Guardian", "Przechwycono taskmgr.exe poza ULTRA — przekierowanie do Menedżera Zadań ZSA.");
                DispatchCustomTaskManagerRequested();
            }
            return true;
        }

        // Anti-loop backoff active for a stubborn window (e.g. "Leave site?" modal or elevated window):
        // gently send WM_CLOSE once per retry, NEVER pile up penalties or trigger an infinite Contract Lockout loop!
        if (inStubbornBackoff)
        {
            if (allowClose)
            {
                if (hwnd != IntPtr.Zero && ShellWin32.IsWindow(hwnd))
                {
                    ShellWin32.PostMessage(hwnd, ShellWin32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
                if (!match.IsBrowserWindow)
                {
                    try { process.CloseMainWindow(); } catch { }
                }
                ZsaLogger.LogInfo("Guardian", $"Oporne okno w okresie anti-loop (60s) — wysłano pojedyncze WM_CLOSE bez nowej kary: proc='{processName}', pid={pid}, hwnd=0x{hwnd.ToInt64():X}, title='{title}'.");
            }
            return true;
        }

        // 1. Instant enforcement — ALWAYS terminate/close the offending app or tab BEFORE UI alarm/contract steals focus!
        if (allowClose)
        {
            if (match.IsBrowserWindow && (isAi || isGameSite || isTorrent || isBypassTool))
            {
                if (hwnd != IntPtr.Zero)
                {
                    bool closed = CloseOffendingBrowserTab(
                        hwnd,
                        processName,
                        title,
                        isForeground,
                        settings,
                        isPremium,
                        hasAiPass,
                        hasGamesPass,
                        isMaxOrUltra);

                    if (RecordStubbornWindowResult(windowKey, survived: !closed, now, processName, pid, hwnd, title))
                    {
                        allowPenalty = false;
                    }

                    ZsaLogger.LogInfo("Guardian", $"Błyskawiczna blokada karty ({match.ViolationType}): proc='{processName}', pid={pid}, closed={closed}, title='{title}', match='{match.TargetName}'.");
                }
                else
                {
                    // Defensive guard: never issue a browser tab penalty without a valid HWND to close.
                    allowPenalty = false;
                }
            }
            else if (isBypassTool)
            {
                if (hwnd != IntPtr.Zero)
                {
                    Win32Native.ShowWindow(hwnd, Win32Native.SW_MINIMIZE);
                    ShellWin32.PostMessage(hwnd, ShellWin32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
                try { process.CloseMainWindow(); } catch { }
                if (!IsProtectedProcess(processName))
                {
                    ScheduleSafeAggressiveKill(pid, processName, delayMs: 300);
                }
                if (RecordNonBrowserCloseAttempt(windowKey, now, processName, pid, hwnd, title))
                {
                    allowPenalty = false;
                }
                ZsaLogger.LogInfo("Guardian", $"Wykryto i zablokowano narzędzie obejścia (BYPASS_TOOL): proc='{processName}', pid={pid}, title='{title}', match='{match.TargetName}'.");
            }
            else if (isInstaller)
            {
                if (hwnd != IntPtr.Zero)
                {
                    Win32Native.ShowWindow(hwnd, Win32Native.SW_MINIMIZE);
                    ShellWin32.PostMessage(hwnd, ShellWin32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
                try { process.CloseMainWindow(); } catch { }

                if (!IsProtectedProcess(processName))
                {
                    ScheduleSafeAggressiveKill(pid, processName, delayMs: 350);
                }
                if (RecordNonBrowserCloseAttempt(windowKey, now, processName, pid, hwnd, title))
                {
                    allowPenalty = false;
                }
                ZsaLogger.LogInfo("Guardian", $"Przechwycono i zamknięto instalator: proc='{processName}', pid={pid}, title='{title}', match='{match.TargetName}'.");
            }
            else if (isAi)
            {
                // Non-browser AI desktop programs (ChatGPT Desktop, Claude, Copilot, Cursor, Perplexity, LM Studio, Ollama, Electron AI apps, etc.)
                if (hwnd != IntPtr.Zero)
                {
                    Win32Native.ShowWindow(hwnd, Win32Native.SW_MINIMIZE);
                    ShellWin32.PostMessage(hwnd, ShellWin32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
                try { process.CloseMainWindow(); } catch { }

                if (!IsProtectedProcess(processName))
                {
                    ScheduleSafeAggressiveKill(pid, processName, delayMs: 300);
                }
                if (RecordNonBrowserCloseAttempt(windowKey, now, processName, pid, hwnd, title))
                {
                    allowPenalty = false;
                }
                ZsaLogger.LogInfo("Guardian", $"Wykryto i zamknięto desktopowy program AI: proc='{processName}', pid={pid}, title='{title}', match='{match.TargetName}'.");
            }
            else if (isTorrent)
            {
                if (hwnd != IntPtr.Zero)
                {
                    Win32Native.ShowWindow(hwnd, Win32Native.SW_MINIMIZE);
                    ShellWin32.PostMessage(hwnd, ShellWin32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }

                try { process.CloseMainWindow(); } catch { }

                if (!IsProtectedProcess(processName))
                {
                    ScheduleSafeAggressiveKill(pid, processName, delayMs: 350);
                }
                if (RecordNonBrowserCloseAttempt(windowKey, now, processName, pid, hwnd, title))
                {
                    allowPenalty = false;
                }

                ZsaLogger.LogInfo("Guardian", $"Wykryto i zamknięto klienta Torrent (zablokowany poza ZSA MAX/ULTRA): proc='{processName}', pid={pid}, title='{title}', match='{match.TargetName}'.");
            }
            else if (isGame)
            {
                if (hwnd != IntPtr.Zero)
                {
                    Win32Native.ShowWindow(hwnd, Win32Native.SW_MINIMIZE);
                    ShellWin32.PostMessage(hwnd, ShellWin32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
                try { process.CloseMainWindow(); } catch { }

                if (!match.IsBrowserWindow && !IsProtectedProcess(processName))
                {
                    ScheduleSafeAggressiveKill(pid, processName, delayMs: settings.GuardianAggressiveKillGames ? 350 : 900);
                }
                if (RecordNonBrowserCloseAttempt(windowKey, now, processName, pid, hwnd, title))
                {
                    allowPenalty = false;
                }

                ZsaLogger.LogInfo("Guardian", $"Wykryto i zamknięto grę: proc='{processName}', pid={pid}, title='{title}', match='{match.TargetName}', aggressiveKill={settings.GuardianAggressiveKillGames}.");
            }
        }

        // 2. Penalty + Alarm / Security Contract escalation
        if (allowPenalty)
        {
            lock (_cooldownLock)
            {
                _penaltyCooldowns[cooldownKey] = now;
            }

            int penalty = (isTorrent || isBypassTool) ? 60 : (isInstaller ? 40 : (isGameSite ? 45 : 50));
            var violation = _economy.RecordViolation(match.ViolationType, match.TargetName, penaltyPoints: penalty);

            string? uninstallCmd = null;
            int bypassAttempts = 0;
            bool requiresSecurityContract = false;

            if (isTorrent || isBypassTool)
            {
                if (isTorrent)
                {
                    uninstallCmd = FindOfficialUninstallCommand(processName) ?? FindOfficialUninstallCommand(match.TargetName);
                }
                bypassAttempts = _economy.RecordSecurityBypassAttempt();
                requiresSecurityContract = bypassAttempts >= 2;
            }

            DispatchViolation(new GuardianEnforcementEvent(
                match,
                violation,
                uninstallCmd,
                requiresSecurityContract,
                bypassAttempts));
        }

        return true;
    }

    private bool RecordStubbornWindowResult(
        string windowKey,
        bool survived,
        DateTimeOffset now,
        string processName,
        int pid,
        IntPtr hwnd,
        string title)
    {
        lock (_cooldownLock)
        {
            if (!survived)
            {
                _stubbornAttempts.Remove(windowKey);
                return false;
            }

            if (!_stubbornAttempts.TryGetValue(windowKey, out var state) ||
                (now - state.LastAttemptUtc) > StubbornAttemptResetWindow)
            {
                state = new StubbornWindowState();
                _stubbornAttempts[windowKey] = state;
            }

            state.ConsecutiveSurvivals++;
            state.LastAttemptUtc = now;

            if (state.ConsecutiveSurvivals >= 2)
            {
                state.PenaltyBackoffUntilUtc = now + StubbornPenaltyBackoff;
                ZsaLogger.LogWarn("Guardian", $"Okno przetrwało {state.ConsecutiveSurvivals} kolejne próby zamknięcia — aktywowano 60s blokadę anti-loop kar (proc='{processName}', pid={pid}, hwnd=0x{hwnd.ToInt64():X}, title='{title}').");
                return true;
            }

            return false;
        }
    }

    private bool RecordNonBrowserCloseAttempt(
        string windowKey,
        DateTimeOffset now,
        string processName,
        int pid,
        IntPtr hwnd,
        string title)
    {
        // A non-browser process that is still alive and matching on a 2nd consecutive close cycle
        // (after previous WM_CLOSE + ScheduleSafeAggressiveKill) is stubborn/elevated/protected -> 60s anti-loop backoff.
        return RecordStubbornWindowResult(windowKey, survived: true, now, processName, pid, hwnd, title);
    }

    private void PruneStaleStubbornEntriesLocked(DateTimeOffset now)
    {
        if (_stubbornAttempts.Count == 0) return;

        List<string>? toRemove = null;
        foreach (var kv in _stubbornAttempts)
        {
            if (kv.Value.PenaltyBackoffUntilUtc <= now &&
                (now - kv.Value.LastAttemptUtc) > StubbornAttemptResetWindow)
            {
                toRemove ??= new List<string>();
                toRemove.Add(kv.Key);
            }
        }

        if (toRemove is not null)
        {
            foreach (var key in toRemove)
            {
                _stubbornAttempts.Remove(key);
            }
        }
    }

    /// <summary>
    /// Read-only lookup of the official Windows UninstallString for a blocked torrent app
    /// so the user can optionally launch the official vendor uninstaller (never silent deletion!).
    /// </summary>
    public static string? FindOfficialUninstallCommand(string? appHint)
    {
        if (string.IsNullOrWhiteSpace(appHint)) return null;
        var needle = appHint.Trim().Replace(".exe", string.Empty, StringComparison.OrdinalIgnoreCase);
        if (needle.Length < 3) return null;

        var roots = new (RegistryKey Hive, string SubKey)[]
        {
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
        };

        foreach (var (hive, subKeyPath) in roots)
        {
            try
            {
                using var uninstallRoot = hive.OpenSubKey(subKeyPath, writable: false);
                if (uninstallRoot is null) continue;

                foreach (var childName in uninstallRoot.GetSubKeyNames())
                {
                    try
                    {
                        using var appKey = uninstallRoot.OpenSubKey(childName, writable: false);
                        if (appKey is null) continue;

                        var displayName = appKey.GetValue("DisplayName") as string;
                        var uninstallString = appKey.GetValue("UninstallString") as string;
                        if (string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(uninstallString))
                        {
                            continue;
                        }

                        if (displayName.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                            childName.Contains(needle, StringComparison.OrdinalIgnoreCase))
                        {
                            return uninstallString.Trim();
                        }
                    }
                    catch
                    {
                        // Ignore inaccessible key
                    }
                }
            }
            catch
            {
                // Ignore inaccessible hive
            }
        }

        return null;
    }

    private static bool FocusWindowWithThreadAttach(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !ShellWin32.IsWindow(hwnd)) return false;

        if (ShellWin32.IsIconic(hwnd))
        {
            Win32Native.ShowWindow(hwnd, ShellWin32.SW_RESTORE);
            Thread.Sleep(50);
        }

        if (Win32Native.GetForegroundWindow() == hwnd)
        {
            return true;
        }

        uint currentThreadId = ShellWin32.GetCurrentThreadId();
        uint targetThreadId = Win32Native.GetWindowThreadProcessId(hwnd, out _);
        IntPtr foregroundHwnd = Win32Native.GetForegroundWindow();
        uint foregroundThreadId = foregroundHwnd != IntPtr.Zero
            ? Win32Native.GetWindowThreadProcessId(foregroundHwnd, out _)
            : 0;

        bool attachedForeground = false;
        bool attachedTarget = false;

        try
        {
            if (foregroundThreadId != 0 && foregroundThreadId != currentThreadId)
            {
                attachedForeground = ShellWin32.AttachThreadInput(currentThreadId, foregroundThreadId, true);
            }

            if (targetThreadId != 0 && targetThreadId != currentThreadId && targetThreadId != foregroundThreadId)
            {
                attachedTarget = ShellWin32.AttachThreadInput(currentThreadId, targetThreadId, true);
            }

            Win32Native.AllowSetForegroundWindow(Win32Native.ASFW_ANY);
            ShellWin32.BringWindowToTop(hwnd);
            Win32Native.SetForegroundWindow(hwnd);
        }
        finally
        {
            if (attachedTarget)
            {
                ShellWin32.AttachThreadInput(currentThreadId, targetThreadId, false);
            }

            if (attachedForeground)
            {
                ShellWin32.AttachThreadInput(currentThreadId, foregroundThreadId, false);
            }
        }

        Thread.Sleep(75);
        return Win32Native.GetForegroundWindow() == hwnd;
    }

    private bool IsWindowStillOffending(
        IntPtr hwnd,
        string processName,
        ZsaSettings settings,
        bool isPremium,
        bool hasAiPass,
        bool hasGamesPass,
        bool isMaxOrUltra,
        out string remainingTitle)
    {
        remainingTitle = string.Empty;
        if (!ShellWin32.IsWindow(hwnd))
        {
            return false;
        }

        remainingTitle = Win32Native.SafeGetWindowTitle(hwnd, WindowTitleTimeoutMs) ?? string.Empty;
        var rematch = GuardianRules.EvaluateWindow(
            processName,
            remainingTitle,
            settings,
            isPremium,
            hasAiPass,
            hasGamesPass,
            isMaxOrUltra,
            isMaxOrUltra);

        return rematch is not null;
    }

    /// <summary>
    /// Reliably closes an offending browser tab using AttachThreadInput + Ctrl+W (with 1 retry),
    /// re-evaluating via GuardianRules.EvaluateWindow after 180ms, and escalating to WM_CLOSE if still offending.
    /// Returns true if the offending tab/window was closed or switched away from the blocked content.
    /// </summary>
    private bool CloseOffendingBrowserTab(
        IntPtr hwnd,
        string processName,
        string offendingTitle,
        bool isForeground,
        ZsaSettings settings,
        bool isPremium,
        bool hasAiPass,
        bool hasGamesPass,
        bool isMaxOrUltra)
    {
        try
        {
            if (!ShellWin32.IsWindow(hwnd)) return true;

            // Attempt 1: focus via AttachThreadInput + send Ctrl+W + wait 180ms + re-evaluate
            if ((isForeground && Win32Native.GetForegroundWindow() == hwnd) || FocusWindowWithThreadAttach(hwnd))
            {
                ShellWin32.SendCtrlW();
                Thread.Sleep(180);
            }

            if (!IsWindowStillOffending(hwnd, processName, settings, isPremium, hasAiPass, hasGamesPass, isMaxOrUltra, out _))
            {
                return true;
            }

            // Attempt 2: retry focus + Ctrl+W once more + wait 180ms + re-evaluate
            if (FocusWindowWithThreadAttach(hwnd))
            {
                ShellWin32.SendCtrlW();
                Thread.Sleep(180);
            }

            if (!IsWindowStillOffending(hwnd, processName, settings, isPremium, hasAiPass, hasGamesPass, isMaxOrUltra, out var stillOffendingTitle))
            {
                return true;
            }

            // Escalation: window STILL matches an offending rule -> send WM_CLOSE to the browser window
            ShellWin32.PostMessage(hwnd, ShellWin32.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            ZsaLogger.LogInfo("Guardian", $"Karta przeglądarki nie zareagowała na 2x Ctrl+W — wysłano WM_CLOSE do okna: '{(string.IsNullOrWhiteSpace(stillOffendingTitle) ? offendingTitle : stillOffendingTitle)}'.");

            Thread.Sleep(150);
            return !IsWindowStillOffending(hwnd, processName, settings, isPremium, hasAiPass, hasGamesPass, isMaxOrUltra, out _);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Guardian", "Nie udało się zamknąć zablokowanej karty przeglądarki.", ex);
            return false;
        }
    }

    private void ScheduleSafeAggressiveKill(int pid, string expectedProcessName, int delayMs = 400)
    {
        if (pid <= 0 || IsProtectedProcess(expectedProcessName)) return;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(Math.Max(150, delayMs)).ConfigureAwait(false);
                if (_disposed) return;

                using var proc = Process.GetProcessById(pid);
                if (proc.HasExited) return;

                if (!string.Equals(proc.ProcessName, expectedProcessName, StringComparison.OrdinalIgnoreCase) ||
                    IsProtectedProcess(proc.ProcessName))
                {
                    return;
                }

                proc.Kill(entireProcessTree: true);
                ZsaLogger.LogInfo("Guardian", $"Guardian 4.0 zamknął oporny proces po {delayMs}ms: '{expectedProcessName}' (PID={pid}).");
            }
            catch
            {
                // Process already exited, access denied, or protected
            }
        });
    }

    private static bool IsProtectedProcess(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return true;
        var norm = processName.Trim();
        if (norm.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            norm = norm[..^4];
        }
        return NeverKillProcesses.Contains(norm);
    }

    private void DispatchViolation(GuardianEnforcementEvent ev)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted) return;

        dispatcher.BeginInvoke(() =>
        {
            if (!_disposed)
            {
                ViolationDetected?.Invoke(ev);
            }
        });
    }

    private void DispatchCustomTaskManagerRequested()
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted) return;

        dispatcher.BeginInvoke(() =>
        {
            if (!_disposed)
            {
                CustomTaskManagerRequested?.Invoke();
            }
        });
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
