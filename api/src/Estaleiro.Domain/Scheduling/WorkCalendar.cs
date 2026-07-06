namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// Working-time calendar. All scheduling arithmetic happens on a working-minute (wm) axis:
/// wm 0 is 08:00 of day 0 and each working day contributes <see cref="MinutesPerDay"/> minutes.
/// Key invariant (§10.2): 17:00 of day N ≡ 08:00 of day N+1 ≡ (N+1) × <see cref="MinutesPerDay"/> wm —
/// comparisons are always made in wm, never on raw timestamps.
/// </summary>
/// <remarks>
/// Only the 7-day house calendar (08:00–12:00 + 13:00–17:00 = 480 wm/day, zero exceptions, §5) is
/// implemented. The class is the seam for FR-3.5 (5-day calendars + PT holiday exceptions):
/// <see cref="IsWorkingDay"/> is where non-working days will plug in; conversions must then walk
/// working days instead of using direct day arithmetic.
/// </remarks>
public sealed class WorkCalendar
{
    private static readonly WorkCalendar SevenDayHouseInstance = new();

    private readonly bool[] _workingDaysOfWeek;

    private WorkCalendar()
    {
        DayStart = new TimeOnly(8, 0);
        MorningEnd = new TimeOnly(12, 0);
        AfternoonStart = new TimeOnly(13, 0);
        DayEnd = new TimeOnly(17, 0);
        MorningMinutes = (int)(MorningEnd - DayStart).TotalMinutes;
        MinutesPerDay = MorningMinutes + (int)(DayEnd - AfternoonStart).TotalMinutes;
        _workingDaysOfWeek = [true, true, true, true, true, true, true];
    }

    /// <summary>The client house calendar: 7-day week, 08:00–12:00 + 13:00–17:00, zero exceptions (§5).</summary>
    public static WorkCalendar SevenDayHouse() => SevenDayHouseInstance;

    /// <summary>Start of the working day (08:00).</summary>
    public TimeOnly DayStart { get; }

    /// <summary>End of the morning period (12:00).</summary>
    public TimeOnly MorningEnd { get; }

    /// <summary>Start of the afternoon period (13:00).</summary>
    public TimeOnly AfternoonStart { get; }

    /// <summary>End of the working day (17:00).</summary>
    public TimeOnly DayEnd { get; }

    /// <summary>Working minutes in one day (480 for the house calendar).</summary>
    public int MinutesPerDay { get; }

    private int MorningMinutes { get; }

    /// <summary>
    /// True when <paramref name="date"/> is a working day. Always true for the 7-day house
    /// calendar; extension seam for 5-day + holiday calendars (FR-3.5).
    /// </summary>
    public bool IsWorkingDay(DateOnly date) => _workingDaysOfWeek[(int)date.DayOfWeek];

    /// <summary>Whole working days to working minutes (1 day = <see cref="MinutesPerDay"/> wm).</summary>
    public int DaysToWm(int days) => checked(days * MinutesPerDay);

    /// <summary>08:00 of day <paramref name="dayIndex"/> (0-based from <paramref name="day0"/>).</summary>
    public DateTime StartOfDay(int dayIndex, DateOnly day0) => day0.AddDays(dayIndex).ToDateTime(DayStart);

    /// <summary>17:00 of day <paramref name="dayIndex"/> (0-based from <paramref name="day0"/>).</summary>
    public DateTime EndOfDay(int dayIndex, DateOnly day0) => day0.AddDays(dayIndex).ToDateTime(DayEnd);

    /// <summary>
    /// Working minutes since project start (08:00 of <paramref name="day0"/>) to a timestamp.
    /// A day-boundary wm value (multiple of <see cref="MinutesPerDay"/>) maps to 08:00 — the
    /// canonical start-of-day representation; use <see cref="MilestoneToDateTime"/> or
    /// <see cref="EndOfDay"/> for the equivalent prior-day 17:00 rendering.
    /// </summary>
    public DateTime WmToDateTime(int wm, DateOnly day0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(wm);
        var (day, minutes) = Math.DivRem(wm, MinutesPerDay);
        var timeOfDay = minutes < MorningMinutes
            ? DayStart.AddMinutes(minutes)
            : AfternoonStart.AddMinutes(minutes - MorningMinutes);
        return day0.AddDays(day).ToDateTime(timeOfDay);
    }

    /// <summary>
    /// Timestamp to working minutes since project start (port of the validated simulator's
    /// <c>dt_to_wm</c>): time before 08:00 clamps to 0, the 12:00–13:00 lunch hour clamps to the
    /// morning total, and time after 17:00 clamps to a full day. This makes 17:00 of day N equal
    /// to 08:00 of day N+1 on the wm axis.
    /// </summary>
    public int DateTimeToWm(DateTime dateTime, DateOnly day0)
    {
        var days = DateOnly.FromDateTime(dateTime).DayNumber - day0.DayNumber;
        var t = (dateTime.Hour * 60) + dateTime.Minute;
        var dayStart = (DayStart.Hour * 60) + DayStart.Minute;
        var morningEnd = (MorningEnd.Hour * 60) + MorningEnd.Minute;
        var afternoonStart = (AfternoonStart.Hour * 60) + AfternoonStart.Minute;
        var dayEnd = (DayEnd.Hour * 60) + DayEnd.Minute;

        int minutes;
        if (t <= dayStart)
        {
            minutes = 0;
        }
        else if (t <= morningEnd)
        {
            minutes = t - dayStart;
        }
        else if (t <= afternoonStart)
        {
            minutes = MorningMinutes;
        }
        else if (t <= dayEnd)
        {
            minutes = MorningMinutes + (t - afternoonStart);
        }
        else
        {
            minutes = MinutesPerDay;
        }

        return (days * MinutesPerDay) + minutes;
    }

    /// <summary>
    /// Renders a milestone at wm position <paramref name="wm"/>: start-type milestones at 08:00 of
    /// their day; end-type milestones sitting exactly on a day boundary after day 0 at 17:00 of the
    /// previous day (house convention, §10.2 / build_plan). Both renderings are the same wm value.
    /// </summary>
    public DateTime MilestoneToDateTime(int wm, MilestoneKind kind, DateOnly day0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(wm);
        if (kind == MilestoneKind.End && wm > 0 && wm % MinutesPerDay == 0)
        {
            return EndOfDay((wm / MinutesPerDay) - 1, day0);
        }

        return WmToDateTime(wm, day0);
    }
}
