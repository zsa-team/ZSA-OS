using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Maximum-Protection Incognito Desktop Service for ZSA OS 9.3.0.
/// Creates an ephemeral RAM-tracked sandbox in %TEMP%\zsa_incognito_&lt;guid&gt;\,
/// monitors user directories for newly created files while active, terminates
/// launched Incognito processes, zero-fills (0x00) and deletes every created
/// file and sandbox directory, clears Clipboard, and sweeps orphaned dirs on startup.
/// </summary>
public sealed class IncognitoDesktopService : IDisposable
{
    private const string SandboxPrefix = "zsa_incognito_";
    private const int ZeroFillBufferBytes = 64 * 1024;

    private readonly object _stateLock = new();
    private readonly ConcurrentDictionary<string, byte> _trackedCreatedFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _trackedCreatedDirs = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<int, byte> _trackedProcessIds = new();
    private readonly List<FileSystemWatcher> _watchers = new();

    private bool _sessionEndingHooked;
    private bool _disposed;

    public bool IsIncognitoActive { get; private set; }
    public string IncognitoRootPath { get; private set; } = string.Empty;
    public string IncognitoDesktopPath { get; private set; } = string.Empty;
    public string IncognitoDownloadsPath { get; private set; } = string.Empty;
    public string IncognitoTempPath { get; private set; } = string.Empty;
    public string IncognitoWebViewProfilePath { get; private set; } = string.Empty;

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
                string webViewDir = Path.Combine(sandboxRoot, "WebView2Profile");

                Directory.CreateDirectory(sandboxRoot);
                Directory.CreateDirectory(desktopDir);
                Directory.CreateDirectory(downloadsDir);
                Directory.CreateDirectory(tempDir);
                Directory.CreateDirectory(webViewDir);

                IncognitoRootPath = sandboxRoot;
                IncognitoDesktopPath = desktopDir;
                IncognitoDownloadsPath = downloadsDir;
                IncognitoTempPath = tempDir;
                IncognitoWebViewProfilePath = webViewDir;

                _trackedCreatedFiles.Clear();
                _trackedCreatedDirs.Clear();
                _trackedProcessIds.Clear();

                StartWatchers(sandboxRoot);
                IsIncognitoActive = true;

                ZsaLogger.LogInfo("Incognito", $"Uruchomiono Pulpit Incognito (sandbox: {sandboxRoot}).");
            }
            catch (Exception ex)
            {
                ZsaLogger.LogError("Incognito", "Nie udało się utworzyć środowiska Pulpitu Incognito.", ex);
                StopWatchersUnsafe();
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
    }

    public (int FilesWiped, int ProcessesClosed) ExitAndWipeIncognito()
    {
        string sandboxToWipe;
        List<int> pidsToKill;
        List<string> trackedFiles;
        List<string> trackedDirs;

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

            _trackedProcessIds.Clear();
            _trackedCreatedFiles.Clear();
            _trackedCreatedDirs.Clear();
            ResetPathsUnsafe();
        }

        int processesClosed = TerminateTrackedProcesses(pidsToKill);
        int filesWiped = 0;

        // 1. Zero-fill and delete every newly created file tracked across user folders
        var alreadyProcessed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var filePath in trackedFiles)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !alreadyProcessed.Add(filePath)) continue;
            if (File.Exists(filePath) && ZeroFillAndDeleteFile(filePath))
            {
                filesWiped++;
            }
        }

        // 2. Zero-fill and delete entire Incognito sandbox directory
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

        // 4. Wipe Windows clipboard so copied data leaves zero traces
        ClearClipboardSafe();

        ZsaLogger.LogInfo("Incognito", $"Zakończono i wyczyszczono Pulpit Incognito (pliki={filesWiped}, procesy={processesClosed}).");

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
    /// Overwrites a file with 0x00 bytes in-place, flushes to disk, truncates, and deletes it.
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
                    byte[] zeroBuf = new byte[Math.Min(ZeroFillBufferBytes, length)];
                    using var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
                    long remaining = length;
                    while (remaining > 0)
                    {
                        int toWrite = (int)Math.Min(zeroBuf.Length, remaining);
                        fs.Write(zeroBuf, 0, toWrite);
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
        IncognitoWebViewProfilePath = string.Empty;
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
            }
        }
    }
}
