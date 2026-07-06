using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Golden;

/// <summary>
/// §10.3.3 acceptance bar (a): the C# pipeline must reproduce start_day, dur and preds
/// (id, type, lag) of EVERY task in the validated schedule.json. Zero divergences allowed.
/// </summary>
public sealed class DistributionParityTests
{
    [Fact]
    public void Pipeline_reproduces_every_golden_task_exactly()
    {
        var golden = GoldenSchedule.LoadOrSkip();
        var plan = PlanBuilder09025.Build(golden);

        var divergences = new List<string>();
        foreach (var task in golden.Tasks)
        {
            if (!plan.Assignments.TryGetValue(task.Id, out var assigned))
            {
                divergences.Add($"id {task.Id}: no assignment produced");
                continue;
            }

            var milestone = assigned.IsMilestone && !golden.WbsById[task.Id].IsSummary;
            if (assigned.StartDay != task.StartDay || assigned.DurationDays != task.Dur || milestone != task.Milestone)
            {
                divergences.Add(
                    $"id {task.Id}: got (start {assigned.StartDay}, dur {assigned.DurationDays}, ms {milestone}) " +
                    $"expected (start {task.StartDay}, dur {task.Dur}, ms {task.Milestone})");
                continue;
            }

            if (!assigned.Predecessors.SequenceEqual(task.Preds))
            {
                divergences.Add(
                    $"id {task.Id}: preds [{string.Join("; ", assigned.Predecessors)}] " +
                    $"expected [{string.Join("; ", task.Preds)}]");
            }
        }

        if (plan.Assignments.Count != golden.Tasks.Count)
        {
            divergences.Add($"assignment count {plan.Assignments.Count} != golden task count {golden.Tasks.Count}");
        }

        if (divergences.Count > 0)
        {
            Assert.Fail(
                $"{divergences.Count} divergences from schedule.json. First 20:\n" +
                string.Join("\n", divergences.Take(20)));
        }
    }

    [Fact]
    public void Pipeline_reproduces_the_validated_chapter_windows()
    {
        var golden = GoldenSchedule.LoadOrSkip();
        var plan = PlanBuilder09025.Build(golden);

        foreach (var (chapterId, (startDay, durationDays)) in PlanBuilder09025.Chapters)
        {
            var assigned = plan.Assignments[chapterId];
            Assert.Equal(startDay, assigned.StartDay);
            Assert.Equal(durationDays, assigned.DurationDays);
        }

        // TOTAL milestone pinned SS+90d from the consignação milestone, at day 90 (§5).
        var total = plan.Assignments[1498];
        Assert.Equal(90, total.StartDay);
        Assert.Equal(0, total.DurationDays);
        Assert.Equal(new[] { new DayLink(1, LinkType.StartToStart, 90) }, total.Predecessors);
    }
}
