namespace Estaleiro.Application.Planning;

/// <summary>
/// Use case: <c>PUT /plan/revisions/{id}/tasks/{taskId}</c> — edits name, duration and/or the
/// pin flag of one row, then re-runs CPM so persisted dates stay consistent (FR-3.3/FR-4.4).
/// </summary>
public sealed class UpdatePlanTask(IPlanRepository repository)
{
    public async Task<TaskDto?> ExecuteAsync(
        Guid revisionId, int taskDocId, UpdateTaskRequest request, Guid? userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var snapshot = await repository.GetAsync(revisionId, cancellationToken);
        var task = snapshot?.Tasks.FirstOrDefault(t => t.DocId == taskDocId);
        if (snapshot is null || task is null)
        {
            return null;
        }

        int? durationWm = null;
        if (request.DurationDays is double days)
        {
            if (task.IsSummary)
            {
                throw new ApplicationRuleException(
                    "SUMMARY_DURATION", "A summary row's duration rolls up from its children and cannot be set.");
            }

            durationWm = PlanDtoMapper.DaysToWm(days);
            if (task.IsMilestone && durationWm != 0)
            {
                throw new ApplicationRuleException(
                    "MILESTONE_DURATION", "A milestone must keep zero duration.");
            }
        }

        var durationOverrides = durationWm is int wm
            ? new Dictionary<int, int> { [taskDocId] = wm }
            : [];
        var updatedTasks = PlanSchedulingHelper.WithDurations(snapshot.Tasks, durationOverrides);
        var scheduleWrites = PlanSchedulingHelper.ComputeScheduleWrites(updatedTasks, snapshot.Links);

        var writes = scheduleWrites
            .Select(w => w.DocId == taskDocId
                ? w with { Name = request.Name, DurationWm = durationWm, Pinned = request.Pinned }
                : w)
            .ToList();

        await repository.ApplyAsync(revisionId, new PlanUpdateBatch
        {
            Tasks = writes,
            AuditAction = "plan.task_updated",
            UserId = userId,
        }, cancellationToken);

        var updated = await repository.GetAsync(revisionId, cancellationToken);
        var updatedTask = updated!.Tasks.First(t => t.DocId == taskDocId);
        return PlanDtoMapper.ToDto(updatedTask);
    }
}
