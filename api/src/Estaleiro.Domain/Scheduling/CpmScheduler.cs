namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// Deterministic CPM engine with MS Project parity (§10.2). The forward pass is an exact port of
/// the field-validated fixed-point simulator: every task's start floor is
/// max(project start, SNET, link floors, parent floor), where a summary's floor (its own link
/// floors ∨ its parent's floor) pushes transitively onto ALL descendants; leaves take
/// start = floor, finish = start + duration; summaries roll up (min child start / max child
/// finish); the whole system iterates to a fixed point (the reference 1,499-task plan converges
/// in ~17 iterations). The backward pass mirrors it from the project finish to produce late
/// dates, total/free slack and the critical flag. Cycles — including cycles created through
/// summary containment — are detected up front and reported with the offending path (FR-3.4).
/// </summary>
public sealed class CpmScheduler
{
    /// <summary>Schedules the forest of root tasks (roots must have no parent).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Deliberate instance API: DI-friendly and leaves room for incremental recalculation state (FR-4.4).")]
    public ScheduleResult Schedule(IReadOnlyList<PlanTask> rootTasks, ScheduleOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(rootTasks);
        options ??= ScheduleOptions.Default;

        var tasks = Flatten(rootTasks);
        var n = tasks.Count;
        if (n == 0)
        {
            return new ScheduleResult(
                new Dictionary<int, TaskSchedule>(),
                options.ProjectStartWm,
                options.ProjectFinishWm ?? options.ProjectStartWm,
                0,
                0);
        }

        var indexById = new Dictionary<int, int>(n);
        for (var i = 0; i < n; i++)
        {
            if (!indexById.TryAdd(tasks[i].Id, i))
            {
                throw new ArgumentException($"Duplicate task id {tasks[i].Id}.", nameof(rootTasks));
            }
        }

        var dur = new int[n];
        var parent = new int[n];
        var children = new int[n][];
        var preds = new (int Pred, LinkType Type, int LagWm)[n][];
        var succs = new List<(int Succ, LinkType Type, int LagWm)>[n];
        for (var i = 0; i < n; i++)
        {
            succs[i] = [];
        }

        for (var i = 0; i < n; i++)
        {
            var t = tasks[i];
            dur[i] = t.DurationWm;
            parent[i] = t.Parent is null ? -1 : indexById[t.Parent.Id];

            var kids = t.Children;
            var childIdx = new int[kids.Count];
            for (var k = 0; k < kids.Count; k++)
            {
                childIdx[k] = indexById[kids[k].Id];
            }

            children[i] = childIdx;

            var links = new (int, LinkType, int)[t.Predecessors.Count];
            for (var j = 0; j < t.Predecessors.Count; j++)
            {
                var link = t.Predecessors[j];
                if (!indexById.TryGetValue(link.PredecessorId, out var p))
                {
                    throw new ArgumentException(
                        $"Task {t.Id} references unknown predecessor {link.PredecessorId}.", nameof(rootTasks));
                }

                links[j] = (p, link.Type, link.LagWm);
                succs[p].Add((i, link.Type, link.LagWm));
            }

            preds[i] = links;
        }

        DetectCycles(tasks, children, preds);

        var (cs, cf, forwardIterations) = ForwardPass(tasks, dur, parent, children, preds, options);
        var pf = options.ProjectFinishWm ?? cf.Max();
        var (ls, lf, backwardIterations) = BackwardPass(dur, parent, children, succs, pf, options);

        var result = new Dictionary<int, TaskSchedule>(n);
        for (var i = 0; i < n; i++)
        {
            var total = Math.Min(ls[i] - cs[i], lf[i] - cf[i]);
            var headroom = int.MaxValue;
            foreach (var (s, type, lag) in succs[i])
            {
                var h = type switch
                {
                    LinkType.FinishToStart => cs[s] - (cf[i] + lag),
                    LinkType.StartToStart => cs[s] - (cs[i] + lag),
                    LinkType.FinishToFinish => cf[s] - (cf[i] + lag),
                    LinkType.StartToFinish => cf[s] - (cs[i] + lag),
                    _ => int.MaxValue,
                };
                headroom = Math.Min(headroom, h);
            }

            if (headroom == int.MaxValue)
            {
                headroom = pf - cf[i];
            }

            var free = Math.Min(total, headroom);
            result.Add(
                tasks[i].Id,
                new TaskSchedule(
                    cs[i],
                    cf[i],
                    ls[i],
                    lf[i],
                    total,
                    free,
                    total <= options.CriticalSlackThresholdWm));
        }

        return new ScheduleResult(result, options.ProjectStartWm, pf, forwardIterations, backwardIterations);
    }

