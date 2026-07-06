using System.Diagnostics.CodeAnalysis;

namespace Estaleiro.Application.Jobs;

/// <summary>
/// Background-job port (§9): enqueues durable jobs executed by the in-process worker
/// (an <c>IHostedService</c> in Infrastructure at MVP; swappable for a separate worker
/// service later without touching Application code).
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix",
    Justification = "IJobQueue is the port name fixed by APP_PROMPT §9, and it does model a queue.")]
public interface IJobQueue
{
    /// <summary>
    /// Persists a job of <paramref name="jobType"/> in the <c>queued</c> state and schedules it
    /// for execution. Returns the job id used to poll status.
    /// </summary>
    /// <param name="jobType">Handler discriminator, e.g. <c>"export.mspdi"</c>. Must be non-blank.</param>
    /// <param name="payloadJson">Optional JSON payload stored as <c>jsonb</c> and handed to the handler.</param>
    /// <param name="cancellationToken">Cancels waiting for queue capacity, not the job itself.</param>
    ValueTask<Guid> EnqueueAsync(string jobType, string? payloadJson = null, CancellationToken cancellationToken = default);
}
