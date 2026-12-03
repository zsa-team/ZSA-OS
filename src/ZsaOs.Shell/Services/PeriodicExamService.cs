using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Periodically launches a snappy 2-question smart exam (default every 5 minutes),
/// prioritizing upcoming Sprawdzian/Kartkówka entries from Terminarz or subjects from the user's connected timetable.
/// </summary>
public sealed class PeriodicExamService : IDisposable
{
    private readonly EconomyService _economy;
    private readonly Func<bool> _isBusy;
    private readonly Action<string, List<ExamQuestion>, string> _onLaunchPeriodicExam;
    private readonly DispatcherTimer _timer;
    private bool _disposed;

    public PeriodicExamService(
        EconomyService economy,
        Func<bool> isBusy,
        Action<string, List<ExamQuestion>, string> onLaunchPeriodicExam)
    {
        _economy = economy;
        _isBusy = isBusy;
        _onLaunchPeriodicExam = onLaunchPeriodicExam;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(5)
        };
        _timer.Tick += (_, _) => OnTick();
    }

    public void Start()
    {
        if (_disposed) return;
        SyncFromSettings();
    }

    public void Stop()
    {
        _timer.Stop();
    }

    public void SyncFromSettings()
    {
        if (_disposed) return;
        if (_economy.ShouldSuppressAutoExams)
        {
            _timer.Stop();
            return;
        }

        var settings = _economy.GetSnapshot().Settings;
        int minutes = Math.Clamp(settings.PeriodicExamIntervalMinutes, 2, 30);
        _timer.Interval = TimeSpan.FromMinutes(minutes);

        if (settings.PeriodicExamEnabled)
        {
            if (!_timer.IsEnabled)
            {
                _timer.Start();
            }
        }
        else
        {
            _timer.Stop();
        }
    }

    public bool TriggerNow()
    {
        if (_disposed || _isBusy()) return false;
        LaunchSmartExam();
        return true;
    }

    private void OnTick()
    {
        if (_disposed || _isBusy()) return;
        if (_economy.ShouldSuppressAutoExams)
        {
            _timer.Stop();
            return;
        }

        var snapshot = _economy.GetSnapshot();
        if (!snapshot.Settings.PeriodicExamEnabled) return;

        LaunchSmartExam();
    }

    private void LaunchSmartExam()
    {
        try
        {
            var snapshot = _economy.GetSnapshot();
            var (subject, questions, reasonBanner, _) = ExamBank.GetSmartPeriodicExam(
                count: 2,
                terminarz: snapshot.Terminarz,
                weeklySchedule: snapshot.WeeklySchedule,
                today: DateTime.Today);

            if (questions.Count == 0) return;

            ZsaLogger.LogInfo("PeriodicExam", $"Uruchamiam test okresowy ({subject}): {reasonBanner}");
            _onLaunchPeriodicExam(subject, questions, reasonBanner);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("PeriodicExam", "Nie udało się uruchomić testu okresowego.", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
    }
}