    private static (int[] Cs, int[] Cf, int Iterations) ForwardPass(
        List<PlanTask> tasks,
        int[] dur,
        int[] parent,
        int[][] children,
        (int Pred, LinkType Type, int LagWm)[][] preds,
        ScheduleOptions options)
    {
        var n = tasks.Count;
        var ps = options.ProjectStartWm;
        var cs = new int[n];
        var cf = new int[n];
        var floor = new int[n];
        for (var i = 0; i < n; i++)
        {
            cs[i] = ps;
            cf[i] = ps + dur[i];
        }

        var iterations = -1;
        for (var it = 0; it < options.MaxIterations; it++)
        {
            var changed = false;

            // pass 1 (document order): floors; leaves take start = floor.
            for (var i = 0; i < n; i++)
            {
                var f = ps;
                foreach (var (p, type, lag) in preds[i])
                {
                    var candidate = type switch
                    {
                        LinkType.FinishToStart => cf[p] + lag,
                        LinkType.StartToStart => cs[p] + lag,
                        LinkType.FinishToFinish => cf[p] + lag - dur[i],
                        LinkType.StartToFinish => cs[p] + lag - dur[i],
                        _ => ps,
                    };
                    if (candidate > f)
                    {
                        f = candidate;
                    }
                }

                var constraint = tasks[i].Constraint;
                if (constraint.Type == ConstraintType.StartNoEarlierThan && constraint.SnetWm > f)
                {
                    f = constraint.SnetWm;
                }

                if (parent[i] >= 0 && floor[parent[i]] > f)
                {
                    f = floor[parent[i]];
                }

                floor[i] = f;
                if (children[i].Length == 0)
                {
                    var s = Math.Max(ps, f);
                    var e = s + dur[i];
                    if (s != cs[i] || e != cf[i])
                    {
                        cs[i] = s;
                        cf[i] = e;
                        changed = true;
                    }
                }
            }

            // pass 2 (reverse document order = bottom-up): summaries roll up from children.
            for (var i = n - 1; i >= 0; i--)
            {
                var kids = children[i];
                if (kids.Length == 0)
                {
                    continue;
                }

                var s = int.MaxValue;
                var e = int.MinValue;
                foreach (var c in kids)
                {
                    s = Math.Min(s, cs[c]);
                    e = Math.Max(e, cf[c]);
                }

                if (s != cs[i] || e != cf[i])
                {
                    cs[i] = s;
                    cf[i] = e;
                    changed = true;
                }
            }

            if (!changed)
            {
                iterations = it + 1;
                break;
            }
        }

        if (iterations < 0)
        {
            throw new ScheduleConvergenceException(
                $"Forward pass did not converge within {options.MaxIterations} iterations.");
        }

        return (cs, cf, iterations);
    }

    private static (int[] Ls, int[] Lf, int Iterations) BackwardPass(
        int[] dur,
        int[] parent,
        int[][] children,
        List<(int Succ, LinkType Type, int LagWm)>[] succs,
        int projectFinishWm,
        ScheduleOptions options)
    {
        var n = dur.Length;
        var ls = new int[n];
        var lf = new int[n];
        var finCeil = new int[n];
        var startCeil = new int[n];
        for (var i = 0; i < n; i++)
        {
            lf[i] = projectFinishWm;
            ls[i] = projectFinishWm - dur[i];
        }

        var iterations = -1;
        for (var it = 0; it < options.MaxIterations; it++)
        {
            var changed = false;

            // pass 1 (document order): finish ceilings flow down the hierarchy (mirror of the
            // forward summary-floor push); leaves take finish = ceiling.
            for (var i = 0; i < n; i++)
            {
                var fc = projectFinishWm;
                var sc = int.MaxValue;
                foreach (var (s, type, lag) in succs[i])
                {
                    switch (type)
                    {
                        case LinkType.FinishToStart:
                            fc = Math.Min(fc, ls[s] - lag);
                            break;
                        case LinkType.FinishToFinish:
                            fc = Math.Min(fc, lf[s] - lag);
                            break;
                        case LinkType.StartToStart:
                            sc = Math.Min(sc, ls[s] - lag);
                            break;
                        case LinkType.StartToFinish:
                            sc = Math.Min(sc, lf[s] - lag);
                            break;
                        default:
                            break;
                    }
                }

                if (parent[i] >= 0 && finCeil[parent[i]] < fc)
                {
                    fc = finCeil[parent[i]];
                }

                finCeil[i] = fc;
                startCeil[i] = sc;
                if (children[i].Length == 0)
                {
                    var f = fc;
                    if (sc != int.MaxValue && sc + dur[i] < f)
                    {
                        f = sc + dur[i];
                    }

                    var s = f - dur[i];
                    if (s != ls[i] || f != lf[i])
                    {
                        ls[i] = s;
                        lf[i] = f;
                        changed = true;
                    }
                }
            }

            // pass 2 (reverse document order): summaries roll up late dates; a start ceiling on a
            // summary (SS/SF successor: it constrains the summary's min-child start) binds the
            // summary row itself, not each descendant.
            for (var i = n - 1; i >= 0; i--)
            {
                var kids = children[i];
                if (kids.Length == 0)
                {
                    continue;
                }

                var s = int.MaxValue;
                var f = int.MinValue;
                foreach (var c in kids)
                {
                    s = Math.Min(s, ls[c]);
                    f = Math.Max(f, lf[c]);
                }

                if (startCeil[i] != int.MaxValue && startCeil[i] < s)
                {
                    s = startCeil[i];
                }

                if (s != ls[i] || f != lf[i])
                {
                    ls[i] = s;
                    lf[i] = f;
                    changed = true;
                }
            }

            if (!changed)
            {
                iterations = it + 1;
                break;
            }
        }

        if (iterations < 0)
        {
            throw new ScheduleConvergenceException(
                $"Backward pass did not converge within {options.MaxIterations} iterations.");
        }

        return (ls, lf, iterations);
    }

