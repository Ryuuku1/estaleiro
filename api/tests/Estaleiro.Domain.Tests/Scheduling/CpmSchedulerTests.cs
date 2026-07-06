using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Scheduling;

public sealed class CpmSchedulerTests
{
    private const LinkType FS = LinkType.FinishToStart;
    private const LinkType SS = LinkType.StartToStart;
    private const LinkType FF = LinkType.FinishToFinish;
    private const LinkType SF = LinkType.StartToFinish;

    private static PlanTask Leaf(int id, int durWm, params TaskLink[] preds) =>
        new(id, $"T{id}", durWm, preds);

    private static ScheduleResult Schedule(params PlanTask[] roots) =>
        new CpmScheduler().Schedule(roots);

    [Fact]
    public void Finish_to_start_with_lag()
    {
        var result = Schedule(Leaf(1, 960), Leaf(2, 480, new TaskLink(1, FS, 480)));
        Assert.Equal(1440, result.Tasks[2].StartWm);
        Assert.Equal(1920, result.Tasks[2].FinishWm);
    }

    [Fact]
    public void Start_to_start_with_lag()
    {
        var result = Schedule(Leaf(1, 960), Leaf(2, 480, new TaskLink(1, SS, 480)));
        Assert.Equal(480, result.Tasks[2].StartWm);
    }

    [Fact]
    public void Finish_to_finish_pushes_the_finish()
    {
        var result = Schedule(Leaf(1, 960), Leaf(2, 480, new TaskLink(1, FF, 0)));
        Assert.Equal(480, result.Tasks[2].StartWm);
        Assert.Equal(960, result.Tasks[2].FinishWm);
    }

    [Fact]
    public void Start_to_finish_pushes_the_finish_from_the_predecessor_start()
    {
        var result = Schedule(Leaf(1, 960), Leaf(2, 480, new TaskLink(1, SF, 960)));
        Assert.Equal(480, result.Tasks[2].StartWm);
        Assert.Equal(960, result.Tasks[2].FinishWm);
    }

    [Fact]
    public void Negative_lag_is_a_lead()
    {
        var result = Schedule(Leaf(1, 960), Leaf(2, 480, new TaskLink(1, FS, -480)));
        Assert.Equal(480, result.Tasks[2].StartWm);
    }

    [Fact]
    public void Nothing_starts_before_project_start()
    {
        var result = Schedule(Leaf(1, 960), Leaf(2, 480, new TaskLink(1, FS, -4800)));
        Assert.Equal(0, result.Tasks[2].StartWm);
    }

    [Fact]
    public void Project_start_option_shifts_the_floor()
    {
        var options = new ScheduleOptions { ProjectStartWm = 960 };
        var result = new CpmScheduler().Schedule([Leaf(1, 480)], options);
        Assert.Equal(960, result.Tasks[1].StartWm);
        Assert.Equal(1440, result.Tasks[1].FinishWm);
    }

    [Fact]
    public void Snet_constraint_floors_the_start()
    {
        var pinned = new PlanTask(1, "snet", 480, constraint: TaskConstraint.StartNoEarlierThan(960));
        var result = Schedule(pinned);
        Assert.Equal(960, result.Tasks[1].StartWm);
    }

    [Fact]
    public void Snet_and_links_combine_with_max()
    {
        var a = Leaf(1, 960);
        var late = new PlanTask(2, "late", 480, [new TaskLink(1, FS, 0)], constraint: TaskConstraint.StartNoEarlierThan(2400));
        var early = new PlanTask(3, "early", 480, [new TaskLink(1, FS, 0)], constraint: TaskConstraint.StartNoEarlierThan(100));
        var result = Schedule(a, late, early);
        Assert.Equal(2400, result.Tasks[2].StartWm); // SNET wins
        Assert.Equal(960, result.Tasks[3].StartWm);  // link wins
    }

