namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// Thrown when the plan's dependency structure is circular (FR-3.4). Summary links count against
/// all descendants of the summary, exactly like MS Project. <see cref="CyclePath"/> lists the task
/// ids along one offending cycle, first id repeated at the end.
/// </summary>
public sealed class CircularDependencyException : InvalidOperationException
{
    public CircularDependencyException()
    {
    }

    public CircularDependencyException(string message)
        : base(message)
    {
    }

    public CircularDependencyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public CircularDependencyException(string message, IReadOnlyList<int> cyclePath)
        : base(message)
    {
        CyclePath = cyclePath;
    }

    /// <summary>Task ids along the detected cycle (first id repeated at the end).</summary>
    public IReadOnlyList<int> CyclePath { get; } = [];
}
