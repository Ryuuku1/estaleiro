using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Scheduling;

public sealed class CpmSchedulerCycleTests
{
    private const LinkType FS = LinkType.FinishToStart;

    [Fact]
    public void Direct_cycle_throws_with_the_cycle_path()
    {
        var a = new PlanTask(1, "A", 480, [new TaskLink(2, FS, 0)]);
        var b = new PlanTask(2, "B", 480, [new TaskLink(1, FS, 0)]);

        var ex = Assert.Throws<CircularDependencyException>(() => new CpmScheduler().Schedule([a, b]));

        Assert.Contains(1, ex.CyclePath);
        Assert.Contains(2, ex.CyclePath);
        Assert.Equal(ex.CyclePath[0], ex.CyclePath[^1]);
        Assert.Contains("->", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Self_link_throws()
    {
        var a = new PlanTask(1, "A", 480, [new TaskLink(1, FS, 0)]);
        var ex = Assert.Throws<CircularDependencyException>(() => new CpmScheduler().Schedule([a]));
        Assert.Equal(new[] { 1, 1 }, ex.CyclePath);
    }

    [Fact]
    public void Three_task_cycle_lists_all_members()
    {
        var a = new PlanTask(1, "A", 480, [new TaskLink(3, FS, 0)]);
        var b = new PlanTask(2, "B", 480, [new TaskLink(1, FS, 0)]);
        var c = new PlanTask(3, "C", 480, [new TaskLink(2, FS, 0)]);

        var ex = Assert.Throws<CircularDependencyException>(() => new CpmScheduler().Schedule([a, b, c]));

        Assert.Superset(new HashSet<int> { 1, 2, 3 }, ex.CyclePath.ToHashSet());
    }

    [Fact]
    public void Summary_linked_after_its_own_descendant_is_circular()
    {
        // the summary's link floor pushes all descendants, including the predecessor itself
        var leaf = new PlanTask(2, "leaf", 480);
        var summary = new PlanTask(1, "S", 0, [new TaskLink(2, FS, 0)], children: [leaf]);

        Assert.Throws<CircularDependencyException>(() => new CpmScheduler().Schedule([summary]));
    }

    [Fact]
    public void Task_linked_after_its_own_parent_summary_is_circular()
    {
        // MS Project semantics: the summary's dates depend on the child, the child's floor on the summary
        var leaf = new PlanTask(2, "leaf", 480, [new TaskLink(1, FS, 0)]);
        _ = new PlanTask(1, "S", 0, children: [leaf]);

        Assert.Throws<CircularDependencyException>(() => new CpmScheduler().Schedule([leaf.Parent!]));
    }

    [Fact]
    public void Acyclic_summary_links_do_not_false_positive()
    {
        // two sibling summaries linked to each other's rows (the 058/25 tipo style) is legal
        var aKids = new[] { new PlanTask(11, "a1", 480), new PlanTask(12, "a2", 480, [new TaskLink(11, FS, 0)]) };
        var a = new PlanTask(1, "A", 0, children: aKids);
        var bKids = new[] { new PlanTask(21, "b1", 480) };
        var b = new PlanTask(2, "B", 0, [new TaskLink(1, LinkType.StartToStart, 3360)], children: bKids);

        var result = new CpmScheduler().Schedule([a, b]);

        Assert.Equal(3360, result.Tasks[21].StartWm);
    }
}
