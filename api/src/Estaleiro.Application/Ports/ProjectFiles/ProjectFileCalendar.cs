namespace Estaleiro.Application.Ports.ProjectFiles;

/// <summary>A working-time window within a day (e.g. 08:00–12:00).</summary>
public sealed record WorkingTimeRange(TimeOnly Start, TimeOnly End)
{
    /// <summary>Length of the window in minutes.</summary>
    public int Minutes => (int)(End - Start).TotalMinutes;
}

/// <summary>Working pattern of one weekday.</summary>
public sealed record ProjectFileWeekDay(DayOfWeek Day, bool IsWorking, IReadOnlyList<WorkingTimeRange> WorkingTimes);

/// <summary>
/// A calendar exception over a date range: non-working when <paramref name="WorkingTimes"/>
/// is empty, otherwise the replacement working times (FR-3.5).
/// </summary>
public sealed record ProjectFileCalendarExceptionRange(
    DateOnly FromDate,
    DateOnly ToDate,
    bool IsWorking,
    IReadOnlyList<WorkingTimeRange> WorkingTimes);

/// <summary>
/// The project's base calendar: per-weekday working times plus exceptions. The §5 house
/// calendar is 7 working days × (08:00–12:00 + 13:00–17:00) with zero exceptions.
/// </summary>
public sealed record ProjectFileCalendar(
    string Name,
    IReadOnlyList<ProjectFileWeekDay> WeekDays,
    IReadOnlyList<ProjectFileCalendarExceptionRange> Exceptions)
{
    /// <summary>
    /// Working minutes of one working day (the wm-axis day length, 480 on the house calendar).
    /// Derived from the first working weekday; 480 when the calendar has no working day.
    /// </summary>
    public int MinutesPerDay
    {
        get
        {
            foreach (var day in WeekDays)
            {
                if (day.IsWorking && day.WorkingTimes.Count > 0)
                {
                    return day.WorkingTimes.Sum(r => r.Minutes);
                }
            }

            return 480;
        }
    }
}
