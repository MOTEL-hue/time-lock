using Xunit;
namespace TimeLock.Tests;

public class ScheduleTests
{
    static BlockRule Rule(int s, int e, params DayOfWeek[] days) =>
        new() { StartMinute = s, EndMinute = e, Days = days.ToList() };

    // 2026-11-23 הוא יום שני
    static DateTime At(int day, int h, int m) => new(2026, 11, day, h, m, 0);

    [Fact]
    public void InsideAndOutsideSameDay()
    {
        var r = Rule(10 * 60, 12 * 60, DayOfWeek.Monday);
        Assert.False(Schedule.IsActive(r, At(23, 9, 59)));
        Assert.True(Schedule.IsActive(r, At(23, 10, 0)));
        Assert.True(Schedule.IsActive(r, At(23, 11, 59)));
        Assert.False(Schedule.IsActive(r, At(23, 12, 0)));
    }

    [Fact]
    public void WrongDayIsInactive()
    {
        var r = Rule(10 * 60, 12 * 60, DayOfWeek.Tuesday);
        Assert.False(Schedule.IsActive(r, At(23, 11, 0)));
        Assert.True(Schedule.IsActive(r, At(24, 11, 0)));
    }

    [Fact]
    public void CrossMidnightBelongsToStartDay()
    {
        var r = Rule(22 * 60, 6 * 60, DayOfWeek.Monday);
        Assert.True(Schedule.IsActive(r, At(23, 23, 0)));   // שני בלילה
        Assert.True(Schedule.IsActive(r, At(24, 5, 59)));   // שלישי לפנות בוקר
        Assert.False(Schedule.IsActive(r, At(24, 6, 0)));
        Assert.False(Schedule.IsActive(r, At(23, 5, 0)));   // שני בבוקר: לא
        Assert.False(Schedule.IsActive(r, At(24, 23, 0)));  // שלישי בלילה: לא
    }

    [Fact]
    public void SundayBeforeMondayWrapsCorrectly()
    {
        var r = Rule(22 * 60, 6 * 60, DayOfWeek.Sunday);
        Assert.True(Schedule.IsActive(r, At(23, 3, 0))); // שני 03:00 שייך לחסימה של ראשון
    }

    [Fact]
    public void AllDayAndDisabled()
    {
        var r = Rule(0, 0, DayOfWeek.Monday);
        Assert.True(Schedule.IsActive(r, At(23, 15, 0)));
        r.Enabled = false;
        Assert.False(Schedule.IsActive(r, At(23, 15, 0)));
    }

    [Fact]
    public void RemainingIsCorrect()
    {
        var r = Rule(10 * 60, 12 * 60, DayOfWeek.Monday);
        Assert.Equal(TimeSpan.FromMinutes(30), Schedule.Remaining(r, At(23, 11, 30)));
    }

    [Fact]
    public void DateRange_ActiveOnlyInsideRange_IgnoringWeekdays()
    {
        var r = new BlockRule { FromDate = new DateTime(2026, 12, 20), ToDate = new DateTime(2026, 12, 22), StartMinute = 600, EndMinute = 720 };
        Assert.True(Schedule.IsActive(r, new DateTime(2026, 12, 21, 11, 0, 0)));
        Assert.False(Schedule.IsActive(r, new DateTime(2026, 12, 23, 11, 0, 0)));
        Assert.False(Schedule.IsActive(r, new DateTime(2026, 12, 19, 11, 0, 0)));
        Assert.False(Schedule.IsActive(r, new DateTime(2026, 12, 21, 13, 0, 0)));
    }

    [Fact]
    public void SingleDate_WithoutEnd_IsOneDayOnly()
    {
        var r = new BlockRule { FromDate = new DateTime(2026, 12, 20), StartMinute = 0, EndMinute = 0 };
        Assert.True(Schedule.IsActive(r, new DateTime(2026, 12, 20, 15, 0, 0)));
        Assert.False(Schedule.IsActive(r, new DateTime(2026, 12, 21, 15, 0, 0)));
    }

    [Fact]
    public void DateRange_CrossMidnight_BelongsToStartDate()
    {
        var r = new BlockRule { FromDate = new DateTime(2026, 12, 20), StartMinute = 22 * 60, EndMinute = 6 * 60 };
        Assert.True(Schedule.IsActive(r, new DateTime(2026, 12, 21, 3, 0, 0)));
        Assert.False(Schedule.IsActive(r, new DateTime(2026, 12, 20, 3, 0, 0)));
    }

    static BlockRule Daily() => new()
    {
        Days = Enum.GetValues<DayOfWeek>().ToList(), StartMinute = 10 * 60, EndMinute = 12 * 60
    };

    [Fact]
    public void Skip_WhileActive_StopsUntilEndThenReturnsTomorrow()
    {
        var r = Daily();
        var now = new DateTime(2026, 12, 15, 11, 0, 0);
        var end = Schedule.NextOccurrenceEnd(r, now);
        Assert.Equal(new DateTime(2026, 12, 15, 12, 0, 0), end);
        r.SkipUntil = end;
        Assert.False(Schedule.IsActive(r, new DateTime(2026, 12, 15, 11, 30, 0)));
        Assert.True(Schedule.IsActive(r, new DateTime(2026, 12, 16, 11, 0, 0)));
    }

    [Fact]
    public void Skip_BeforeStart_SkipsTodaysOccurrenceOnly()
    {
        var r = Daily();
        r.SkipUntil = Schedule.NextOccurrenceEnd(r, new DateTime(2026, 12, 15, 9, 0, 0));
        Assert.False(Schedule.IsActive(r, new DateTime(2026, 12, 15, 10, 30, 0)));
        Assert.True(Schedule.IsActive(r, new DateTime(2026, 12, 16, 10, 30, 0)));
    }

    [Fact]
    public void Skip_Twice_SkipsTheFollowingOccurrenceToo()
    {
        var r = Daily();
        var now = new DateTime(2026, 12, 15, 11, 0, 0);
        r.SkipUntil = Schedule.NextOccurrenceEnd(r, now);
        r.SkipUntil = Schedule.NextOccurrenceEnd(r, now);
        Assert.Equal(new DateTime(2026, 12, 16, 12, 0, 0), r.SkipUntil);
    }
}
