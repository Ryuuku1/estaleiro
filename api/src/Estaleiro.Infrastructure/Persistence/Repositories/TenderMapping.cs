using Estaleiro.Application.Tenders;
using Estaleiro.Infrastructure.Persistence.Entities;

namespace Estaleiro.Infrastructure.Persistence.Repositories;

/// <summary>Maps between the tender REST contract strings and the persistence enums (§9).</summary>
internal static class TenderMapping
{
    public static TenderStatus ParseStatus(string value) => value switch
    {
        TenderStatuses.Proposta => TenderStatus.Proposta,
        TenderStatuses.Adjudicada => TenderStatus.Adjudicada,
        TenderStatuses.EmExecucao => TenderStatus.EmExecucao,
        TenderStatuses.Concluida => TenderStatus.Concluida,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown tender status."),
    };

    public static string StatusToContract(TenderStatus value) => value switch
    {
        TenderStatus.Proposta => TenderStatuses.Proposta,
        TenderStatus.Adjudicada => TenderStatuses.Adjudicada,
        TenderStatus.EmExecucao => TenderStatuses.EmExecucao,
        TenderStatus.Concluida => TenderStatuses.Concluida,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown tender status."),
    };

    public static PrazoKind ParsePrazoKind(string value) => value switch
    {
        PrazoKinds.Corridos => PrazoKind.Corridos,
        PrazoKinds.Uteis => PrazoKind.Uteis,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown prazo kind."),
    };

    public static string PrazoKindToContract(PrazoKind value) => value switch
    {
        PrazoKind.Corridos => PrazoKinds.Corridos,
        PrazoKind.Uteis => PrazoKinds.Uteis,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown prazo kind."),
    };

    public static TenderDto ToDto(Tender tender) => new(
        tender.Id,
        tender.Reference,
        tender.Title,
        string.IsNullOrWhiteSpace(tender.DonoDaObra) ? null : tender.DonoDaObra,
        tender.Municipality,
        tender.PrazoDays,
        PrazoKindToContract(tender.PrazoKind),
        tender.ContractPrice,
        tender.ProposalDeadline,
        tender.Adjudicacao,
        tender.Consignacao,
        tender.PssApproval,
        StatusToContract(tender.Status),
        TenderRules.ComputeExecutionStart(tender.Consignacao, tender.PssApproval),
        tender.CreatedAt);
}
