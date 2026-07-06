namespace Estaleiro.Domain.Scheduling;

/// <summary>Options for <see cref="CpmScheduler"/>. Defaults match the validated reference run.</summary>
public sealed record ScheduleOptions
{
    public static ScheduleOptions Default { get; } = new();

    /// <summary>Project start on the working-minute axis (floor for every task). Default 0.</summary>
    public int ProjectStartWm { get; init; }

    /// <summary>
    /// Backward-pass anchor. Default (null) uses the computed project finish
    /// (max task finish). Set explicitly to compute slack against a pinned contractual end.
    /// </summary>
    public int? ProjectFinishWm { get; init; }

    /// <summary>Critical = TotalSlackWm ≤ this threshold (FR-4.2). Default 0.</summary>
    public int CriticalSlackThresholdWm { get; init; }

    /// <summary>
    /// Fixed-point iteration cap for each pass. The reference 1,499-task plan converges in ~17
    /// iterations; exceeding the cap throws <see cref="ScheduleConvergenceException"/>.
    /// </summary>
    public int MaxIterations { get; init; } = 200;
}
