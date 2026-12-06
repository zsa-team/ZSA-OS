using System.Threading;
using System.Windows;

namespace ZsaOs.Zas;

public partial class App : Application
{
    private const string StudyWatcherMutexName = @"Local\ZsaOs_ZAS_StudyWatcher_920";

    private Mutex? _instanceMutex;
    private bool _ownsInstanceMutex;

    public static bool StartedWithStudyPrep { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        var hasStudyPrepArg = e.Args.Any(arg =>
            string.Equals(arg, "--study-prep", StringComparison.OrdinalIgnoreCase) ||
            arg.StartsWith("--study-prep=", StringComparison.OrdinalIgnoreCase));

        StartedWithStudyPrep = hasStudyPrepArg;

        try
        {
            _instanceMutex = new Mutex(initiallyOwned: true, StudyWatcherMutexName, out var createdNew);
            _ownsInstanceMutex = createdNew;

            // If ZAS 9.4.0 is already running, its FileSystemWatcher will pick up
            // %LocalAppData%\ZSA_OS\zas_study_request.json and bring itself to front.
            if (hasStudyPrepArg && !createdNew)
            {
                _instanceMutex.Dispose();
                _instanceMutex = null;
                Shutdown(0);
                return;
            }
        }
        catch
        {
            // Continue startup even if named mutex is unavailable
        }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_instanceMutex is not null)
        {
            try
            {
                if (_ownsInstanceMutex)
                {
                    _instanceMutex.ReleaseMutex();
                }
            }
            catch
            {
                // Ignore mutex release errors on shutdown
            }
            finally
            {
                _instanceMutex.Dispose();
                _instanceMutex = null;
                _ownsInstanceMutex = false;
            }
        }

        base.OnExit(e);
    }
}
