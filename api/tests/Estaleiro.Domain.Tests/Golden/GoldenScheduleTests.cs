using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Golden;

/// <summary>Sanity checks on the fixture and the WBS reconstruction (§10.3.3 metadata).</summary>
public sealed class GoldenScheduleTests
{
    [Fact]
    public void Fixture_has_expected_shape()
    {
        var golden = GoldenSchedule.LoadOrSkip();

        Assert.Equal(new DateOnly(2026, 6, 1), golden.Day0);
        Assert.Equal(1498, golden.Tasks.Count);
        Assert.Equal(1092, golden.Tasks.Sum(t => t.Preds.Count));
        Assert.Equal(17, golden.Tasks.Count(t => t.Milestone));
    }

    [Fact]
    public void Wbs_reconstruction_matches_summary_flags()
    {
        var golden = GoldenSchedule.LoadOrSkip();

        foreach (var task in golden.Tasks)
        {
            var node = golden.WbsById[task.Id];
            Assert.Equal(task.Summary, node.IsSummary);
        }
    }

    [Fact]
    public void PlanTask_forest_preserves_document_order_and_links()
    {
        var golden = GoldenSchedule.LoadOrSkip();
        var roots = golden.BuildPlanTaskForest();

        var flattened = new List<PlanTask>();
        void Walk(PlanTask t)
        {
            flattened.Add(t);
            foreach (var child in t.Children)
            {
                Walk(child);
            }
        }

        foreach (var root in roots)
        {
            Walk(root);
        }

        Assert.Equal(golden.Tasks.Select(t => t.Id), flattened.Select(t => t.Id));
        Assert.Equal(1092, flattened.Sum(t => t.Predecessors.Count));
    }
}
