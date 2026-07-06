using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Scheduling;

public sealed class DistributionPlanTests
{
    [Fact]
    public void Rollup_assigns_unassigned_summaries_bottom_up()
    {
        var tree = new WbsNode(10, "root",
        [
            new WbsNode(11, "A", [new WbsNode(12), new WbsNode(13)]),
            new WbsNode(14),
        ]);
        var plan = new DistributionPlan();
        plan.Assign(12, 2, 3);
        plan.Assign(13, 4, 6);
        plan.Assign(14, 0, 5);

        var span = plan.Rollup(tree);

        Assert.Equal((0, 10), span);
        Assert.Equal(2, plan.Assignments[11].StartDay);
        Assert.Equal(8, plan.Assignments[11].DurationDays);
        Assert.Equal(10, plan.Assignments[11].StartDay + plan.Assignments[11].DurationDays);
        Assert.Empty(plan.Assignments[11].Predecessors);
        Assert.Equal(0, plan.Assignments[10].StartDay);
        Assert.Equal(10, plan.Assignments[10].DurationDays);
    }

    [Fact]
    public void Rollup_updates_preassigned_summaries_but_keeps_their_links()
    {
        var links = new[] { new DayLink(1, LinkType.FinishToStart, 0) };
        var tree = new WbsNode(2, "chapter", [new WbsNode(3), new WbsNode(4)]);
        var plan = new DistributionPlan();
        plan.Assign(2, 0, 90, links);
        plan.Assign(3, 5, 10);
        plan.Assign(4, 20, 30);

        plan.Rollup(tree);

        var chapter = plan.Assignments[2];
        Assert.Equal(5, chapter.StartDay);
        Assert.Equal(45, chapter.DurationDays);
        Assert.Equal(links, chapter.Predecessors);
    }

    [Fact]
    public void Rollup_never_assigns_the_project_summary_row_id_0()
    {
        var tree = new WbsNode(0, "project", [new WbsNode(1)]);
        var plan = new DistributionPlan();
        plan.Assign(1, 3, 4);

        var span = plan.Rollup(tree);

        Assert.Equal((3, 7), span);
        Assert.False(plan.Assignments.ContainsKey(0));
    }

    [Fact]
    public void Rollup_returns_null_for_fully_unassigned_subtrees()
    {
        var tree = new WbsNode(1, "root", [new WbsNode(2), new WbsNode(3, "S", [new WbsNode(4)])]);
        var plan = new DistributionPlan();

        Assert.Null(plan.Rollup(tree));
        Assert.Empty(plan.Assignments);
    }

    [Fact]
    public void Rollup_keeps_a_pinned_summary_window()
    {
        var tree = new WbsNode(5, "S", [new WbsNode(6), new WbsNode(7)]);
        var plan = new DistributionPlan();
        plan.Assign(5, 0, 100);
        plan.Pin(5);
        plan.Assign(6, 10, 5);
        plan.Assign(7, 20, 10);

        plan.Rollup(tree);

        Assert.Equal(0, plan.Assignments[5].StartDay);
        Assert.Equal(100, plan.Assignments[5].DurationDays);
    }

    [Fact]
    public void Assign_is_a_no_op_for_pinned_assigned_tasks()
    {
        var plan = new DistributionPlan();
        plan.Assign(1, 5, 10);
        plan.Pin(1);
        plan.Assign(1, 99, 99);

        Assert.Equal(5, plan.Assignments[1].StartDay);
        Assert.Equal(10, plan.Assignments[1].DurationDays);
        Assert.True(plan.IsPinned(1));
        Assert.Contains(1, plan.PinnedIds);
    }

    [Fact]
    public void Pin_before_first_assignment_lets_the_first_write_stick()
    {
        var plan = new DistributionPlan();
        plan.Pin(1);
        plan.Assign(1, 5, 10);
        plan.Assign(1, 99, 99);

        Assert.Equal(5, plan.Assignments[1].StartDay);
        Assert.Equal(10, plan.Assignments[1].DurationDays);
    }
}
