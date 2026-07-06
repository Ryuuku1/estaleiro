using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Scheduling;

public sealed class WorkCalendarTests
{
    private static readonly DateOnly Day0 = new(2026, 6, 1);
    private static readonly WorkCalendar Calendar = WorkCalendar.SevenDayHouse();

    [Fact]
    public void House_calendar_is_480_wm_per_day()
    {
        Assert.Equal(480, Calendar.MinutesPerDay);
        Assert.Equal(new TimeOnly(8, 0), Calendar.DayStart);
        Assert.Equal(new TimeOnly(12, 0), Calendar.MorningEnd);
        Assert.Equal(new TimeOnly(13, 0), Calendar.AfternoonStart);
        Assert.Equal(new TimeOnly(17, 0), Calendar.DayEnd);
        Assert.Equal(43200, Calendar.DaysToWm(90));
    }

    [Fact]
    public void House_calendar_works_every_day_of_the_week()
    {
        for (var i = 0; i < 14; i++)
        {
            Assert.True(Calendar.IsWorkingDay(Day0.AddDays(i)));
        }
    }

    [Fact]
    public void Day_boundaries_map_to_0800_and_1700()
    {
        Assert.Equal(new DateTime(2026, 6, 1, 8, 0, 0), Calendar.StartOfDay(0, Day0));
        Assert.Equal(new DateTime(2026, 6, 1, 17, 0, 0), Calendar.EndOfDay(0, Day0));
        Assert.Equal(new DateTime(2026, 8, 30, 8, 0, 0), Calendar.StartOfDay(90, Day0));
        Assert.Equal(new DateTime(2026, 8, 29, 17, 0, 0), Calendar.EndOfDay(89, Day0));
    }

    [Fact]
    public void Boundary_equivalence_1700_of_day_N_equals_0800_of_day_N_plus_1()
    {
        for (var day = 0; day < 120; day++)
        {
            var endOfDay = Calendar.DateTimeToWm(Calendar.EndOfDay(day, Day0), Day0);
            var startOfNext = Calendar.DateTimeToWm(Calendar.StartOfDay(day + 1, Day0), Day0);
            Assert.Equal((day + 1) * 480, endOfDay);
            Assert.Equal(endOfDay, startOfNext);
        }
    }

    [Theory]
    [InlineData(0, 2026, 6, 1, 8, 0)]     // day 0 08:00
    [InlineData(239, 2026, 6, 1, 11, 59)] // end of morning
    [InlineData(240, 2026, 6, 1, 13, 0)]  // afternoon starts at 13:00 (lunch skipped)
    [InlineData(241, 2026, 6, 1, 13, 1)]
    [InlineData(480, 2026, 6, 2, 8, 0)]   // full day = next day 08:00
    [InlineData(43200, 2026, 8, 30, 8, 0)] // day 90
    public void WmToDateTime_maps_working_minutes(int wm, int y, int m, int d, int hh, int mm)
    {
        Assert.Equal(new DateTime(y, m, d, hh, mm, 0), Calendar.WmToDateTime(wm, Day0));
    }

    [Theory]
    [InlineData(7, 0, 0)]    // before work start clamps to 0
    [InlineData(8, 0, 0)]
    [InlineData(8, 30, 30)]
    [InlineData(12, 0, 240)]
    [InlineData(12, 30, 240)] // lunch hour clamps to the morning total
    [InlineData(13, 0, 240)]
    [InlineData(15, 0, 360)]
    [InlineData(17, 0, 480)]
    [InlineData(20, 15, 480)] // after work end clamps to a full day
    public void DateTimeToWm_clamps_non_working_time(int hour, int minute, int expectedWm)
    {
        var dt = new DateTime(2026, 6, 1, hour, minute, 0);
        Assert.Equal(expectedWm, Calendar.DateTimeToWm(dt, Day0));
    }

    [Fact]
    public void Wm_round_trips_through_DateTime()
    {
        for (var wm = 0; wm <= 480 * 10; wm++)
        {
            Assert.Equal(wm, Calendar.DateTimeToWm(Calendar.WmToDateTime(wm, Day0), Day0));
        }
    }

    [Fact]
    public void Negative_wm_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.WmToDateTime(-1, Day0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Calendar.MilestoneToDateTime(-1, MilestoneKind.Start, Day0));
    }

    [Fact]
    public void Milestones_render_per_house_convention()
    {
        // start-type milestone at day 0 → 08:00
        Assert.Equal(new DateTime(2026, 6, 1, 8, 0, 0), Calendar.MilestoneToDateTime(0, MilestoneKind.Start, Day0));

        // end-type milestone at day 90 boundary → 17:00 of day 89 (same wm position)
        Assert.Equal(new DateTime(2026, 8, 29, 17, 0, 0), Calendar.MilestoneToDateTime(43200, MilestoneKind.End, Day0));

        // end-type at wm 0 stays at 08:00 of day 0
        Assert.Equal(new DateTime(2026, 6, 1, 8, 0, 0), Calendar.MilestoneToDateTime(0, MilestoneKind.End, Day0));

        // end-type off a day boundary renders at the exact time
        Assert.Equal(new DateTime(2026, 6, 1, 9, 40, 0), Calendar.MilestoneToDateTime(100, MilestoneKind.End, Day0));

        // start-type at a boundary stays 08:00
        Assert.Equal(new DateTime(2026, 8, 30, 8, 0, 0), Calendar.MilestoneToDateTime(43200, MilestoneKind.Start, Day0));
    }

    [Fact]
    public void Milestone_renderings_are_wm_equivalent()
    {
        var endRendering = Calendar.MilestoneToDateTime(43200, MilestoneKind.End, Day0);
        var startRendering = Calendar.MilestoneToDateTime(43200, MilestoneKind.Start, Day0);
        Assert.Equal(43200, Calendar.DateTimeToWm(endRendering, Day0));
        Assert.Equal(43200, Calendar.DateTimeToWm(startRendering, Day0));
    }
}
