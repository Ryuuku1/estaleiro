using Estaleiro.Application;
using Estaleiro.Application.Jobs;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Estaleiro.Infrastructure.Tests.Persistence;

/// <summary>
/// End-to-end job state machine through the real DI wiring (queue + hosted worker + Postgres):
/// queued → running (with persisted progress) → done | failed.
/// </summary>
[Collection(PersistenceCollection.Name)]
public sealed class JobWorkerTests(PostgresFixture fixture)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private sealed class DelegateJobHandler(
        string jobType, Func<JobExecutionContext, CancellationToken, Task<string?>> execute) : IJobHandler
    {
        public string JobType => jobType;

        public Task<string?> ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken)
            => execute(context, cancellationToken);
    }

    private IHost BuildHost(params IJobHandler[] handlers)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = fixture.ConnectionString,
        });
        builder.Services.AddEstaleiroApplication();
        builder.Services.AddEstaleiroInfrastructure(builder.Configuration);
        foreach (var handler in handlers)
        {
            builder.Services.AddSingleton(handler);
        }

        return builder.Build();
    }

    private async Task<Job> WaitForJobAsync(
        Guid jobId, Func<Job, bool> predicate, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + Timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using (var context = fixture.CreateContext())
            {
                var job = await context.Jobs.AsNoTracking()
                    .SingleOrDefaultAsync(j => j.Id == jobId, cancellationToken);
                if (job is not null && predicate(job))
                {
                    return job;
                }
            }

            await Task.Delay(PollInterval, cancellationToken);
        }

        throw new TimeoutException($"Job {jobId} did not reach the expected state within {Timeout}.");
    }

    [Fact]
    public async Task Job_transitions_queued_running_done_with_persisted_progress()
    {
        fixture.SkipUnlessAvailable();
        var cancellationToken = TestContext.Current.CancellationToken;

        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new DelegateJobHandler("test.success", async (context, ct) =>
        {
            await context.ReportProgressAsync(42, ct);
            await release.Task.WaitAsync(ct);
            return """{"exported":true}""";
        });

        using var host = BuildHost(handler);
        await host.StartAsync(cancellationToken);
        try
        {
            var queue = host.Services.GetRequiredService<IJobQueue>();
            var jobId = await queue.EnqueueAsync("test.success", """{"tenderId":1}""", cancellationToken);

            // Observe the intermediate state: running, with the handler's progress persisted.
            var running = await WaitForJobAsync(
                jobId, j => j.Status == JobStatus.Running && j.Progress == 42, cancellationToken);
            Assert.NotNull(running.StartedAt);
            Assert.Null(running.FinishedAt);
            Assert.Equal("""{"tenderId": 1}""", running.Payload); // jsonb normalizes spacing

            release.SetResult();

            var done = await WaitForJobAsync(jobId, j => j.Status == JobStatus.Done, cancellationToken);
            Assert.Equal(100, done.Progress);
            Assert.NotNull(done.StartedAt);
            Assert.NotNull(done.FinishedAt);
            Assert.Null(done.Error);
            Assert.NotNull(done.Result);
            Assert.Contains("exported", done.Result);
        }
        finally
        {
            await host.StopAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task Failing_handler_marks_job_failed_with_error()
    {
        fixture.SkipUnlessAvailable();
        var cancellationToken = TestContext.Current.CancellationToken;

        var handler = new DelegateJobHandler("test.failure",
            (_, _) => throw new InvalidOperationException("the MPP file is corrupted"));

        using var host = BuildHost(handler);
        await host.StartAsync(cancellationToken);
        try
        {
            var queue = host.Services.GetRequiredService<IJobQueue>();
            var jobId = await queue.EnqueueAsync("test.failure", cancellationToken: cancellationToken);

            var failed = await WaitForJobAsync(jobId, j => j.Status == JobStatus.Failed, cancellationToken);
            Assert.Equal("the MPP file is corrupted", failed.Error);
            Assert.NotNull(failed.StartedAt);
            Assert.NotNull(failed.FinishedAt);
            Assert.Null(failed.Result);
        }
        finally
        {
            await host.StopAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task Unknown_job_type_fails_instead_of_hanging()
    {
        fixture.SkipUnlessAvailable();
        var cancellationToken = TestContext.Current.CancellationToken;

        using var host = BuildHost();
        await host.StartAsync(cancellationToken);
        try
        {
            var queue = host.Services.GetRequiredService<IJobQueue>();
            var jobId = await queue.EnqueueAsync("test.no-such-handler", cancellationToken: cancellationToken);

            var failed = await WaitForJobAsync(jobId, j => j.Status == JobStatus.Failed, cancellationToken);
            Assert.Contains("No handler registered", failed.Error);
        }
        finally
        {
            await host.StopAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task Queued_jobs_left_by_a_previous_process_are_recovered_on_startup()
    {
        fixture.SkipUnlessAvailable();
        var cancellationToken = TestContext.Current.CancellationToken;

        // Simulate a crash: a queued row exists but no worker ever saw it.
        var orphanId = Guid.NewGuid();
        await using (var context = fixture.CreateContext())
        {
            context.Jobs.Add(new Job
            {
                Id = orphanId,
                Type = "test.recovered",
                Status = JobStatus.Queued,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await context.SaveChangesAsync(cancellationToken);
        }

        var handler = new DelegateJobHandler("test.recovered",
            (_, _) => Task.FromResult<string?>("""{"recovered":true}"""));

        using var host = BuildHost(handler);
        await host.StartAsync(cancellationToken);
        try
        {
            var done = await WaitForJobAsync(orphanId, j => j.Status == JobStatus.Done, cancellationToken);
            Assert.Contains("recovered", done.Result);
        }
        finally
        {
            await host.StopAsync(cancellationToken);
        }
    }
}
