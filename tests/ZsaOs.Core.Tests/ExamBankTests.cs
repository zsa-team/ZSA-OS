using Xunit;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;

namespace ZsaOs.Core.Tests;

public sealed class ExamBankTests
{
    [Fact]
    public void AllQuestions_HaveValidStructureUniqueIdsAndAtLeast235Questions()
    {
        var all = ExamBank.GetAllQuestions();
        Assert.True(all.Count >= 235, $"Expected at least 235 questions, got {all.Count}.");

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var q in all)
        {
            Assert.False(string.IsNullOrWhiteSpace(q.Id));
            Assert.True(ids.Add(q.Id), $"Duplicate question id: {q.Id}");
            Assert.False(string.IsNullOrWhiteSpace(q.Subject));
            Assert.False(string.IsNullOrWhiteSpace(q.Text));
            Assert.NotNull(q.Options);
            Assert.Equal(4, q.Options.Length);
            Assert.All(q.Options, opt => Assert.False(string.IsNullOrWhiteSpace(opt)));
            Assert.InRange(q.CorrectIndex, 0, q.Options.Length - 1);
        }
    }

    [Theory]
    [InlineData("INF.03", 60)]
    [InlineData("INF.04", 20)]
    [InlineData("Matematyka", 15)]
    [InlineData("Język polski", 15)]
    [InlineData("Język angielski", 15)]
    [InlineData("Fizyka", 15)]
    [InlineData("Historia", 15)]
    [InlineData("Chemia", 15)]
    [InlineData("Biologia", 15)]
    [InlineData("Geografia", 15)]
    [InlineData("Język hiszpański", 15)]
    [InlineData("Edukacja Obywatelska", 10)]
    [InlineData("Wiedza o ZSA", 15)]
    public void AllSchoolSubjects_AreWellStocked(string subject, int minQuestions)
    {
        var pool = ExamBank.GetBySubject(subject);
        Assert.True(pool.Count >= minQuestions, $"Expected >= {minQuestions} questions for {subject}, got {pool.Count}.");
    }

    [Fact]
    public void GetRandomExam_WithForcedSubjectOrTimetableSubject_ReturnsUniqueQuestions()
    {
        var (subject, questions) = ExamBank.GetRandomExam(5, forcedSubject: "Matematyka", rng: new Random(42));
        Assert.Equal("Matematyka", subject);
        Assert.Equal(5, questions.Count);
        Assert.All(questions, q => Assert.Equal("Matematyka", q.Subject));
        Assert.Equal(5, questions.Select(q => q.Id).Distinct().Count());

        // Mapping raw timetable subject name works too
        var (mappedSubj, mappedQ) = ExamBank.GetRandomExam(3, forcedSubject: "Pracownia systemów baz danych", rng: new Random(42));
        Assert.Equal("INF.03", mappedSubj);
        Assert.Equal(3, mappedQ.Count);
    }

    [Fact]
    public void GetRandomExam_WithoutForcedSubject_FavorsInf03RoughlyHalfTheTime()
    {
        var rng = new Random(12345);
        int inf03Count = 0;
        const int runs = 100;
        for (int i = 0; i < runs; i++)
        {
            var (subject, questions) = ExamBank.GetRandomExam(3, forcedSubject: null, rng: rng);
            Assert.Equal(3, questions.Count);
            if (subject == "INF.03") inf03Count++;
        }

        Assert.InRange(inf03Count, 30, 70);
    }

    [Fact]
    public void GetSmartPeriodicExam_PrioritizesUpcomingTerminarzAndFallsBackToSchedule()
    {
        var today = new DateTime(2026, 11, 25);
        var terminarz = new List<TerminarzItem>
        {
            new()
            {
                Id = "t1",
                DateIso = "2026-11-27",
                DayKey = "friday",
                Type = "Sprawdzian",
                Subject = "Chemia",
                Topic = "Węglowodory",
                Room = "s. Lab5",
                IsDone = false
            },
            new()
            {
                Id = "t2",
                DateIso = "2026-11-26",
                DayKey = "thursday",
                Type = "Kartkówka",
                Subject = "Biologia",
                Topic = "Komórka",
                Room = "s. 504",
                IsDone = true // Already done -> should be skipped!
            }
        };

        var schedule = SchoolScheduleData.GetDemoWeeklySchedule();
        var rng = new Random(2026);
        int terminarzHits = 0;
        for (int i = 0; i < 100; i++)
        {
            var (subject, questions, banner, matched) = ExamBank.GetSmartPeriodicExam(3, terminarz, schedule, today, rng);
            Assert.Equal(3, questions.Count);
            if (matched is not null)
            {
                terminarzHits++;
                Assert.Equal("t1", matched.Id);
                Assert.Equal("Chemia", subject);
                Assert.Contains("PRZYGOTOWANIE DO SPRAWDZIANU: Chemia (za 2 dni)", banner);
            }
            else
            {
                Assert.Contains("LOSOWY TEST CO 5 MIN", banner);
            }
        }

        Assert.InRange(terminarzHits, 45, 85);

        // When no terminarz & no schedule -> picks from all ExamBank subjects
        var (fallbackSubject, fallbackQs, fallbackBanner, fallbackMatch) =
            ExamBank.GetSmartPeriodicExam(3, null, null, today, new Random(11));
        Assert.False(string.IsNullOrWhiteSpace(fallbackSubject));
        Assert.Equal(3, fallbackQs.Count);
        Assert.Null(fallbackMatch);
        Assert.Contains("LOSOWY TEST CO 5 MIN", fallbackBanner);
    }

    [Fact]
    public void GetExamForTroll_Supports30UniqueQuestionsWithDifficultyLevelAndPadding()
    {
        var (subject, level, questions) = ExamBank.GetExamForTroll(30, "INF.04", "koszmar", new Random(99));
        Assert.Equal("INF.04", subject);
        Assert.Equal("koszmar", level);
        Assert.Equal(30, questions.Count);
        Assert.Equal(30, questions.Select(q => q.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(questions, q => Assert.Equal("koszmar", q.DifficultyLevel));
        Assert.True(questions.Count(q => q.Subject == "INF.04") >= 20);

        var (chemSubj, chemLevel, chemQs) = ExamBank.GetExamForTroll(30, "Chemia", "podstawowy", new Random(7));
        Assert.Equal("Chemia", chemSubj);
        Assert.Equal("podstawowy", chemLevel);
        Assert.Equal(30, chemQs.Count);
        Assert.Equal(30, chemQs.Select(q => q.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(chemQs, q => Assert.Equal("podstawowy", q.DifficultyLevel));
    }
}