    private static List<PlanTask> Flatten(IReadOnlyList<PlanTask> rootTasks)
    {
        var list = new List<PlanTask>();
        var stack = new Stack<PlanTask>();
        for (var r = rootTasks.Count - 1; r >= 0; r--)
        {
            var root = rootTasks[r];
            if (root is null)
            {
                throw new ArgumentException("Root tasks must not contain null entries.", nameof(rootTasks));
            }

            if (root.Parent is not null)
            {
                throw new ArgumentException(
                    $"Task {root.Id} is not a root task (it has parent {root.Parent.Id}).", nameof(rootTasks));
            }

            stack.Push(root);
        }

        while (stack.Count > 0)
        {
            var t = stack.Pop();
            list.Add(t);
            for (var c = t.Children.Count - 1; c >= 0; c--)
            {
                stack.Push(t.Children[c]);
            }
        }

        return list;
    }

    /// <summary>
    /// Structural cycle detection over the constraint-flow graph. Two nodes per task: F(t) carries
    /// downward floor/ceiling flow, R(t) carries rolled-up dates. Edges: link p→t gives
    /// R(p)→F(t); hierarchy gives F(parent)→F(child) and R(child)→R(parent); leaves close the
    /// loop with F(t)→R(t). Any directed cycle here is a true circular dependency — including
    /// links from a summary to its own descendants.
    /// </summary>
    private static void DetectCycles(
        List<PlanTask> tasks,
        int[][] children,
        (int Pred, LinkType Type, int LagWm)[][] preds)
    {
        var n = tasks.Count;
        var adj = new List<int>[2 * n];
        for (var i = 0; i < 2 * n; i++)
        {
            adj[i] = [];
        }

        for (var i = 0; i < n; i++)
        {
            if (children[i].Length == 0)
            {
                adj[i].Add(n + i);
            }

            foreach (var c in children[i])
            {
                adj[i].Add(c);
                adj[n + c].Add(n + i);
            }

            foreach (var (p, _, _) in preds[i])
            {
                adj[n + p].Add(i);
            }
        }

        var color = new byte[2 * n];
        var stack = new List<(int Node, int Edge)>();
        for (var start = 0; start < 2 * n; start++)
        {
            if (color[start] != 0)
            {
                continue;
            }

            color[start] = 1;
            stack.Clear();
            stack.Add((start, 0));
            while (stack.Count > 0)
            {
                var (u, e) = stack[^1];
                if (e < adj[u].Count)
                {
                    stack[^1] = (u, e + 1);
                    var v = adj[u][e];
                    if (color[v] == 0)
                    {
                        color[v] = 1;
                        stack.Add((v, 0));
                    }
                    else if (color[v] == 1)
                    {
                        ThrowCycle(tasks, stack, v, n);
                    }
                }
                else
                {
                    color[u] = 2;
                    stack.RemoveAt(stack.Count - 1);
                }
            }
        }
    }

    private static void ThrowCycle(List<PlanTask> tasks, List<(int Node, int Edge)> stack, int backEdgeTarget, int n)
    {
        var first = stack.FindIndex(f => f.Node == backEdgeTarget);
        var ids = new List<int>();
        for (var i = first; i < stack.Count; i++)
        {
            var id = tasks[stack[i].Node % n].Id;
            if (ids.Count == 0 || ids[^1] != id)
            {
                ids.Add(id);
            }
        }

        if (ids.Count == 1 || ids[0] != ids[^1])
        {
            ids.Add(ids[0]);
        }

        var nameById = new Dictionary<int, string>();
        foreach (var t in tasks)
        {
            nameById.TryAdd(t.Id, t.Name);
        }

        var path = string.Join(" -> ", ids.Select(id => $"{id} ({nameById[id]})"));
        throw new CircularDependencyException($"Circular dependency detected: {path}.", ids);
    }
}
