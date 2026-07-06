using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Application.Planning;

/// <summary>
/// Use case: <c>POST /plan/revisions/{id}/distribute</c> — the §10.1 auto-planner. For every
/// chapter (summary row) with a window it runs <see cref="DurationDistributor"/> (leaf-count
/// weights), applying the §10.1.7 <see cref="PreparatoryWorksProfile"/> to the TRABALHOS
/// PREPARATÓRIOS / estaleiro chapter. Pinned tasks are inviolable (FR-3.3): their windows and
/// links survive; distribution flows around them. Auto links strictly inside distributed
/// chapters are replaced; chapter-level links (template, §10.1.9), milestone conventions and
/// pinned tasks' links are never touched. Finishes with a CPM run and persists everything.
/// </summary>
public sealed class DistributePlan(IPlanRepository repository)
{
    public async Task<PlanDto?> ExecuteAsync(
        Guid revisionId, string? weightStrategy, Guid? userId, CancellationToken cancellationToken)
    {
        var snapshot = await repository.GetAsync(revisionId, cancellationToken);
        if (snapshot is null)
        {
            return null;
        }

        if (weightStrategy is not null && !DistributeRequestValidator.KnownStrategies.Contains(weightStrategy))
        {
            throw new ApplicationRuleException(
                "UNKNOWN_WEIGHT_STRATEGY", $"Unknown weight strategy '{weightStrategy}'.");
        }

        var mpd = WorkCalendar.SevenDayHouse().MinutesPerDay;
        var byDocId = snapshot.Tasks.ToDictionary(t => t.DocId);

        var chapters = FindDistributableChapters(snapshot);
        if (chapters.Count == 0)
        {
            throw new ApplicationRuleException(
                "NO_CHAPTER_WINDOWS", "No chapter has a duration window set; nothing to distribute.");
        }

        // --- §10.1 pipeline over an in-memory DistributionPlan ------------------------------
        var plan = new DistributionPlan();
        var pinnedDocIds = new HashSet<int>(snapshot.Tasks.Where(t => t.Pinned).Select(t => t.DocId));
        foreach (var task in snapshot.Tasks)
        {
            if (!task.Pinned)
            {
                continue;
            }

            if (task is { ScheduledStartWm: int start, ScheduledFinishWm: int finish })
            {
                plan.Assign(task.DocId, start / mpd, (finish - start) / mpd, []);
            }

            plan.Pin(task.DocId);
        }

        var distributor = new DurationDistributor(LeafCountWeightStrategy.Instance);
        var tpProfile = new PreparatoryWorksProfile();
        var descendants = new HashSet<int>();
        foreach (var chapter in chapters)
        {
            var windowStart = chapter.WindowStartDay!.Value;
            var windowDays = chapter.WindowDurationDays!.Value;
            var node = PlanDomainFactory.BuildWbsTree(snapshot.Tasks, chapter.DocId);

            plan.Assign(chapter.DocId, windowStart, windowDays, []);
            if (PreparatoryWorksProfile.AppliesTo(chapter.Name))
            {
                tpProfile.Apply(node, windowStart, windowDays, plan);
            }
            else
            {
                distributor.Distribute(node, windowStart, windowDays, plan);
            }

            plan.Rollup(node);
            descendants.UnionWith(PlanDomainFactory.CollectDescendants(snapshot.Tasks, chapter.DocId));
        }

        // --- link replacement: auto links strictly inside chapters, away from pins/milestones -
        bool Replaceable(int docId) => descendants.Contains(docId)
            && !pinnedDocIds.Contains(docId)
            && !byDocId[docId].IsMilestone;

        var removals = snapshot.Links
            .Where(l => Replaceable(l.PredecessorDocId) && Replaceable(l.SuccessorDocId))
            .Select(l => new PlanLinkKey(l.PredecessorDocId, l.SuccessorDocId))
            .ToList();
        var removedPairs = removals.ToHashSet();
        var keptPairs = snapshot.Links
            .Where(l => !removedPairs.Contains(new PlanLinkKey(l.PredecessorDocId, l.SuccessorDocId)))
            .Select(l => new PlanLinkKey(l.PredecessorDocId, l.SuccessorDocId))
            .ToHashSet();

        var additions = new List<PlanLinkSnapshot>();
        foreach (var (docId, assignment) in plan.Assignments)
        {
            if (!Replaceable(docId))
            {
                continue;
            }

            foreach (var pred in assignment.Predecessors)
            {
                var pair = new PlanLinkKey(pred.PredecessorId, docId);
                if (keptPairs.Add(pair))
                {
                    additions.Add(new PlanLinkSnapshot(pred.PredecessorId, docId, pred.Type, pred.LagDays * mpd));
                }
            }
        }

        // --- duration writes for every (re)assigned, unpinned, non-milestone row -------------
        var durationWrites = new Dictionary<int, int>();
        foreach (var (docId, assignment) in plan.Assignments)
        {
            if (!byDocId.TryGetValue(docId, out var row)
                || row.Pinned
                || row.IsMilestone
                || (!descendants.Contains(docId) && !chapters.Any(c => c.DocId == docId)))
            {
                continue;
            }

            durationWrites[docId] = assignment.DurationDays * mpd;
        }

        // --- CPM over the updated graph, then one atomic persistence batch -------------------
        var updatedTasks = PlanSchedulingHelper.WithDurations(snapshot.Tasks, durationWrites);
        var updatedLinks = snapshot.Links
            .Where(l => !removedPairs.Contains(new PlanLinkKey(l.PredecessorDocId, l.SuccessorDocId)))
            .Concat(additions)
            .ToList();
        var scheduleWrites = PlanSchedulingHelper.ComputeScheduleWrites(updatedTasks, updatedLinks);

        var writes = scheduleWrites
            .Select(w => durationWrites.TryGetValue(w.DocId, out var wm) ? w with { DurationWm = wm } : w)
            .ToList();

        await repository.ApplyAsync(revisionId, new PlanUpdateBatch
        {
            Tasks = writes,
            AddLinks = additions,
            RemoveLinks = removals,
            AuditAction = "plan.distributed",
            UserId = userId,
        }, cancellationToken);

        var updated = await repository.GetAsync(revisionId, cancellationToken);
        return PlanDtoMapper.ToDto(updated!);
    }

    /// <summary>
    /// Chapters to distribute: summary rows with a window whose ancestors carry no window
    /// themselves (a nested windowed summary is handled by its own ancestor's run).
    /// </summary>
    private static List<PlanTaskSnapshot> FindDistributableChapters(PlanSnapshot snapshot)
    {
        var byDocId = snapshot.Tasks.ToDictionary(t => t.DocId);
        var result = new List<PlanTaskSnapshot>();
        foreach (var task in snapshot.Tasks)
        {
            if (!task.IsSummary || !task.HasWindow)
            {
                continue;
            }

            var ancestorHasWindow = false;
            var parent = task.ParentDocId;
            while (parent is int parentDocId && byDocId.TryGetValue(parentDocId, out var ancestor))
            {
                if (ancestor.HasWindow)
                {
                    ancestorHasWindow = true;
                    break;
                }

                parent = ancestor.ParentDocId;
            }

            if (!ancestorHasWindow)
            {
                result.Add(task);
            }
        }

        return result;
    }
}
