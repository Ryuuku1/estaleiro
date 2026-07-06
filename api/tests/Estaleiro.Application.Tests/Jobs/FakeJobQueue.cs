using Estaleiro.Application.Jobs;

namespace Estaleiro.Application.Tests.Jobs;

/// <summary>
/// In-memory <see cref="IJobQueue"/> test double honoring the port contract: non-blank job
/// type, unique ids, FIFO recording of what was enqueued.
/// </summary>
public sealed class FakeJobQueue : IJobQueue
{
    private readonly List<EnqueuedJob> _enqueued = [];

    public sealed record EnqueuedJob(Guid Id, string JobType, string? PayloadJson);

    public IReadOnlyList<EnqueuedJob> Enqueued => _enqueued;

    public ValueTask<Guid> EnqueueAsync(
        string jobType, string? payloadJson = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobType);
        cancellationToken.ThrowIfCancellationRequested();

        var id = Guid.NewGuid();
        _enqueued.Add(new EnqueuedJob(id, jobType, payloadJson));
        return ValueTask.FromResult(id);
    }
}