    [Fact]
    public void Summary_link_pushes_all_descendants_transitively()
    {
        var x = Leaf(1, 480);
        var c1 = Leaf(3, 480);
        var c2 = Leaf(5, 480);
        var sub = new PlanTask(4, "sub", 0, children: [c2]);
        var summary = new PlanTask(2, "S", 0, [new TaskLink(1, SS, 960)], children: [c1, sub]);

        var result = Schedule(x, summary);

        Assert.Equal(960, result.Tasks[3].StartWm); // direct child pushed
        Assert.Equal(960, result.Tasks[5].StartWm); // grandchild pushed transitively
        Assert.Equal(960, result.Tasks[2].StartWm); // summary rolls up
        Assert.Equal(1440, result.Tasks[2].FinishWm);
    }

    [Fact]
    public void Summaries_roll_up_min_start_and_max_finish()
    {
        var early = Leaf(2, 480);
        var late = new PlanTask(3, "late", 960, constraint: TaskConstraint.StartNoEarlierThan(2400));
        var summary = new PlanTask(1, "S", 0, children: [early, late]);

        var result = Schedule(summary);

        Assert.Equal(0, result.Tasks[1].StartWm);
        Assert.Equal(3360, result.Tasks[1].FinishWm);
    }

    [Fact]
    public void End_milestone_sits_at_the_chapter_finish()
    {
        var work = Leaf(2, 43200);
        var chapter = new PlanTask(1, "CAP", 0, children: [work]);
        var milestone = new PlanTask(3, "fim", 0, [new TaskLink(1, FF, 0)], isMilestone: true, milestoneKind: MilestoneKind.End);

        var result = Schedule(chapter, milestone);

        Assert.Equal(43200, result.Tasks[3].StartWm);
        Assert.Equal(43200, result.Tasks[3].FinishWm);
    }

    [Fact]
    public void Chain_is_critical_and_parallel_short_task_has_slack()
    {
        var a = Leaf(1, 960);
        var b = Leaf(2, 1440, new TaskLink(1, FS, 0));
        var c = Leaf(3, 480);

        var result = Schedule(a, b, c);

        Assert.Equal(2400, result.ProjectFinishWm);
        Assert.True(result.Tasks[1].IsCritical);
        Assert.True(result.Tasks[2].IsCritical);
        Assert.Equal(0, result.Tasks[1].TotalSlackWm);
        Assert.Equal(0, result.Tasks[2].TotalSlackWm);
        Assert.False(result.Tasks[3].IsCritical);
        Assert.Equal(1920, result.Tasks[3].TotalSlackWm);
        Assert.Equal(1920, result.Tasks[3].FreeSlackWm);
    }

    [Fact]
    public void Free_slack_measures_headroom_to_the_earliest_successor()
    {
        var shortTask = Leaf(1, 480);
        var longTask = Leaf(2, 1440);
        var join = Leaf(3, 480, new TaskLink(1, FS, 0), new TaskLink(2, FS, 0));

        var result = Schedule(shortTask, longTask, join);

        Assert.Equal(1440, result.Tasks[3].StartWm);
        Assert.Equal(960, result.Tasks[1].TotalSlackWm);
        Assert.Equal(960, result.Tasks[1].FreeSlackWm);
        Assert.True(result.Tasks[2].IsCritical);
        Assert.Equal(0, result.Tasks[2].FreeSlackWm);
    }

    [Fact]
    public void Critical_threshold_widens_the_critical_set()
    {
        var a = Leaf(1, 960);
        var b = Leaf(2, 1440, new TaskLink(1, FS, 0));
        var c = Leaf(3, 480);

        var options = new ScheduleOptions { CriticalSlackThresholdWm = 1920 };
        var result = new CpmScheduler().Schedule([a, b, c], options);

        Assert.True(result.Tasks[3].IsCritical);
    }

    [Fact]
    public void Pinned_project_finish_grows_slack()
    {
        var a = Leaf(1, 960);
        var options = new ScheduleOptions { ProjectFinishWm = 1920 };
        var result = new CpmScheduler().Schedule([a], options);

        Assert.Equal(1920, result.ProjectFinishWm);
        Assert.Equal(960, result.Tasks[1].TotalSlackWm);
        Assert.False(result.Tasks[1].IsCritical);
    }

