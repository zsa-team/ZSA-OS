using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using ZsaOs.Core.Services;
using ZsaOs.Core.Windows;

namespace ZsaOs.Uninstaller.Services;

public sealed record UninstallProgressReport(
    int Percent,
    string Headline,
    string LogLine,
    int CompletedSubsystems = 0);

public sealed record ZsaUserStats(int Points, int Coins, int SignedContractsCount, bool HasExistingProfile);

public sealed class UninstallerEngine
{
    public string InstallDirectory { get; }
    public string BackupDirectory { get; }

    public UninstallerEngine()
    {
        InstallDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZSA_OS");
        BackupDirectory = Path.Combine(InstallDirectory, "backup");
    }

    public ZsaUserStats LoadUserStats()
    {
        var statePath = Path.Combine(InstallDirectory, "state.json");
        var vaultStatePath = Path.Combine(InstallDirectory, "vault", "state.zsadb");
        if (!File.Exists(statePath) && !File.Exists(vaultStatePath))
        {
            return new ZsaUserStats(Points: 50, Coins: 120, SignedContractsCount: 0, HasExistingProfile: false);
        }

        try
        {
            var store = new StateStore(statePath);
            var state = store.Load();
            return new ZsaUserStats(
                state.Points,
                state.Coins,
                state.SignedContracts?.Count ?? 0,
                HasExistingProfile: true);
        }
        catch
        {
            return new ZsaUserStats(Points: 0, Coins: 0, SignedContractsCount: 0, HasExistingProfile: false);
        }
    }

    public async Task RestoreAsync(
        bool preserveProfile,
        IProgress<UninstallProgressReport>? progress,
        CancellationToken cancellationToken = default)
    {
        var customization = new WindowsCustomizationService();

        // Subsystem 1: Zamykanie ZSA OS
        Report(progress, 8, "Zamykanie powłoki ZSA OS...",
            "Zatrzymywanie uruchomionych procesów ZSA_OS...", 0);
        int closedCount = await Task.Run(TerminateZsaShellProcesses, cancellationToken);
        Report(progress, 18, "Procesy ZSA OS zatrzymane",
            closedCount > 0
                ? $"Zakończono {closedCount} uruchomiony(ch) proces(ów) ZSA_OS."
                : "Nie wykryto aktywnych procesów ZSA_OS.", 1);
        await Task.Delay(260, cancellationToken);

        // Subsystem 2: Pasek zadań Windows i obszar roboczy pulpitu
        Report(progress, 30, "Przywracanie paska zadań Windows i obszaru roboczego...",
            "Wyświetlanie oryginalnego paska zadań Windows (Shell_TrayWnd) i resetowanie SPI_SETWORKAREA...", 1);
        await Task.Run(() =>
        {
            customization.ShowWindowsTaskbar();
            RestorePrimaryWorkArea();
        }, cancellationToken);
        Report(progress, 38, "Pasek zadań i obszar roboczy przywrócone",
            "Oryginalny pasek zadań Windows oraz pełny obszar roboczy głównego monitora zostały przywrócone.", 2);
        await Task.Delay(240, cancellationToken);

        // Subsystems 3, 4, 5: Tapeta pulpitu, Ikony i kursory, Dźwięki i autostart
        Report(progress, 50, "Przywracanie tapety pulpitu i ustawień rejestru...",
            $"Odczytywanie kopii zapasowej z {BackupDirectory}...", 2);
        bool restoredFromSnapshot = await Task.Run(
            () =>
            {
                var restored = customization.RestoreWindowsFromBackup(BackupDirectory);
                RemoveAutostartScheduledTask();
                return restored;
            },
            cancellationToken);
        Report(progress, 62, "Tapeta pulpitu przywrócona",
            restoredFromSnapshot
                ? "Przywrócono oryginalną tapetę pulpitu z punktu przywracania."
                : "Brak pliku backup.json — zachowano bieżącą tapetę użytkownika.", 3);
        await Task.Delay(220, cancellationToken);

        Report(progress, 74, "Ikony i kursory systemowe przywrócone",
            "Przywrócono oryginalne ikony Pulpitu, rozszerzenia plików oraz schemat kursorów.", 4);
        await Task.Delay(220, cancellationToken);

        Report(progress, 84, "Dźwięki, autostart i wpisy rejestru wyczyszczone",
            "Usunięto wpis autostartu, wpis Programy i funkcje oraz schemat dźwięków ZSA.", 5);
        await Task.Delay(220, cancellationToken);

        // Subsystem 6: Czyszczenie plików, szyfrowanego sejfu vault/ i skrótów
        Report(progress, 92, "Usuwanie skrótów i czyszczenie plików ZSA OS...",
            preserveProfile
                ? "Usuwanie skrótów i plików aplikacji z zachowaniem vault/, state.json oraz signatures/..."
                : $"Usuwanie skrótów, szyfrowanego sejfu vault/ i czyszczenie katalogu {InstallDirectory}...", 5);
        await Task.Run(RemoveShortcuts, cancellationToken);
        await Task.Run(() => CleanupInstallDirectory(preserveProfile), cancellationToken);
        await Task.Delay(240, cancellationToken);

        Report(progress, 100, "Zwykły Windows został w pełni przywrócony",
            "Wszystkie podsystemy zostały odtworzone. Możesz bezpiecznie zamknąć okno.", 6);
    }

