using Estaleiro.Application.Jobs;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Jobs;

/// <summary>EF Core read side of the job store (status polling + SSE).</summary>
public sealed class JobStore(EstaleiroDbContext dbContext) : IJobStore
{
    public async Task<JobRecord?> GetAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await dbContext.Jobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);
        return job is null
            ? null
            : new JobRecord(job.Id, job.Type, ToContract(job.Status), job.Progress, job.Error, job.Result);
    }

    private static string ToContract(JobStatus status) => status switch
    {
        JobStatus.Queued => JobStatuses.Queued,
        JobStatus.Running => JobStatuses.Running,
        JobStatus.Done => JobStatuses.Done,
        JobStatus.Failed => JobStatuses.Failed,
        _ => JobStatuses.Queued,
    };
}
