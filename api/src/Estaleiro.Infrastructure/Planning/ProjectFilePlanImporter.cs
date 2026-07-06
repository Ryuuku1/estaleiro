using System.Globalization;
using Estaleiro.Application.Abstractions;
using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Infrastructure.Persistence;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Planning;

/// <summary>Outcome of importing a project file into a new plan revision.</summary>
public sealed record ProjectFileImportResult(Guid RevisionId, int TaskCount, int LinkCount);

/// <summary>
/// Maps a parsed <see cref="ProjectFileModel"/> into a new head <see cref="PlanRevision"/> (FR-2.2).
/// The WBS tree is reconstructed from document order + outline level (parent = nearest preceding row
/// with a smaller level); doc ids are the file row ids and are persisted so they stay stable. Links
/// reference file UIDs, remapped to doc ids here.
/// </summary>
public sealed class ProjectFilePlanImporter(EstaleiroDbContext dbContext, IClock clock)
{
    public async Task<ProjectFileImportResult> ImportAsync(
        Guid tenderId, ProjectFileModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        var tenderExists = await dbContext.Tenders.AnyAsync(t => t.Id == tenderId, cancellationToken);
        if (!tenderExists)
        {
            throw new InvalidOperationException($"Tender {tenderId} does not exist.");
        }

        if (model.Tasks.Count == 0)
        {
            throw new InvalidOperationException("The project file contains no tasks.");
        }

        var nextNumber = await dbContext.PlanRevisions
            .Where(r => r.TenderId == tenderId)
            .Select(r => (int?)r.Number)
            .MaxAsync(cancellationToken) ?? 0;

        var now = clock.UtcNow;
        var revision = new PlanRevision
        {
            Id = Guid.CreateVersion7(),
            TenderId = tenderId,
            Number = nextNumber + 1,
            Cause = nextNumber == 0 ? RevisionCause.Proposta : RevisionCause.Reprogramacao,
            CreatedAt = now,
        };
        dbContext.PlanRevisions.Add(revision);

        // Rows in document order; parent = nearest earlier row with a smaller outline level.
        var idToGuid = new Dictionary<int, Guid>(model.Tasks.Count);
        var parentStack = new Stack<(int OutlineLevel, Guid Id)>();
        var orderIndex = 0;

        foreach (var task in model.Tasks)
        {
            while (parentStack.Count > 0 && parentStack.Peek().OutlineLevel >= task.OutlineLevel)
            {
                parentStack.Pop();
            }

            var parentId = parentStack.Count > 0 ? parentStack.Peek().Id : (Guid?)null;
            var id = Guid.CreateVersion7();
            idToGuid[task.Uid] = id;

            // MS Project auto-flags every 0-duration row as a milestone, so a budget/BOQ import
            // arrives with thousands of "milestone" line items that are really schedulable
            // activities (they get durations from distribution). Only keep the milestone flag for
            // rows whose name actually signals a milestone (§5 markers); otherwise import as an
            // activity so the distributor can size it.
            var isMilestone = task.IsMilestone && !task.IsSummary && IsGenuineMilestone(task.Name);

            dbContext.PlanTasks.Add(new PlanTask
            {
                Id = id,
                RevisionId = revision.Id,
                DocId = task.Id,
                ParentId = parentId,
                OrderIndex = orderIndex++,
                OutlineLevel = task.OutlineLevel,
                Name = task.Name,
                ArticleCode = task.CustomFields.Artigo,
                Quantity = ParseQuantity(task.CustomFields.Quantidade),
                Unit = task.CustomFields.Unidade,
                DurationWm = task.DurationWorkingMinutes,
                IsMilestone = isMilestone,
                IsSummary = task.IsSummary,
            });

            parentStack.Push((task.OutlineLevel, id));
        }

        var linkCount = 0;
        foreach (var link in model.Links)
        {
            if (idToGuid.TryGetValue(link.PredecessorUid, out var pred)
                && idToGuid.TryGetValue(link.SuccessorUid, out var succ))
            {
                dbContext.TaskLinks.Add(new TaskLink
                {
                    Id = Guid.CreateVersion7(),
                    RevisionId = revision.Id,
                    PredecessorTaskId = pred,
                    SuccessorTaskId = succ,
                    Type = link.Type,
                    LagWm = link.LagWorkingMinutes,
                });
                linkCount++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new ProjectFileImportResult(revision.Id, model.Tasks.Count, linkCount);
    }

    private static readonly string[] MilestoneKeywords =
    [
        "marco", "inicio", "início", "conclus", "consigna", "adjudica",
        "receção", "rececao", "recepção", "total da empreitada", "fim da",
    ];

    /// <summary>
    /// True when a zero-duration row's name signals a genuine schedule milestone (§5 markers),
    /// as opposed to a BOQ line item that MS Project auto-flagged as a milestone for having no
    /// duration.
    /// </summary>
    private static bool IsGenuineMilestone(string name)
    {
        var lower = name.ToLowerInvariant();
        return MilestoneKeywords.Any(k => lower.Contains(k, StringComparison.Ordinal));
    }

    private static decimal? ParseQuantity(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        // House files use PT formatting ("1.234,56"); tolerate invariant too.
        var normalized = raw.Trim().Replace(".", string.Empty, StringComparison.Ordinal)
            .Replace(',', '.');
        return decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }
}
