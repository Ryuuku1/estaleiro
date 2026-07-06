namespace Estaleiro.Application.Jobs;

/// <summary>A background job as read from persistence (raw result JSON kept for the caller to parse).</summary>
public sealed record JobRecord(
    Guid Id, string Type, string Status, int Progress, string? Error, string? ResultJson);

/// <summary>Read side of the job store (status polling + SSE); §9 port.</summary>
public interface IJobStore
{
    Task<JobRecord?> GetAsync(Guid jobId, CancellationToken cancellationToken);
}
