using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Services;
using ZsaOs.Shell.Infrastructure;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Periodically monitors the user's connected Librus school timetable (AT MANS w Łomży)
/// and fires live 5-minute pre-lesson alerts (with dramatic s. 603 Mister E. warning)
/// and lesson-start broadcasts to ZSA 24 TV, Notification Center, and Pan ZSA.
/// Does nothing when no class/timetable is linked yet (State == "unlinked").
/// </summary>
public sealed class ScheduleEventService : IDisposable
{
    private readonly EconomyService _economy;
    private readonly DispatcherTimer _timer;
    private readonly NewsBroadcastService _news;
    private readonly AudioService _audio;
    private readonly Func<bool> _isBusy;
    private readonly Action<string, string, string> _recordNotification;
    private readonly Action<string, string> _mascotSay;
    private readonly HashSet<string> _firedKeys = new(StringComparer.OrdinalIgnoreCase);

    private bool _disposed;

    public ScheduleEventService(
        EconomyService economy,
        NewsBroadcastService news,
        AudioService audio,
        Func<bool> isBusy,
        Action<string, string, string> recordNotification,
        Action<string, string> mascotSay)
    {
        _economy = economy;
        _news = news;
        _audio = audio;
        _isBusy = isBusy;
        _recordNotification = recordNotification;
        _mascotSay = mascotSay;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _timer.Tick += (_, _) => CheckScheduleTick();
    }

    public void Start()
    {
        if (_disposed) return;
        _timer.Start();
        ZsaLogger.LogInfo("Schedule", "ScheduleEventService uruchomiony (monitoring podpiętego planu lekcji co 30s).");
    }

    public void Stop()
    {
        _timer.Stop();
    }

    private void CheckScheduleTick()
    {
        if (_disposed || _isBusy()) return;

        try
        {
            var snapshot = _economy.GetSnapshot();
            if (!snapshot.Librus.IsConnected || snapshot.WeeklySchedule.Count == 0)
            {
                return;
            }

            var status = snapshot.LiveSchedule;
            if (status is null || string.Equals(status.State, "unlinked", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var now = DateTime.Now;
            string dateKey = now.ToString("yyyyMMdd");
            string classLabel = string.IsNullOrWhiteSpace(snapshot.Librus.ClassName)
                ? "Twoja klasa"
                : snapshot.Librus.ClassName.Trim();
            string classTag = classLabel.ToUpperInvariant();

            if (_firedKeys.Count > 40)
            {
                _firedKeys.RemoveWhere(k => !k.StartsWith(dateKey, StringComparison.Ordinal));
            }

            // 1. 5-minute warning before lesson starts (1s .. 330s remaining)
            if ((status.State == "break" || status.State == "before") &&
                status.NextLesson is not null &&
                status.RemainingSeconds is > 0 and <= 330)
            {
                var next = status.NextLesson;
                string key = $"{dateKey}:pre5:{classLabel}:{next.LessonNumber}";
                if (_firedKeys.Add(key))
                {
                    bool is603 = next.Room.Contains("603", StringComparison.OrdinalIgnoreCase);
                    int mins = Math.Max(1, (int)Math.Ceiling(status.RemainingSeconds / 60.0));

                    if (is603)
                    {
                        _audio.Play("alarm");
                        var news = NewsBank.CreateLiveEventNews(
                            category: "SALA 603 • ALERT",
                            title: $"PILNE: Za {mins} min zajęcia w s. 603 u Mister E. ({next.StartTime})! {classLabel} — telefony do plecaków, cisza absolutna!",
                            sceneHint: "room603",
                            locationTag: "ŁOMŻA • SALA 603 • STREFA SPECJALNA");
                        _news.PushLiveEvent(news);
                        _recordNotification(
                            "SALA 603",
                            $"Za {mins} min: {next.Subject} ({next.Room})",
                            "Strefa Najwyższego Rygoru Mister E.! Zadbaj o absolutną ciszę i wyłącz karty AI.");
                        _mascotSay(
                            $"ALARM! Za {mins} min wchodzisz do sali 603 (Mister E.)! Schowaj telefon i nie klikaj długopisem!",
                            "shocked");
                    }
                    else
                    {
                        _audio.Play("bell");
                        var news = NewsBank.CreateLiveEventNews(
                            category: $"PLAN {classTag} • ZA {mins} MIN",
                            title: $"DZWONEK ZA {mins} MIN: Lekcja {next.LessonNumber} — {next.Subject} ({next.Room}, start {next.StartTime}).",
                            sceneHint: "schedule_live",
                            locationTag: $"ŁOMŻA • PLAN {classTag}");
                        _news.PushLiveEvent(news);
                        _recordNotification(
                            "PLAN LEKCJI",
                            $"Za {mins} min: {next.Subject} ({next.Room})",
                            $"Klasa {classLabel} • Lekcja {next.LessonNumber} ({next.StartTime}-{next.EndTime}).");
                        _mascotSay(
                            $"Za {mins} min dzwonek! Kierunek {next.Room}: {next.Subject} ({next.StartTime}).",
                            "normal");
                    }
                }
            }

            // 2. Lesson start announcement (within first 90 seconds of the 45-minute lesson)
            if (status.State == "lesson" &&
                status.CurrentLesson is not null &&
                status.RemainingSeconds >= (45 * 60) - 90)
            {
                var cur = status.CurrentLesson;
                string key = $"{dateKey}:start:{classLabel}:{cur.LessonNumber}";
                if (_firedKeys.Add(key))
                {
                    bool is603 = cur.Room.Contains("603", StringComparison.OrdinalIgnoreCase);
                    _audio.Play(is603 ? "alarm" : "bell");

                    var news = NewsBank.CreateLiveEventNews(
                        category: is603 ? "SALA 603 • NA ŻYWO" : $"PLAN {classTag} • START LEKCJI",
                        title: is603
                            ? $"DZWONEK W SALI 603: Rozpoczęły się zajęcia u Mister E. ({cur.StartTime}-{cur.EndTime})! Poziom hałasu: 0,0 dB."
                            : $"START LEKCJI {cur.LessonNumber} ({classLabel}): {cur.Subject} w {cur.Room} ({cur.StartTime}-{cur.EndTime}).",
                        sceneHint: is603 ? "room603" : "schedule_live",
                        locationTag: is603 ? "ŁOMŻA • SALA 603 • STREFA SPECJALNA" : $"ŁOMŻA • PLAN {classTag}");

                    _news.PushLiveEvent(news);
                    _recordNotification(
                        is603 ? "SALA 603" : "PLAN LEKCJI",
                        $"Rozpoczęła się lekcja {cur.LessonNumber}: {cur.Subject}",
                        $"Sala {cur.Room} ({cur.StartTime}-{cur.EndTime}). Powodzenia!");
                    _mascotSay(
                        is603
                            ? $"Dzwonek! Rozpoczęła się lekcja w s. 603 z Mister E.. Cisza 0,0 dB!"
                            : $"Dzwonek! Rozpoczęła się {cur.LessonNumber}. lekcja: {cur.Subject} ({cur.Room}). Powodzenia!",
                        is603 ? "shocked" : "happy");
                }
            }
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("Schedule", "Błąd sprawdzania planu lekcji.", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
    }
}
