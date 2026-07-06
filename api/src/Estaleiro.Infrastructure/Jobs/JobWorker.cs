using Estaleiro.Application.Abstractions;
using Estaleiro.Application.Jobs;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Estaleiro.Infrastructure.Jobs;

/// <summary>
/// In-process job worker (§9): drains <see cref="ChannelJobQueue"/> and drives each job row
/// through queued → running → done | failed, persisting progress along the way. Deliberately
/// resilient at startup — a missing database must never prevent the API from serving /health.
/// </summary>
public sealed partial class JobWorker(
    ChannelJobQueue queue,
    IServiceScopeFactory scopeFactory,
    IClock clock,
    ILogger<JobWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RecoverQueuedJobsAsync(stoppingToken);

        await foreach (var jobId in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(jobId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                LogProcessingFailure(logger, exception, jobId);
            }
        }
    }

    /// <summary>
    /// Re-enqueues rows left in <c>queued</c> by a previous process (restart/redeploy). Best
    /// effort: if the database is unreachable the worker keeps serving the channel regardless.
    /// </summary>
    private async Task RecoverQueuedJobsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<EstaleiroDbContext>();
            var queuedIds = await dbContext.Jobs
                .Where(j => j.Status == JobStatus.Queued)
                .OrderBy(j => j.CreatedAt)
                .Select(j => j.Id)
                .Take(ChannelJobQueue.Capacity)
                .ToListAsync(cancellationToken);

            foreach (var jobId in queuedIds)
            {
                await ProcessAsync(jobId, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogRecoveryFailure(logger, exception);
        }
    }

    private async Task ProcessAsync(Guid jobId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<EstaleiroDbContext>();

        var job = await dbContext.Jobs.SingleOrDefaultAsync(j => j.Id == jobId, cancellationToken);
        if (job is null || job.Status != JobStatus.Queued)
        {
            return;
        }

        job.Status = JobStatus.Running;
        job.StartedAt = clock.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        LogJobStarted(logger, job.Id, job.Type);

        try
        {
            var handlers = scope.ServiceProvider.GetRequiredService<IEnumerable<IJobHandler>>();
            var handler = handlers.FirstOrDefault(h => string.Equals(h.JobType, job.Type, StringComparison.Ordinal))
                ?? throw new InvalidOperationException($"No handler registered for job type '{job.Type}'.");

            var context = new JobExecutionContext
            {
                JobId = job.Id,
                PayloadJson = job.Payload,
                ReportProgressAsync = async (percent, ct) =>
                {
                    job.Progress = Math.Clamp(percent, 0, 100);
                    await dbContext.SaveChangesAsync(ct);
                },
            };

            var result = await handler.ExecuteAsync(context, cancellationToken);

            job.Status = JobStatus.Done;
            job.Progress = 100;
            job.Result = result;
            job.FinishedAt = clock.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            LogJobDone(logger, job.Id, job.Type);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            job.Status = JobStatus.Failed;
            job.Error = exception.Message;
            job.FinishedAt = clock.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            LogJobFailed(logger, exception, job.Id, job.Type);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} ({JobType}) started.")]
    private static partial void LogJobStarted(ILogger logger, Guid jobId, string jobType);

    [LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} ({JobType}) completed.")]
    private static partial void LogJobDone(ILogger logger, Guid jobId, string jobType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Job {JobId} ({JobType}) failed.")]
    private static partial void LogJobFailed(ILogger logger, Exception exception, Guid jobId, string jobType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Processing job {JobId} failed outside the handler.")]
    private static partial void LogProcessingFailure(ILogger logger, Exception exception, Guid jobId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Queued-job recovery failed; continuing without recovery.")]
    private static partial void LogRecoveryFailure(ILogger logger, Exception exception);
}
