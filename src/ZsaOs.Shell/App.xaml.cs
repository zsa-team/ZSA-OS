using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using ZsaOs.Core.Windows;
using ZsaOs.Shell.Infrastructure;
using ZsaOs.Shell.Services;

namespace ZsaOs.Shell;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\ZSA_OS_4_Instance";

    private Mutex? _instanceMutex;
    private ShellCoordinator? _coordinator;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ZsaLogger.LogInfo("App", $"Uruchamianie ZSA OS 9.4.0 (PID={Environment.ProcessId}, BaseDir='{AppContext.BaseDirectory}').");

        // Guaranteed safety nets: Windows taskbar is NEVER left hidden and every exception is logged
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            ZsaLogger.LogError("AppDomain", "Nieobsłużony wyjątek AppDomain.", args.ExceptionObject as Exception);
            RestoreTaskbarEmergency();
        };
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            ZsaLogger.LogError("TaskScheduler", "Nieobserwowany wyjątek zadania asynchronicznego.", args.Exception);
            args.SetObserved();
        };

        bool restoreFlag = e.Args.Any(a => string.Equals(a, "--restore", StringComparison.OrdinalIgnoreCase));
        bool noBootExam = e.Args.Any(a =>
            string.Equals(a, "--no-boot-exam", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "--skip-boot-exam", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "--skip-exam", StringComparison.OrdinalIgnoreCase));
        bool autostartDelay = e.Args.Any(a => string.Equals(a, "--autostart-delay", StringComparison.OrdinalIgnoreCase));

        if (restoreFlag)
        {
            ZsaLogger.LogInfo("App", "Wykryto flagę --restore. Uruchamianie przywracania Windows.");
            HandleRestoreFlagAndExit();
            return;
        }

        _instanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
        if (!createdNew)
        {
            ZsaLogger.LogWarn("App", "Wykryto drugą instancję ZSA OS 9.4.0 — zamykanie duplikatu.");
            MessageBox.Show(
                "ZSA OS 9.4.0 jest już uruchomiony!\nUżyj paska ZSA na dole ekranu lub skrótu Ctrl + Shift + Alt + W + 6767 (Panel Administratora 2FA).",
                "ZSA OS 9.4.0 — AT MANS Łomża Edition",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown(0);
            return;
        }

        try
        {
            if (autostartDelay)
            {
                await WaitForWindowsDesktopReadyAsync();
            }

            _coordinator = new ShellCoordinator();
            _coordinator.Start(skipBootExam: noBootExam);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("App", "Krytyczny błąd podczas uruchamiania ZSA OS 9.4.0.", ex);
            RestoreTaskbarEmergency();
            Shutdown(1);
        }
    }

    private static async Task WaitForWindowsDesktopReadyAsync()
    {
        ZsaLogger.LogInfo("App", "Wykryto flagę --autostart-delay — oczekiwanie na gotowość powłoki Explorer (Shell_TrayWnd).");

        const int maxAttempts = 30; // up to 15s (30 * 500ms)
        for (int i = 0; i < maxAttempts; i++)
        {
            IntPtr tray = Win32Native.FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero && Win32Native.IsWindowVisible(tray))
            {
                ZsaLogger.LogInfo("App", $"Shell_TrayWnd gotowe po {i * 500} ms — odczekuję 1500 ms na stabilizację pulpitu.");
                break;
            }

            await Task.Delay(500);
        }

        await Task.Delay(1500);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ZsaLogger.LogInfo("App", $"Zamykanie ZSA OS 9.4.0 (kod wyjścia={e.ApplicationExitCode}).");

        try
        {
            _coordinator?.Dispose();
        }
        catch (Exception ex)
        {
            ZsaLogger.LogError("App", "Błąd podczas zamykania ShellCoordinator.", ex);
        }
        finally
        {
            RestoreTaskbarEmergency();

            if (_instanceMutex is not null)
            {
                try
                {
                    _instanceMutex.ReleaseMutex();
                }
                catch
                {
                    // Ignore if not owned
                }
                _instanceMutex.Dispose();
                _instanceMutex = null;
            }
        }

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ZsaLogger.LogError("Dispatcher", "Nieobsłużony wyjątek wątku UI (DispatcherUnhandledException).", e.Exception);
        RestoreTaskbarEmergency();
        e.Handled = true;
    }

    private static void HandleRestoreFlagAndExit()
    {
        RestoreTaskbarEmergency();

        var uninstaller = ShellCoordinator.FindUninstallerExecutable();
        if (!string.IsNullOrWhiteSpace(uninstaller))
        {
            try
            {
                Process.Start(new ProcessStartInfo(uninstaller)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(uninstaller) ?? AppContext.BaseDirectory
                });
                Current.Shutdown(0);
                return;
            }
            catch (Exception ex)
            {
                ZsaLogger.LogWarn("App", "Nie udało się uruchomić ZSA_OS_Uninstaller.exe — używam bezpośredniego przywracania.", ex);
            }
        }

        var backupDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZSA_OS",
            "backup");
        new WindowsCustomizationService().RestoreWindowsFromBackup(backupDir);
        Current.Shutdown(0);
    }

    private static void RestoreTaskbarEmergency()
    {
        try
        {
            WorkAreaAndFullscreenService.RestoreFullWorkAreaEmergency();
        }
        catch
        {
            // Never throw from emergency cleanup
        }

        try
        {
            new WindowsCustomizationService().ShowWindowsTaskbar();
        }
        catch
        {
            // Never throw from emergency cleanup
        }
    }
}
