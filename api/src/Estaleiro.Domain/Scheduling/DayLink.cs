namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// A predecessor dependency expressed in whole working days — the unit of the §10.1 duration
/// distributor. Convert to the engine's working-minute representation with <see cref="ToTaskLink"/>.
/// </summary>
public readonly record struct DayLink(int PredecessorId, LinkType Type, int LagDays)
{
    /// <summary>Converts the day-based lag to working minutes using <paramref name="calendar"/>.</summary>
    public TaskLink ToTaskLink(WorkCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        return new TaskLink(PredecessorId, Type, calendar.DaysToWm(LagDays));
    }
}
