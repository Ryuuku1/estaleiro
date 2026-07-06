namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// Thrown when a scheduling pass does not reach a fixed point within
/// <see cref="ScheduleOptions.MaxIterations"/> iterations.
/// </summary>
public sealed class ScheduleConvergenceException : InvalidOperationException
{
    public ScheduleConvergenceException()
    {
    }

    public ScheduleConvergenceException(string message)
        : base(message)
    {
    }

    public ScheduleConvergenceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
