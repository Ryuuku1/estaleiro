namespace Estaleiro.Application.Planning;

/// <summary>
/// Use case: <c>PUT /plan/revisions/{id}/chapters/{taskId}/window</c> — sets a chapter's
/// duration window (FR-3.2). The target row must be a summary.
/// </summary>
public sealed class SetChapterWindow(IPlanRepository repository)
{
    /// <summary>Returns false when the revision or task does not exist.</summary>
    public async Task<bool> ExecuteAsync(
        Guid revisionId, int taskDocId, ChapterWindowRequest request, Guid? userId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var snapshot = await repository.GetAsync(revisionId, cancellationToken);
        var task = snapshot?.Tasks.FirstOrDefault(t => t.DocId == taskDocId);
        if (snapshot is null || task is null)
        {
            return false;
        }

        if (!task.IsSummary)
        {
            throw new ApplicationRuleException(
                "NOT_A_CHAPTER", $"Task {taskDocId} is not a summary row; windows apply to chapters only.");
        }

        await repository.ApplyAsync(revisionId, new PlanUpdateBatch
        {
            Tasks =
            [
                new PlanTaskWrite
                {
                    DocId = taskDocId,
                    SetWindow = true,
                    WindowStartDay = request.StartDay,
                    WindowDurationDays = request.DurationDays,
                },
            ],
            AuditAction = "plan.window_set",
            UserId = userId,
        }, cancellationToken);
        return true;
    }
}

/// <summary>Use case: <c>DELETE /plan/revisions/{id}/chapters/{taskId}/window</c> — clears the window.</summary>
public sealed class ClearChapterWindow(IPlanRepository repository)
{
    /// <summary>Returns false when the revision or task does not exist.</summary>
    public async Task<bool> ExecuteAsync(
        Guid revisionId, int taskDocId, Guid? userId, CancellationToken cancellationToken)
    {
        var snapshot = await repository.GetAsync(revisionId, cancellationToken);
        var task = snapshot?.Tasks.FirstOrDefault(t => t.DocId == taskDocId);
        if (snapshot is null || task is null)
        {
            return false;
        }

        await repository.ApplyAsync(revisionId, new PlanUpdateBatch
        {
            Tasks = [new PlanTaskWrite { DocId = taskDocId, SetWindow = true }],
            AuditAction = "plan.window_cleared",
            UserId = userId,
        }, cancellationToken);
        return true;
    }
}