    [Fact]
    public void Pinned_end_milestone_chain_is_critical()
    {
        // house convention (§5): end milestone's only predecessor is the start milestone SS+prazo
        var start = new PlanTask(1, "consignação", 0, isMilestone: true);
        var work = Leaf(2, 960, new TaskLink(1, FS, 0));
        var end = new PlanTask(3, "conclusão", 0, [new TaskLink(1, SS, 43200)], isMilestone: true, milestoneKind: MilestoneKind.End);

        var result = Schedule(start, work, end);

        Assert.Equal(43200, result.ProjectFinishWm);
        Assert.True(result.Tasks[1].IsCritical);
        Assert.True(result.Tasks[3].IsCritical);
        Assert.False(result.Tasks[2].IsCritical);
        Assert.Equal(43200 - 960, result.Tasks[2].TotalSlackWm);
    }

    [Fact]
    public void Schedule_is_deterministic()
    {
        var first = Schedule(BuildSmallPlan());
        var second = Schedule(BuildSmallPlan());

        Assert.Equal(first.Tasks.Count, second.Tasks.Count);
        foreach (var (id, schedule) in first.Tasks)
        {
            Assert.Equal(schedule, second.Tasks[id]);
        }

        Assert.Equal(first.ForwardIterations, second.ForwardIterations);
        Assert.Equal(first.BackwardIterations, second.BackwardIterations);
    }

    [Fact]
    public void Empty_plan_yields_empty_result()
    {
        var result = new CpmScheduler().Schedule([]);
        Assert.Empty(result.Tasks);
    }

    [Fact]
    public void Duplicate_ids_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => Schedule(Leaf(1, 480), Leaf(1, 960)));
    }

    [Fact]
    public void Unknown_predecessor_ids_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => Schedule(Leaf(1, 480, new TaskLink(99, FS, 0))));
    }

    [Fact]
    public void Non_root_tasks_are_rejected_as_roots()
    {
        var child = Leaf(2, 480);
        var parent = new PlanTask(1, "p", 0, children: [child]);
        _ = parent;
        Assert.Throws<ArgumentException>(() => Schedule(child));
    }

    [Fact]
    public void Iteration_cap_throws_a_convergence_exception()
    {
        var a = Leaf(1, 960);
        var b = Leaf(2, 480, new TaskLink(1, FS, 0));
        var options = new ScheduleOptions { MaxIterations = 1 };
        Assert.Throws<ScheduleConvergenceException>(() => new CpmScheduler().Schedule([a, b], options));
    }

    [Fact]
    public void Slack_invariants_hold_on_a_mixed_plan()
    {
        var result = Schedule(BuildSmallPlan());

        foreach (var (id, s) in result.Tasks)
        {
            Assert.True(s.FinishWm >= s.StartWm, $"task {id}: finish before start");
            Assert.True(s.LateStartWm >= s.StartWm, $"task {id}: late start before early start");
            Assert.True(s.LateFinishWm >= s.FinishWm, $"task {id}: late finish before early finish");
            Assert.True(s.TotalSlackWm >= 0, $"task {id}: negative total slack");
            Assert.True(s.FreeSlackWm >= 0, $"task {id}: negative free slack");
            Assert.True(s.FreeSlackWm <= s.TotalSlackWm, $"task {id}: free slack exceeds total slack");
        }
    }

    private static PlanTask BuildSmallPlan()
    {
        var m0 = new PlanTask(1, "início", 0, isMilestone: true);
        var t1 = Leaf(2, 3360, new TaskLink(1, FS, 0));
        var t2 = Leaf(3, 4800, new TaskLink(2, SS, 960));
        var t3 = Leaf(4, 960, new TaskLink(3, FF, 480));
        var sub = new PlanTask(5, "sub", 0, [new TaskLink(2, SS, 1440)], children: [Leaf(6, 2400), Leaf(7, 1920, new TaskLink(6, FS, 0))]);
        return new PlanTask(8, "root", 0, children: [m0, t1, t2, t3, sub]);
    }
}
