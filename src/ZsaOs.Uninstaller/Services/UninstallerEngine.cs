using System.Diagnostics;
using System.IO;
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
        if (!File.Exists(statePath))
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

        // Subsystem 2: Pasek zadań Windows
        Report(progress, 30, "Przywracanie paska zadań Windows...",
            "Wyświetlanie oryginalnego paska zadań Windows (Shell_TrayWnd)...", 1);
        await Task.Run(customization.ShowWindowsTaskbar, cancellationToken);
        Report(progress, 38, "Pasek zadań Windows przywrócony",
            "Oryginalny pasek zadań Windows został odblokowany i przywrócony.", 2);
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

        // Subsystem 6: Czyszczenie plików i skrótów
        Report(progress, 92, "Usuwanie skrótów i czyszczenie plików ZSA OS...",
            preserveProfile
                ? "Usuwanie skrótów i plików aplikacji z zachowaniem state.json oraz signatures/..."
                : $"Usuwanie skrótów i czyszczenie katalogu {InstallDirectory}...", 5);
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
            if (preserveProfile && string.Equals(name, "signatures", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch
            {
                // Locked subdir will be cleaned on exit
            }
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
}
