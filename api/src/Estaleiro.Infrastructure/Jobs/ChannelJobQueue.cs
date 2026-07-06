using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;
using Estaleiro.Application.Abstractions;
using Estaleiro.Application.Jobs;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Estaleiro.Infrastructure.Jobs;

/// <summary>
/// In-process <see cref="IJobQueue"/> (§9 background jobs): persists the job row first
/// (status <c>queued</c>), then signals the worker through a bounded channel. The row is the
/// durable source of truth — the channel is only a wake-up; <see cref="JobWorker"/> recovers
/// queued rows on startup.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix",
    Justification = "Implements the IJobQueue port fixed by APP_PROMPT §9, and it does model a queue.")]
public sealed class ChannelJobQueue(IServiceScopeFactory scopeFactory, IClock clock) : IJobQueue
{
    /// <summary>Bounded so runaway producers apply backpressure instead of exhausting memory.</summary>
    internal const int Capacity = 256;

    private readonly Channel<Guid> _channel = Channel.CreateBounded<Guid>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
        });

    /// <summary>Consumed exclusively by <see cref="JobWorker"/>.</summary>
    internal ChannelReader<Guid> Reader => _channel.Reader;

    public async ValueTask<Guid> EnqueueAsync(
        string jobType, string? payloadJson = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobType);

        var job = new Job
        {
            Id = Guid.NewGuid(),
            Type = jobType,
            Status = JobStatus.Queued,
            Progress = 0,
            Payload = payloadJson,
            CreatedAt = clock.UtcNow,
        };

        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<EstaleiroDbContext>();
            dbContext.Jobs.Add(job);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await _channel.Writer.WriteAsync(job.Id, cancellationToken);
        return job.Id;
    }
}
