using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using Microsoft.Win32;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Maximum-Protection Incognito 2.0 Desktop Service for ZSA OS 9.4.0.
/// Creates an ephemeral RAM-tracked sandbox in %TEMP%\zsa_incognito_&lt;guid&gt;\,
/// isolates launched executables via redirected TEMP/TMP/APPDATA/LOCALAPPDATA + Win32 Job Object
/// (JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE), monitors user directories for newly created files,
/// terminates all Incognito process trees, performs 2-pass cryptographic-random + 0x00 zero-fill wipe,
/// purges newly created Windows Recent .lnk items, clears Clipboard, and flushes DNS silently.
/// </summary>
public sealed class IncognitoDesktopService : IDisposable
{
    private const string SandboxPrefix = "zsa_incognito_";
    private const int ZeroFillBufferBytes = 64 * 1024;

    private static readonly HashSet<string> DirectExecutableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".bat", ".cmd"
    };

    private readonly object _stateLock = new();
    private readonly ConcurrentDictionary<string, byte> _trackedCreatedFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _trackedCreatedDirs = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<int, byte> _trackedProcessIds = new();
    private readonly List<FileSystemWatcher> _watchers = new();

    private IncognitoJobObject? _jobObject;
    private DateTime _enteredAtUtc;
    private bool _sessionEndingHooked;
    private bool _disposed;

    public bool IsIncognitoActive { get; private set; }
    public string IncognitoRootPath { get; private set; } = string.Empty;
    public string IncognitoDesktopPath { get; private set; } = string.Empty;
    public string IncognitoDownloadsPath { get; private set; } = string.Empty;
    public string IncognitoTempPath { get; private set; } = string.Empty;
    public string IncognitoAppDataPath { get; private set; } = string.Empty;
    public string IncognitoLocalAppDataPath { get; private set; } = string.Empty;
    public string IncognitoWebViewProfilePath { get; private set; } = string.Empty;

    public event Action? IncognitoExiting;
    public event Action<bool>? IncognitoStateChanged;
    public event Action<int, int>? IncognitoWiped;

    public IncognitoDesktopService()
    {
        try
        {
            SystemEvents.SessionEnding += OnSessionEnding;
            _sessionEndingHooked = true;
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Incognito", "Nie udało się podpiąć zdarzenia SystemEvents.SessionEnding.", ex);
        }
    }

    public bool EnterIncognito()
    {
        if (_disposed) return false;

        lock (_stateLock)
        {
            if (IsIncognitoActive)
            {
                return true;
            }

            try
            {
                string sandboxRoot = Path.Combine(Path.GetTempPath(), $"{SandboxPrefix}{Guid.NewGuid():N}");
                string desktopDir = Path.Combine(sandboxRoot, "Desktop");
                string downloadsDir = Path.Combine(sandboxRoot, "Downloads");
                string tempDir = Path.Combine(sandboxRoot, "Temp");
                string appDataDir = Path.Combine(sandboxRoot, "AppData");
                string localAppDataDir = Path.Combine(sandboxRoot, "LocalAppData");
                string webViewDir = Path.Combine(sandboxRoot, "WebView2Profile");

                Directory.CreateDirectory(sandboxRoot);
                Directory.CreateDirectory(desktopDir);
                Directory.CreateDirectory(downloadsDir);
                Directory.CreateDirectory(tempDir);
                Directory.CreateDirectory(appDataDir);
                Directory.CreateDirectory(localAppDataDir);
                Directory.CreateDirectory(webViewDir);

                IncognitoRootPath = sandboxRoot;
                IncognitoDesktopPath = desktopDir;
                IncognitoDownloadsPath = downloadsDir;
                IncognitoTempPath = tempDir;
                IncognitoAppDataPath = appDataDir;
                IncognitoLocalAppDataPath = localAppDataDir;
                IncognitoWebViewProfilePath = webViewDir;

                _trackedCreatedFiles.Clear();
                _trackedCreatedDirs.Clear();
                _trackedProcessIds.Clear();

                _jobObject?.Dispose();
                _jobObject = new IncognitoJobObject();
                _enteredAtUtc = DateTime.UtcNow;

                StartWatchers(sandboxRoot);
                IsIncognitoActive = true;

                ZsaLogger.LogInfo("Incognito", $"Uruchomiono Pulpit Incognito 2.0 (sandbox: {sandboxRoot}, JobObject={_jobObject.IsValid}).");
            }
            catch (Exception ex)
            {
                ZsaLogger.LogError("Incognito", "Nie udało się utworzyć środowiska Pulpitu Incognito.", ex);
                StopWatchersUnsafe();
                _jobObject?.Dispose();
                _jobObject = null;
                ResetPathsUnsafe();
                IsIncognitoActive = false;
                return false;
            }
        }

        IncognitoStateChanged?.Invoke(true);
        return true;
    }

    public void TrackLaunchedProcess(int pid)
    {
        if (pid <= 0 || pid == Environment.ProcessId) return;
        if (!IsIncognitoActive) return;

        _trackedProcessIds.TryAdd(pid, 0);
        try
        {
            _jobObject?.AssignProcessId(pid);
        }
        catch
        {
            // Best-effort Job Object attachment for externally launched PIDs
        }
    }

    /// <summary>
    /// Launches an executable, document, shortcut, or URI inside the active Incognito 2.0 sandbox.
    /// Direct executables launch with UseShellExecute=false and redirected TEMP/TMP/APPDATA/LOCALAPPDATA
    /// plus ZSA_INCOGNITO=1, and are immediately bound to the Incognito Win32 Job Object.
    /// Documents, directories, shortcuts (.lnk/.url), and URIs fall back cleanly to UseShellExecute=true.
    /// </summary>
    public Process? LaunchInIncognitoSandbox(string filePath, string? arguments = null, string? workingDir = null)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;

        string tempDir;
        string appDataDir;
        string localAppDataDir;
        IncognitoJobObject? jobObject;
        bool active;

        lock (_stateLock)
        {
            active = IsIncognitoActive;
            tempDir = IncognitoTempPath;
            appDataDir = IncognitoAppDataPath;
            localAppDataDir = IncognitoLocalAppDataPath;
            jobObject = _jobObject;
        }

        string effectiveWorkingDir = !string.IsNullOrWhiteSpace(workingDir)
            ? workingDir
            : (File.Exists(filePath) ? Path.GetDirectoryName(filePath) ?? string.Empty : string.Empty);

        bool canDirectLaunch = active && IsDirectExecutablePath(filePath);
        Process? proc = null;

        if (canDirectLaunch)
        {
            try
            {
                Directory.CreateDirectory(tempDir);
                Directory.CreateDirectory(appDataDir);
                Directory.CreateDirectory(localAppDataDir);

                var psi = new ProcessStartInfo
                {
                    FileName = filePath,
                    Arguments = arguments ?? string.Empty,
                    WorkingDirectory = effectiveWorkingDir,
                    UseShellExecute = false
                };

                psi.Environment["TEMP"] = tempDir;
                psi.Environment["TMP"] = tempDir;
                psi.Environment["APPDATA"] = appDataDir;
                psi.Environment["LOCALAPPDATA"] = localAppDataDir;
                psi.Environment["ZSA_INCOGNITO"] = "1";

                proc = Process.Start(psi);
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("Incognito", $"Bezpośrednie uruchomienie w piaskownicy dla '{filePath}' nie powiodło się — fallback do ShellExecute.", ex);
                proc = null;
            }
        }

        if (proc is null)
        {
            try
            {
                var shellPsi = new ProcessStartInfo
                {
                    FileName = filePath,
                    Arguments = arguments ?? string.Empty,
                    WorkingDirectory = effectiveWorkingDir,
                    UseShellExecute = true
                };
                proc = Process.Start(shellPsi);
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("Incognito", $"Nie udało się uruchomić '{filePath}' w trybie Incognito.", ex);
                return null;
            }
        }

        if (proc is not null && active)
        {
            try
            {
                _trackedProcessIds.TryAdd(proc.Id, 0);
                if (jobObject is not null)
                {
                    if (!jobObject.AssignProcess(proc))
                    {
                        jobObject.AssignProcessId(proc.Id);
                    }
                }
            }
            catch
            {
                // Process may have exited immediately or delegated to an existing host
            }
        }

        return proc;
    }

    private static bool IsDirectExecutablePath(string filePath)
    {
        try
        {
            if (Directory.Exists(filePath)) return false;
            if (Uri.TryCreate(filePath, UriKind.Absolute, out var uri) && !uri.IsFile) return false;
            string ext = Path.GetExtension(filePath);
            if (!DirectExecutableExtensions.Contains(ext)) return false;
            return File.Exists(filePath);
        }
        catch
        {
            return false;
        }
    }

    public (int FilesWiped, int ProcessesClosed) ExitAndWipeIncognito()
    {
        string sandboxToWipe;
        List<int> pidsToKill;
        List<string> trackedFiles;
        List<string> trackedDirs;
        IncognitoJobObject? jobToTerminate;
        DateTime enteredAtUtc;

        lock (_stateLock)
        {
            if (!IsIncognitoActive && string.IsNullOrWhiteSpace(IncognitoRootPath))
            {
                return (0, 0);
            }

            IsIncognitoActive = false;
            StopWatchersUnsafe();

            sandboxToWipe = IncognitoRootPath;
            pidsToKill = _trackedProcessIds.Keys.ToList();
            trackedFiles = _trackedCreatedFiles.Keys.ToList();
            trackedDirs = _trackedCreatedDirs.Keys.ToList();
            jobToTerminate = _jobObject;
            enteredAtUtc = _enteredAtUtc;

            _jobObject = null;
            _trackedProcessIds.Clear();
            _trackedCreatedFiles.Clear();
            _trackedCreatedDirs.Clear();
            ResetPathsUnsafe();
        }

        // Notify ShellCoordinator to close Incognito WebView2 windows first so profile file locks are released before zero-fill wipe
        try
        {
            IncognitoExiting?.Invoke();
        }
        catch
        {
            // Continue wipe even if pre-exit callback throws
        }

        // Terminate the Win32 Job Object first to kill entire sandboxed process trees atomically
        int processesClosed = 0;
        if (jobToTerminate is not null)
        {
            try
            {
                // Count still-living tracked PIDs prior to Job termination for accurate reporting
                int aliveBeforeJobKill = CountAliveProcesses(pidsToKill);
                if (jobToTerminate.Terminate(1))
                {
                    processesClosed += aliveBeforeJobKill;
                }
            }
            catch
            {
                // Continue fallback termination
            }
            finally
            {
                jobToTerminate.Dispose();
            }
        }

        // Also kill any remaining tracked processes that could not be bound to the Job Object (e.g. ShellExecute-launched)
        processesClosed += TerminateTrackedProcesses(pidsToKill);

        // Brief settle wait for closed processes/WebView2 children to release handles before 2-pass wipe
        try { Thread.Sleep(180); } catch { }
        int filesWiped = 0;

        // 1. 2-pass wipe and delete every newly created file tracked across user folders
        var alreadyProcessed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var filePath in trackedFiles)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !alreadyProcessed.Add(filePath)) continue;
            if (File.Exists(filePath) && ZeroFillAndDeleteFile(filePath))
            {
                filesWiped++;
            }
        }

        // 2. 2-pass wipe and delete entire Incognito sandbox directory
        if (!string.IsNullOrWhiteSpace(sandboxToWipe) && Directory.Exists(sandboxToWipe))
        {
            filesWiped += ZeroFillAndDeleteDirectory(sandboxToWipe);
        }

        // 3. Remove tracked newly created directories (deepest first)
        foreach (var dirPath in trackedDirs
                     .Where(d => !string.IsNullOrWhiteSpace(d))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderByDescending(d => d.Length))
        {
            try
            {
                if (Directory.Exists(dirPath))
                {
                    filesWiped += ZeroFillAndDeleteDirectory(dirPath);
                }
            }
            catch
            {
                // Best-effort cleanup
            }
        }

        // 4. Delete any .lnk files created in %APPDATA%\Microsoft\Windows\Recent since EnterIncognito()
        filesWiped += WipeRecentLinksSince(enteredAtUtc);

        // 5. Wipe Windows clipboard so copied data leaves zero traces
        ClearClipboardSafe();

        // 6. Silently flush Windows DNS resolver cache (non-blocking best-effort)
        FlushDnsCacheSilentAsync();

        ZsaLogger.LogInfo("Incognito", $"Zakończono i wyczyszczono Pulpit Incognito 2.0 (pliki={filesWiped}, procesy={processesClosed}).");

        IncognitoWiped?.Invoke(filesWiped, processesClosed);
        IncognitoStateChanged?.Invoke(false);

        return (filesWiped, processesClosed);
    }

    /// <summary>
    /// Sweeps any orphaned %TEMP%\zsa_incognito_* sandboxes left behind after power loss or crash.
    /// Safe to call at Shell startup.
    /// </summary>
    public static int SweepOrphanedIncognitoDirs()
    {
        int totalFilesWiped = 0;
        try
        {
            string tempRoot = Path.GetTempPath();
            if (!Directory.Exists(tempRoot)) return 0;

            foreach (var dir in Directory.EnumerateDirectories(tempRoot, $"{SandboxPrefix}*"))
            {
                try
                {
                    totalFilesWiped += ZeroFillAndDeleteDirectory(dir);
                }
                catch (Exception ex)
                {
                    ZsaLogger.LogWarn("Incognito", $"Nie udało się wyczyścić osieroconego katalogu '{dir}'.", ex);
                }
            }

            if (totalFilesWiped > 0)
            {
                ZsaLogger.LogInfo("Incognito", $"Startup sweep wyczyścił osierocone dane Incognito ({totalFilesWiped} plików).");
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Incognito", "Błąd podczas skanowania osieroconych katalogów Incognito.", ex);
        }

        return totalFilesWiped;
    }

    /// <summary>
    /// 2-pass forensic wipe: overwrites a file in-place with cryptographically random bytes
    /// (RandomNumberGenerator.Fill), flushes, overwrites with 0x00 bytes, flushes to disk,
    /// truncates to 0 bytes, and deletes it.
    /// </summary>
    public static bool ZeroFillAndDeleteFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;

        try
        {
            try
            {
                File.SetAttributes(path, FileAttributes.Normal);
            }
            catch
            {
                // Continue even if attribute clear is restricted
            }

            try
            {
                var info = new FileInfo(path);
                long length = info.Length;
                if (length > 0)
                {
                    byte[] buf = new byte[Math.Min(ZeroFillBufferBytes, length)];
                    using var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);

                    // Pass 1: Cryptographic random overwrite
                    long remaining = length;
                    while (remaining > 0)
                    {
                        int toWrite = (int)Math.Min(buf.Length, remaining);
                        RandomNumberGenerator.Fill(buf.AsSpan(0, toWrite));
                        fs.Write(buf, 0, toWrite);
                        remaining -= toWrite;
                    }
                    fs.Flush(flushToDisk: true);

                    // Pass 2: 0x00 zero-fill overwrite
                    fs.Seek(0, SeekOrigin.Begin);
                    Array.Clear(buf);
                    remaining = length;
                    while (remaining > 0)
                    {
                        int toWrite = (int)Math.Min(buf.Length, remaining);
                        fs.Write(buf, 0, toWrite);
                        remaining -= toWrite;
                    }
                    fs.Flush(flushToDisk: true);
                    fs.SetLength(0);
                }
            }
            catch
            {
                // File may be locked or sparse; still attempt deletion
            }

            File.Delete(path);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Recursively zero-fills and deletes every file in a directory, then deletes the directory tree.
    /// </summary>
    public static int ZeroFillAndDeleteDirectory(string dirPath)
    {
        if (string.IsNullOrWhiteSpace(dirPath) || !Directory.Exists(dirPath)) return 0;

        int wiped = 0;

        try
        {
            foreach (var file in Directory.EnumerateFiles(dirPath, "*", SearchOption.AllDirectories))
            {
                if (ZeroFillAndDeleteFile(file))
                {
                    wiped++;
                }
            }
        }
        catch
        {
            // Ignore enumeration errors on locked subdirectories
        }

        try
        {
            var subDirs = Directory.EnumerateDirectories(dirPath, "*", SearchOption.AllDirectories)
                .OrderByDescending(d => d.Length)
                .ToList();

            foreach (var sub in subDirs)
            {
                TryDeleteEmptyDir(sub);
            }
        }
        catch
        {
            // Ignore enumeration errors
        }

        TryDeleteEmptyDir(dirPath);
        return wiped;
    }

    private static void TryDeleteEmptyDir(string dirPath)
    {
        try
        {
            if (!Directory.Exists(dirPath)) return;
            try
            {
                File.SetAttributes(dirPath, FileAttributes.Normal);
            }
            catch
            {
                // Ignore attribute reset failure
            }

            Directory.Delete(dirPath, recursive: true);
        }
        catch
        {
            // Best-effort delete
        }
    }

    private void StartWatchers(string sandboxRoot)
    {
        StopWatchersUnsafe();

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var targets = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Path.Combine(userProfile, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            sandboxRoot
        };

        foreach (var dir in targets.Where(d => !string.IsNullOrWhiteSpace(d)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(dir)) continue;

            try
            {
                var watcher = new FileSystemWatcher(dir)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.CreationTime,
                    InternalBufferSize = 32768
                };

                watcher.Created += OnWatcherCreated;
                watcher.Renamed += OnWatcherRenamed;
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("Incognito", $"Nie udało się uruchomić FileSystemWatcher dla '{dir}'.", ex);
            }
        }
    }

    private void OnWatcherCreated(object sender, FileSystemEventArgs e)
    {
        if (!IsIncognitoActive || string.IsNullOrWhiteSpace(e.FullPath)) return;
        RecordCreatedPath(e.FullPath);
    }

    private void OnWatcherRenamed(object sender, RenamedEventArgs e)
    {
        if (!IsIncognitoActive || string.IsNullOrWhiteSpace(e.FullPath)) return;
        RecordCreatedPath(e.FullPath);
    }

    private void RecordCreatedPath(string fullPath)
    {
        try
        {
            if (Directory.Exists(fullPath))
            {
                _trackedCreatedDirs.TryAdd(fullPath, 0);
            }
            else
            {
                _trackedCreatedFiles.TryAdd(fullPath, 0);
            }
        }
        catch
        {
            // Never throw inside FileSystemWatcher callbacks
        }
    }

    private static int CountAliveProcesses(List<int> pids)
    {
        int alive = 0;
        foreach (int pid in pids)
        {
            try
            {
                using var proc = Process.GetProcessById(pid);
                if (!proc.HasExited) alive++;
            }
            catch
            {
                // Already exited
            }
        }
        return alive;
    }

    private static int WipeRecentLinksSince(DateTime sinceUtc)
    {
        if (sinceUtc == default) return 0;

        int wiped = 0;
        try
        {
            string recentDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft",
                "Windows",
                "Recent");

            if (!Directory.Exists(recentDir)) return 0;

            DateTime thresholdUtc = sinceUtc.AddSeconds(-2);
            foreach (var lnkPath in Directory.EnumerateFiles(recentDir, "*.lnk", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var fi = new FileInfo(lnkPath);
                    if (fi.CreationTimeUtc >= thresholdUtc || fi.LastWriteTimeUtc >= thresholdUtc)
                    {
                        if (ZeroFillAndDeleteFile(lnkPath))
                        {
                            wiped++;
                        }
                    }
                }
                catch
                {
                    // Best-effort Recent cleanup
                }
            }
        }
        catch
        {
            // Ignore inaccessible Recent folder
        }

        return wiped;
    }

    private static void FlushDnsCacheSilentAsync()
    {
        _ = Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "ipconfig.exe",
                    Arguments = "/flushdns",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using var proc = Process.Start(psi);
                proc?.WaitForExit(3000);
            }
            catch
            {
                // Best-effort silent DNS flush
            }
        });
    }

    private static int TerminateTrackedProcesses(List<int> pids)
    {
        int closed = 0;
        foreach (int pid in pids)
        {
            try
            {
                using var proc = Process.GetProcessById(pid);
                if (proc.HasExited) continue;
                proc.Kill(entireProcessTree: true);
                proc.WaitForExit(1500);
                closed++;
            }
            catch
            {
                // Process already exited or access denied
            }
        }

        return closed;
    }

    private static void ClearClipboardSafe()
    {
        try
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.HasShutdownStarted)
            {
                if (dispatcher.CheckAccess())
                {
                    Clipboard.Clear();
                }
                else
                {
                    dispatcher.Invoke(Clipboard.Clear, System.Windows.Threading.DispatcherPriority.Send);
                }
            }
        }
        catch
        {
            // Ignore clipboard contention errors
        }
    }

    private void StopWatchersUnsafe()
    {
        foreach (var watcher in _watchers)
        {
            try
            {
                watcher.EnableRaisingEvents = false;
                watcher.Created -= OnWatcherCreated;
                watcher.Renamed -= OnWatcherRenamed;
                watcher.Dispose();
            }
            catch
            {
                // Ignore dispose errors
            }
        }
        _watchers.Clear();
    }

    private void ResetPathsUnsafe()
    {
        IncognitoRootPath = string.Empty;
        IncognitoDesktopPath = string.Empty;
        IncognitoDownloadsPath = string.Empty;
        IncognitoTempPath = string.Empty;
        IncognitoAppDataPath = string.Empty;
        IncognitoLocalAppDataPath = string.Empty;
        IncognitoWebViewProfilePath = string.Empty;
        _enteredAtUtc = default;
    }

    private void OnSessionEnding(object? sender, SessionEndingEventArgs e)
    {
        try
        {
            if (IsIncognitoActive)
            {
                ExitAndWipeIncognito();
            }
        }
        catch
        {
            // Never block Windows logoff/shutdown
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_sessionEndingHooked)
        {
            try
            {
                SystemEvents.SessionEnding -= OnSessionEnding;
            }
            catch
            {
                // Ignore
            }
            _sessionEndingHooked = false;
        }

        if (IsIncognitoActive)
        {
            ExitAndWipeIncognito();
        }
        else
        {
            lock (_stateLock)
            {
                StopWatchersUnsafe();
                _jobObject?.Dispose();
                _jobObject = null;
            }
        }
    }
}
