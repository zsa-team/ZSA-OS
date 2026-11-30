using System.Globalization;
using ZsaOs.Core.Models;

namespace ZsaOs.Core.Content;

public sealed record SchoolClassRoomEntry(
    string ClassCode,
    string SchoolTrack,
    string HomeRoom,
    string ProfileHint);

public static class SchoolScheduleData
{
    public const string ClassName = "3B AT Prog";
    public const string SchoolName = "Akademickie Technikum MANS w Łomży";

    public static IReadOnlyList<SchoolClassRoomEntry> ZsaSchoolDirectory { get; } = new List<SchoolClassRoomEntry>
    {
        // Akademickie Liceum Ogólnokształcące (ALO)
        new("1A ALO", "ALO", "s. 100", "Klasa mundurowa / oddział przygotowania wojskowego"),
        new("1B ALO", "ALO", "s. 200", "Klasa ogólnokształcąca ALO"),
        new("2A ALO", "ALO", "s. 102", "Klasa mundurowa ALO"),
        new("2B ALO", "ALO", "s. 507", "Klasa ogólnokształcąca ALO"),
        new("3A ALO", "ALO", "s. 603", "Strefa Rygoru Sali 603 — oddział ALO"),
        new("4A ALO", "ALO", "s. 603", "Maturzyści ALO — Strefa Rygoru Sali 603"),
        new("4B ALO", "ALO", "s. 502", "Maturzyści ALO"),
        new("4C ALO", "ALO", "s. 108", "Maturzyści ALO"),

        // Akademickie Technikum (AT)
        new("1A AT", "AT", "s. 608", "Pierwszoklasiści technikum AT MANS"),
        new("1B AT", "AT", "s. 403", "Pierwszoklasiści technikum AT MANS"),
        new("2A AT", "AT", "s. 306", "Technikum AT MANS"),
        new("2BC AT", "AT", "s. 305", "Technikum AT MANS"),
        new("3A AT", "AT", "s. 505", "Technikum AT MANS"),
        new("3B AT", "AT", "s. 104", "Technik Programista (3B AT Prog)"),
        new("4A AT", "AT", "s. 500", "Technikum AT MANS"),
        new("4BC AT", "AT", "s. 308", "Pracownia baz danych i systemów"),
        new("4D AT", "AT", "s. 606", "Pracownia programowania i aplikacji"),
        new("5A AT", "AT", "s. 400", "Klasa maturalna AT MANS"),
        new("5B AT", "AT", "s. 207", "Klasa maturalna AT MANS"),
        new("5C AT", "AT", "s. 600", "Klasa maturalna IT / pracownia sieciowa")
    };

    private static readonly IReadOnlyList<BellSlot> BellSlots = new List<BellSlot>
    {
        new(1, "08:00", "08:45", new TimeSpan(8, 0, 0), new TimeSpan(8, 45, 0)),
        new(2, "08:55", "09:40", new TimeSpan(8, 55, 0), new TimeSpan(9, 40, 0)),
        new(3, "09:50", "10:35", new TimeSpan(9, 50, 0), new TimeSpan(10, 35, 0)),
        new(4, "10:45", "11:30", new TimeSpan(10, 45, 0), new TimeSpan(11, 30, 0)),
        new(5, "11:50", "12:35", new TimeSpan(11, 50, 0), new TimeSpan(12, 35, 0)),
        new(6, "12:40", "13:25", new TimeSpan(12, 40, 0), new TimeSpan(13, 25, 0)),
        new(7, "13:30", "14:15", new TimeSpan(13, 30, 0), new TimeSpan(14, 15, 0)),
        new(8, "14:20", "15:05", new TimeSpan(14, 20, 0), new TimeSpan(15, 5, 0)),
        new(9, "15:10", "15:55", new TimeSpan(15, 10, 0), new TimeSpan(15, 55, 0)),
        new(10, "16:00", "16:45", new TimeSpan(16, 0, 0), new TimeSpan(16, 45, 0))
    };

