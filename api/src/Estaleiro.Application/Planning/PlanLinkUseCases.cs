using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Application.Planning;

/// <summary>
/// Use case: <c>POST /plan/revisions/{id}/links</c> — creates a dependency link (FR-3.4).
/// Cycles are rejected before persisting: the CPM engine's structural detection throws
/// <see cref="CircularDependencyException"/> (carrying the cycle path), which the API maps
/// to 409 ProblemDetails.
/// </summary>
public sealed class AddPlanLink(IPlanRepository repository)
{
    public async Task<LinkDto?> ExecuteAsync(
        Guid revisionId, CreateLinkRequest request, Guid? userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var snapshot = await repository.GetAsync(revisionId, cancellationToken);
        if (snapshot is null)
        {
            return null;
        }

        var docIds = snapshot.Tasks.Select(t => t.DocId).ToHashSet();
        if (!docIds.Contains(request.PredecessorId))
        {
            throw new ApplicationRuleException(
                "UNKNOWN_TASK", $"Predecessor task {request.PredecessorId} does not exist in this revision.");
        }

        if (!docIds.Contains(request.SuccessorId))
        {
            throw new ApplicationRuleException(
                "UNKNOWN_TASK", $"Successor task {request.SuccessorId} does not exist in this revision.");
        }

        if (snapshot.Links.Any(l =>
                l.PredecessorDocId == request.PredecessorId && l.SuccessorDocId == request.SuccessorId))
        {
            throw new ApplicationRuleException(
                "DUPLICATE_LINK",
                $"A link {request.PredecessorId} → {request.SuccessorId} already exists.",
                409);
        }

        var link = new PlanLinkSnapshot(
            request.PredecessorId,
            request.SuccessorId,
            LinkTypeExtensions.ParseAbbreviation(request.Type),
            PlanDtoMapper.DaysToWm(request.LagDays));

        // Schedules with the new link — throws CircularDependencyException on a cycle (→ 409).
        var updatedLinks = snapshot.Links.Append(link).ToList();
        var scheduleWrites = PlanSchedulingHelper.ComputeScheduleWrites(snapshot.Tasks, updatedLinks);

        await repository.ApplyAsync(revisionId, new PlanUpdateBatch
        {
            Tasks = scheduleWrites,
            AddLinks = [link],
            AuditAction = "plan.link_added",
            UserId = userId,
        }, cancellationToken);

        return PlanDtoMapper.ToDto(link);
    }
}

/// <summary>Use case: <c>DELETE /plan/revisions/{id}/links?predecessorId=&amp;successorId=&amp;type=</c>.</summary>
public sealed class RemovePlanLink(IPlanRepository repository)
{
    /// <summary>Returns false when the revision or the link does not exist.</summary>
    public async Task<bool> ExecuteAsync(
        Guid revisionId, int predecessorDocId, int successorDocId, string? type, Guid? userId,
        CancellationToken cancellationToken)
    {
        var snapshot = await repository.GetAsync(revisionId, cancellationToken);
        if (snapshot is null)
        {
            return false;
        }

        var typeFilter = type is null ? (LinkType?)null : LinkTypeExtensions.ParseAbbreviation(type);
        var link = snapshot.Links.FirstOrDefault(l =>
            l.PredecessorDocId == predecessorDocId
            && l.SuccessorDocId == successorDocId
            && (typeFilter is null || l.Type == typeFilter));
        if (link is null)
        {
            return false;
        }

        var remaining = snapshot.Links.Where(l => l != link).ToList();
        var scheduleWrites = PlanSchedulingHelper.ComputeScheduleWrites(snapshot.Tasks, remaining);

        await repository.ApplyAsync(revisionId, new PlanUpdateBatch
        {
            Tasks = scheduleWrites,
            RemoveLinks = [new PlanLinkKey(predecessorDocId, successorDocId)],
            AuditAction = "plan.link_removed",
            UserId = userId,
        }, cancellationToken);
        return true;
    }
}
