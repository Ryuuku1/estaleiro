namespace Estaleiro.Domain.Scheduling;

/// <summary>
/// Chapter-window duration distribution (§10.1) — an exact port of the field-validated reference
/// implementation (<c>build_plan.py::distribute</c>), including Python's round-half-to-even
/// rounding and float evaluation order. Distributes a window of whole working days
/// <c>[startDay, startDay + windowDays)</c> over a parent's children:
/// weighted sequential shares, stretch factor for realistic trade overlap, monotonic offsets,
/// last child pinned to the window end, FS links between contiguous siblings and SS+delta
/// otherwise, first child anchored by its parent (no predecessor), recursion into summaries.
/// Pinned tasks keep their assignment; siblings link around their actual pinned window.
/// </summary>
public sealed class DurationDistributor
{
    private readonly IDurationWeightStrategy _weights;
    private readonly DistributionOptions _options;

    public DurationDistributor(IDurationWeightStrategy? weights = null, DistributionOptions? options = null)
    {
        _weights = weights ?? LeafCountWeightStrategy.Instance;
        _options = options ?? DistributionOptions.Default;
    }

    /// <summary>
    /// Distributes <c>[startDay, startDay + windowDays)</c> over the children of
    /// <paramref name="parent"/>, writing assignments into <paramref name="plan"/>.
    /// The parent itself is not assigned.
    /// </summary>
    public void Distribute(WbsNode parent, int startDay, int windowDays, DistributionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(plan);

        var kids = parent.Children;
        var n = kids.Count;
        if (n == 0)
        {
            return;
        }

        var d = windowDays;
        var minDur = _options.MinDurationDays;

        if (n == 1)
        {
            var only = kids[0];
            if (only.IsSummary)
            {
                plan.Assign(only.Id, startDay, d, []);
                var effective = plan.Assignments[only.Id];
                Distribute(only, effective.StartDay, effective.DurationDays, plan);
            }
            else
            {
                plan.Assign(only.Id, startDay, Math.Max(minDur, d), []);
            }

            return;
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowDays);

        var weights = new double[n];
        for (var i = 0; i < n; i++)
        {
            weights[i] = Math.Max(1.0, _weights.GetWeight(kids[i]));
        }

        var total = 0.0;
        for (var i = 0; i < n; i++)
        {
            total += weights[i];
        }

        var raw = new double[n];
        for (var i = 0; i < n; i++)
        {
            raw[i] = weights[i] / total * d;
        }

        var anySummary = false;
        for (var i = 0; i < n; i++)
        {
            anySummary |= kids[i].IsSummary;
        }

        var stretch = anySummary ? _options.SummaryStretch : _options.LeafStretch;

        var durs = new int[n];
        var offs = new int[n];
        var cum = 0.0;
        for (var i = 0; i < n; i++)
        {
            var r = raw[i];
            var di = Math.Max(minDur, Math.Min(d, (int)Math.Round(r * stretch, MidpointRounding.ToEven)));
            var frac = cum / d;
            var o = (int)Math.Round(frac * (d - di), MidpointRounding.ToEven);
            if (i > 0)
            {
                o = Math.Max(o, offs[i - 1]);
            }

            offs[i] = o;
            durs[i] = di;
            cum += r;
        }

        // last child ends exactly at the window end
        offs[n - 1] = Math.Max(offs[n - 2], d - durs[n - 1]);
        durs[n - 1] = Math.Max(minDur, d - offs[n - 1]);

        // no child may overrun the window
        for (var i = 0; i < n; i++)
        {
            durs[i] = Math.Max(minDur, Math.Min(durs[i], d - offs[i]));
        }

        // pinned children keep their existing window; siblings link around the actual position
        for (var i = 0; i < n; i++)
        {
            if (plan.IsPinned(kids[i].Id) && plan.TryGetAssignment(kids[i].Id, out var pinned))
            {
                offs[i] = pinned.StartDay - startDay;
                durs[i] = pinned.DurationDays;
            }
        }

        int? prevId = null;
        var prevOff = 0;
        var prevEnd = 0;
        for (var i = 0; i < n; i++)
        {
            var kid = kids[i];
            IReadOnlyList<DayLink> preds = [];
            if (prevId is int pid)
            {
                preds = offs[i] == prevEnd
                    ? [new DayLink(pid, LinkType.FinishToStart, 0)]
                    : [new DayLink(pid, LinkType.StartToStart, offs[i] - prevOff)];
            }

            var absStart = startDay + offs[i];
            plan.Assign(kid.Id, absStart, durs[i], preds);
            if (kid.IsSummary)
            {
                var effective = plan.Assignments[kid.Id];
                Distribute(kid, effective.StartDay, effective.DurationDays, plan);
            }

            prevId = kid.Id;
            prevOff = offs[i];
            prevEnd = offs[i] + durs[i];
        }
    }
}