    private static readonly IReadOnlyDictionary<int, BellSlot> BellByNumber =
        BellSlots.ToDictionary(b => b.Number);

    private static readonly IReadOnlyList<ScheduleDayDto> WeeklySchedule = new List<ScheduleDayDto>
    {
        new()
        {
            DayOfWeek = DayOfWeek.Monday,
            DayKey = "monday",
            DayNamePl = "Poniedziałek",
            Lessons = new List<ScheduleLessonEntry>
            {
                CreateLesson(1, "Pracownia Programowania Aplikacji Desktopowych", "s. 606"),
                CreateLesson(2, "Język hiszpański", "s. 306"),
                CreateLesson(3, "Zajęcia z wychowawcą", "s. 104"),
                CreateLesson(4, "Wychowanie fizyczne", "s. H3"),
                CreateLesson(5, "Zajęcia z wychowawcą", "s. 603", isSubstitution: true, note: "Zastępstwo • Mister E. — Strefa Najwyższego Rygoru!"),
                CreateLesson(6, "Matematyka", "s. 100"),
                CreateLesson(7, "Język polski", "s. 505"),
                CreateLesson(8, "Matematyka", "s. 100"),
                CreateLesson(9, "Pracownia systemów baz danych", "s. 308"),
                CreateLesson(10, "Pracownia Programowania Aplikacji Internetowych", "s. 606")
            }
        },
        new()
        {
            DayOfWeek = DayOfWeek.Tuesday,
            DayKey = "tuesday",
            DayNamePl = "Wtorek",
            Lessons = new List<ScheduleLessonEntry>
            {
                CreateLesson(1, "Programowanie zaawansowane aplikacji webowych", "s. 606"),
                CreateLesson(2, "Programowanie aplikacji mobilnych", "s. 606"),
                CreateLesson(3, "Edukacja Obywatelska", "s. B1"),
                CreateLesson(4, "Pracownia Programowania Aplikacji Internetowych", "s. 606"),
                CreateLesson(5, "Programowanie aplikacji desktopowych", "s. 606")
            }
        },
        new()
        {
            DayOfWeek = DayOfWeek.Wednesday,
            DayKey = "wednesday",
            DayNamePl = "Środa",
            Lessons = new List<ScheduleLessonEntry>
            {
                CreateLesson(3, "Język angielski", "s. C06"),
                CreateLesson(4, "Język angielski", "s. C06"),
                CreateLesson(5, "Język polski", "s. 505"),
                CreateLesson(6, "Fizyka", "s. D1"),
                CreateLesson(7, "Pracownia systemów baz danych", "s. 308")
            }
        },
        new()
        {
            DayOfWeek = DayOfWeek.Thursday,
            DayKey = "thursday",
            DayNamePl = "Czwartek",
            Lessons = new List<ScheduleLessonEntry>
            {
                CreateLesson(1, "Chemia", "s. Lab5"),
                CreateLesson(2, "Informatyka rozszerzona", "s. 308"),
                CreateLesson(3, "Geografia", "s. 207"),
                CreateLesson(4, "Pracownia Programowania Aplikacji Internetowych", "s. 606"),
                CreateLesson(5, "Matematyka", "s. 100"),
                CreateLesson(6, "Informatyka", "s. 600")
            }
        },
        new()
        {
            DayOfWeek = DayOfWeek.Friday,
            DayKey = "friday",
            DayNamePl = "Piątek",
            Lessons = new List<ScheduleLessonEntry>
            {
                CreateLesson(1, "Pracownia Programowania Aplikacji Webowych", "s. 509"),
                CreateLesson(2, "Pracownia Programowania Aplikacji Mobilnych", "s. 509"),
                CreateLesson(3, "Historia", "s. Hist"),
                CreateLesson(4, "Wychowanie fizyczne", "s. H2"),
                CreateLesson(5, "Język polski", "s. 505"),
                CreateLesson(6, "Matematyka", "s. 100"),
                CreateLesson(7, "Wychowanie fizyczne", "s. H2"),
                CreateLesson(8, "Biologia", "s. 504"),
                CreateLesson(9, "Język angielski zawodowy", "s. 502")
            }
        }
    };

