using System.Globalization;
using System.Text;

namespace Estaleiro.Domain.Scheduling;

/// <summary>Where a rule places its matched tasks inside the chapter window <c>[0, D)</c>.</summary>
public enum PreparatoryPlacement
{
    /// <summary>Anchored at the window start: <c>[0, min(cap, D))</c>.</summary>
    WindowStart = 0,

    /// <summary>Anchored at the window end: <c>[D − min(cap, D), D)</c>.</summary>
    WindowEnd = 1,

    /// <summary>Spans the whole window: <c>[0, D)</c>.</summary>
    FullWindow = 2,

    /// <summary>
    /// Fills the middle: starts where the <see cref="PreparatoryWorksRule.LinkFromKey"/> task
    /// ends and finishes <see cref="PreparatoryWorksRule.EndMarginDays"/> before the window end.
    /// </summary>
    Middle = 3,
}

/// <summary>
/// One data-driven placement rule of the §10.1.7 TRABALHOS PREPARATÓRIOS / estaleiro profile.
/// Rules are evaluated in order; the first rule with any <see cref="NamePatterns"/> substring
/// contained in the task's normalized name (lowercase, diacritics stripped) wins.
/// </summary>
public sealed record PreparatoryWorksRule
{
    /// <summary>Stable rule key, referenced by <see cref="LinkFromKey"/>.</summary>
    public required string Key { get; init; }

    /// <summary>Normalized substrings (lowercase, no diacritics); any match selects the rule.</summary>
    public required IReadOnlyList<string> NamePatterns { get; init; }

    public required PreparatoryPlacement Placement { get; init; }

    /// <summary>Maximum duration in working days; null = the full window.</summary>
    public int? DurationCapDays { get; init; }

    /// <summary>For <see cref="PreparatoryPlacement.Middle"/>: the task ends this many days before the window end.</summary>
    public int EndMarginDays { get; init; }

    /// <summary>Key of the rule whose first matched task anchors this task's predecessor link.</summary>
    public string? LinkFromKey { get; init; }

    /// <summary>Link type towards <see cref="LinkFromKey"/> (lag derived from the computed offsets).</summary>
    public LinkType LinkType { get; init; } = LinkType.FinishToStart;
}

/// <summary>
/// The §10.1.7 special distribution profile for the "TRABALHOS PREPARATÓRIOS / estaleiro"
/// chapter: montagem (≈7d at the start) → manutenção (full middle, FS) → desmontagem (≈7d at the
/// end, FS); "aplicação de planos" tasks span the whole window; painel at the start, placa at the
/// end (SS from painel); compilação técnica and telas finais occupy the last ~10 days anchored
/// SS+lag from the montagem task. Rules are data-driven name-pattern matches (leaf tasks only)
/// reproducing the field-validated reference table (<c>build_plan.py::TP_MANUAL</c>) exactly for
/// the 90-day golden window. Leaves matching no rule span the full window.
/// </summary>
public sealed class PreparatoryWorksProfile
{
    private const string FallbackKey = "";

    private readonly IReadOnlyList<PreparatoryWorksRule> _rules;

    public PreparatoryWorksProfile(IReadOnlyList<PreparatoryWorksRule>? rules = null)
    {
        _rules = rules ?? DefaultRules;
    }

    /// <summary>
    /// The house rule table. Order matters: "placa" precedes "aplicação" (a placa row mentions
    /// aplicação), "painel" precedes "montagem"/"desmontagem" (the painel row mentions both) and
    /// "desmontagem" precedes "montagem" (substring containment).
    /// </summary>
    public static IReadOnlyList<PreparatoryWorksRule> DefaultRules { get; } =
    [
        new PreparatoryWorksRule
        {
            Key = "placa",
            NamePatterns = ["placa"],
            Placement = PreparatoryPlacement.WindowEnd,
            DurationCapDays = 5,
            LinkFromKey = "painel",
            LinkType = LinkType.StartToStart,
        },
        new PreparatoryWorksRule
        {
            Key = "compilacao",
            NamePatterns = ["compilacao tecnica"],
            Placement = PreparatoryPlacement.WindowEnd,
            DurationCapDays = 10,
            LinkFromKey = "montagem",
            LinkType = LinkType.StartToStart,
        },
        new PreparatoryWorksRule
        {
            Key = "telas",
            NamePatterns = ["telas finais"],
            Placement = PreparatoryPlacement.WindowEnd,
            DurationCapDays = 10,
            LinkFromKey = "montagem",
            LinkType = LinkType.StartToStart,
        },
        new PreparatoryWorksRule
        {
            Key = "painel",
            NamePatterns = ["painel"],
            Placement = PreparatoryPlacement.WindowStart,
            DurationCapDays = 5,
        },
        new PreparatoryWorksRule
        {
            Key = "aplicacao",
            NamePatterns = ["aplicacao", "plano de seguranca", "gestao de residuos", "qualidade"],
            Placement = PreparatoryPlacement.FullWindow,
        },
        new PreparatoryWorksRule
        {
            Key = "desmontagem",
            NamePatterns = ["desmontagem"],
            Placement = PreparatoryPlacement.WindowEnd,
            DurationCapDays = 7,
            LinkFromKey = "manutencao",
            LinkType = LinkType.FinishToStart,
        },
        new PreparatoryWorksRule
        {
            Key = "montagem",
            NamePatterns = ["montagem"],
            Placement = PreparatoryPlacement.WindowStart,
            DurationCapDays = 7,
        },
        new PreparatoryWorksRule
        {
            Key = "manutencao",
            NamePatterns = ["manutencao"],
            Placement = PreparatoryPlacement.Middle,
            EndMarginDays = 7,
            LinkFromKey = "montagem",
            LinkType = LinkType.FinishToStart,
        },
    ];