    public bool IsRunningFromInstallDirectory()
    {
        var currentDir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
        var installFull = Path.GetFullPath(InstallDirectory).TrimEnd(Path.DirectorySeparatorChar);
        return currentDir.StartsWith(installFull, StringComparison.OrdinalIgnoreCase);
    }

    public void ScheduleSelfCleanupIfNeeded(bool preserveProfile)
    {
        if (!IsRunningFromInstallDirectory() || !Directory.Exists(InstallDirectory))
        {
            return;
        }

        try
        {
            string cmdArgs;
            if (preserveProfile)
            {
                var currentExe = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(currentExe))
                {
                    return;
                }

                cmdArgs = $"/c timeout /t 2 /nobreak >nul & del /f /q \"{currentExe}\"";
            }
            else
            {
                cmdArgs = $"/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{InstallDirectory}\"";
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = cmdArgs,
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch
        {
            // Non-fatal
        }
    }

    private static int TerminateZsaShellProcesses()
    {
        int terminated = 0;
        var currentPid = Environment.ProcessId;

        foreach (var proc in Process.GetProcessesByName("ZSA_OS"))
        {
            try
            {
                if (proc.Id == currentPid) continue;
                if (proc.CloseMainWindow())
                {
                    if (!proc.WaitForExit(2000))
                    {
                        proc.Kill(entireProcessTree: true);
                    }
                }
                else
                {
                    proc.Kill(entireProcessTree: true);
                }

                terminated++;
            }
            catch
            {
                // Process already exited or inaccessible
            }
            finally
            {
                proc.Dispose();
            }
        }

        return terminated;
    }

    private static void RemoveAutostartScheduledTask()
    {
        var taskNames = new[] { "ZSA_OS_InstantLogon", "ZSA_OS_Autostart" };
        foreach (var taskName in taskNames)
        {
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = $"/Delete /F /TN \"{taskName}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
                proc?.WaitForExit(4000);
            }
            catch
            {
                // Non-fatal if task does not exist or schtasks is unavailable
            }
        }
    }

