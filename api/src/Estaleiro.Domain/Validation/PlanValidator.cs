using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Domain.Validation;

/// <summary>A chapter window in whole working days: <c>[StartDay, StartDay + DurationDays)</c>.</summary>
public readonly record struct ChapterWindow(int StartDay, int DurationDays);

/// <summary>Everything <see cref="PlanValidator"/> needs about a scheduled plan.</summary>
public sealed record PlanValidationInput
{
    /// <summary>The scheduled forest, document order (roots have no parent).</summary>
    public required IReadOnlyList<PlanTask> Roots { get; init; }

    /// <summary>The engine output for <see cref="Roots"/>.</summary>
    public required ScheduleResult Schedule { get; init; }

    public required WorkCalendar Calendar { get; init; }

    /// <summary>Contractual prazo de execução in days.</summary>
    public required int PrazoDays { get; init; }

    /// <summary>Chapter windows keyed by task id (FR-3.2).</summary>
    public IReadOnlyDictionary<int, ChapterWindow> ChapterWindows { get; init; }
        = new Dictionary<int, ChapterWindow>();
}

/// <summary>
/// FR-4.5 + FR-7.4 (DCMA-14 subset) plan health validation over a scheduled forest:
/// plan end vs prazo and chapters outside their windows are errors; orphan leaves (no
/// predecessor AND no successor, excluding anchored first children) and negative slack are
/// warnings; excessive lags (&gt; 30d), leaf-duration outliers (&gt; 120d) and chapters without
/// windows are informational. Score = 100 − 15·errors − 5·warnings − 1·infos, floored at 0.
/// </summary>
public sealed class PlanValidator
{
    internal const int ErrorWeight = 15;
    internal const int WarningWeight = 5;
    internal const int InfoWeight = 1;

    internal const int ExcessiveLagDays = 30;
    internal const int DurationOutlierDays = 120;

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Deliberate instance API mirroring CpmScheduler: DI-friendly and open for configurable rule sets.")]
    public PlanValidationReport Validate(PlanValidationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var findings = new List<ValidationFinding>();
        var mpd = input.Calendar.MinutesPerDay;
        var tasks = Flatten(input.Roots);
        var successorIds = BuildSuccessorIndex(tasks);

        CheckPrazo(input, findings, mpd);
        CheckChapterWindows(input, findings, tasks, mpd);
        CheckOrphans(findings, tasks, successorIds);
        CheckSlackLagsAndDurations(input, findings, tasks, mpd);
        CheckMissingWindows(input, findings);

        var score = 100;
        foreach (var finding in findings)
        {
            score -= finding.Severity switch
            {
                ValidationSeverity.Error => ErrorWeight,
                ValidationSeverity.Warning => WarningWeight,
                _ => InfoWeight,
            };
        }

        return new PlanValidationReport(Math.Max(0, score), findings);
    }

    private static void CheckPrazo(PlanValidationInput input, List<ValidationFinding> findings, int mpd)
    {
        var endDay = CeilDiv(input.Schedule.ProjectFinishWm - input.Schedule.ProjectStartWm, mpd);
        if (endDay > input.PrazoDays)
        {
            findings.Add(new ValidationFinding(
                ValidationSeverity.Error,
                "PLAN_EXCEEDS_PRAZO",
                $"O plano termina ao dia {endDay}, ultrapassando o prazo de execução de {input.PrazoDays} dias."));
        }
        else if (endDay < input.PrazoDays)
        {
            findings.Add(new ValidationFinding(
                ValidationSeverity.Info,
                "PLAN_ENDS_BEFORE_PRAZO",
                $"O plano termina ao dia {endDay}, antes do prazo de execução de {input.PrazoDays} dias."));
        }
    }

    private static void CheckChapterWindows(
        PlanValidationInput input, List<ValidationFinding> findings, List<PlanTask> tasks, int mpd)
    {
        var byId = tasks.ToDictionary(t => t.Id);
        foreach (var (taskId, window) in input.ChapterWindows.OrderBy(w => w.Key))
        {
            if (!byId.TryGetValue(taskId, out var task)
                || !input.Schedule.Tasks.TryGetValue(taskId, out var schedule))
            {
                continue;
            }

            var startDay = schedule.StartWm / mpd;
            var finishDay = CeilDiv(schedule.FinishWm, mpd);
            var windowEnd = window.StartDay + window.DurationDays;
            if (startDay < window.StartDay || finishDay > windowEnd)
            {
                findings.Add(new ValidationFinding(
                    ValidationSeverity.Error,
                    "CHAPTER_OUTSIDE_WINDOW",
                    $"O capítulo \"{task.Name}\" está agendado para [{startDay}, {finishDay}) fora da janela " +
                    $"[{window.StartDay}, {windowEnd}).",
                    taskId));
            }
        }
    }