    public static IReadOnlyList<BellSlot> GetBellSlots() => BellSlots;

    public static List<ScheduleDayDto> GetDemoWeeklySchedule() =>
        WeeklySchedule.Select(day => new ScheduleDayDto
        {
            DayOfWeek = day.DayOfWeek,
            DayKey = day.DayKey,
            DayNamePl = day.DayNamePl,
            Lessons = day.Lessons.Select(l => new ScheduleLessonEntry
            {
                LessonNumber = l.LessonNumber,
                StartTime = l.StartTime,
                EndTime = l.EndTime,
                Subject = l.Subject,
                Room = l.Room,
                IsSubstitution = l.IsSubstitution,
                Note = l.Note
            }).ToList()
        }).ToList();

    public static List<ScheduleDayDto> GetWeeklySchedule() => GetDemoWeeklySchedule();

    public static List<TerminarzItem> GetDemoTerminarz(DateTime today)
    {
        var baseDate = today.Date;
        DateTime NextSchoolDay(int offsetDays)
        {
            var dt = baseDate.AddDays(offsetDays);
            while (dt.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                dt = dt.AddDays(1);
            }
            return dt;
        }

        var d1 = NextSchoolDay(1);
        var d2 = NextSchoolDay(2);
        var d3 = NextSchoolDay(3);
        var d4 = NextSchoolDay(5);
        var d5 = NextSchoolDay(6);

        return new List<TerminarzItem>
        {
            new()
            {
                Id = "demo_term_01",
                DateIso = d1.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DayKey = GetDayKey(d1.DayOfWeek),
                Type = "Sprawdzian",
                Subject = "Matematyka",
                Topic = "Funkcja kwadratowa, delta i nierówności wielomianowe",
                Room = "s. 100",
                FromLibrus = true,
                IsDone = false
            },
            new()
            {
                Id = "demo_term_02",
                DateIso = d2.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DayKey = GetDayKey(d2.DayOfWeek),
                Type = "Kartkówka",
                Subject = "Pracownia systemów baz danych",
                Topic = "Złączenia INNER JOIN, LEFT JOIN i klauzula HAVING w MySQL",
                Room = "s. 308",
                FromLibrus = true,
                IsDone = false
            },
            new()
            {
                Id = "demo_term_03",
                DateIso = d3.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DayKey = GetDayKey(d3.DayOfWeek),
                Type = "Sprawdzian",
                Subject = "Język polski",
                Topic = "„Lalka” Bolesława Prusa — motywy, bohaterowie i kontekst pozytywizmu",
                Room = "s. 505",
                FromLibrus = true,
                IsDone = false
            },
            new()
            {
                Id = "demo_term_04",
                DateIso = d4.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DayKey = GetDayKey(d4.DayOfWeek),
                Type = "Kartkówka",
                Subject = "Chemia",
                Topic = "Węglowodory nasycone i nienasycone — nazewnictwo i reakcje",
                Room = "s. Lab5",
                FromLibrus = true,
                IsDone = false
            },
            new()
            {
                Id = "demo_term_05",
                DateIso = d5.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DayKey = GetDayKey(d5.DayOfWeek),
                Type = "Sprawdzian",
                Subject = "INF.03",
                Topic = "Arkusz praktyczny INF.03: HTML5, CSS Grid, PHP 8 i mysqli",
                Room = "s. 606",
                FromLibrus = true,
                IsDone = false
            }
        };
    }

    public static List<ScheduleLessonEntry> GetDayLessons(DayOfWeek day)
    {
        var match = WeeklySchedule.FirstOrDefault(d => d.DayOfWeek == day);
        return match is null ? new List<ScheduleLessonEntry>() : match.Lessons.ToList();
    }

