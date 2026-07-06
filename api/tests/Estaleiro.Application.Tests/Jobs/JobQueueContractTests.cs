using Estaleiro.Application.Jobs;

namespace Estaleiro.Application.Tests.Jobs;

/// <summary>
/// Exercises the <see cref="IJobQueue"/> port contract against the fake, pinning down the
/// behavior every implementation (in-process channel today, external worker later) must honor.
/// </summary>
public sealed class JobQueueContractTests
{
    private readonly FakeJobQueue _queue = new();

    [Fact]
    public async Task Enqueue_returns_a_unique_id_per_job()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var first = await _queue.EnqueueAsync("export.mspdi", cancellationToken: cancellationToken);
        var second = await _queue.EnqueueAsync("export.mspdi", cancellationToken: cancellationToken);

        Assert.NotEqual(Guid.Empty, first);
        Assert.NotEqual(Guid.Empty, second);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task Enqueue_records_type_and_payload_in_order()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var first = await _queue.EnqueueAsync("import.boq", """{"path":"a.xlsx"}""", cancellationToken);
        var second = await _queue.EnqueueAsync("export.pdf", payloadJson: null, cancellationToken);

        Assert.Collection(
            _queue.Enqueued,
            job =>
            {
                Assert.Equal(first, job.Id);
                Assert.Equal("import.boq", job.JobType);
                Assert.Equal("""{"path":"a.xlsx"}""", job.PayloadJson);
            },
            job =>
            {
                Assert.Equal(second, job.Id);
                Assert.Equal("export.pdf", job.JobType);
                Assert.Null(job.PayloadJson);
            });
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Enqueue_rejects_blank_job_types(string jobType)
        => await Assert.ThrowsAsync<ArgumentException>(
            () => _queue.EnqueueAsync(jobType, cancellationToken: TestContext.Current.CancellationToken).AsTask());

    [Fact]
    public async Task Enqueue_rejects_null_job_type()
        => await Assert.ThrowsAsync<ArgumentNullException>(
            () => _queue.EnqueueAsync(null!, cancellationToken: TestContext.Current.CancellationToken).AsTask());

    [Fact]
    public async Task Enqueue_honors_cancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _queue.EnqueueAsync("export.mspdi", cancellationToken: cancellation.Token).AsTask());
        Assert.Empty(_queue.Enqueued);
    }
}
