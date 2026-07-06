namespace Estaleiro.Application.Exports;

/// <summary>One row of the tender PDF Gantt table (FR-8.3).</summary>
public sealed record PlanPdfRow(
    int DocId,
    int OutlineLevel,
    string Name,
    string? ArticleCode,
    bool IsSummary,
    bool IsMilestone,
    bool IsCritical,
    int StartDay,
    int FinishDay,
    double DurationDays,
    string Predecessors);

/// <summary>Render-ready tender PDF pack model (FR-8.3), assembled in the Application layer.</summary>
public sealed record PlanPdfDocument(
    string TenderReference,
    string TenderTitle,
    string? DonoDaObra,
    int RevisionNumber,
    DateOnly ProjectStart,
    int TotalDays,
    IReadOnlyList<PlanPdfRow> Rows);

/// <summary>Renders the tender PDF pack (QuestPDF in Infrastructure); §9 port.</summary>
public interface IPlanPdfRenderer
{
    byte[] Render(PlanPdfDocument document);
}
