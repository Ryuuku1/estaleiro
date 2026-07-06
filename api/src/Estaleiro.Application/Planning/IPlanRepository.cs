namespace Estaleiro.Application.Planning;

/// <summary>
/// Plan persistence port (§9 <c>IPlanRepository</c>): loads revision snapshots keyed by doc ids
/// and applies atomic mutation batches. Doc ids are persisted per row and stay stable across
/// every operation.
/// </summary>
public interface IPlanRepository
{
    /// <summary>Loads a revision snapshot, or null when the revision does not exist.</summary>
    Task<PlanSnapshot?> GetAsync(Guid revisionId, CancellationToken cancellationToken);

    /// <summary>Loads the head (highest-numbered) revision of a tender, or null when absent.</summary>
    Task<PlanSnapshot?> GetHeadAsync(Guid tenderId, CancellationToken cancellationToken);

    /// <summary>Applies <paramref name="batch"/> atomically (task writes, link changes, audit entry).</summary>
    Task ApplyAsync(Guid revisionId, PlanUpdateBatch batch, CancellationToken cancellationToken);

    /// <summary>
    /// Reassigns display order (<c>order_index</c>) from <paramref name="orderedDocIds"/> — the full
    /// new document order. Validates it is a permutation of the revision's ids that keeps every parent
    /// before its descendants; throws <see cref="ApplicationRuleException"/> otherwise.
    /// </summary>
    Task ReorderAsync(
        Guid revisionId, IReadOnlyList<int> orderedDocIds, Guid? userId, CancellationToken cancellationToken);
}
