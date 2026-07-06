using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Golden;

/// <summary>
/// §10.3.3 acceptance bar (c): backward-pass sanity on the golden plan — the pinned end chain is
/// critical, no negative slack anywhere, and the critical set is plausible (§5: ~2% on the
/// reference file; asserted as non-empty and a small fraction, not an exact percentage).
/// </summary>
public sealed class BackwardPassSanityTests
{
    [Fact]
    public void End_milestone_and_pinned_chain_are_critical()
    {
        var golden = GoldenSchedule.LoadOrSkip();
        var result = new CpmScheduler().Schedule(golden.BuildPlanTaskForest());

        // TOTAL milestone (day 90, pinned SS+90 from the consignação milestone)
        Assert.True(result.Tasks[1498].IsCritical, "end milestone 1498 must be critical");
        Assert.Equal(0, result.Tasks[1498].TotalSlackWm);

        // its pinned predecessor: the consignação milestone
        Assert.True(result.Tasks[1].IsCritical, "consignação milestone 1 must be critical");
    }

    [Fact]
    public void Total_slack_is_never_negative()
    {
        var golden = GoldenSchedule.LoadOrSkip();
        var result = new CpmScheduler().Schedule(golden.BuildPlanTaskForest());

        var negatives = result.Tasks.Where(kv => kv.Value.TotalSlackWm < 0).Select(kv => kv.Key).ToList();
        if (negatives.Count > 0)
        {
            Assert.Fail($"{negatives.Count} tasks with negative total slack: {string.Join(", ", negatives.Take(20))}");
        }
    }

    [Fact]
    public void Free_slack_is_bounded_by_total_slack_and_non_negative()
    {
        var golden = GoldenSchedule.LoadOrSkip();
        var result = new CpmScheduler().Schedule(golden.BuildPlanTaskForest());

        foreach (var (id, schedule) in result.Tasks)
        {
            Assert.True(schedule.FreeSlackWm >= 0, $"task {id}: free slack {schedule.FreeSlackWm} < 0");
            Assert.True(
                schedule.FreeSlackWm <= schedule.TotalSlackWm,
                $"task {id}: free slack {schedule.FreeSlackWm} > total slack {schedule.TotalSlackWm}");
        }
    }

    [Fact]
    public void Critical_set_is_plausible()
    {
        var golden = GoldenSchedule.LoadOrSkip();
        var result = new CpmScheduler().Schedule(golden.BuildPlanTaskForest());

        var critical = result.Tasks.Where(kv => kv.Value.IsCritical).Select(kv => kv.Key).ToHashSet();

        Assert.NotEmpty(critical);
        Assert.Contains(1, critical);
        Assert.Contains(1498, critical);

        // plausible, not everything: the reference file sits around ~2% critical (§5)
        Assert.True(
            critical.Count < result.Tasks.Count / 2,
            $"critical set implausibly large: {critical.Count} of {result.Tasks.Count}");
    }
}
