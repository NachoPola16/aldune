using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

public class ReminderPresetsTests
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(2);

    [Fact]
    public void InOneHour_IsAlwaysNowPlusOneHour()
    {
        var now = new DateTimeOffset(2026, 9, 11, 15, 30, 0, Offset);
        Assert.Equal(now.AddHours(1), ReminderPresets.InOneHour(now));
    }

    [Fact]
    public void Tonight_BeforeEightPm_IsTodayAtEight()
    {
        var now = new DateTimeOffset(2026, 9, 11, 14, 0, 0, Offset);
        var expected = new DateTimeOffset(2026, 9, 11, 20, 0, 0, Offset);
        Assert.Equal(expected, ReminderPresets.Tonight(now));
    }

    [Fact]
    public void Tonight_AtExactlyEightPm_IsTomorrowAtEight()
    {
        var now = new DateTimeOffset(2026, 9, 11, 20, 0, 0, Offset);
        var expected = new DateTimeOffset(2026, 9, 12, 20, 0, 0, Offset);
        Assert.Equal(expected, ReminderPresets.Tonight(now));
    }

    [Fact]
    public void Tonight_AfterEightPm_IsTomorrowAtEight()
    {
        var now = new DateTimeOffset(2026, 9, 11, 23, 45, 0, Offset);
        var expected = new DateTimeOffset(2026, 9, 12, 20, 0, 0, Offset);
        Assert.Equal(expected, ReminderPresets.Tonight(now));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(8, 59)]
    [InlineData(23, 0)]
    public void TomorrowMorning_IsAlwaysTheNextDayAtNine_RegardlessOfCurrentTime(int hour, int minute)
    {
        var now = new DateTimeOffset(2026, 9, 11, hour, minute, 0, Offset);
        var expected = new DateTimeOffset(2026, 9, 12, 9, 0, 0, Offset);
        Assert.Equal(expected, ReminderPresets.TomorrowMorning(now));
    }

    // --- Added 2026-12-18 (reminders were too fiddly to set): 15 minutes, the weekend, and quick hours on a chosen day ---------------
    // 2026-01-02 is a Friday, 01-03 a Saturday, 01-04 a Sunday.

    [Fact]
    public void InFifteenMinutes_IsNowPlusFifteen()
    {
        var now = new DateTimeOffset(2026, 9, 11, 15, 30, 0, Offset);
        Assert.Equal(now.AddMinutes(15), ReminderPresets.InFifteenMinutes(now));
    }

    [Theory]
    [InlineData(2, 18, 3, 10)]   // Friday evening -> Saturday 10:00
    [InlineData(3, 9, 3, 10)]    // Saturday before ten -> that morning
    [InlineData(3, 10, 4, 10)]   // Saturday from ten on -> Sunday 10:00
    [InlineData(4, 9, 4, 10)]    // Sunday before ten -> that morning
    [InlineData(4, 12, 10, 10)]  // Sunday afternoon -> next Saturday
    public void ThisWeekend_IsTheNextWeekendMorningStillAhead(int day, int hour, int expectedDay, int expectedHour)
    {
        var now = new DateTimeOffset(2026, 1, day, hour, 0, 0, Offset);
        Assert.Equal(new DateTimeOffset(2026, 1, expectedDay, expectedHour, 0, 0, Offset), ReminderPresets.ThisWeekend(now));
    }

    [Fact]
    public void AtHour_OnAFutureDay_IsThatDayAtThatHour()
    {
        var now = new DateTimeOffset(2026, 1, 2, 18, 0, 0, Offset);
        Assert.Equal(new DateTimeOffset(2026, 1, 5, 13, 0, 0, Offset), ReminderPresets.AtHour(new DateOnly(2026, 1, 5), 13, now));
    }

    [Fact]
    public void AtHour_TodayWithTheHourStillAhead_IsToday_AndAlreadyGone_IsTomorrow()
    {
        var now = new DateTimeOffset(2026, 1, 2, 12, 30, 0, Offset);
        var today = new DateOnly(2026, 1, 2);
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 18, 0, 0, Offset), ReminderPresets.AtHour(today, 18, now));
        Assert.Equal(new DateTimeOffset(2026, 1, 3, 9, 0, 0, Offset), ReminderPresets.AtHour(today, 9, now));
    }

    [Fact]
    public void AtHour_OnAPastDay_IsNull()
    {
        var now = new DateTimeOffset(2026, 1, 2, 12, 0, 0, Offset);
        Assert.Null(ReminderPresets.AtHour(new DateOnly(2026, 1, 1), 18, now));
    }

    [Fact]
    public void QuickHours_AreMorningMiddayEveningAndNight()
    {
        Assert.Equal(new[] { 9, 13, 18, 21 }, ReminderPresets.QuickHours);
    }
}
