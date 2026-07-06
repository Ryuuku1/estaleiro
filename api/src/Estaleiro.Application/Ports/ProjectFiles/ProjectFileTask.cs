namespace Estaleiro.Application.Ports.ProjectFiles;

/// <summary>Constraint kinds carried by the transport model (FR-4.3 subset).</summary>
public enum ProjectFileConstraintType
{
    /// <summary>Default: as soon as possible.</summary>
    Asap = 0,

    /// <summary>Start no earlier than <see cref="ProjectFileTask.ConstraintDate"/> (SNET, §5 consignação pinning).</summary>
    StartNoEarlierThan = 1,
}

/// <summary>
/// One task row in document order. <paramref name="Uid"/> is the stable MS Project UniqueID
/// (links reference it); <paramref name="Id"/> is the row number. Duration is in working
/// minutes; <see cref="ProjectFileCustomFields"/> carries the §5 house custom-field values.
/// </summary>
public sealed record ProjectFileTask(
    int Uid,
    int Id,
    int OutlineLevel,
    string Name,
    int DurationWorkingMinutes,
    bool IsMilestone,
    bool IsSummary,
    DateTime? Start,
    DateTime? Finish,
    ProjectFileConstraintType ConstraintType,
    DateTime? ConstraintDate,
    double? PercentComplete,
    ProjectFileCustomFields CustomFields);

/// <summary>
/// The §5 house custom fields, mapped 1:1 to aliased MS Project fields on import/export:
/// Text1 "Quantidade", Text2 "Unid.", Text6 "Art.", Text7 "Rendimento Equipa / Dia",
/// Text14 "Rendimento Calculado / Dia", Number1 "Dur.Calc.", Number2 "Rend.Calc.",
/// Duration1 "Trabalho em Dias Úteis" (stored here in working minutes).
/// </summary>
public sealed record ProjectFileCustomFields(
    string? Quantidade,
    string? Unidade,
    string? Artigo,
    string? RendimentoEquipaDia,
    string? RendimentoCalculadoDia,
    double? DurCalc,
    double? RendCalc,
    int? TrabalhoDiasUteisWm)
{
    /// <summary>All fields absent.</summary>
    public static ProjectFileCustomFields Empty { get; } = new(null, null, null, null, null, null, null, null);
}
