using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Scheduling;

/// <summary>
/// Distributor invariants on randomized trees with deterministic seeds (§10.1 / FR-4.4):
/// children stay inside the parent window, the last child ends the window, offsets are monotonic,
/// durations lie in [1, D], the first child has no predecessor, FS links only when contiguous
/// and SS lags equal the offset delta.
/// </summary>
public sealed class DurationDistributorPropertyTests
{
    [Fact]
    public void Invariants_hold_on_randomized_trees()
    {
        for (var seed = 1; seed <= 40; seed++)
        {
            var rng = new Random(seed);
            var nextId = 1;
            var root = GenerateSummary(rng, depth: 0, nextId: ref nextId);
            var windowStart = rng.Next(0, 40);
            var windowDays = rng.Next(3, 121);

            var plan = new DistributionPlan();
            new DurationDistributor().Distribute(root, windowStart, windowDays, plan);

            VerifyWindow(root, windowStart, windowDays, plan, seed);
        }
    }

    private static WbsNode GenerateSummary(Random rng, int depth, ref int nextId)
    {
        var id = nextId++;
        var childCount = rng.Next(2, 6);
        var children = new List<WbsNode>();
        for (var i = 0; i < childCount; i++)
        {
            var makeSummary = depth < 3 && rng.NextDouble() < 0.4;
            if (makeSummary)
            {
                children.Add(GenerateSummary(rng, depth + 1, ref nextId));
            }
            else
            {
                children.Add(new WbsNode(nextId++));
            }
        }

        return new WbsNode(id, $"S{id}", children);
    }

    private static void VerifyWindow(WbsNode parent, int windowStart, int windowDays, DistributionPlan plan, int seed)
    {
        var kids = parent.Children;
        if (kids.Count == 0)
        {
            return;
        }

        var context = $"seed {seed}, parent {parent.Id}, window [{windowStart}, +{windowDays})";

        if (kids.Count == 1)
        {
            var only = plan.Assignments[kids[0].Id];
            Assert.True(only.StartDay == windowStart, $"{context}: single child must start the window");
            var expectedDur = kids[0].IsSummary ? windowDays : Math.Max(1, windowDays);
            Assert.True(only.DurationDays == expectedDur, $"{context}: single child duration {only.DurationDays} != {expectedDur}");
            Assert.Empty(only.Predecessors);
            if (kids[0].IsSummary)
            {
                VerifyWindow(kids[0], only.StartDay, only.DurationDays, plan, seed);
            }

            return;
        }

        var prevOff = 0;
        var prevEnd = 0;
        for (var i = 0; i < kids.Count; i++)
        {
            var kid = kids[i];
            Assert.True(plan.Assignments.ContainsKey(kid.Id), $"{context}: child {kid.Id} unassigned");
            var assigned = plan.Assignments[kid.Id];
            var off = assigned.StartDay - windowStart;
            var dur = assigned.DurationDays;

            Assert.True(off >= 0, $"{context}: child {kid.Id} offset {off} < 0");
            Assert.True(off + dur <= windowDays, $"{context}: child {kid.Id} overruns the window (off {off} + dur {dur} > {windowDays})");
            Assert.True(dur >= 1 && dur <= windowDays, $"{context}: child {kid.Id} duration {dur} outside [1, {windowDays}]");

            if (i == 0)
            {
                Assert.True(off == 0, $"{context}: first child must start the window (off {off})");
                Assert.Empty(assigned.Predecessors);
            }
            else
            {
                Assert.True(off >= prevOff, $"{context}: offsets not monotonic at child {kid.Id}");
                var link = Assert.Single(assigned.Predecessors);
                Assert.True(link.PredecessorId == kids[i - 1].Id, $"{context}: child {kid.Id} must link to its previous sibling");
                if (link.Type == LinkType.FinishToStart)
                {
                    Assert.True(link.LagDays == 0, $"{context}: FS link with lag {link.LagDays}");
                    Assert.True(off == prevEnd, $"{context}: FS link on non-contiguous child {kid.Id}");
                }
                else
                {
                    Assert.True(link.Type == LinkType.StartToStart, $"{context}: unexpected link type {link.Type}");
                    Assert.True(link.LagDays == off - prevOff, $"{context}: SS lag {link.LagDays} != offset delta {off - prevOff}");
                    Assert.True(link.LagDays >= 0, $"{context}: negative SS lag {link.LagDays}");
                }
            }

            if (i == kids.Count - 1)
            {
                Assert.True(off + dur == windowDays, $"{context}: last child must end the window (off {off} + dur {dur} != {windowDays})");
            }

            if (kid.IsSummary)
            {
                VerifyWindow(kid, assigned.StartDay, assigned.DurationDays, plan, seed);
            }

            prevOff = off;
            prevEnd = off + dur;
        }
    }
}
