using System.Globalization;
using System.Text.Json;
using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Tests.Golden;

internal sealed record GoldenTask(
    int Id,
    int Level,
    string Name,
    bool Summary,
    bool Milestone,
    int StartDay,
    int Dur,
    IReadOnlyList<DayLink> Preds);

/// <summary>
/// Loader for the validated golden schedule (<c>fixtures/schedule.json</c>: the 058/25 90-day
/// plan computed by the field-validated reference pipeline — 1,498 tasks in document order).
/// The WBS tree is reconstructed from (id, level): parent = nearest preceding task with a
/// smaller outline level. Tests self-skip when the gitignored fixture is absent.
/// </summary>
internal sealed class GoldenSchedule
{
    private static readonly Lazy<GoldenSchedule?> Cached = new(TryLoad);

    private readonly int[] _parentIdx;
    private readonly List<int>[] _childIdx;

    private GoldenSchedule(DateOnly day0, IReadOnlyList<GoldenTask> tasks, int[] parentIdx, List<int>[] childIdx)
    {
        Day0 = day0;
        Tasks = tasks;
        _parentIdx = parentIdx;
        _childIdx = childIdx;

        var n = tasks.Count;
        var nodes = new WbsNode[n];
        for (var i = n - 1; i >= 0; i--)
        {
            var t = tasks[i];
            nodes[i] = new WbsNode(t.Id, t.Name, childIdx[i].Select(c => nodes[c]).ToArray());
        }

        var roots = new List<WbsNode>();
        for (var i = 0; i < n; i++)
        {
            if (parentIdx[i] < 0)
            {
                roots.Add(nodes[i]);
            }
        }

        WbsRoots = roots;
        WbsById = nodes.ToDictionary(x => x.Id);
        TasksById = tasks.ToDictionary(t => t.Id);
    }

    public DateOnly Day0 { get; }

    /// <summary>All tasks in document order.</summary>
    public IReadOnlyList<GoldenTask> Tasks { get; }

    public IReadOnlyList<WbsNode> WbsRoots { get; }

    public IReadOnlyDictionary<int, WbsNode> WbsById { get; }

    public IReadOnlyDictionary<int, GoldenTask> TasksById { get; }

    /// <summary>Loads the cached fixture or dynamically skips the calling test when absent.</summary>
    public static GoldenSchedule LoadOrSkip()
    {
        var golden = Cached.Value;
        if (golden is null)
        {
            Assert.Skip("fixtures/schedule.json not found — golden fixture tests skipped.");
        }

        return golden!;
    }

    /// <summary>
    /// Builds a fresh <see cref="PlanTask"/> forest straight from the stored golden values
    /// (durations, links, milestone flags), the same inputs the validated forward-pass simulator
    /// consumed. Durations and lags converted at 480 wm per day; all constraints ASAP.
    /// </summary>
    public IReadOnlyList<PlanTask> BuildPlanTaskForest()
    {
        var calendar = WorkCalendar.SevenDayHouse();
        var n = Tasks.Count;
        var nodes = new PlanTask[n];
        for (var i = n - 1; i >= 0; i--)
        {
            var t = Tasks[i];
            nodes[i] = new PlanTask(
                t.Id,
                t.Name,
                calendar.DaysToWm(t.Dur),
                t.Preds.Select(p => p.ToTaskLink(calendar)).ToArray(),
                isMilestone: t.Milestone,
                milestoneKind: t.StartDay > 0 ? MilestoneKind.End : MilestoneKind.Start,
                children: _childIdx[i].Select(c => nodes[c]).ToArray());
        }

        var roots = new List<PlanTask>();
        for (var i = 0; i < n; i++)
        {
            if (_parentIdx[i] < 0)
            {
                roots.Add(nodes[i]);
            }
        }

        return roots;
    }

    private static GoldenSchedule? TryLoad()
    {
        var path = FindFixturePath();
        if (path is null)
        {
            return null;
        }

        using var stream = File.OpenRead(path);
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        var day0 = DateOnly.ParseExact(root.GetProperty("day0").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        var tasks = new List<GoldenTask>();
        foreach (var el in root.GetProperty("tasks").EnumerateArray())
        {
            var preds = new List<DayLink>();
            foreach (var p in el.GetProperty("preds").EnumerateArray())
            {
                preds.Add(new DayLink(
                    p[0].GetInt32(),
                    LinkTypeExtensions.ParseAbbreviation(p[1].GetString()!),
                    p[2].GetInt32()));
            }

            tasks.Add(new GoldenTask(
                el.GetProperty("id").GetInt32(),
                el.GetProperty("level").GetInt32(),
                el.GetProperty("name").GetString() ?? "",
                el.GetProperty("summary").GetBoolean(),
                el.GetProperty("milestone").GetBoolean(),
                el.GetProperty("start_day").GetInt32(),
                el.GetProperty("dur").GetInt32(),
                preds));
        }

        var n = tasks.Count;
        var parentIdx = new int[n];
        var childIdx = new List<int>[n];
        for (var i = 0; i < n; i++)
        {
            childIdx[i] = [];
        }

        // parent = nearest preceding task with a smaller outline level (document order).
        var stack = new List<int>();
        for (var i = 0; i < n; i++)
        {
            while (stack.Count > 0 && tasks[stack[^1]].Level >= tasks[i].Level)
            {
                stack.RemoveAt(stack.Count - 1);
            }

            parentIdx[i] = stack.Count > 0 ? stack[^1] : -1;
            if (parentIdx[i] >= 0)
            {
                childIdx[parentIdx[i]].Add(i);
            }

            stack.Add(i);
        }

        return new GoldenSchedule(day0, tasks, parentIdx, childIdx);
    }

    private static string? FindFixturePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "fixtures", "schedule.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