    private static void CheckOrphans(
        List<ValidationFinding> findings, List<PlanTask> tasks, HashSet<int> successorIds)
    {
        var anchoredFirstChildren = new HashSet<int>();
        foreach (var task in tasks)
        {
            if (task.Children.Count > 0)
            {
                anchoredFirstChildren.Add(task.Children[0].Id);
            }
        }

        foreach (var task in tasks)
        {
            if (task.IsSummary || task.IsMilestone)
            {
                continue;
            }

            var anchored = task.Parent is null || anchoredFirstChildren.Contains(task.Id);
            if (!anchored && task.Predecessors.Count == 0 && !successorIds.Contains(task.Id))
            {
                findings.Add(new ValidationFinding(
                    ValidationSeverity.Warning,
                    "ORPHAN_TASK",
                    $"A tarefa \"{task.Name}\" não tem predecessoras nem sucessoras.",
                    task.Id));
            }
        }
    }

    private static void CheckSlackLagsAndDurations(
        PlanValidationInput input, List<ValidationFinding> findings, List<PlanTask> tasks, int mpd)
    {
        foreach (var task in tasks)
        {
            if (input.Schedule.Tasks.TryGetValue(task.Id, out var schedule) && schedule.TotalSlackWm < 0)
            {
                findings.Add(new ValidationFinding(
                    ValidationSeverity.Warning,
                    "NEGATIVE_SLACK",
                    $"A tarefa \"{task.Name}\" tem folga total negativa ({(double)schedule.TotalSlackWm / mpd:0.#} dias).",
                    task.Id));
            }

            foreach (var link in task.Predecessors)
            {
                if (link.LagWm > ExcessiveLagDays * mpd)
                {
                    findings.Add(new ValidationFinding(
                        ValidationSeverity.Info,
                        "EXCESSIVE_LAG",
                        $"A ligação {link.PredecessorId} → {task.Id} tem um desfasamento de " +
                        $"{(double)link.LagWm / mpd:0.#} dias (> {ExcessiveLagDays}).",
                        task.Id));
                }
            }

            if (!task.IsSummary && !task.IsMilestone && task.DurationWm > DurationOutlierDays * mpd)
            {
                findings.Add(new ValidationFinding(
                    ValidationSeverity.Info,
                    "DURATION_OUTLIER",
                    $"A tarefa \"{task.Name}\" dura {(double)task.DurationWm / mpd:0.#} dias (> {DurationOutlierDays}).",
                    task.Id));
            }
        }
    }

    private static void CheckMissingWindows(PlanValidationInput input, List<ValidationFinding> findings)
    {
        foreach (var chapter in FindChapterCandidates(input.Roots))
        {
            if (!input.ChapterWindows.ContainsKey(chapter.Id))
            {
                findings.Add(new ValidationFinding(
                    ValidationSeverity.Info,
                    "MISSING_CHAPTER_WINDOW",
                    $"O capítulo \"{chapter.Name}\" não tem janela de duração definida.",
                    chapter.Id));
            }
        }
    }

    /// <summary>
    /// Chapter rows by structure (§5 WBS): with a single wrapper summary its summary children
    /// are the chapters; otherwise the root summaries themselves are.
    /// </summary>
    internal static IReadOnlyList<PlanTask> FindChapterCandidates(IReadOnlyList<PlanTask> roots)
    {
        var rootSummaries = roots.Where(r => r.IsSummary).ToList();
        return rootSummaries.Count == 1
            ? rootSummaries[0].Children.Where(c => c.IsSummary).ToList()
            : rootSummaries;
    }

    private static HashSet<int> BuildSuccessorIndex(List<PlanTask> tasks)
    {
        var predecessorsWithSuccessors = new HashSet<int>();
        foreach (var task in tasks)
        {
            foreach (var link in task.Predecessors)
            {
                predecessorsWithSuccessors.Add(link.PredecessorId);
            }
        }

        return predecessorsWithSuccessors;
    }

    private static List<PlanTask> Flatten(IReadOnlyList<PlanTask> roots)
    {
        var list = new List<PlanTask>();
        var stack = new Stack<PlanTask>();
        for (var i = roots.Count - 1; i >= 0; i--)
        {
            stack.Push(roots[i]);
        }

        while (stack.Count > 0)
        {
            var task = stack.Pop();
            list.Add(task);
            for (var c = task.Children.Count - 1; c >= 0; c--)
            {
                stack.Push(task.Children[c]);
            }
        }

        return list;
    }

    private static int CeilDiv(int value, int divisor) => (value + divisor - 1) / divisor;
}
