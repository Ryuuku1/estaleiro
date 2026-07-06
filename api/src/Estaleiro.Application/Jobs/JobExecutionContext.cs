namespace Estaleiro.Application.Jobs;

/// <summary>Reports job progress as a percentage clamped to 0–100.</summary>
public delegate Task JobProgressReporter(int percent, CancellationToken cancellationToken);

/// <summary>Everything a <see cref="IJobHandler"/> receives about the job it is executing.</summary>
public sealed class JobExecutionContext
{
    /// <summary>Persistent id of the job row.</summary>
    public required Guid JobId { get; init; }

    /// <summary>The JSON payload supplied at enqueue time, if any.</summary>
    public string? PayloadJson { get; init; }

    /// <summary>Persists a progress percentage visible to job-status pollers.</summary>
    public required JobProgressReporter ReportProgressAsync { get; init; }
}
