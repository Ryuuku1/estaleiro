namespace Estaleiro.Application.Jobs;

/// <summary>
/// Executes jobs of a single <see cref="JobType"/>. Implementations are registered in DI and
/// resolved by the worker per job; throwing marks the job <c>failed</c> with the exception message.
/// </summary>
public interface IJobHandler
{
    /// <summary>The job type this handler executes (matched ordinally against the queued type).</summary>
    string JobType { get; }

    /// <summary>Runs the job and returns an optional JSON result stored as <c>jsonb</c>.</summary>
    Task<string?> ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken);
}
