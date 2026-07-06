using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Infrastructure.Persistence.Entities;

/// <summary>A dependency link between two tasks of the same revision (FR-3.4).</summary>
public sealed class TaskLink
{
    public Guid Id { get; set; }

    public Guid RevisionId { get; set; }

    public PlanRevision? Revision { get; set; }

    public Guid PredecessorTaskId { get; set; }

    public PlanTask? Predecessor { get; set; }

    public Guid SuccessorTaskId { get; set; }

    public PlanTask? Successor { get; set; }

    /// <summary>FS / SS / FF / SF, MS Project semantics (Domain <see cref="LinkType"/>).</summary>
    public LinkType Type { get; set; }

    /// <summary>Lag in working minutes (negative = lead).</summary>
    public int LagWm { get; set; }
}
