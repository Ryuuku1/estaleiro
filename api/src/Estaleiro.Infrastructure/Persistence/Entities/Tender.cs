namespace Estaleiro.Infrastructure.Persistence.Entities;

/// <summary>How the contractual prazo is counted (art. 471.º CCP).</summary>
public enum PrazoKind
{
    /// <summary>Dias corridos — continuous calendar days (the standard convention).</summary>
    Corridos = 0,

    /// <summary>Dias úteis — working days.</summary>
    Uteis = 1,
}

/// <summary>Tender lifecycle status (FR-1.1).</summary>
public enum TenderStatus
{
    /// <summary>Proposal being prepared / submitted.</summary>
    Proposta = 0,

    /// <summary>Contract awarded.</summary>
    Adjudicada = 1,

    /// <summary>Works in execution.</summary>
    EmExecucao = 2,

    /// <summary>Works concluded.</summary>
    Concluida = 3,
}

/// <summary>A public-works tender / obra (FR-1.1) — aggregate root of the planning graph.</summary>
public sealed class Tender
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; } = TenantDefaults.DefaultTenantId;

    /// <summary>Tender reference, e.g. "058/25".</summary>
    public required string Reference { get; set; }

    public required string Title { get; set; }

    /// <summary>Contracting authority (owner).</summary>
    public required string DonoDaObra { get; set; }

    /// <summary>Drives the municipal holiday calendar.</summary>
    public string? Municipality { get; set; }

    /// <summary>Prazo de execução in days, counted per <see cref="PrazoKind"/>.</summary>
    public int PrazoDays { get; set; }

    public PrazoKind PrazoKind { get; set; }

    public decimal? ContractPrice { get; set; }

    public DateOnly? ProposalDeadline { get; set; }

    public DateOnly? Adjudicacao { get; set; }

    public DateOnly? Consignacao { get; set; }

    public DateOnly? PssApproval { get; set; }

    public TenderStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<PlanRevision> Revisions { get; } = [];
}
