using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Application.Planning;

/// <summary>
/// Shared use-case plumbing: runs the Domain CPM engine over a snapshot's rows and turns the
/// result into persistence writes (denormalized dates/slack/critical snapshot, §9).
/// Propagates <see cref="CircularDependencyException"/> untouched — the API maps it to 409.
/// </summary>
internal static class PlanSchedulingHelper
{
    /// <summary>Schedules <paramref name="tasks"/>+<paramref name="links"/> and returns per-row schedule writes.</summary>
    public static IReadOnlyList<PlanTaskWrite> ComputeScheduleWrites(
        IReadOnlyList<PlanTaskSnapshot> tasks, IReadOnlyList<PlanLinkSnapshot> links)
    {
        var result = Schedule(tasks, links);
        var writes = new List<PlanTaskWrite>(tasks.Count);
        foreach (var task in tasks)
        {
            var schedule = result.Tasks[task.DocId];
            writes.Add(new PlanTaskWrite
            {
                DocId = task.DocId,
                SetSchedule = true,
                ScheduledStartWm = schedule.StartWm,
                ScheduledFinishWm = schedule.FinishWm,
                TotalSlackWm = schedule.TotalSlackWm,
                IsCritical = schedule.IsCritical,
            });
        }

        return writes;
    }

    public static ScheduleResult Schedule(
        IReadOnlyList<PlanTaskSnapshot> tasks, IReadOnlyList<PlanLinkSnapshot> links)
    {
        var forest = PlanDomainFactory.BuildForest(tasks, links);
        return new CpmScheduler().Schedule(forest);
    }

    /// <summary>Returns a copy of <paramref name="tasks"/> with per-row duration overrides applied.</summary>
    public static IReadOnlyList<PlanTaskSnapshot> WithDurations(
        IReadOnlyList<PlanTaskSnapshot> tasks, IReadOnlyDictionary<int, int> durationWmByDocId)
    {
        if (durationWmByDocId.Count == 0)
        {
            return tasks;
        }

        return tasks
            .Select(t => durationWmByDocId.TryGetValue(t.DocId, out var wm) ? t with { DurationWm = wm } : t)
            .ToList();
    }
}
