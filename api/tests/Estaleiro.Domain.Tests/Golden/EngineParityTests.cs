using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Golden;

/// <summary>
/// §10.3.3 acceptance bar (b): the CPM engine, fed only durations + links + hierarchy from the
/// golden plan (first children anchored by parent floors, no SNET — exactly like the exported
/// file), must compute every start/finish equal to the stored values on the working-minute axis.
/// This is the port of the validated <c>simulate_engine.py</c> comparison. Zero diffs allowed.
/// </summary>
public sealed class EngineParityTests
{
    [Fact]
    public void Forward_pass_reproduces_every_stored_date()
    {
        var golden = GoldenSchedule.LoadOrSkip();
        var roots = golden.BuildPlanTaskForest();
        var wmPerDay = WorkCalendar.SevenDayHouse().MinutesPerDay;

        var result = new CpmScheduler().Schedule(roots);

        var diffs = new List<string>();
        foreach (var task in golden.Tasks)
        {
            var computed = result.Tasks[task.Id];
            var expectedStart = task.StartDay * wmPerDay;
            var expectedFinish = (task.StartDay + task.Dur) * wmPerDay;
            if (computed.StartWm != expectedStart || computed.FinishWm != expectedFinish)
            {
                diffs.Add(
                    $"id {task.Id}: computed [{computed.StartWm}, {computed.FinishWm}] wm " +
                    $"expected [{expectedStart}, {expectedFinish}] wm ({task.Name})");
            }
        }

        if (diffs.Count > 0)
        {
            Assert.Fail(
                $"{diffs.Count} tasks with computed dates differing from schedule.json. First 20:\n" +
                string.Join("\n", diffs.Take(20)));
        }

        // project finish = day 90 on the wm axis
        Assert.Equal(90 * wmPerDay, result.ProjectFinishWm);
    }

    [Fact]
    public void Forward_pass_converges_quickly()
    {
        var golden = GoldenSchedule.LoadOrSkip();
        var roots = golden.BuildPlanTaskForest();

        var result = new CpmScheduler().Schedule(roots);

        // the reference simulator converged in 17 iterations on the 1,499-task file
        Assert.InRange(result.ForwardIterations, 1, 199);
        Assert.InRange(result.BackwardIterations, 1, 199);
    }
}
