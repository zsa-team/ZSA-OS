using System.IO;
using System.Text.Json;
using ZsaOs.Core.Models;

namespace ZsaOs.Zas.Services;

public sealed record ZasContextSnapshot(
    string StudentName,
    string ActiveClass,
    string StationName,
    string SchoolName,
    string BillingServerUrl,
    bool LibrusConnected,
    List<ScheduleDayDto> WeeklySchedule,
    List<TerminarzItem> UpcomingTerminarz,
    string CurrentLessonSummary,
    string NextLessonSummary);

public sealed class ZasStateReader
{
    private readonly string _stateFilePath;

    public ZasStateReader()
        : this(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
    {
    }

    public ZasStateReader(string localAppData)
    {
        _stateFilePath = Path.Combine(localAppData, "ZSA_OS", "state.json");
    }

    public ZasContextSnapshot ReadContext()
    {
        var studentName = Environment.UserName;
        var activeClass = string.Empty;
        var stationName = Environment.MachineName;
        var schoolName = "Akademickie Technikum MANS w Łomży";
        var billingServerUrl = BillingEndpoint.DefaultUrl;
        var librusConnected = false;
        var weeklySchedule = new List<ScheduleDayDto>();
        var terminarz = new List<TerminarzItem>();

        if (File.Exists(_stateFilePath))
        {
            try
            {
                var raw = File.ReadAllText(_stateFilePath);
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;

                if (TryGetString(root, "userName", out var u) && !string.IsNullOrWhiteSpace(u))
                {
                    studentName = u;
                }

                if (root.TryGetProperty("legitymacjaProfile", out var leg) && leg.ValueKind == JsonValueKind.Object)
                {
                    if (TryGetString(leg, "fullName", out var full) && !string.IsNullOrWhiteSpace(full))
                    {
                        studentName = full;
                    }
                    if (TryGetString(leg, "className", out var cls) && !string.IsNullOrWhiteSpace(cls))
                    {
                        activeClass = cls;
                    }
                    if (TryGetString(leg, "schoolName", out var sch) && !string.IsNullOrWhiteSpace(sch))
                    {
                        schoolName = sch;
                    }
                }

                if (root.TryGetProperty("settings", out var settings) && settings.ValueKind == JsonValueKind.Object)
                {
                    if (TryGetString(settings, "billingServerUrl", out var url) && !string.IsNullOrWhiteSpace(url))
                    {
                        billingServerUrl = BillingEndpoint.Normalize(url);
                    }

                    if (TryGetString(settings, "stationDisplayName", out var st) && !string.IsNullOrWhiteSpace(st))
                    {
                        stationName = st;
                    }
                    else if (TryGetString(settings, "roomNumber", out var room) && !string.IsNullOrWhiteSpace(room))
                    {
                        TryGetString(settings, "computerNumberOrName", out var pc);
                        stationName = StationIdentityHelper.FormatStationName(room, pc);
                    }
                }

                if (root.TryGetProperty("librus", out var librus) && librus.ValueKind == JsonValueKind.Object)
                {
                    if (librus.TryGetProperty("isConnected", out var connProp) && connProp.ValueKind == JsonValueKind.True)
                    {
                        librusConnected = true;
                    }

                    if (TryGetString(librus, "studentDisplayName", out var lName) && !string.IsNullOrWhiteSpace(lName))
                    {
                        studentName = lName;
                    }

                    if (TryGetString(librus, "className", out var lClass) && !string.IsNullOrWhiteSpace(lClass))
                    {
                        activeClass = lClass;
                    }

                    if (TryGetString(librus, "schoolName", out var lSchool) && !string.IsNullOrWhiteSpace(lSchool))
                    {
                        schoolName = lSchool;
                    }

                    if (librus.TryGetProperty("weeklySchedule", out var schedProp) && schedProp.ValueKind == JsonValueKind.Array)
                    {
                        var parsed = JsonSerializer.Deserialize<List<ScheduleDayDto>>(schedProp.GetRawText(), ZsaJsonOptions.Default);
                        if (parsed is { Count: > 0 })
                        {
                            weeklySchedule = parsed;
                        }
                    }
                }

                if (root.TryGetProperty("terminarz", out var termProp) && termProp.ValueKind == JsonValueKind.Array)
                {
                    var parsedTerm = JsonSerializer.Deserialize<List<TerminarzItem>>(termProp.GetRawText(), ZsaJsonOptions.Default);
                    if (parsedTerm is { Count: > 0 })
                    {
                        terminarz = parsedTerm.Where(t => !t.IsDone).Take(8).ToList();
                    }
                }
            }
            catch
            {
                // Resilient to malformed or locked state.json
            }
        }

        var (currentSummary, nextSummary) = EvaluateScheduleStatus(librusConnected, weeklySchedule, DateTime.Now);

        return new ZasContextSnapshot(
            StudentName: studentName,
            ActiveClass: activeClass,
            StationName: stationName,
            SchoolName: schoolName,
            BillingServerUrl: billingServerUrl,
            LibrusConnected: librusConnected,
            WeeklySchedule: weeklySchedule,
            UpcomingTerminarz: terminarz,
            CurrentLessonSummary: currentSummary,
            NextLessonSummary: nextSummary);
    }

    public static (string Current, string Next) EvaluateScheduleStatus(
        bool librusConnected,
        List<ScheduleDayDto> weeklySchedule,
        DateTime now)
    {
        if (!librusConnected || weeklySchedule.Count == 0)
        {
            return ("Librus niepołączony", "Zaloguj się w ZSA OS");
        }

        var today = weeklySchedule.FirstOrDefault(d => d.DayOfWeek == now.DayOfWeek);
        if (today is null || today.Lessons.Count == 0)
        {
            return ("Brak lekcji dzisiaj", "Sprawdź plan tygodniowy");
        }

        var ordered = today.Lessons.OrderBy(l => l.LessonNumber).ToList();
        var currentTime = now.TimeOfDay;

        ScheduleLessonEntry? currentLesson = null;
        ScheduleLessonEntry? nextLesson = null;

        foreach (var lesson in ordered)
        {
            if (!TryParseTime(lesson.StartTime, out var start) || !TryParseTime(lesson.EndTime, out var end))
            {
                continue;
            }

            if (currentTime >= start && currentTime <= end)
            {
                currentLesson = lesson;
            }
            else if (currentTime < start && nextLesson is null)
            {
                nextLesson = lesson;
            }
        }

        var currentText = currentLesson is not null
            ? $"{currentLesson.Subject} ({currentLesson.StartTime}–{currentLesson.EndTime}{(string.IsNullOrWhiteSpace(currentLesson.Room) ? "" : $", s. {currentLesson.Room}")})"
            : "Przerwa / poza lekcją";

        var nextText = nextLesson is not null
            ? $"{nextLesson.Subject} o {nextLesson.StartTime}{(string.IsNullOrWhiteSpace(nextLesson.Room) ? "" : $" (s. {nextLesson.Room})")}"
            : "Koniec zajęć na dziś";

        return (currentText, nextText);
    }

    public static bool TryParseTime(string? text, out TimeSpan result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }
        return TimeSpan.TryParse(text.Trim(), out result);
    }

    private static bool TryGetString(JsonElement element, string propertyName, out string value)
    {
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            value = prop.GetString() ?? string.Empty;
            return true;
        }
        value = string.Empty;
        return false;
    }
}