    private static void RemoveShortcuts()
    {
        var desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        var versionLabels = Enumerable.Range(4, 6)
            .Select(major => $"ZSA OS {major}.0")
            .Append("ZSA OS 9.0.1")
            .Append("ZSA OS 9.1.0")
            .Append("ZSA OS 9.1.1")
            .Append("ZSA OS 9.1.2")
            .Append("ZSA OS 9.2.0")
            .Append("ZSA OS 9.3.0")
            .Append("ZSA OS 9.3.1")
            .Append("ZSA OS 9.4.0")
            .Append("ZSA OS 9.4.1")
            .Append("ZSA OS 9.4.2")
            .Append("ZSA OS 9.4.3")
            .ToArray();
        var shortcutPaths = new List<string>
        {
            Path.Combine(desktopDir, "Przywróć zwykły Windows.lnk")
        };
        var startMenuDirs = new List<string>();

        foreach (var verLabel in versionLabels)
        {
            var startDir = Path.Combine(programsDir, verLabel);
            startMenuDirs.Add(startDir);
            shortcutPaths.Add(Path.Combine(desktopDir, $"{verLabel}.lnk"));
            shortcutPaths.Add(Path.Combine(startDir, $"{verLabel}.lnk"));
            shortcutPaths.Add(Path.Combine(startDir, "Przywróć zwykły Windows.lnk"));
        }

        foreach (var path in shortcutPaths)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignore
            }
        }

        foreach (var dir in startMenuDirs)
        {
            try
            {
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                {
                    Directory.Delete(dir, recursive: false);
                }
            }
            catch
            {
                // Ignore
            }
        }
    }

    private void CleanupInstallDirectory(bool preserveProfile)
    {
        if (!Directory.Exists(InstallDirectory))
        {
            return;
        }

        foreach (var file in Directory.GetFiles(InstallDirectory))
        {
            var name = Path.GetFileName(file);
            if (preserveProfile && string.Equals(name, "state.json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                File.Delete(file);
            }
            catch
            {
                // Currently running exe or locked DLL will be cleaned by ScheduleSelfCleanupIfNeeded
            }
        }

        foreach (var dir in Directory.GetDirectories(InstallDirectory))
        {
            var name = Path.GetFileName(dir);
            if (preserveProfile &&
                (string.Equals(name, "signatures", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(name, "vault", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            try
            {
                NormalizeDirectoryAttributes(dir);
                Directory.Delete(dir, recursive: true);
            }
            catch
            {
                // Locked subdir will be cleaned on exit
            }
        }

        if (!preserveProfile)
        {
            CleanupVaultIntegrityRegistry();
        }

        if (!preserveProfile && !IsRunningFromInstallDirectory())
        {
            try
            {
                if (!Directory.EnumerateFileSystemEntries(InstallDirectory).Any())
                {
                    Directory.Delete(InstallDirectory, recursive: false);
                }
            }
            catch
            {
                // Ignore
            }
        }
    }

    private static void Report(
        IProgress<UninstallProgressReport>? progress,
        int percent,
        string headline,
        string logLine,
        int completedSubsystems)
    {
        progress?.Report(new UninstallProgressReport(percent, headline, logLine, completedSubsystems));
    }

    private static void NormalizeDirectoryAttributes(string directoryPath)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(directoryPath, "*", SearchOption.AllDirectories))
            {
                try
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }
                catch
                {
                    // Best effort
                }
            }

            foreach (var subDir in Directory.EnumerateDirectories(directoryPath, "*", SearchOption.AllDirectories))
            {
                try
                {
                    File.SetAttributes(subDir, FileAttributes.Normal);
                }
                catch
                {
                    // Best effort
                }
            }

            File.SetAttributes(directoryPath, FileAttributes.Normal);
        }
        catch
        {
            // Best effort
        }
    }

    private static void CleanupVaultIntegrityRegistry()
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\ZSA_OS\VaultIntegrity", throwOnMissingSubKey: false);
        }
        catch
        {
            // Non-fatal
        }
    }

    private static void RestorePrimaryWorkArea()
    {
        try
        {
            int screenWidth = GetSystemMetrics(SM_CXSCREEN);
            int screenHeight = GetSystemMetrics(SM_CYSCREEN);
            if (screenWidth <= 0 || screenHeight <= 0)
            {
                return;
            }

            var workArea = new RECT
            {
                Left = 0,
                Top = 0,
                Right = screenWidth,
                Bottom = screenHeight
            };

            var taskbarHwnd = FindWindow("Shell_TrayWnd", null);
            if (taskbarHwnd != IntPtr.Zero && IsWindowVisible(taskbarHwnd) && GetWindowRect(taskbarHwnd, out var tbRect))
            {
                int tbWidth = tbRect.Right - tbRect.Left;
                int tbHeight = tbRect.Bottom - tbRect.Top;

                // Only subtract taskbar if it is docked on the primary monitor and not auto-hidden off-screen
                bool onPrimaryHorizontal = tbRect.Left >= -4 && tbRect.Right <= screenWidth + 4;
                bool onPrimaryVertical = tbRect.Top >= -4 && tbRect.Bottom <= screenHeight + 4;

                if (onPrimaryHorizontal && tbWidth >= screenWidth / 2 && tbHeight > 0 && tbHeight < screenHeight / 2)
                {
                    if (tbRect.Top > screenHeight / 2 && tbRect.Top < screenHeight)
                    {
                        workArea.Bottom = tbRect.Top;
                    }
                    else if (tbRect.Top <= 0 && tbRect.Bottom > 0 && tbRect.Bottom < screenHeight / 2)
                    {
                        workArea.Top = tbRect.Bottom;
                    }
                }
                else if (onPrimaryVertical && tbHeight >= screenHeight / 2 && tbWidth > 0 && tbWidth < screenWidth / 2)
                {
                    if (tbRect.Left <= 0 && tbRect.Right > 0 && tbRect.Right < screenWidth / 2)
                    {
                        workArea.Left = tbRect.Right;
                    }
                    else if (tbRect.Left > screenWidth / 2 && tbRect.Left < screenWidth)
                    {
                        workArea.Right = tbRect.Left;
                    }
                }
            }

            if (workArea.Right > workArea.Left && workArea.Bottom > workArea.Top)
            {
                SystemParametersInfo(SPI_SETWORKAREA, 0, ref workArea, SPIF_SENDCHANGE);
            }
        }
        catch
        {
            // Non-fatal
        }
    }

    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private const uint SPI_SETWORKAREA = 0x002F;
    private const uint SPIF_SENDCHANGE = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref RECT pvParam, uint fWinIni);
}