    public static string MapLessonSubjectToExamSubject(string? lessonSubject)
    {
        if (string.IsNullOrWhiteSpace(lessonSubject))
        {
            return "INF.03";
        }

        var s = lessonSubject.Trim().ToLowerInvariant();

        if (s.Contains("inf.04") || s.Contains("inf04"))
        {
            return "INF.04";
        }

        if (s.Contains("inf.03") || s.Contains("inf03") || s.Contains("inf.02") ||
            s.Contains("programowan") || s.Contains("baz danych") || s.Contains("informatyk") ||
            s.Contains("aplikacj") || s.Contains("webow") || s.Contains("mobiln") ||
            s.Contains("desktop") || s.Contains("internetow") || s.Contains("sieci") ||
            s.Contains("systemów operacyjnych") || s.Contains("pracownia"))
        {
            return "INF.03";
        }

        if (s.Contains("matemat")) return "Matematyka";
        if (s.Contains("polski")) return "Język polski";
        if (s.Contains("angielsk")) return "Język angielski";
        if (s.Contains("hiszpań") || s.Contains("hiszpan")) return "Język hiszpański";
        if (s.Contains("chemi")) return "Chemia";
        if (s.Contains("biolog")) return "Biologia";
        if (s.Contains("geograf")) return "Geografia";
        if (s.Contains("fizyk")) return "Fizyka";
        if (s.Contains("histori")) return "Historia";
        if (s.Contains("obywatelsk") || s.Contains("wos") || s.Contains("wiedza o społeczeństwie")) return "Edukacja Obywatelska";
        if (s.Contains("wychowaw") || s.Contains("zsa") || s.Contains("wychowanie fizyczne") || s.Contains("wf")) return "Wiedza o ZSA";

        return "INF.03";
    }

    public static LiveScheduleStatus GetCurrentStatus(DateTime now) =>
        GetCurrentStatus(now, WeeklySchedule.ToList(), ClassName);

