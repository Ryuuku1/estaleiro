using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Infrastructure.Persistence.Entities;

/// <summary>
/// A WBS row of a plan revision: chapter summary, leaf activity or milestone. Scheduled dates and
/// slack are a denormalized snapshot (§9) so historic revisions render without re-computation.
/// Working-minute values (<c>*Wm</c>) use the Domain engine's time axis.
/// </summary>
public sealed class PlanTask
{
    public Guid Id { get; set; }

    public Guid RevisionId { get; set; }

    public PlanRevision? Revision { get; set; }

    /// <summary>
    /// Stable MS Project-style 1-based document-order id, persisted at import/creation and never
    /// recomputed — it is the task id of the REST contract and of the Domain engine.
    /// </summary>
    public int DocId { get; set; }

    /// <summary>Self-referencing WBS tree; null for top-level rows.</summary>
    public Guid? ParentId { get; set; }

    public PlanTask? Parent { get; set; }

    public ICollection<PlanTask> Children { get; } = [];

    /// <summary>Flat display order within the revision (MS Project row order).</summary>
    public int OrderIndex { get; set; }

    /// <summary>WBS depth, 1-based (outline depth up to 7 observed, §5).</summary>
    public int OutlineLevel { get; set; }

    public required string Name { get; set; }

    /// <summary>BOQ article code, e.g. "4.3.1.1.1" (the "Art." custom field, §5).</summary>
    public string? ArticleCode { get; set; }

    public decimal? Quantity { get; set; }

    public string? Unit { get; set; }

    /// <summary>Unit price from the BOQ/LPU. Total planned value is Quantity × UnitPrice.</summary>
    public decimal? UnitPrice { get; set; }

    /// <summary>Duration in working minutes.</summary>
    public int DurationWm { get; set; }

    public bool IsMilestone { get; set; }

    public MilestoneKind? MilestoneKind { get; set; }

    public bool IsSummary { get; set; }

    /// <summary>User pins survive re-distribution (FR-3.3): pinned rows are never overwritten.</summary>
    public bool Pinned { get; set; }

    /// <summary>Chapter window start day (FR-3.2); only meaningful on summary rows.</summary>
    public int? WindowStartDay { get; set; }

    /// <summary>Chapter window duration in days (FR-3.2); only meaningful on summary rows.</summary>
    public int? WindowDurationDays { get; set; }

    public int? ScheduledStartWm { get; set; }

    public int? ScheduledFinishWm { get; set; }

    public int? TotalSlackWm { get; set; }

    public bool IsCritical { get; set; }
}
