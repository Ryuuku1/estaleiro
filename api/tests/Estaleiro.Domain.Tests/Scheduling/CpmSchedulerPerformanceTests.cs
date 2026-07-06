using System.Diagnostics;
using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Scheduling;

public sealed class CpmSchedulerPerformanceTests
{
    /// <summary>NFR-1 / FR-4.4: full schedule (forward + backward + slack) of 2,000 tasks &lt; 200 ms.</summary>
    [Fact]
    public void Schedules_2000_tasks_under_200_ms()
    {
        var roots = BuildLargePlan(out var taskCount);
        Assert.True(taskCount >= 2000, $"generated plan too small: {taskCount}");

        var scheduler = new CpmScheduler();
        _ = scheduler.Schedule(roots); // warm-up (JIT)

        var stopwatch = Stopwatch.StartNew();
        var result = scheduler.Schedule(roots);
        stopwatch.Stop();

        Assert.Equal(taskCount, result.Tasks.Count);
        Assert.True(
            stopwatch.ElapsedMilliseconds < 200,
            $"full schedule of {taskCount} tasks took {stopwatch.ElapsedMilliseconds} ms (budget: 200 ms)");
    }

    private static List<PlanTask> BuildLargePlan(out int taskCount)
    {
        const LinkType FS = LinkType.FinishToStart;
        const LinkType SS = LinkType.StartToStart;

        var wm = WorkCalendar.SevenDayHouse().MinutesPerDay;
        var roots = new List<PlanTask>();
        var nextId = 1;

        var startMilestone = new PlanTask(nextId++, "consignação", 0, isMilestone: true);
        roots.Add(startMilestone);

        var count = 1;
        var previousChapterId = -1;
        for (var chapter = 0; chapter < 16; chapter++)
        {
            TaskLink[] chapterPreds = previousChapterId < 0
                ? [new TaskLink(startMilestone.Id, FS, 0)]
                : [new TaskLink(previousChapterId, SS, 7 * wm)];

            var subSummaries = new List<PlanTask>();
            var previousSubId = -1;
            for (var sub = 0; sub < 4; sub++)
            {
                var leaves = new List<PlanTask>();
                var previousLeafId = -1;
                for (var leaf = 0; leaf < 30; leaf++)
                {
                    TaskLink[] preds = previousLeafId < 0
                        ? []
                        : [new TaskLink(previousLeafId, FS, 0)];
                    var task = new PlanTask(nextId, $"leaf {nextId}", ((leaf % 9) + 1) * wm, preds);
                    previousLeafId = nextId;
                    nextId++;
                    leaves.Add(task);
                    count++;
                }

                TaskLink[] subPreds = previousSubId < 0
                    ? []
                    : [new TaskLink(previousSubId, SS, 3 * wm)];
                var subSummary = new PlanTask(nextId, $"sub {nextId}", 0, subPreds, children: leaves);
                previousSubId = nextId;
                nextId++;
                subSummaries.Add(subSummary);
                count++;
            }

            var chapterSummary = new PlanTask(nextId, $"chapter {nextId}", 0, chapterPreds, children: subSummaries);
            previousChapterId = nextId;
            nextId++;
            roots.Add(chapterSummary);
            count++;
        }

        var endMilestone = new PlanTask(
            nextId++,
            "conclusão",
            0,
            [new TaskLink(startMilestone.Id, SS, 700 * wm), new TaskLink(previousChapterId, LinkType.FinishToFinish, 0)],
            isMilestone: true,
            milestoneKind: MilestoneKind.End);
        roots.Add(endMilestone);
        count++;

        taskCount = count;
        return roots;
    }
}