    public static LiveScheduleStatus GetCurrentStatus(
        DateTime now,
        List<ScheduleDayDto>? customSchedule,
        string? className)
    {
        var dayNamePl = GetPolishDayName(now.DayOfWeek);

        if (customSchedule is null || customSchedule.Count == 0)
        {
            return new LiveScheduleStatus
            {
                State = "unlinked",
                DayNamePl = dayNamePl,
                CurrentLesson = null,
                NextLesson = null,
                RemainingSeconds = 0,
                IsRoom603Alert = false,
                BannerText = "KLASA NIEPRZYPISANA • Zaloguj się w Librus, aby podpiąć swój plan lekcji i Terminarz!"
            };
        }

        var displayClass = string.IsNullOrWhiteSpace(className) ? "Twoja klasa" : className.Trim();

        if (now.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            var mondayFirst = GetDayLessonsFrom(customSchedule, DayOfWeek.Monday).FirstOrDefault();
            var nextInfo = mondayFirst is not null
                ? $"w poniedziałek o {mondayFirst.StartTime} start: {mondayFirst.Subject} ({mondayFirst.Room})."
                : "odpocznij przed kolejnym tygodniem w AT MANS Łomża!";
            return new LiveScheduleStatus
            {
                State = "weekend",
                DayNamePl = dayNamePl,
                CurrentLesson = null,
                NextLesson = mondayFirst,
                RemainingSeconds = 0,
                IsRoom603Alert = false,
                BannerText = $"WEEKEND! {displayClass} ładuje baterie — {nextInfo}"
            };
        }

        var lessons = GetDayLessonsFrom(customSchedule, now.DayOfWeek)
            .OrderBy(l => ResolveTimes(l).Start)
            .ThenBy(l => l.LessonNumber)
            .ToList();

        if (lessons.Count == 0)
        {
            return new LiveScheduleStatus
            {
                State = "after",
                DayNamePl = dayNamePl,
                CurrentLesson = null,
                NextLesson = GetNextSchoolDayFirstLessonFrom(customSchedule, now.DayOfWeek),
                RemainingSeconds = 0,
                IsRoom603Alert = false,
                BannerText = $"Brak lekcji w planie klasy {displayClass} na dziś ({dayNamePl})."
            };
        }

        var time = now.TimeOfDay;

        for (int i = 0; i < lessons.Count; i++)
        {
            var lesson = lessons[i];
            var (start, end) = ResolveTimes(lesson);
            if (time >= start && time < end)
            {
                var nextLesson = i + 1 < lessons.Count ? lessons[i + 1] : null;
                int remaining = Math.Max(0, (int)Math.Ceiling((end - time).TotalSeconds));
                bool is603 = IsRoom603(lesson) || IsRoom603(nextLesson);

                var banner = IsRoom603(lesson)
                    ? $"ALARM: STREFA RYGORU s. 603! Trwa lekcja ({displayClass}) • Do dzwonka: {FormatCountdown(remaining)}"
                    : $"LEKCJA {lesson.LessonNumber} ({displayClass}): {lesson.Subject} ({lesson.Room}) • Do dzwonka: {FormatCountdown(remaining)}";

                return new LiveScheduleStatus
                {
                    State = "lesson",
                    DayNamePl = dayNamePl,
                    CurrentLesson = lesson,
                    NextLesson = nextLesson,
                    RemainingSeconds = remaining,
                    IsRoom603Alert = is603,
                    BannerText = banner
                };
            }
        }

        var firstLesson = lessons[0];
        var (firstStart, _) = ResolveTimes(firstLesson);
        if (time < firstStart)
        {
            int remaining = Math.Max(0, (int)Math.Ceiling((firstStart - time).TotalSeconds));
            bool is603 = IsRoom603(firstLesson);
            return new LiveScheduleStatus
            {
                State = "before",
                DayNamePl = dayNamePl,
                CurrentLesson = null,
                NextLesson = firstLesson,
                RemainingSeconds = remaining,
                IsRoom603Alert = is603,
                BannerText = $"PRZED LEKCJAMI ({displayClass}) • Start o {firstLesson.StartTime}: {firstLesson.Subject} ({firstLesson.Room}) za {FormatCountdown(remaining)}"
            };
        }

        var lastLesson = lessons[^1];
        var (_, lastEnd) = ResolveTimes(lastLesson);
        if (time >= lastEnd)
        {
            var nextDayFirst = GetNextSchoolDayFirstLessonFrom(customSchedule, now.DayOfWeek);
            return new LiveScheduleStatus
            {
                State = "after",
                DayNamePl = dayNamePl,
                CurrentLesson = null,
                NextLesson = nextDayFirst,
                RemainingSeconds = 0,
                IsRoom603Alert = false,
                BannerText = $"KONIEC LEKCJI ({dayNamePl})! {displayClass} wolna — czas na kodowanie, ZSA Market albo drzemkę."
            };
        }

        // Between lessons -> break
        var upcoming = lessons.First(l => ResolveTimes(l).Start > time);
        var (upcomingStart, _) = ResolveTimes(upcoming);
        int breakRemaining = Math.Max(0, (int)Math.Ceiling((upcomingStart - time).TotalSeconds));
        bool upcoming603 = IsRoom603(upcoming);

        var breakBanner = upcoming603
            ? $"UWAGA: PRZERWA PRZED SALĄ 603! Strefa Rygoru Mister E. za {FormatCountdown(breakRemaining)} — schowaj telefon!"
            : $"PRZERWA ({displayClass}) • Za {FormatCountdown(breakRemaining)}: {upcoming.Subject} ({upcoming.Room})";

        return new LiveScheduleStatus
        {
            State = "break",
            DayNamePl = dayNamePl,
            CurrentLesson = null,
            NextLesson = upcoming,
            RemainingSeconds = breakRemaining,
            IsRoom603Alert = upcoming603,
            BannerText = breakBanner
        };
    }

