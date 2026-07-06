namespace Estaleiro.Application.Planning;

/// <summary>
/// Use case: <c>POST /plan/revisions/{id}/schedule</c> — CPM only (FR-4.1/4.2): forward +
/// backward pass over the current durations/links, persisting dates, slack and the critical flag.
/// </summary>
public sealed class SchedulePlan(IPlanRepository repository)
{
    public async Task<PlanDto?> ExecuteAsync(Guid revisionId, Guid? userId, CancellationToken cancellationToken)
    {
        var snapshot = await repository.GetAsync(revisionId, cancellationToken);
        if (snapshot is null)
        {
            return null;
        }

        var writes = PlanSchedulingHelper.ComputeScheduleWrites(snapshot.Tasks, snapshot.Links);
        await repository.ApplyAsync(revisionId, new PlanUpdateBatch
        {
            Tasks = writes,
            AuditAction = "plan.scheduled",
            UserId = userId,
        }, cancellationToken);

        var updated = await repository.GetAsync(revisionId, cancellationToken);
        return PlanDtoMapper.ToDto(updated!);
    }
}
