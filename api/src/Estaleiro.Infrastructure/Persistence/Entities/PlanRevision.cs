namespace Estaleiro.Infrastructure.Persistence.Entities;

/// <summary>Legal cause of a plan revision (FR-9.1).</summary>
public enum RevisionCause
{
    /// <summary>Original proposal plan (art. 57.º/2 CCP).</summary>
    Proposta = 0,

    /// <summary>Contractual plan after adjudication.</summary>
    Contratual = 1,

    /// <summary>Adjustment to the final consignação (art. 361.º/3-7).</summary>
    RevConsig = 2,

    /// <summary>Erros e omissões (art. 378.º).</summary>
    EO = 3,

    /// <summary>Trabalhos complementares (arts. 370.º–374.º).</summary>
    TrabalhosComplementares = 4,

    /// <summary>Prorrogação — deadline extension.</summary>
    Prorrogacao = 5,

    /// <summary>Reprogramação — re-planning without a specific statutory trigger.</summary>
    Reprogramacao = 6,
}

/// <summary>
/// An immutable full-snapshot revision of a tender's plano de trabalhos (FR-9.1);
/// the current plan is the highest approved number.
/// </summary>
public sealed class PlanRevision
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; } = TenantDefaults.DefaultTenantId;

    public Guid TenderId { get; set; }

    public Tender? Tender { get; set; }

    /// <summary>Sequential revision number per tender, starting at 1.</summary>
    public int Number { get; set; }

    public RevisionCause Cause { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ApprovedAt { get; set; }

    public ICollection<PlanTask> Tasks { get; } = [];

    public ICollection<TaskLink> Links { get; } = [];
}
