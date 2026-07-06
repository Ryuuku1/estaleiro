using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Infrastructure.Tests.ProjectFiles;

/// <summary>
/// §10.3.2 — independent forward-pass check through the REAL adapter path (the C# counterpart of
/// <c>simulate_engine.py</c>): fixture XML → <see cref="ProjectFileModel"/> → Domain
/// <see cref="PlanTask"/> forest (hierarchy from outline level in document order, durations,
/// links, milestones) → <see cref="CpmScheduler"/>. Every computed start/finish must equal the
/// stored XML dates on the working-minute axis. Zero diffs allowed.
/// </summary>
public sealed class EngineParityTests(ITestOutputHelper output)
{
    [Fact]
    public void Cpm_engine_reproduces_every_stored_date_from_the_adapter_model()
    {
        var model = FixtureFiles.ReadModelOrSkip(FixtureFiles.PlanXml);
        var calendar = WorkCalendar.SevenDayHouse();
        var day0 = DateOnly.FromDateTime(model.Properties.StartDate!.Value);

        var roots = BuildPlanTaskForest(model, calendar, day0);
        var result = new CpmScheduler().Schedule(roots);

        var diffs = new List<string>();
        foreach (var task in model.Tasks)
        {
            var computed = result.Tasks[task.Uid];
            var expectedStart = calendar.DateTimeToWm(task.Start!.Value, day0);
            var expectedFinish = calendar.DateTimeToWm(task.Finish!.Value, day0);
            if (computed.StartWm != expectedStart || computed.FinishWm != expectedFinish)
            {
                diffs.Add(
                    $"uid {task.Uid}: computed [{computed.StartWm}, {computed.FinishWm}] wm, " +
                    $"stored [{expectedStart}, {expectedFinish}] wm ({task.Name})");
            }
        }

        output.WriteLine(
            $"engine parity diffs: {diffs.Count}; forward-pass iterations: {result.ForwardIterations}; " +
            $"backward-pass iterations: {result.BackwardIterations}");
        if (diffs.Count > 0)
        {
            Assert.Fail(
                $"{diffs.Count} tasks with computed dates differing from the stored XML (zero allowed). First 20:\n" +
                string.Join("\n", diffs.Take(20)));
        }

        // The reference simulator converged in ~17 fixed-point iterations on this plan.
        Assert.InRange(result.ForwardIterations, 1, 199);
        Assert.Equal(90 * calendar.MinutesPerDay, result.ProjectFinishWm);
    }

    /// <summary>
    /// Rebuilds the Domain forest exactly as an import will: parent = nearest preceding row with
    /// a smaller outline level; links by task uid; SNET constraints converted to wm; milestones
    /// carry zero duration. Nodes are created in reverse document order so children exist before
    /// their parent (PlanTask trees are built bottom-up).
    /// </summary>
    private static List<PlanTask> BuildPlanTaskForest(ProjectFileModel model, WorkCalendar calendar, DateOnly day0)
    {
        var tasks = model.Tasks;
        var n = tasks.Count;
        var parentIndex = new int[n];
        var childIndexes = new List<int>[n];
        for (var i = 0; i < n; i++)
        {
            childIndexes[i] = [];
        }

        var stack = new List<int>();
        for (var i = 0; i < n; i++)
        {
            while (stack.Count > 0 && tasks[stack[^1]].OutlineLevel >= tasks[i].OutlineLevel)
            {
                stack.RemoveAt(stack.Count - 1);
            }

            parentIndex[i] = stack.Count > 0 ? stack[^1] : -1;
            if (parentIndex[i] >= 0)
            {
                childIndexes[parentIndex[i]].Add(i);
            }

            stack.Add(i);
        }

        var linksBySuccessor = model.Links.ToLookup(l => l.SuccessorUid);
        var nodes = new PlanTask[n];
        for (var i = n - 1; i >= 0; i--)
        {
            var task = tasks[i];
            var predecessors = linksBySuccessor[task.Uid]
                .Select(l => new TaskLink(l.PredecessorUid, l.Type, l.LagWorkingMinutes))
                .ToArray();
            var constraint =
                task.ConstraintType == ProjectFileConstraintType.StartNoEarlierThan
                && task.ConstraintDate is { } constraintDate
                    ? TaskConstraint.StartNoEarlierThan(calendar.DateTimeToWm(constraintDate, day0))
                    : TaskConstraint.Asap;
            nodes[i] = new PlanTask(
                task.Uid,
                task.Name,
                task.IsMilestone ? 0 : task.DurationWorkingMinutes,
                predecessors,
                isMilestone: task.IsMilestone,
                constraint: constraint,
                children: childIndexes[i].Select(c => nodes[c]).ToArray());
        }

        var roots = new List<PlanTask>();
        for (var i = 0; i < n; i++)
        {
            if (parentIndex[i] < 0)
            {
                roots.Add(nodes[i]);
            }
        }

        return roots;
    }
}
