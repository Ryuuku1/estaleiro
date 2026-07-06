using Estaleiro.Domain.Scheduling;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Estaleiro.Infrastructure.Persistence;

/// <summary>
/// Enums are stored as text (§9 data model). Database spellings follow the APP_PROMPT data
/// model exactly: lowercase snake for statuses/kinds, cause codes and link abbreviations as-is.
/// </summary>
internal static class EnumConverters
{
    public static readonly ValueConverter<TenderStatus, string> TenderStatus =
        new(v => TenderStatusToDb(v), v => TenderStatusFromDb(v));

    public static readonly ValueConverter<PrazoKind, string> PrazoKind =
        new(v => PrazoKindToDb(v), v => PrazoKindFromDb(v));

    public static readonly ValueConverter<JobStatus, string> JobStatus =
        new(v => JobStatusToDb(v), v => JobStatusFromDb(v));

    public static readonly ValueConverter<LinkType, string> LinkType =
        new(v => v.ToAbbreviation(), v => LinkTypeExtensions.ParseAbbreviation(v));

    private static string TenderStatusToDb(TenderStatus value) => value switch
    {
        Entities.TenderStatus.Proposta => "proposta",
        Entities.TenderStatus.Adjudicada => "adjudicada",
        Entities.TenderStatus.EmExecucao => "em_execucao",
        Entities.TenderStatus.Concluida => "concluida",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown tender status."),
    };

    private static TenderStatus TenderStatusFromDb(string value) => value switch
    {
        "proposta" => Entities.TenderStatus.Proposta,
        "adjudicada" => Entities.TenderStatus.Adjudicada,
        "em_execucao" => Entities.TenderStatus.EmExecucao,
        "concluida" => Entities.TenderStatus.Concluida,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown tender status."),
    };

    private static string PrazoKindToDb(PrazoKind value) => value switch
    {
        Entities.PrazoKind.Corridos => "corridos",
        Entities.PrazoKind.Uteis => "uteis",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown prazo kind."),
    };

    private static PrazoKind PrazoKindFromDb(string value) => value switch
    {
        "corridos" => Entities.PrazoKind.Corridos,
        "uteis" => Entities.PrazoKind.Uteis,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown prazo kind."),
    };

    private static string JobStatusToDb(JobStatus value) => value switch
    {
        Entities.JobStatus.Queued => "queued",
        Entities.JobStatus.Running => "running",
        Entities.JobStatus.Done => "done",
        Entities.JobStatus.Failed => "failed",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown job status."),
    };

    private static JobStatus JobStatusFromDb(string value) => value switch
    {
        "queued" => Entities.JobStatus.Queued,
        "running" => Entities.JobStatus.Running,
        "done" => Entities.JobStatus.Done,
        "failed" => Entities.JobStatus.Failed,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown job status."),
    };
}
