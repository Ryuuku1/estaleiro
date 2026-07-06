namespace Estaleiro.Application.Planning;

/// <summary>
/// Use case: <c>POST /plan/revisions/{id}/reorder</c> (FR-3.1) — persists a new document order for
/// the revision's tasks (drag / move up-down). Order-only: links, durations and dates are untouched.
/// </summary>
public sealed class ReorderPlanTasks(IPlanRepository repository)
{
    public async Task<PlanDto?> ExecuteAsync(
        Guid revisionId, IReadOnlyList<int> orderedIds, Guid? userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orderedIds);

        var snapshot = await repository.GetAsync(revisionId, cancellationToken);
        if (snapshot is null)
        {
            return null;
        }

        await repository.ReorderAsync(revisionId, orderedIds, userId, cancellationToken);
        var updated = await repository.GetAsync(revisionId, cancellationToken);
        return PlanDtoMapper.ToDto(updated!);
    }
}
