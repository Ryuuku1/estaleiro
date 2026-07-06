using System.Globalization;
using Estaleiro.Application.Exports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Estaleiro.Infrastructure.Pdf;

/// <summary>
/// QuestPDF (Community licence — PO free-path decision) tender PDF pack renderer (FR-8.3): cover
/// page, chapter-summary Gantt and a paginated detailed Gantt (table + proportional timeline bars,
/// summary brackets black, tasks blue, critical red, milestones diamonds). Timeline bars are drawn
/// with proportional relative columns, so no low-level canvas dependency is needed.
/// </summary>
public sealed class PdfPlanRenderer : IPlanPdfRenderer
{
    private static readonly Color SummaryColor = Colors.Black;
    private static readonly Color TaskColor = Colors.Blue.Medium;
    private static readonly Color CriticalColor = Colors.Red.Medium;
    private static readonly Color MilestoneColor = Colors.Black;

    static PdfPlanRenderer() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Render(PlanPdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var culture = CultureInfo.GetCultureInfo("pt-PT");

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A3.Landscape());
                page.Margin(1.2f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(8));
                ComposeCover(page, document, culture);
            });

            container.Page(page =>
            {
                page.Size(PageSizes.A3.Landscape());
                page.Margin(1.2f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(8));
                ComposeHeader(page, document, "Plano de Trabalhos — detalhe");
                page.Content().Element(content => ComposeTable(content, document, culture));
                ComposeFooter(page, document);
            });
        }).GeneratePdf();
    }

    private static void ComposeCover(PageDescriptor page, PlanPdfDocument document, CultureInfo culture)
    {
        page.Content().PaddingVertical(60).Column(column =>
        {
            column.Spacing(14);
            column.Item().Text("Plano de Trabalhos").FontSize(28).Bold();
            column.Item().Text($"Concurso {document.TenderReference}").FontSize(16);
            column.Item().Text(document.TenderTitle).FontSize(14).SemiBold();
            if (!string.IsNullOrWhiteSpace(document.DonoDaObra))
            {
                column.Item().Text($"Dono da obra: {document.DonoDaObra}").FontSize(11);
            }

            column.Item().PaddingTop(20).Text($"Revisão {document.RevisionNumber}").FontSize(11);
            column.Item().Text(
                $"Início: {document.ProjectStart.ToString("dd/MM/yyyy", culture)}  ·  " +
                $"Prazo: {document.TotalDays} dias corridos").FontSize(11);
        });
    }

    private static void ComposeHeader(PageDescriptor page, PlanPdfDocument document, string subtitle)
        => page.Header().PaddingBottom(6).Column(column =>
        {
            column.Item().Text($"Concurso {document.TenderReference} — {document.TenderTitle}").Bold().FontSize(10);
            column.Item().Text(subtitle).FontSize(8).FontColor(Colors.Grey.Darken1);
        });

    private static void ComposeFooter(PageDescriptor page, PlanPdfDocument document)
        => page.Footer().Row(row =>
        {
            row.RelativeItem().Text($"Concurso {document.TenderReference}").FontSize(7).FontColor(Colors.Grey.Medium);
            row.RelativeItem().AlignRight().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(7).FontColor(Colors.Grey.Medium));
                text.Span("Página ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        });

    private static void ComposeTable(IContainer container, PlanPdfDocument document, CultureInfo culture)
    {
        var totalDays = Math.Max(1, document.TotalDays);
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(26);   // ID
                columns.ConstantColumn(58);   // Art.
                columns.RelativeColumn(3);     // Nome
                columns.ConstantColumn(30);   // Dur
                columns.ConstantColumn(52);   // Início
                columns.ConstantColumn(52);   // Fim
                columns.RelativeColumn(1.4f);  // Predecessoras
                columns.RelativeColumn(4);     // Timeline
            });

            table.Header(header =>
            {
                HeaderCell(header, "ID");
                HeaderCell(header, "Art.");
                HeaderCell(header, "Nome");
                HeaderCell(header, "Dur.");
                HeaderCell(header, "Início");
                HeaderCell(header, "Fim");
                HeaderCell(header, "Predec.");
                HeaderCell(header, "Cronograma");
            });

            foreach (var row in document.Rows)
            {
                var textStyle = TextStyle.Default.FontSize(7);
                if (row.IsSummary)
                {
                    textStyle = textStyle.Bold();
                }

                Cell(table).Text(row.DocId.ToString(CultureInfo.InvariantCulture)).Style(textStyle);
                Cell(table).Text(row.ArticleCode ?? string.Empty).Style(textStyle);
                Cell(table).PaddingLeft((row.OutlineLevel - 1) * 6f)
                    .Text(Truncate(row.Name, 70)).Style(textStyle);
                Cell(table).AlignRight()
                    .Text(row.IsMilestone ? string.Empty : $"{row.DurationDays:0.#}").Style(textStyle);
                Cell(table).Text(FormatDay(document.ProjectStart, row.StartDay, culture)).Style(textStyle);
                Cell(table).Text(
                    row.IsMilestone ? string.Empty : FormatDay(document.ProjectStart, row.FinishDay, culture))
                    .Style(textStyle);
                Cell(table).Text(row.Predecessors).Style(textStyle.FontColor(Colors.Grey.Darken1));
                Cell(table).Element(cell => ComposeTimeline(cell, row, totalDays));
            }
        });
    }

    private static void ComposeTimeline(IContainer container, PlanPdfRow row, int totalDays)
    {
        var start = Math.Clamp(row.StartDay, 0, totalDays);
        var end = Math.Clamp(row.IsMilestone ? row.StartDay : row.FinishDay + 1, start, totalDays);
        var duration = Math.Max(row.IsMilestone ? 0 : 1, end - start);
        var trailing = Math.Max(0, totalDays - start - duration);

        var color = row.IsCritical ? CriticalColor
            : row.IsSummary ? SummaryColor
            : row.IsMilestone ? MilestoneColor
            : TaskColor;

        container.Height(9).Row(bar =>
        {
            if (start > 0)
            {
                bar.RelativeItem(start);
            }

            if (row.IsMilestone)
            {
                bar.ConstantItem(9).AlignMiddle().Height(7).Background(color);
            }
            else
            {
                var height = row.IsSummary ? 4f : 7f;
                bar.RelativeItem(duration).AlignMiddle().Height(height).Background(color);
            }

            if (trailing > 0)
            {
                bar.RelativeItem(trailing);
            }
        });
    }

    private static IContainer Cell(TableDescriptor table)
        => table.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(1).PaddingHorizontal(2);

    private static void HeaderCell(TableCellDescriptor header, string text)
        => header.Cell().Background(Colors.Grey.Lighten3).Padding(2).Text(text).Bold().FontSize(7);

    private static string FormatDay(DateOnly projectStart, int dayIndex, CultureInfo culture)
        => projectStart.AddDays(dayIndex).ToString("dd/MM/yy", culture);

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..(max - 1)] + "…";
}
