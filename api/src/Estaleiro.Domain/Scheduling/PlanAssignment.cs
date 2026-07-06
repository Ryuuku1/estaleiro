namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// One task's distribution output: absolute start day (from project day 0), duration in working
/// days and its predecessor links (day lags). Mirrors the reference pipeline's per-task record.
/// </summary>
public sealed record PlanAssignment(
    int StartDay,
    int DurationDays,
    IReadOnlyList<DayLink> Predecessors,
    bool IsMilestone = false);
