using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Scheduling;

/// <summary>
/// Exact-value tests for the §10.1 distributor, hand-computed with the reference algorithm
/// (Python round-half-to-even semantics included).
/// </summary>
public sealed class DurationDistributorTests
{
    private const LinkType FS = LinkType.FinishToStart;
    private const LinkType SS = LinkType.StartToStart;

    private static PlanAssignment Distribute(WbsNode parent, int start, int days, DistributionPlan plan, int childId)
    {
        new DurationDistributor().Distribute(parent, start, days, plan);
        return plan.Assignments[childId];
    }

    [Fact]
    public void Two_equal_leaves_in_a_10_day_window()
    {
        // raw = [5, 5]; stretch 1.3 → round(6.5) = 6 (half-to-even); last child pinned to the end
        var parent = new WbsNode(1, "P", [new WbsNode(2), new WbsNode(3)]);
        var plan = new DistributionPlan();
        new DurationDistributor().Distribute(parent, 0, 10, plan);

        Assert.Equal(new PlanAssignment(0, 6, []), plan.Assignments[2], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(4, 6, [new DayLink(2, SS, 4)]), plan.Assignments[3], PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Three_equal_leaves_in_a_9_day_window()
    {
        // raw = 3 each; stretch 1.3 → round(3.9) = 4; offsets round(frac·(D−d)) then monotonic
        var parent = new WbsNode(1, "P", [new WbsNode(2), new WbsNode(3), new WbsNode(4)]);
        var plan = new DistributionPlan();
        new DurationDistributor().Distribute(parent, 0, 9, plan);

        Assert.Equal(new PlanAssignment(0, 4, []), plan.Assignments[2], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(2, 4, [new DayLink(2, SS, 2)]), plan.Assignments[3], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(5, 4, [new DayLink(3, SS, 3)]), plan.Assignments[4], PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Contiguous_siblings_get_FS_links()
    {
        // D=2, two leaves: d = round(1.3) = 1 each; second child starts exactly at the first's end
        var parent = new WbsNode(1, "P", [new WbsNode(2), new WbsNode(3)]);
        var plan = new DistributionPlan();
        new DurationDistributor().Distribute(parent, 5, 2, plan);

        Assert.Equal(new PlanAssignment(5, 1, []), plan.Assignments[2], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(6, 1, [new DayLink(2, FS, 0)]), plan.Assignments[3], PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Summary_child_switches_to_the_1_6_stretch_and_recurses()
    {
        // window 20: leaf (w=1) and summary of 2 leaves (w=2); stretch 1.6
        var summaryChild = new WbsNode(3, "S", [new WbsNode(4), new WbsNode(5)]);
        var parent = new WbsNode(1, "P", [new WbsNode(2), summaryChild]);
        var plan = new DistributionPlan();
        new DurationDistributor().Distribute(parent, 0, 20, plan);

        Assert.Equal(new PlanAssignment(0, 11, []), plan.Assignments[2], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(0, 20, [new DayLink(2, SS, 0)]), plan.Assignments[3], PlanAssignmentComparer.Instance);

        // recursion into the summary's window [0, 20): two equal leaves, stretch 1.3 → 13d each
        Assert.Equal(new PlanAssignment(0, 13, []), plan.Assignments[4], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(7, 13, [new DayLink(4, SS, 7)]), plan.Assignments[5], PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Single_leaf_child_takes_the_whole_window()
    {
        var parent = new WbsNode(1, "P", [new WbsNode(2)]);
        var plan = new DistributionPlan();
        Assert.Equal(new PlanAssignment(3, 15, []), Distribute(parent, 3, 15, plan, 2), PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Single_summary_child_takes_the_window_and_recurses()
    {
        var inner = new WbsNode(3);
        var summaryChild = new WbsNode(2, "S", [inner]);
        var parent = new WbsNode(1, "P", [summaryChild]);
        var plan = new DistributionPlan();
        new DurationDistributor().Distribute(parent, 3, 15, plan);

        Assert.Equal(new PlanAssignment(3, 15, []), plan.Assignments[2], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(3, 15, []), plan.Assignments[3], PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Custom_stretch_options_are_honoured()
    {
        // stretch 1.0: two equal leaves in 10 days → 5 + 5, contiguous → FS
        var parent = new WbsNode(1, "P", [new WbsNode(2), new WbsNode(3)]);
        var plan = new DistributionPlan();
        var distributor = new DurationDistributor(options: new DistributionOptions { LeafStretch = 1.0 });
        distributor.Distribute(parent, 0, 10, plan);

        Assert.Equal(new PlanAssignment(0, 5, []), plan.Assignments[2], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(5, 5, [new DayLink(2, FS, 0)]), plan.Assignments[3], PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Custom_weight_strategy_is_honoured()
    {
        // weights 1 : 4 in 10 days, stretch 1.3: d1 = round(2·1.3) = 3, d2 = min(10, round(10.4)) = 10
        var parent = new WbsNode(1, "P", [new WbsNode(2), new WbsNode(3)]);
        var plan = new DistributionPlan();
        var distributor = new DurationDistributor(new FixedWeights(new Dictionary<int, double> { [2] = 1, [3] = 4 }));
        distributor.Distribute(parent, 0, 10, plan);

        Assert.Equal(new PlanAssignment(0, 3, []), plan.Assignments[2], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(0, 10, [new DayLink(2, SS, 0)]), plan.Assignments[3], PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Pinned_child_keeps_its_window_and_links_and_siblings_flow_around_it()
    {
        // unpinned baseline for D=30, three equal leaves: (0,13,[]), (6,13,[SS+6]), (17,13,[SS+11])
        var parent = new WbsNode(1, "P", [new WbsNode(2), new WbsNode(3), new WbsNode(4)]);
        var plan = new DistributionPlan();
        var custom = new[] { new DayLink(999, FS, 2) };
        plan.Assign(3, 10, 4, custom);
        plan.Pin(3);

        new DurationDistributor().Distribute(parent, 0, 30, plan);

        Assert.Equal(new PlanAssignment(0, 13, []), plan.Assignments[2], PlanAssignmentComparer.Instance);
        // pinned: untouched
        Assert.Equal(new PlanAssignment(10, 4, custom), plan.Assignments[3], PlanAssignmentComparer.Instance);
        // next sibling links around the pinned window: off 17 vs pinned end 14 → SS + (17 − 10)
        Assert.Equal(new PlanAssignment(17, 13, [new DayLink(3, SS, 7)]), plan.Assignments[4], PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Pinned_summary_recursion_uses_the_pinned_window()
    {
        var summaryChild = new WbsNode(2, "S", [new WbsNode(3), new WbsNode(4)]);
        var parent = new WbsNode(1, "P", [summaryChild]);
        var plan = new DistributionPlan();
        plan.Assign(2, 5, 10, []);
        plan.Pin(2);

        new DurationDistributor().Distribute(parent, 0, 40, plan);

        // summary keeps its pinned window; children distributed inside [5, 15)
        Assert.Equal(new PlanAssignment(5, 10, []), plan.Assignments[2], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(5, 6, []), plan.Assignments[3], PlanAssignmentComparer.Instance);
        Assert.Equal(new PlanAssignment(9, 6, [new DayLink(3, SS, 4)]), plan.Assignments[4], PlanAssignmentComparer.Instance);
    }

    [Fact]
    public void Distribution_is_deterministic()
    {
        var planA = new DistributionPlan();
        var planB = new DistributionPlan();
        new DurationDistributor().Distribute(BuildTree(), 2, 45, planA);
        new DurationDistributor().Distribute(BuildTree(), 2, 45, planB);

        Assert.Equal(planA.Assignments.Count, planB.Assignments.Count);
        foreach (var (id, assignment) in planA.Assignments)
        {
            Assert.Equal(assignment, planB.Assignments[id], PlanAssignmentComparer.Instance);
        }
    }

    [Fact]
    public void Empty_parent_is_a_no_op_and_invalid_window_throws()
    {
        var plan = new DistributionPlan();
        new DurationDistributor().Distribute(new WbsNode(1), 0, 10, plan);
        Assert.Empty(plan.Assignments);

        var parent = new WbsNode(1, "P", [new WbsNode(2), new WbsNode(3)]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new DurationDistributor().Distribute(parent, 0, 0, plan));
    }

    private static WbsNode BuildTree() =>
        new(1, "root",
        [
            new WbsNode(2, "a", [new WbsNode(3), new WbsNode(4), new WbsNode(5)]),
            new WbsNode(6),
            new WbsNode(7, "b", [new WbsNode(8), new WbsNode(9)]),
        ]);

    private sealed class FixedWeights(IReadOnlyDictionary<int, double> weights) : IDurationWeightStrategy
    {
        public double GetWeight(WbsNode node) => weights[node.Id];
    }
}

/// <summary>Value comparison for <see cref="PlanAssignment"/> (its record equality is reference-based for the link list).</summary>
internal sealed class PlanAssignmentComparer : IEqualityComparer<PlanAssignment>
{
    public static PlanAssignmentComparer Instance { get; } = new();

    public bool Equals(PlanAssignment? x, PlanAssignment? y)
    {
        if (x is null || y is null)
        {
            return ReferenceEquals(x, y);
        }

        return x.StartDay == y.StartDay
            && x.DurationDays == y.DurationDays
            && x.IsMilestone == y.IsMilestone
            && x.Predecessors.SequenceEqual(y.Predecessors);
    }

    public int GetHashCode(PlanAssignment obj) =>
        HashCode.Combine(obj.StartDay, obj.DurationDays, obj.IsMilestone, obj.Predecessors.Count);
}
