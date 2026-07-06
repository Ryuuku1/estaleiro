using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Scheduling;

public sealed class PlanTaskTests
{
    [Fact]
    public void Builds_tree_and_sets_parents()
    {
        var leaf1 = new PlanTask(2, "a", 480);
        var leaf2 = new PlanTask(3, "b", 960);
        var summary = new PlanTask(1, "S", 0, children: [leaf1, leaf2]);

        Assert.True(summary.IsSummary);
        Assert.False(leaf1.IsSummary);
        Assert.Same(summary, leaf1.Parent);
        Assert.Same(summary, leaf2.Parent);
        Assert.Null(summary.Parent);
        Assert.Equal(new[] { 2, 3 }, summary.Children.Select(c => c.Id));
    }

    [Fact]
    public void Milestone_must_have_zero_duration_and_no_children()
    {
        Assert.Throws<ArgumentException>(() => new PlanTask(1, "m", 480, isMilestone: true));
        var child = new PlanTask(2, "c", 480);
        Assert.Throws<ArgumentException>(() => new PlanTask(1, "m", 0, isMilestone: true, children: [child]));
    }

    [Fact]
    public void Negative_duration_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlanTask(1, "t", -1));
    }

    [Fact]
    public void A_task_cannot_be_attached_to_two_parents()
    {
        var child = new PlanTask(3, "c", 480);
        _ = new PlanTask(1, "p1", 0, children: [child]);
        Assert.Throws<ArgumentException>(() => new PlanTask(2, "p2", 0, children: [child]));
    }

    [Fact]
    public void Constraints_default_to_asap()
    {
        var task = new PlanTask(1, "t", 480);
        Assert.Equal(TaskConstraint.Asap, task.Constraint);
        Assert.Equal(ConstraintType.AsSoonAsPossible, task.Constraint.Type);

        var snet = TaskConstraint.StartNoEarlierThan(960);
        Assert.Equal(ConstraintType.StartNoEarlierThan, snet.Type);
        Assert.Equal(960, snet.SnetWm);
    }
}
