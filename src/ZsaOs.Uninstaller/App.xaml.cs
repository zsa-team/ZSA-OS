using System.Windows;
using ZsaOs.Uninstaller.Services;

namespace ZsaOs.Uninstaller;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool isSilent = e.Args.Any(arg =>
            string.Equals(arg, "--silent", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(arg, "/silent", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase));

        bool preserveProfile = e.Args.Any(arg =>
            string.Equals(arg, "--keep-profile", StringComparison.OrdinalIgnoreCase));

        if (isSilent)
        {
            try
            {
                var engine = new UninstallerEngine();
                await engine.RestoreAsync(preserveProfile, progress: null);
                engine.ScheduleSelfCleanupIfNeeded(preserveProfile);
                Shutdown(0);
            }
            catch
            {
                Shutdown(1);
            }

            return;
        }

        ShutdownMode = ShutdownMode.OnLastWindowClose;
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }
}
