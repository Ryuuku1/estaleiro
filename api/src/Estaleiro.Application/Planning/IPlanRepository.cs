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
}
