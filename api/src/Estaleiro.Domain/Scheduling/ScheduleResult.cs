namespace Estaleiro.Domain.Scheduling;

/// <summary>Computed schedule for one task. All values in working minutes from project start.</summary>
public readonly record struct TaskSchedule(
    int StartWm,
    int FinishWm,
    int LateStartWm,
    int LateFinishWm,
    int TotalSlackWm,
    int FreeSlackWm,
    bool IsCritical);

/// <summary>Output of a <see cref="CpmScheduler"/> run.</summary>
public sealed class ScheduleResult
{
    internal ScheduleResult(
        IReadOnlyDictionary<int, TaskSchedule> tasks,
        int projectStartWm,
        int projectFinishWm,
        int forwardIterations,
        int backwardIterations)
    {
        Tasks = tasks;
        ProjectStartWm = projectStartWm;
        ProjectFinishWm = projectFinishWm;
        ForwardIterations = forwardIterations;
        BackwardIterations = backwardIterations;
    }

    /// <summary>Computed schedule per task id.</summary>
    public IReadOnlyDictionary<int, TaskSchedule> Tasks { get; }

    public int ProjectStartWm { get; }

    /// <summary>The backward-pass anchor: max computed finish, unless pinned via options.</summary>
    public int ProjectFinishWm { get; }

    /// <summary>Fixed-point iterations the forward pass needed to converge.</summary>
    public int ForwardIterations { get; }

    /// <summary>Fixed-point iterations the backward pass needed to converge.</summary>
    public int BackwardIterations { get; }
}
