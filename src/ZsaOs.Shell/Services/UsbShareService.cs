using System.IO;
using System.Text;
using System.Windows.Interop;
using System.Windows.Threading;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

public sealed record UsbShareCopyResult(
    bool Success,
    string Message,
    string TargetFolder);

public sealed class UsbShareService : IDisposable
{
    private const string SetupFolderName = "ZSA_OS_9.3.0_Setup";
    private const string SetupExeFileName = "ZSA_OS_9.3.0_Setup.exe";
    private const int WM_DEVICECHANGE = 0x0219;
    private const int DBT_DEVICEARRIVAL = 0x8000;
    private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;
    private static readonly TimeSpan PerDriveCooldown = TimeSpan.FromMinutes(10);

    private readonly EconomyService _economy;
    private readonly Func<bool> _isPaused;
    private readonly DispatcherTimer _timer;
    private readonly HashSet<string> _knownDrives = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _promptCooldowns = new(StringComparer.OrdinalIgnoreCase);

    private HwndSource? _deviceListenerSource;
    private bool _initialized;
    private bool _disposed;

    public event Action<string, string, double>? UsbDriveDetected;

    public UsbShareService(EconomyService economy, Func<bool> isPaused)
    {
        _economy = economy;
        _isPaused = isPaused;
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1800)
        };
        _timer.Tick += (_, _) => PollRemovableDrives();
    }

    public void Start()
    {
        if (_disposed) return;

        SnapshotInitialDrives();
        StartDeviceChangeListener();
        _timer.Start();
        ZsaLogger.LogInfo("UsbShare", $"Monitor nośników USB uruchomiony (WM_DEVICECHANGE + DriveInfo, wykryto początkowo {_knownDrives.Count} pendrive'ów).");
    }

    public void Stop()
    {
        _timer.Stop();
        StopDeviceChangeListener();
    }

    private void StartDeviceChangeListener()
    {
        if (_deviceListenerSource is not null) return;
        try
        {
            var parameters = new HwndSourceParameters("ZsaUsbDeviceListener")
            {
                Width = 0,
                Height = 0,
                WindowStyle = 0
            };
            _deviceListenerSource = new HwndSource(parameters);
            _deviceListenerSource.AddHook(OnDeviceChangeWndProc);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("UsbShare", "Nie udało się utworzyć odbiornika WM_DEVICECHANGE — aktywne skanowanie DriveInfo.", ex);
        }
    }

    private void StopDeviceChangeListener()
    {
        if (_deviceListenerSource is null) return;
        try
        {
            _deviceListenerSource.RemoveHook(OnDeviceChangeWndProc);
            _deviceListenerSource.Dispose();
        }
        catch
        {
            // Ignore shutdown disposal error
        }
        _deviceListenerSource = null;
    }

    private IntPtr OnDeviceChangeWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_DEVICECHANGE && !_disposed && _initialized)
        {
            int evt = wParam.ToInt32();
            if (evt == DBT_DEVICEARRIVAL || evt == DBT_DEVICEREMOVECOMPLETE)
            {
                _timer.Dispatcher.BeginInvoke(PollRemovableDrives);
            }
        }
        return IntPtr.Zero;
    }

    private void SnapshotInitialDrives()
    {
        _knownDrives.Clear();
        foreach (var drive in GetReadyRemovableDrives())
        {
            _knownDrives.Add(NormalizeDriveLetter(drive.Name));
        }
        _initialized = true;
    }

    private void PollRemovableDrives()
    {
        if (_disposed || !_initialized) return;

        try
        {
            var currentDrives = GetReadyRemovableDrives();
            var currentLetters = new HashSet<string>(
                currentDrives.Select(d => NormalizeDriveLetter(d.Name)),
                StringComparer.OrdinalIgnoreCase);

            // Drop disconnected drives so re-inserting later can be detected
            _knownDrives.RemoveWhere(known => !currentLetters.Contains(known));

            var settings = _economy.GetSnapshot().Settings;

            foreach (var drive in currentDrives)
            {
                string driveLetter = NormalizeDriveLetter(drive.Name);
                if (_knownDrives.Contains(driveLetter))
                {
                    continue;
                }

                _knownDrives.Add(driveLetter);

                if (!settings.UsbSharePromptEnabled || _isPaused())
                {
                    continue;
                }

                var now = DateTimeOffset.Now;
                if (_promptCooldowns.TryGetValue(driveLetter, out var lastPrompt) && now - lastPrompt < PerDriveCooldown)
                {
                    continue;
                }

                _promptCooldowns[driveLetter] = now;

                string volumeLabel = "Pendrive USB";
                double freeSpaceGb = 0;
                try
                {
                    if (!string.IsNullOrWhiteSpace(drive.VolumeLabel))
                    {
                        volumeLabel = drive.VolumeLabel.Trim();
                    }
                    freeSpaceGb = Math.Round(drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0), 2);
                }
                catch
                {
                    // Use safe fallbacks if drive metadata is transiently unavailable
                }

                ZsaLogger.LogInfo("UsbShare", $"Wykryto nowy nośnik USB: {driveLetter} ('{volumeLabel}', wolne {freeSpaceGb:0.##} GB).");
                UsbDriveDetected?.Invoke(driveLetter, volumeLabel, freeSpaceGb);
                break; // One prompt at a time
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("UsbShare", "Błąd podczas skanowania nośników wymiennych.", ex);
        }
    }

    /// <summary>
    /// Creates a clean, transparent ZSA_OS_9.3.0_Setup folder on the selected USB drive ONLY after explicit user confirmation.
    /// NEVER modifies existing files on the drive and NEVER creates autorun.inf.
    /// </summary>
    public async Task<UsbShareCopyResult> CreateInstallerOnUsbAsync(
        string driveLetter,
        IProgress<(int percent, string status)>? progress = null,
        CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            try
            {
                string normalized = NormalizeDriveLetter(driveLetter);
                string root = normalized.EndsWith("\\", StringComparison.Ordinal) ? normalized : normalized + "\\";
                string targetRoot = Path.Combine(root, SetupFolderName);

                if (!Directory.Exists(root))
                {
                    string demoMsg = $"Nośnik {normalized} nie jest obecnie podłączony (jeśli to test z Panelu Demo, podłącz prawdziwy pendrive USB).";
                    ZsaLogger.LogWarn("UsbShare", demoMsg);
                    return new UsbShareCopyResult(false, demoMsg, targetRoot);
                }

                progress?.Report((5, $"Tworzenie czystego folderu {SetupFolderName} na {normalized}..."));
                Directory.CreateDirectory(targetRoot);

                string payloadDir = Path.Combine(targetRoot, "payload");
                Directory.CreateDirectory(payloadDir);

                var copyPlan = BuildCopyPlan(targetRoot, payloadDir);
                int totalFiles = Math.Max(1, copyPlan.Count);
                int copied = 0;

                foreach (var (sourceFile, destFile, label) in copyPlan)
                {
                    ct.ThrowIfCancellationRequested();

                    // Extra safety guard: never write autorun.inf under any circumstance
                    if (string.Equals(Path.GetFileName(destFile), "autorun.inf", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var destParent = Path.GetDirectoryName(destFile);
                    if (!string.IsNullOrWhiteSpace(destParent))
                    {
                        Directory.CreateDirectory(destParent);
                    }

                    File.Copy(sourceFile, destFile, overwrite: true);
                    copied++;

                    int pct = 10 + (int)Math.Round(copied * 82.0 / totalFiles);
                    progress?.Report((Math.Clamp(pct, 10, 92), $"Kopiowanie: {label} ({copied}/{totalFiles})"));
                }

                progress?.Report((95, "Zapisywanie pliku README_ZSA_OS_9.txt..."));
                WriteReadmeFile(targetRoot);

                progress?.Report((100, $"Gotowe! Utworzono czysty pakiet {SetupFolderName} na {normalized}."));
                ZsaLogger.LogInfo("UsbShare", $"Pomyślnie utworzono pakiet instalacyjny w '{targetRoot}' ({copied} plików).");

                return new UsbShareCopyResult(
                    Success: true,
                    Message: $"Pomyślnie utworzono pakiet ZSA OS 9.3.0 w folderze {targetRoot}! Twoje pozostałe pliki na pendrive pozostały nietknięte.",
                    TargetFolder: targetRoot);
            }
            catch (OperationCanceledException)
            {
                return new UsbShareCopyResult(false, "Anulowano kopiowanie pakietu na pendrive.", string.Empty);
            }
            catch (Exception ex)
            {
                ZsaLogger.LogError("UsbShare", $"Błąd tworzenia instalatora ZSA OS na '{driveLetter}'.", ex);
                return new UsbShareCopyResult(
                    Success: false,
                    Message: $"Nie udało się zapisać pakietu na pendrive ({ex.Message}). Sprawdź czy nośnik nie jest zabezpieczony przed zapisem.",
                    TargetFolder: string.Empty);
            }
        }, ct);
    }

    private static List<(string Source, string Dest, string Label)> BuildCopyPlan(string targetRoot, string payloadDir)
    {
        var plan = new List<(string Source, string Dest, string Label)>();
        var addedDest = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddFile(string src, string dst, string label)
        {
            if (!File.Exists(src)) return;
            if (string.Equals(Path.GetFileName(dst), "autorun.inf", StringComparison.OrdinalIgnoreCase)) return;
            if (addedDest.Add(dst))
            {
                plan.Add((src, dst, label));
            }
        }

        // 1. Locate ZSA_OS_9.3.0_Setup.exe / ZSA_OS_Setup.exe in dist / installer / sibling / current folders
        var setupExe = FindInstallerExecutable();
        if (!string.IsNullOrWhiteSpace(setupExe))
        {
            AddFile(setupExe, Path.Combine(targetRoot, SetupExeFileName), SetupExeFileName);
        }

        // 2. Copy Shell binaries & runtime files from AppContext.BaseDirectory into payload\
        var baseDir = AppContext.BaseDirectory;
        if (Directory.Exists(baseDir))
        {
            foreach (var file in Directory.EnumerateFiles(baseDir, "*", SearchOption.TopDirectoryOnly))
            {
                var ext = Path.GetExtension(file);
                if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
                    ext.Equals(".dll", StringComparison.OrdinalIgnoreCase) ||
                    ext.Equals(".json", StringComparison.OrdinalIgnoreCase))
                {
                    var name = Path.GetFileName(file);
                    AddFile(file, Path.Combine(payloadDir, name), name);
                }
            }

            // Copy runtimes folder if present (needed for WebView2Loader.dll)
            AddDirectoryRecursive(Path.Combine(baseDir, "runtimes"), Path.Combine(payloadDir, "runtimes"), "runtimes", AddFile);

            // Copy wwwroot\ and assets\
            AddDirectoryRecursive(Path.Combine(baseDir, "wwwroot"), Path.Combine(payloadDir, "wwwroot"), "wwwroot", AddFile);
            AddDirectoryRecursive(Path.Combine(baseDir, "assets"), Path.Combine(payloadDir, "assets"), "assets", AddFile);
        }

        // 3. Ensure ZSA_OS_Uninstaller.exe is included in payload\
        var uninstallerExe = ShellCoordinator.FindUninstallerExecutable();
        if (!string.IsNullOrWhiteSpace(uninstallerExe))
        {
            AddFile(uninstallerExe, Path.Combine(payloadDir, "ZSA_OS_Uninstaller.exe"), "ZSA_OS_Uninstaller.exe");
        }

        return plan;
    }

    private static void AddDirectoryRecursive(
        string sourceDir,
        string destDir,
        string labelPrefix,
        Action<string, string, string> addFile)
    {
        if (!Directory.Exists(sourceDir)) return;

        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(sourceDir, file);
            if (rel.Contains("WebView2Data", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            addFile(file, Path.Combine(destDir, rel), $"{labelPrefix}\\{rel}");
        }
    }

    private static string? FindInstallerExecutable()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDir, SetupExeFileName),
            Path.Combine(baseDir, "ZSA_OS_Setup.exe"),
            Path.GetFullPath(Path.Combine(baseDir, "..", SetupExeFileName)),
            Path.GetFullPath(Path.Combine(baseDir, "..", "ZSA_OS_Setup.exe")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "dist", SetupExeFileName)),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "dist", "ZSA_OS_Setup.exe")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "dist", SetupExeFileName)),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "dist", "ZSA_OS_Setup.exe")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "ZsaOs.Installer", "bin", "Release", "net10.0-windows", "ZSA_OS_Setup.exe")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "ZsaOs.Installer", "bin", "Debug", "net10.0-windows", "ZSA_OS_Setup.exe"))
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    private static void WriteReadmeFile(string targetRoot)
    {
        var readmePath = Path.Combine(targetRoot, "README_ZSA_OS_9.txt");
        var content = """
            ===================================================================
              ZSA OS 9.3.0 — AT MANS Łomża Edition (Pakiet Instalacyjny USB)
            ===================================================================

            Ten folder został utworzony wyłącznie za wyraźną zgodą użytkownika
            poprzez funkcję „Ambasador ZSA USB”. Żadne inne pliki na tym
            pendrive nie zostały zmodyfikowane ani usunięte.

            JAK URUCHOMIĆ / ZAINSTALOWAĆ ZSA OS 9.3.0:
            1. Uruchom plik ZSA_OS_9.3.0_Setup.exe (jeśli znajduje się w tym folderze),
               lub uruchom bezpośrednio payload\ZSA_OS.exe w trybie przenośnym.
            2. Wszystkie funkcje ZSA OS 9.3.0 działają jako bezpieczna nakładka
               edukacyjno-satyryczna (tryb MANS / przygotowanie do INF.03).

            JAK PRZYWRÓCIĆ ZWYKŁY WINDOWS W DOWOLNYM MOMENCIE:
            - Panel Administratora 2FA: Ctrl + Shift + Alt + W + 6767
            - Menu Start ZSA OS -> „Przywróć Windows”
            - Lub uruchom plik: payload\ZSA_OS_Uninstaller.exe

            Powodzenia na egzaminie INF.03! — Zespół ZSA OS 9.3.0 AT MANS Edition
            """;

        File.WriteAllText(readmePath, content, Encoding.UTF8);
    }

    private static List<DriveInfo> GetReadyRemovableDrives()
    {
        var list = new List<DriveInfo>();
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType == DriveType.Removable && d.IsReady)
                    {
                        list.Add(d);
                    }
                }
                catch
                {
                    // Skip unreadable drive
                }
            }
        }
        catch
        {
            // Ignore system drive enumeration error
        }
        return list;
    }

    private static string NormalizeDriveLetter(string drive)
    {
        if (string.IsNullOrWhiteSpace(drive)) return "USB:\\";
        var clean = drive.Trim().TrimEnd('\\').ToUpperInvariant();
        if (!clean.EndsWith(":", StringComparison.Ordinal))
        {
            clean += ":";
        }
        return clean + "\\";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
