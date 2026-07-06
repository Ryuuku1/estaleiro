namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// How a zero-duration milestone renders on the timestamp axis (§10.2). Both kinds occupy the
/// same working-minute position; only the DateTime rendering differs.
/// </summary>
public enum MilestoneKind
{
    /// <summary>Rendered at 08:00 of its day (e.g. the consignação start milestone).</summary>
    Start = 0,

    /// <summary>
    /// Rendered at 17:00 of the previous day when it sits on a day boundary after day 0
    /// (e.g. chapter-end and CONCLUSÃO milestones).
    /// </summary>
    End = 1,
}
