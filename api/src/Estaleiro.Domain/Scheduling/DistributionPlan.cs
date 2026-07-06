namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// Mutable store of per-task <see cref="PlanAssignment"/>s produced by the §10.1 pipeline
/// (the reference implementation's <c>sched</c> dictionary), plus user pins: a pinned task's
/// assignment is never overwritten — <see cref="Assign"/> becomes a no-op and
/// <see cref="Rollup"/> keeps the pinned window, so re-distribution flows around it (FR-3.3).
/// </summary>
public sealed class DistributionPlan
{
    private readonly Dictionary<int, PlanAssignment> _assignments = [];
    private readonly HashSet<int> _pinned = [];

    public IReadOnlyDictionary<int, PlanAssignment> Assignments => _assignments;

    public IReadOnlyCollection<int> PinnedIds => _pinned;

    /// <summary>
    /// Records an assignment. No-op when <paramref name="taskId"/> is pinned and already assigned.
    /// </summary>
    public void Assign(
        int taskId,
        int startDay,
        int durationDays,
        IReadOnlyList<DayLink>? predecessors = null,
        bool isMilestone = false)
    {
        if (_pinned.Contains(taskId) && _assignments.ContainsKey(taskId))
        {
            return;
        }

        _assignments[taskId] = new PlanAssignment(
            startDay,
            durationDays,
            predecessors is null || predecessors.Count == 0 ? [] : predecessors.ToArray(),
            isMilestone);
    }

    /// <summary>Marks a task as pinned; its current (and first, if not yet assigned) assignment sticks.</summary>
    public void Pin(int taskId) => _pinned.Add(taskId);

    public bool IsPinned(int taskId) => _pinned.Contains(taskId);

    public bool TryGetAssignment(int taskId, out PlanAssignment assignment)
    {
        if (_assignments.TryGetValue(taskId, out var found))
        {
            assignment = found;
            return true;
        }

        assignment = null!;
        return false;
    }

    /// <summary>
    /// Bottom-up rollup of unassigned summaries (exact port of the reference <c>rollup()</c>):
    /// a summary's span becomes [min child start, max child end); already-assigned summaries keep
    /// their predecessors and milestone flag but adopt the rolled-up window (unless pinned); id 0
    /// (the project summary row) is never assigned. Returns the node's span or null when nothing
    /// under it is assigned.
    /// </summary>
    public (int StartDay, int EndDay)? Rollup(WbsNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (node.Children.Count == 0)
        {
            return _assignments.TryGetValue(node.Id, out var leaf)
                ? (leaf.StartDay, leaf.StartDay + leaf.DurationDays)
                : null;
        }

        var hasSpan = false;
        var s0 = int.MaxValue;
        var e0 = int.MinValue;
        foreach (var child in node.Children)
        {
            if (Rollup(child) is (int s, int e))
            {
                hasSpan = true;
                s0 = Math.Min(s0, s);
                e0 = Math.Max(e0, e);
            }
        }

        if (!hasSpan)
        {
            return null;
        }

        if (node.Id != 0)
        {
            if (_pinned.Contains(node.Id) && _assignments.ContainsKey(node.Id))
            {
                // pinned window is inviolable
            }
            else if (_assignments.TryGetValue(node.Id, out var existing))
            {
                _assignments[node.Id] = existing with
                {
                    StartDay = s0,
                    DurationDays = Math.Max(e0 - s0, 0),
                };
            }
            else
            {
                Assign(node.Id, s0, e0 - s0, []);
            }
        }

        return (s0, e0);
    }
}
