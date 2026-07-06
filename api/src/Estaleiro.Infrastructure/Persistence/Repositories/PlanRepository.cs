using System.Text.Json;
using Estaleiro.Application.Abstractions;
using Estaleiro.Application.Planning;
using Estaleiro.Application.Tenders;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IPlanRepository"/>. Loads revision snapshots keyed by the
/// stable persisted doc id and applies mutation batches atomically (one <c>SaveChanges</c>) with an
/// audit entry. Doc ids never change; parent/link references cross from Guids to doc ids here so the
/// Application and Domain layers only ever see doc ids.
/// </summary>
public sealed class PlanRepository(EstaleiroDbContext dbContext, IClock clock) : IPlanRepository
{
    public async Task<PlanSnapshot?> GetAsync(Guid revisionId, CancellationToken cancellationToken)
    {
        var revision = await dbContext.PlanRevisions
            .AsNoTracking()
            .Include(r => r.Tender)
            .FirstOrDefaultAsync(r => r.Id == revisionId, cancellationToken);
        return revision is null ? null : await BuildSnapshotAsync(revision, cancellationToken);
    }

    public async Task<PlanSnapshot?> GetHeadAsync(Guid tenderId, CancellationToken cancellationToken)
    {
        var revision = await dbContext.PlanRevisions
            .AsNoTracking()
            .Include(r => r.Tender)
            .Where(r => r.TenderId == tenderId)
            .OrderByDescending(r => r.Number)
            .FirstOrDefaultAsync(cancellationToken);
        return revision is null ? null : await BuildSnapshotAsync(revision, cancellationToken);
    }

    public async Task ApplyAsync(Guid revisionId, PlanUpdateBatch batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);

        var tasks = await dbContext.PlanTasks
            .Where(t => t.RevisionId == revisionId)
            .ToListAsync(cancellationToken);
        var byDocId = tasks.ToDictionary(t => t.DocId);

        foreach (var write in batch.Tasks)
        {
            if (!byDocId.TryGetValue(write.DocId, out var task))
            {
                continue;
            }

            if (write.Name is not null)
            {
                task.Name = write.Name;
            }

            if (write.DurationWm is int durationWm)
            {
                task.DurationWm = durationWm;
            }

            if (write.Pinned is bool pinned)
            {
                task.Pinned = pinned;
            }

            if (write.SetWindow)
            {
                task.WindowStartDay = write.WindowStartDay;
                task.WindowDurationDays = write.WindowDurationDays;
            }

            if (write.SetSchedule)
            {
                task.ScheduledStartWm = write.ScheduledStartWm;
                task.ScheduledFinishWm = write.ScheduledFinishWm;
                task.TotalSlackWm = write.TotalSlackWm;
                task.IsCritical = write.IsCritical;
            }
        }

        if (batch.RemoveLinks.Count > 0)
        {
            var removeKeys = batch.RemoveLinks
                .Where(k => byDocId.ContainsKey(k.PredecessorDocId) && byDocId.ContainsKey(k.SuccessorDocId))
                .Select(k => (byDocId[k.PredecessorDocId].Id, byDocId[k.SuccessorDocId].Id))
                .ToHashSet();
            if (removeKeys.Count > 0)
            {
                var links = await dbContext.TaskLinks
                    .Where(l => l.RevisionId == revisionId)
                    .ToListAsync(cancellationToken);
                foreach (var link in links)
                {
                    if (removeKeys.Contains((link.PredecessorTaskId, link.SuccessorTaskId)))
                    {
                        dbContext.TaskLinks.Remove(link);
                    }
                }
            }
        }

        foreach (var add in batch.AddLinks)
        {
            if (byDocId.TryGetValue(add.PredecessorDocId, out var pred)
                && byDocId.TryGetValue(add.SuccessorDocId, out var succ))
            {
                dbContext.TaskLinks.Add(new TaskLink
                {
                    Id = Guid.CreateVersion7(),
                    RevisionId = revisionId,
                    PredecessorTaskId = pred.Id,
                    SuccessorTaskId = succ.Id,
                    Type = add.Type,
                    LagWm = add.LagWm,
                });
            }
        }

        if (batch.AuditAction is not null)
        {
            dbContext.AuditEntries.Add(new AuditEntry
            {
                At = clock.UtcNow,
                UserId = batch.UserId,
                Action = batch.AuditAction,
                EntityType = nameof(PlanRevision),
                EntityId = revisionId,
                Diff = JsonSerializer.Serialize(new
                {
                    tasks = batch.Tasks.Count,
                    addLinks = batch.AddLinks.Count,
                    removeLinks = batch.RemoveLinks.Count,
                }),
            });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<PlanSnapshot> BuildSnapshotAsync(
        PlanRevision revision, CancellationToken cancellationToken)
    {
        var tasks = await dbContext.PlanTasks
            .AsNoTracking()
            .Where(t => t.RevisionId == revision.Id)
            .OrderBy(t => t.OrderIndex)
            .ToListAsync(cancellationToken);

        var docIdById = tasks.ToDictionary(t => t.Id, t => t.DocId);

        var taskSnapshots = tasks
            .Select(t => new PlanTaskSnapshot(
                t.Id,
                t.DocId,
                t.ParentId is Guid parentId && docIdById.TryGetValue(parentId, out var parentDocId)
                    ? parentDocId
                    : null,
                t.OrderIndex,
                t.OutlineLevel,
                t.Name,
                t.ArticleCode,
                t.Quantity,
                t.Unit,
                t.DurationWm,
                t.IsMilestone,
                t.MilestoneKind,
                t.IsSummary,
                t.Pinned,
                t.WindowStartDay,
                t.WindowDurationDays,
                t.ScheduledStartWm,
                t.ScheduledFinishWm,
                t.TotalSlackWm,
                t.IsCritical))
            .ToList();

        var links = await dbContext.TaskLinks
            .AsNoTracking()
            .Where(l => l.RevisionId == revision.Id)
            .ToListAsync(cancellationToken);

        var linkSnapshots = links
            .Where(l => docIdById.ContainsKey(l.PredecessorTaskId) && docIdById.ContainsKey(l.SuccessorTaskId))
            .Select(l => new PlanLinkSnapshot(
                docIdById[l.PredecessorTaskId],
                docIdById[l.SuccessorTaskId],
                l.Type,
                l.LagWm))
            .ToList();

        var tender = revision.Tender;
        var projectStart = tender is null
            ? null
            : TenderRules.ComputeExecutionStart(tender.Consignacao, tender.PssApproval);

        return new PlanSnapshot(
            revision.Id,
            revision.Number,
            revision.Cause.ToString(),
            revision.TenderId,
            tender?.PrazoDays ?? 0,
            projectStart,
            taskSnapshots,
            linkSnapshots);
    }
}
