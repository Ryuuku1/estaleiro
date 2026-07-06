using Estaleiro.Domain.Scheduling;
using DomainPlanTask = Estaleiro.Domain.Scheduling.PlanTask;

namespace Estaleiro.Application.Planning;

/// <summary>
/// Builds Domain scheduling structures from persistence snapshots. Tasks must be supplied in
/// document order (parents before children, <c>order_index</c> sorted); domain ids are the
/// persisted doc ids.
/// </summary>
public static class PlanDomainFactory
{
    /// <summary>Builds the immutable <see cref="DomainPlanTask"/> forest (roots in document order).</summary>
    public static IReadOnlyList<DomainPlanTask> BuildForest(
        IReadOnlyList<PlanTaskSnapshot> tasks, IReadOnlyList<PlanLinkSnapshot> links)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(links);

        var n = tasks.Count;
        var indexByDocId = new Dictionary<int, int>(n);
        for (var i = 0; i < n; i++)
        {
            if (!indexByDocId.TryAdd(tasks[i].DocId, i))
            {
                throw new ApplicationRuleException(
                    "DUPLICATE_DOC_ID", $"Duplicate doc id {tasks[i].DocId} in revision.", 500);
            }
        }

        var childIdx = new List<int>[n];
        for (var i = 0; i < n; i++)
        {
            childIdx[i] = [];
        }

        for (var i = 0; i < n; i++)
        {
            if (tasks[i].ParentDocId is int parentDocId)
            {
                if (!indexByDocId.TryGetValue(parentDocId, out var p) || p >= i)
                {
                    throw new ApplicationRuleException(
                        "BROKEN_HIERARCHY",
                        $"Task {tasks[i].DocId} references parent {parentDocId} that does not precede it.",
                        500);
                }

                childIdx[p].Add(i);
            }
        }

        var predsBySucc = new Dictionary<int, List<TaskLink>>();
        foreach (var link in links)
        {
            if (!predsBySucc.TryGetValue(link.SuccessorDocId, out var list))
            {
                list = [];
                predsBySucc[link.SuccessorDocId] = list;
            }

            list.Add(new TaskLink(link.PredecessorDocId, link.Type, link.LagWm));
        }

        // children always follow their parent in document order → reverse iteration builds bottom-up.
        var nodes = new DomainPlanTask[n];
        for (var i = n - 1; i >= 0; i--)
        {
            var t = tasks[i];
            // A row with children is a summary; the milestone flag never wins over structure
            // (imported files sometimes flag zero-duration summary/total rows as milestones).
            var hasChildren = childIdx[i].Count > 0;
            var isMilestone = t.IsMilestone && !hasChildren;
            nodes[i] = new DomainPlanTask(
                t.DocId,
                t.Name,
                isMilestone ? 0 : t.DurationWm,
                predsBySucc.TryGetValue(t.DocId, out var preds) ? preds : [],
                isMilestone: isMilestone,
                milestoneKind: t.MilestoneKind ?? MilestoneKind.Start,
                constraint: t.Pinned && t.ScheduledStartWm is int startWm
                    ? TaskConstraint.StartNoEarlierThan(startWm)
                    : TaskConstraint.Asap,
                children: childIdx[i].Select(c => nodes[c]).ToArray());
        }

        var roots = new List<DomainPlanTask>();
        for (var i = 0; i < n; i++)
        {
            if (tasks[i].ParentDocId is null)
            {
                roots.Add(nodes[i]);
            }
        }

        return roots;
    }

    /// <summary>
    /// Builds the structural <see cref="WbsNode"/> tree of one chapter for §10.1 distribution.
    /// Milestone rows are excluded — they keep their own conventions (§5) and are never
    /// redistributed.
    /// </summary>
    public static WbsNode BuildWbsTree(IReadOnlyList<PlanTaskSnapshot> tasks, int chapterDocId)
    {
        ArgumentNullException.ThrowIfNull(tasks);

        var childrenByParent = tasks
            .Where(t => t.ParentDocId is not null)
            .GroupBy(t => t.ParentDocId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.OrderIndex).ToList());

        var chapter = tasks.FirstOrDefault(t => t.DocId == chapterDocId)
            ?? throw new ApplicationRuleException("UNKNOWN_TASK", $"Task {chapterDocId} not found.", 404);

        return Build(chapter);

        WbsNode Build(PlanTaskSnapshot row)
        {
            // Exclude only LEAF milestones (0-duration markers). A row with children is a summary
            // even if the imported file flags it as a milestone (a budget "total row" artifact, §5),
            // so it must stay in the tree or its leaves would never be distributed.
            var children = childrenByParent.TryGetValue(row.DocId, out var kids)
                ? kids.Where(k => !k.IsMilestone || childrenByParent.ContainsKey(k.DocId))
                    .Select(Build).ToArray()
                : [];
            return new WbsNode(row.DocId, row.Name, children);
        }
    }

    /// <summary>Doc ids strictly under <paramref name="chapterDocId"/> (all rows, milestones included).</summary>
    public static HashSet<int> CollectDescendants(IReadOnlyList<PlanTaskSnapshot> tasks, int chapterDocId)
    {
        ArgumentNullException.ThrowIfNull(tasks);

        var childrenByParent = tasks
            .Where(t => t.ParentDocId is not null)
            .ToLookup(t => t.ParentDocId!.Value);

        var result = new HashSet<int>();
        var stack = new Stack<int>();
        stack.Push(chapterDocId);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            foreach (var child in childrenByParent[current])
            {
                if (result.Add(child.DocId))
                {
                    stack.Push(child.DocId);
                }
            }
        }

        return result;
    }
}