    /// <summary>True when <paramref name="chapterName"/> is the TP/estaleiro chapter (§10.1.7).</summary>
    public static bool AppliesTo(string chapterName)
    {
        ArgumentNullException.ThrowIfNull(chapterName);
        var normalized = Normalize(chapterName);
        return normalized.Contains("preparatorio", StringComparison.Ordinal)
            || normalized.Contains("estaleiro", StringComparison.Ordinal);
    }

    /// <summary>
    /// Assigns every leaf under <paramref name="chapter"/> inside the window
    /// <c>[startDay, startDay + windowDays)</c> per the rule table, writing into
    /// <paramref name="plan"/> (pinned tasks keep their assignment). The chapter itself and its
    /// intermediate summaries are not assigned — run <see cref="DistributionPlan.Rollup"/> after.
    /// </summary>
    public void Apply(WbsNode chapter, int startDay, int windowDays, DistributionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(chapter);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowDays);

        var leaves = new List<WbsNode>();
        CollectLeaves(chapter, leaves);

        var d = windowDays;
        var matches = new List<(WbsNode Leaf, PreparatoryWorksRule Rule)>(leaves.Count);
        var firstByKey = new Dictionary<string, WbsNode>(StringComparer.Ordinal);
        foreach (var leaf in leaves)
        {
            var rule = MatchRule(leaf.Name);
            matches.Add((leaf, rule));
            firstByKey.TryAdd(rule.Key, leaf);
        }

        // pass 1: placements (offset, duration) relative to the window.
        var placements = new Dictionary<int, (int Offset, int Duration)>(leaves.Count);
        foreach (var (leaf, rule) in matches)
        {
            placements[leaf.Id] = Place(rule, d, matches, placements);
        }

        // pass 2: links + assignment.
        foreach (var (leaf, rule) in matches)
        {
            var (offset, duration) = placements[leaf.Id];
            IReadOnlyList<DayLink> preds = [];
            if (rule.LinkFromKey is not null
                && firstByKey.TryGetValue(rule.LinkFromKey, out var anchor)
                && anchor.Id != leaf.Id)
            {
                var (anchorOffset, anchorDuration) = placements[anchor.Id];
                var lag = rule.LinkType == LinkType.StartToStart
                    ? offset - anchorOffset
                    : offset - (anchorOffset + anchorDuration);
                preds = [new DayLink(anchor.Id, rule.LinkType, lag)];
            }

            plan.Assign(leaf.Id, startDay + offset, duration, preds);
        }
    }

    private static (int Offset, int Duration) Place(
        PreparatoryWorksRule rule,
        int windowDays,
        List<(WbsNode Leaf, PreparatoryWorksRule Rule)> matches,
        Dictionary<int, (int Offset, int Duration)> placements)
    {
        var d = windowDays;
        switch (rule.Placement)
        {
            case PreparatoryPlacement.WindowStart:
            {
                var duration = Math.Min(rule.DurationCapDays ?? d, d);
                return (0, duration);
            }

            case PreparatoryPlacement.WindowEnd:
            {
                var duration = Math.Min(rule.DurationCapDays ?? d, d);
                return (d - duration, duration);
            }

            case PreparatoryPlacement.Middle:
            {
                var start = 0;
                if (rule.LinkFromKey is not null)
                {
                    // anchor = the first task matched by the LinkFrom rule, already placed
                    // (WindowStart rules carry no dependencies on other placements).
                    foreach (var (leaf, matchedRule) in matches)
                    {
                        if (string.Equals(matchedRule.Key, rule.LinkFromKey, StringComparison.Ordinal))
                        {
                            var placed = placements.TryGetValue(leaf.Id, out var p)
                                ? p
                                : Place(matchedRule, d, matches, placements);
                            start = placed.Offset + placed.Duration;
                            break;
                        }
                    }
                }

                start = Math.Min(start, d - 1);
                var end = Math.Max(start + 1, d - rule.EndMarginDays);
                return (start, end - start);
            }

            case PreparatoryPlacement.FullWindow:
            default:
                return (0, d);
        }
    }

    private PreparatoryWorksRule MatchRule(string name)
    {
        var normalized = Normalize(name);
        foreach (var rule in _rules)
        {
            foreach (var pattern in rule.NamePatterns)
            {
                if (normalized.Contains(pattern, StringComparison.Ordinal))
                {
                    return rule;
                }
            }
        }

        return FallbackRule;
    }

    private static PreparatoryWorksRule FallbackRule { get; } = new()
    {
        Key = FallbackKey,
        NamePatterns = [],
        Placement = PreparatoryPlacement.FullWindow,
    };

    private static void CollectLeaves(WbsNode node, List<WbsNode> leaves)
    {
        if (!node.IsSummary)
        {
            leaves.Add(node);
            return;
        }

        foreach (var child in node.Children)
        {
            CollectLeaves(child, leaves);
        }
    }

    /// <summary>Lowercase + diacritics stripped ("Manutenção" → "manutencao").</summary>
    internal static string Normalize(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }
}
