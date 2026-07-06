using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using Estaleiro.Application.Abstractions;
using Estaleiro.Application.Jobs;
using Estaleiro.Application.Storage;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Jobs.Handlers;

/// <summary>
/// Executes <c>import.boq</c> (FR-2.1): parses a mapa de quantidades from Excel (ClosedXML) using the
/// supplied column mapping, builds a WBS tree from dotted article codes ("4.3.1.1.1"), and creates a
/// new head plan revision (leaf durations default to 1 day, no links). Skipped rows (blank / repeated
/// headers) are reported in the job result (NFR-2).
/// </summary>
public sealed class BoqImportHandler(
    IFileStorage storage, EstaleiroDbContext dbContext, IClock clock) : IJobHandler
{
    public string JobType => "import.boq";

    public async Task<string?> ExecuteAsync(JobExecutionContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var payload = JsonSerializer.Deserialize<ImportBoqPayload>(context.PayloadJson ?? "{}")
            ?? throw new InvalidOperationException("Missing BOQ import payload.");

        await context.ReportProgressAsync(10, cancellationToken);

        var tempPath = Path.Combine(Path.GetTempPath(), $"estaleiro-boq-{context.JobId:N}.xlsx");
        try
        {
            await using (var source = await storage.OpenReadAsync(payload.Bucket, payload.Path, cancellationToken))
            await using (var file = File.Create(tempPath))
            {
                await source.CopyToAsync(file, cancellationToken);
            }

            await context.ReportProgressAsync(35, cancellationToken);
            var (rows, skipped) = await Task.Run(() => Parse(tempPath, payload.Mapping), cancellationToken);
            if (rows.Count == 0)
            {
                throw new InvalidOperationException("No BOQ rows found with the given column mapping.");
            }

            await context.ReportProgressAsync(70, cancellationToken);
            var result = await PersistAsync(payload.TenderId, rows, cancellationToken);
            await context.ReportProgressAsync(100, cancellationToken);

            return JsonSerializer.Serialize(new
            {
                revisionId = result.RevisionId,
                taskCount = result.TaskCount,
                skippedRows = skipped,
            });
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static (List<BoqRow> Rows, int Skipped) Parse(string path, BoqMappingPayload mapping)
    {
        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheets.First();

        var articleCol = ColumnNumber(mapping.ArticleColumn);
        var descriptionCol = ColumnNumber(mapping.DescriptionColumn);
        var unitCol = mapping.UnitColumn is null ? (int?)null : ColumnNumber(mapping.UnitColumn);
        var quantityCol = mapping.QuantityColumn is null ? (int?)null : ColumnNumber(mapping.QuantityColumn);
        var priceCol = mapping.UnitPriceColumn is null ? (int?)null : ColumnNumber(mapping.UnitPriceColumn);

        var rows = new List<BoqRow>();
        var skipped = 0;
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;

        for (var r = mapping.HeaderRow + 1; r <= lastRow; r++)
        {
            var row = sheet.Row(r);
            var article = row.Cell(articleCol).GetString().Trim();
            var description = row.Cell(descriptionCol).GetString().Trim();

            // A row needs at least a code or a description; skip blanks and repeated header lines.
            if (string.IsNullOrWhiteSpace(article) && string.IsNullOrWhiteSpace(description))
            {
                continue;
            }

            if (IsRepeatedHeader(description, mapping))
            {
                skipped++;
                continue;
            }

            rows.Add(new BoqRow(
                article,
                string.IsNullOrWhiteSpace(description) ? article : description,
                unitCol is int u ? row.Cell(u).GetString().Trim() : null,
                quantityCol is int q ? ParseDecimal(row.Cell(q).GetString()) : null,
                priceCol is int p ? ParseDecimal(row.Cell(p).GetString()) : null));
        }

        return (rows, skipped);
    }

    private async Task<(Guid RevisionId, int TaskCount)> PersistAsync(
        Guid tenderId, List<BoqRow> rows, CancellationToken cancellationToken)
    {
        var tenderExists = await dbContext.Tenders.AnyAsync(t => t.Id == tenderId, cancellationToken);
        if (!tenderExists)
        {
            throw new InvalidOperationException($"Tender {tenderId} does not exist.");
        }

        var nextNumber = await dbContext.PlanRevisions
            .Where(rv => rv.TenderId == tenderId)
            .Select(rv => (int?)rv.Number)
            .MaxAsync(cancellationToken) ?? 0;

        var revision = new PlanRevision
        {
            Id = Guid.CreateVersion7(),
            TenderId = tenderId,
            Number = nextNumber + 1,
            Cause = nextNumber == 0 ? RevisionCause.Proposta : RevisionCause.Reprogramacao,
            CreatedAt = clock.UtcNow,
        };
        dbContext.PlanRevisions.Add(revision);

        var mpd = Domain.Scheduling.WorkCalendar.SevenDayHouse().MinutesPerDay;
        var docId = 1;
        var orderIndex = 0;

        // Article code prefix → the row that owns it, so children attach to their parent article.
        var byCode = new Dictionary<string, (Guid Id, PlanTask Task)>(StringComparer.Ordinal);
        var created = new List<PlanTask>();

        foreach (var row in rows)
        {
            var outlineLevel = string.IsNullOrEmpty(row.Article)
                ? 1
                : row.Article.Count(c => c == '.') + 1;
            var parentId = FindParent(row.Article, byCode);

            var task = new PlanTask
            {
                Id = Guid.CreateVersion7(),
                RevisionId = revision.Id,
                DocId = docId++,
                ParentId = parentId,
                OrderIndex = orderIndex++,
                OutlineLevel = outlineLevel,
                Name = row.Description,
                ArticleCode = string.IsNullOrEmpty(row.Article) ? null : row.Article,
                Quantity = row.Quantity,
                Unit = row.Unit,
                UnitPrice = row.UnitPrice,
                DurationWm = mpd, // default 1 day; refined by distribution / rendimento later
                IsMilestone = false,
                IsSummary = false,
            };
            created.Add(task);
            dbContext.PlanTasks.Add(task);

            if (!string.IsNullOrEmpty(row.Article))
            {
                byCode[row.Article] = (task.Id, task);
            }
        }

        // A row that is the code-prefix parent of any other row is a summary.
        var codes = created
            .Where(t => t.ArticleCode is not null)
            .Select(t => t.ArticleCode!)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var task in created)
        {
            if (task.ArticleCode is not null && codes.Any(c =>
                    c.Length > task.ArticleCode.Length &&
                    c.StartsWith(task.ArticleCode + ".", StringComparison.Ordinal)))
            {
                task.IsSummary = true;
                task.DurationWm = 0;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return (revision.Id, created.Count);

        Guid? FindParent(string article, Dictionary<string, (Guid Id, PlanTask Task)> lookup)
        {
            if (string.IsNullOrEmpty(article))
            {
                return null;
            }

            var lastDot = article.LastIndexOf('.');
            while (lastDot > 0)
            {
                var prefix = article[..lastDot];
                if (lookup.TryGetValue(prefix, out var parent))
                {
                    return parent.Id;
                }

                lastDot = prefix.LastIndexOf('.');
            }

            return null;
        }
    }

    private static bool IsRepeatedHeader(string description, BoqMappingPayload mapping)
        => description.Equals("Descrição", StringComparison.OrdinalIgnoreCase)
            || description.Equals("Designação", StringComparison.OrdinalIgnoreCase)
            || description.Equals(mapping.DescriptionColumn, StringComparison.OrdinalIgnoreCase);

    private static int ColumnNumber(string column)
    {
        var trimmed = column.Trim().ToUpperInvariant();
        if (int.TryParse(trimmed, out var numeric))
        {
            return numeric;
        }

        var result = 0;
        foreach (var c in trimmed)
        {
            if (c is < 'A' or > 'Z')
            {
                throw new InvalidOperationException($"Invalid column '{column}'.");
            }

            result = (result * 26) + (c - 'A' + 1);
        }

        return result == 0 ? 1 : result;
    }

    private static decimal? ParseDecimal(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var normalized = raw.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
        if (normalized.Contains(',', StringComparison.Ordinal))
        {
            normalized = normalized.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.');
        }

        return decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private sealed record BoqRow(string Article, string Description, string? Unit, decimal? Quantity, decimal? UnitPrice);
}