    public static string GetDayKey(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "monday",
        DayOfWeek.Tuesday => "tuesday",
        DayOfWeek.Wednesday => "wednesday",
        DayOfWeek.Thursday => "thursday",
        DayOfWeek.Friday => "friday",
        DayOfWeek.Saturday => "saturday",
        DayOfWeek.Sunday => "sunday",
        _ => "monday"
    };

    private static (TimeSpan Start, TimeSpan End) ResolveTimes(ScheduleLessonEntry lesson)
    {
        if (TimeSpan.TryParse(lesson.StartTime, CultureInfo.InvariantCulture, out var parsedStart) &&
            TimeSpan.TryParse(lesson.EndTime, CultureInfo.InvariantCulture, out var parsedEnd) &&
            parsedEnd > parsedStart)
        {
            return (parsedStart, parsedEnd);
        }

        if (BellByNumber.TryGetValue(lesson.LessonNumber, out var slot))
        {
            return (slot.Start, slot.End);
        }

        // Safe fallback if custom Librus slot number exceeds 10
        int offset = Math.Max(0, lesson.LessonNumber - 1);
        var fallbackStart = new TimeSpan(8, 0, 0).Add(TimeSpan.FromMinutes(offset * 55));
        return (fallbackStart, fallbackStart.Add(TimeSpan.FromMinutes(45)));
    }

    private static List<ScheduleLessonEntry> GetDayLessonsFrom(List<ScheduleDayDto> schedule, DayOfWeek day)
    {
        var dayKey = GetDayKey(day);
        var match = schedule.FirstOrDefault(d =>
            d.DayOfWeek == day ||
            string.Equals(d.DayKey, dayKey, StringComparison.OrdinalIgnoreCase));
        return match?.Lessons is { Count: > 0 } ? match.Lessons.ToList() : new List<ScheduleLessonEntry>();
    }

    private static ScheduleLessonEntry? GetNextSchoolDayFirstLessonFrom(List<ScheduleDayDto> schedule, DayOfWeek currentDay)
    {
        var nextDay = currentDay switch
        {
            DayOfWeek.Monday => DayOfWeek.Tuesday,
            DayOfWeek.Tuesday => DayOfWeek.Wednesday,
            DayOfWeek.Wednesday => DayOfWeek.Thursday,
            DayOfWeek.Thursday => DayOfWeek.Friday,
            _ => DayOfWeek.Monday
        };
        return GetDayLessonsFrom(schedule, nextDay).FirstOrDefault();
    }

    private static ScheduleLessonEntry CreateLesson(
        int lessonNumber,
        string subject,
        string room,
        bool isSubstitution = false,
        string note = "")
    {
        var slot = BellByNumber[lessonNumber];
        return new ScheduleLessonEntry
        {
            LessonNumber = lessonNumber,
            StartTime = slot.StartTime,
            EndTime = slot.EndTime,
            Subject = subject,
            Room = room,
            IsSubstitution = isSubstitution,
            Note = note
        };
    }

    private static bool IsRoom603(ScheduleLessonEntry? lesson) =>
        lesson is not null && lesson.Room.Contains("603", StringComparison.OrdinalIgnoreCase);

    private static string GetPolishDayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Poniedziałek",
        DayOfWeek.Tuesday => "Wtorek",
        DayOfWeek.Wednesday => "Środa",
        DayOfWeek.Thursday => "Czwartek",
        DayOfWeek.Friday => "Piątek",
        DayOfWeek.Saturday => "Sobota",
        DayOfWeek.Sunday => "Niedziela",
        _ => "Dzień szkolny"
    };

    private static string FormatCountdown(int totalSeconds)
    {
        var ts = TimeSpan.FromSeconds(Math.Max(0, totalSeconds));
        return ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours}h {ts.Minutes:00}m"
            : $"{ts.Minutes:00}:{ts.Seconds:00}";
    }
}
