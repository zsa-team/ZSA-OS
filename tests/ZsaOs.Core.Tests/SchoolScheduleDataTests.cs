using Xunit;
using ZsaOs.Core.Content;

namespace ZsaOs.Core.Tests;

public sealed class SchoolScheduleDataTests
{
    [Fact]
    public void BellSlots_HasExact10SlotsWith20MinBreakBeforeSlot5()
    {
        var slots = SchoolScheduleData.GetBellSlots();
        Assert.Equal(10, slots.Count);
        Assert.Equal("08:00", slots[0].StartTime);
        Assert.Equal("08:45", slots[0].EndTime);
        Assert.Equal("10:45", slots[3].StartTime);
        Assert.Equal("11:30", slots[3].EndTime);
        Assert.Equal("11:50", slots[4].StartTime);
        Assert.Equal("12:35", slots[4].EndTime);
        Assert.Equal(TimeSpan.FromMinutes(20), slots[4].Start - slots[3].End);
        Assert.Equal("16:00", slots[9].StartTime);
        Assert.Equal("16:45", slots[9].EndTime);
    }

    [Fact]
    public void WeeklySchedule_HasExact5DaysAndAllReal3BAtProgLessons()
    {
        var week = SchoolScheduleData.GetWeeklySchedule();
        Assert.Equal(5, week.Count);

        var mon = SchoolScheduleData.GetDayLessons(DayOfWeek.Monday);
        var tue = SchoolScheduleData.GetDayLessons(DayOfWeek.Tuesday);
        var wed = SchoolScheduleData.GetDayLessons(DayOfWeek.Wednesday);
        var thu = SchoolScheduleData.GetDayLessons(DayOfWeek.Thursday);
        var fri = SchoolScheduleData.GetDayLessons(DayOfWeek.Friday);

        Assert.Equal(10, mon.Count);
        Assert.Equal(5, tue.Count);
        Assert.Equal(5, wed.Count);
        Assert.Equal(6, thu.Count);
        Assert.Equal(9, fri.Count);

        // Monday 5th lesson: Room 603 Mister E. substitution
        var mon5 = mon.Single(l => l.LessonNumber == 5);
        Assert.Equal("s. 603", mon5.Room);
        Assert.True(mon5.IsSubstitution);
        Assert.Contains("Mister E.", mon5.Note);
        Assert.Equal("11:50", mon5.StartTime);
        Assert.Equal("12:35", mon5.EndTime);

        // Spot-check key rooms across the week
        Assert.Equal("s. 606", mon.Single(l => l.LessonNumber == 1).Room);
        Assert.Equal("s. 308", mon.Single(l => l.LessonNumber == 9).Room);
        Assert.Equal("s. B1", tue.Single(l => l.LessonNumber == 3).Room);
        Assert.Equal("s. C06", wed.Single(l => l.LessonNumber == 3).Room);
        Assert.Equal("s. D1", wed.Single(l => l.LessonNumber == 6).Room);
        Assert.Equal("s. Lab5", thu.Single(l => l.LessonNumber == 1).Room);
        Assert.Equal("s. 600", thu.Single(l => l.LessonNumber == 6).Room);
        Assert.Equal("s. 509", fri.Single(l => l.LessonNumber == 1).Room);
        Assert.Equal("s. Hist", fri.Single(l => l.LessonNumber == 3).Room);
        Assert.Equal("s. H2", fri.Single(l => l.LessonNumber == 4).Room);
        Assert.Equal("s. 502", fri.Single(l => l.LessonNumber == 9).Room);
    }

