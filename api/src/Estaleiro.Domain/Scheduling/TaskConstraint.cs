namespace Estaleiro.Domain.Scheduling;

/// <summary>Scheduling constraint kinds supported by the engine (FR-4.3).</summary>
public enum ConstraintType
{
    /// <summary>Default: the task starts as early as its links and parent allow.</summary>
    AsSoonAsPossible = 0,

    /// <summary>The task cannot start before a fixed working-minute position (SNET).</summary>
    StartNoEarlierThan = 1,
}

/// <summary>
/// A task constraint: <see cref="Asap"/> (default) or <see cref="StartNoEarlierThan"/> with a
/// working-minute floor. Used to pin the consignação milestone at the real consignação date (§5).
/// </summary>
public readonly record struct TaskConstraint(ConstraintType Type, int SnetWm)
{
    /// <summary>As-soon-as-possible (the default for <c>default(TaskConstraint)</c>).</summary>
    public static TaskConstraint Asap => default;

    /// <summary>Start-no-earlier-than at <paramref name="snetWm"/> working minutes from project start.</summary>
    public static TaskConstraint StartNoEarlierThan(int snetWm) => new(ConstraintType.StartNoEarlierThan, snetWm);
}
