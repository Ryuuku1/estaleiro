using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Application.Planning;

/// <summary>
/// One plan row as loaded from persistence. <see cref="DocId"/> is the stable MS Project-style
/// 1-based document-order id (persisted, never recomputed); <see cref="Uid"/> is the database key.
/// Working-minute values use the Domain engine's time axis (480 wm/day house calendar).
/// </summary>
public sealed record PlanTaskSnapshot(
    Guid Uid,
    int DocId,
    int? ParentDocId,
    int OrderIndex,
    int OutlineLevel,
    string Name,
    string? ArticleCode,
    decimal? Quantity,
    string? Unit,
    decimal? UnitPrice,
    int DurationWm,
    bool IsMilestone,
    MilestoneKind? MilestoneKind,
    bool IsSummary,
    bool Pinned,
    int? WindowStartDay,
    int? WindowDurationDays,
    int? ScheduledStartWm,
    int? ScheduledFinishWm,
    int? TotalSlackWm,
    bool IsCritical)
{
    public bool HasWindow => WindowStartDay is not null && WindowDurationDays is not null;
}

/// <summary>One dependency link between two rows of the same revision (doc ids).</summary>
public sealed record PlanLinkSnapshot(int PredecessorDocId, int SuccessorDocId, LinkType Type, int LagWm);

/// <summary>A full read snapshot of one plan revision plus the tender facts use cases need.</summary>
public sealed record PlanSnapshot(
    Guid RevisionId,
    int RevisionNumber,
    string Cause,
    Guid TenderId,
    int PrazoDays,
    DateOnly? ProjectStart,
    IReadOnlyList<PlanTaskSnapshot> Tasks,
    IReadOnlyList<PlanLinkSnapshot> Links);

/// <summary>Identifies a link for removal (one link per pair, MS Project semantics).</summary>
public sealed record PlanLinkKey(int PredecessorDocId, int SuccessorDocId);

/// <summary>
/// A partial write to one plan row. Nullable fields are "set when non-null"; window and schedule
/// blocks are applied only when their <c>Set*</c> flag is true (so they can be cleared).
/// </summary>
public sealed record PlanTaskWrite
{
    public required int DocId { get; init; }

    public string? Name { get; init; }

    public int? DurationWm { get; init; }

    public bool? Pinned { get; init; }

    public bool SetWindow { get; init; }

    public int? WindowStartDay { get; init; }

    public int? WindowDurationDays { get; init; }

    public bool SetSchedule { get; init; }

    public int? ScheduledStartWm { get; init; }

    public int? ScheduledFinishWm { get; init; }

    public int? TotalSlackWm { get; init; }

    public bool IsCritical { get; init; }

    public bool SetArticleCode { get; init; }

    public string? ArticleCode { get; init; }

    public bool SetQuantity { get; init; }

    public decimal? Quantity { get; init; }

    public bool SetUnit { get; init; }

    public string? Unit { get; init; }

    public bool SetUnitPrice { get; init; }

    public decimal? UnitPrice { get; init; }
}

/// <summary>An atomic batch of plan mutations, persisted in one transaction with an audit entry.</summary>
public sealed record PlanUpdateBatch
{
    public IReadOnlyList<PlanTaskWrite> Tasks { get; init; } = [];

    public IReadOnlyList<PlanLinkSnapshot> AddLinks { get; init; } = [];

    public IReadOnlyList<PlanLinkKey> RemoveLinks { get; init; } = [];

    /// <summary>Audit verb, e.g. <c>plan.distributed</c> (NFR-5).</summary>
    public string? AuditAction { get; init; }

    public Guid? UserId { get; init; }
}
