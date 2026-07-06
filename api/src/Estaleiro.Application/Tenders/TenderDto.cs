namespace Estaleiro.Application.Tenders;

/// <summary>Contract string values for the tender lifecycle status (REST contract).</summary>
public static class TenderStatuses
{
    public const string Proposta = "proposta";
    public const string Adjudicada = "adjudicada";
    public const string EmExecucao = "em_execucao";
    public const string Concluida = "concluida";

    public static readonly IReadOnlyList<string> All = [Proposta, Adjudicada, EmExecucao, Concluida];
}

/// <summary>Contract string values for how the prazo is counted (art. 471.º CCP).</summary>
public static class PrazoKinds
{
    public const string Corridos = "corridos";
    public const string Uteis = "uteis";

    public static readonly IReadOnlyList<string> All = [Corridos, Uteis];
}

/// <summary>FR-1.2: execution start = max(consignação, PSS approval notification) (art. 362.º).</summary>
public static class TenderRules
{
    public static DateOnly? ComputeExecutionStart(DateOnly? consignacao, DateOnly? pssApproval)
        => (consignacao, pssApproval) switch
        {
            (DateOnly c, DateOnly p) => c >= p ? c : p,
            (DateOnly c, null) => c,
            (null, DateOnly p) => p,
            _ => null,
        };
}

/// <summary>REST contract representation of a tender (FR-1.1).</summary>
public sealed record TenderDto(
    Guid Id,
    string Reference,
    string Title,
    string? DonoDaObra,
    string? Municipality,
    int PrazoDays,
    string PrazoKind,
    decimal? ContractPrice,
    DateOnly? ProposalDeadline,
    DateOnly? Adjudicacao,
    DateOnly? Consignacao,
    DateOnly? PssApproval,
    string Status,
    DateOnly? ExecutionStart,
    DateTimeOffset CreatedAt);