    [Fact]
    public void GetCurrentStatus_ReturnsExpectedStatesForLessonBreakBeforeAfterAndWeekend()
    {
        // Monday 2026-11-23 at 12:00 -> during 5th lesson in s. 603
        var monLesson5 = SchoolScheduleData.GetCurrentStatus(new DateTime(2026, 11, 23, 12, 0, 0));
        Assert.Equal("lesson", monLesson5.State);
        Assert.True(monLesson5.IsRoom603Alert);
        Assert.NotNull(monLesson5.CurrentLesson);
        Assert.Equal("s. 603", monLesson5.CurrentLesson!.Room);
        Assert.True(monLesson5.RemainingSeconds > 0);

        // Monday 2026-11-23 at 11:40 -> 20-min break right before s. 603
        var monBreak = SchoolScheduleData.GetCurrentStatus(new DateTime(2026, 11, 23, 11, 40, 0));
        Assert.Equal("break", monBreak.State);
        Assert.True(monBreak.IsRoom603Alert);
        Assert.Null(monBreak.CurrentLesson);
        Assert.NotNull(monBreak.NextLesson);
        Assert.Equal("s. 603", monBreak.NextLesson!.Room);
        Assert.Equal(600, monBreak.RemainingSeconds);

        // Wednesday 2026-11-25 at 09:00 -> before 3rd lesson (09:50)
        var wedBefore = SchoolScheduleData.GetCurrentStatus(new DateTime(2026, 11, 25, 9, 0, 0));
        Assert.Equal("before", wedBefore.State);
        Assert.NotNull(wedBefore.NextLesson);
        Assert.Equal(3, wedBefore.NextLesson!.LessonNumber);
        Assert.Equal("s. C06", wedBefore.NextLesson.Room);

        // Tuesday 2026-11-24 at 13:30 -> after 5th lesson (ended 12:35)
        var tueAfter = SchoolScheduleData.GetCurrentStatus(new DateTime(2026, 11, 24, 13, 30, 0));
        Assert.Equal("after", tueAfter.State);
        Assert.Null(tueAfter.CurrentLesson);

        // Saturday 2026-11-28 at 12:00 -> weekend
        var sat = SchoolScheduleData.GetCurrentStatus(new DateTime(2026, 11, 28, 12, 0, 0));
        Assert.Equal("weekend", sat.State);
        Assert.False(sat.IsRoom603Alert);
    }

    [Fact]
    public void GetCurrentStatus_WithNoConnectedSchedule_ReturnsUnlinkedState()
    {
        var now = new DateTime(2026, 11, 23, 12, 0, 0);
        var unlinkedNull = SchoolScheduleData.GetCurrentStatus(now, null, null);
        Assert.Equal("unlinked", unlinkedNull.State);
        Assert.False(unlinkedNull.IsRoom603Alert);
        Assert.Contains("KLASA NIEPRZYPISANA", unlinkedNull.BannerText);

        var unlinkedEmpty = SchoolScheduleData.GetCurrentStatus(now, new List<ZsaOs.Core.Models.ScheduleDayDto>(), "");
        Assert.Equal("unlinked", unlinkedEmpty.State);
    }

    [Fact]
    public void GetDemoTerminarz_Returns5UpcomingItemsRelativeToToday()
    {
        var today = new DateTime(2026, 11, 23);
        var items = SchoolScheduleData.GetDemoTerminarz(today);
        Assert.Equal(5, items.Count);
        Assert.All(items, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Id));
            Assert.False(string.IsNullOrWhiteSpace(item.DateIso));
            Assert.False(string.IsNullOrWhiteSpace(item.DayKey));
            Assert.True(item.FromLibrus);
            Assert.False(item.IsDone);
        });
    }

    [Theory]
    [InlineData("Pracownia Programowania Aplikacji Desktopowych", "INF.03")]
    [InlineData("Pracownia systemów baz danych", "INF.03")]
    [InlineData("Informatyka rozszerzona", "INF.03")]
    [InlineData("Chemia", "Chemia")]
    [InlineData("Biologia", "Biologia")]
    [InlineData("Geografia", "Geografia")]
    [InlineData("Język hiszpański", "Język hiszpański")]
    [InlineData("Edukacja Obywatelska", "Edukacja Obywatelska")]
    [InlineData("Matematyka", "Matematyka")]
    [InlineData("Język polski", "Język polski")]
    [InlineData("Język angielski zawodowy", "Język angielski")]
    [InlineData("Fizyka", "Fizyka")]
    [InlineData("Historia", "Historia")]
    public void MapLessonSubjectToExamSubject_MapsToValidExamBankSubject(string lessonSubject, string expectedExamSubject)
    {
        var mapped = SchoolScheduleData.MapLessonSubjectToExamSubject(lessonSubject);
        Assert.Equal(expectedExamSubject, mapped);
        Assert.NotEmpty(ExamBank.GetBySubject(mapped));
    }

    [Fact]
    public void ZsaSchoolDirectory_ContainsAll20RealLomzaClassesAndRooms()
    {
        var dir = SchoolScheduleData.ZsaSchoolDirectory;
        Assert.Equal(20, dir.Count);
        Assert.Contains(dir, c => c.ClassCode == "1A ALO" && c.HomeRoom == "s. 100");
        Assert.Contains(dir, c => c.ClassCode == "3A ALO" && c.HomeRoom == "s. 603");
        Assert.Contains(dir, c => c.ClassCode == "4A ALO" && c.HomeRoom == "s. 603");
        Assert.Contains(dir, c => c.ClassCode == "3B AT" && c.HomeRoom == "s. 104");
        Assert.Contains(dir, c => c.ClassCode == "4D AT" && c.HomeRoom == "s. 606");
        Assert.Contains(dir, c => c.ClassCode == "5C AT" && c.HomeRoom == "s. 600");
    }
}
