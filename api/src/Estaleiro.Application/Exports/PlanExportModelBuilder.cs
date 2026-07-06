using System.Globalization;
using Estaleiro.Application.Planning;
using Estaleiro.Application.Ports.ProjectFiles;
using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Application.Exports;

/// <summary>
/// Builds the library-neutral <see cref="ProjectFileModel"/> for export from a plan snapshot
/// (FR-8.1). Runs a fresh CPM pass so exported dates always reflect current durations/links, writes
/// the §5 house custom-field values, and applies the export profile (FR-8.5): <c>tipo</c> keeps
/// links exactly as stored (chapter links on summaries), <c>house</c> re-points any link touching a
/// summary onto that chapter's first leaf task.
/// </summary>
public static class PlanExportModelBuilder
{
    public static ProjectFileModel Build(PlanSnapshot snapshot, string profile, DateOnly projectStart)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var calendar = WorkCalendar.SevenDayHouse();
        var mpd = calendar.MinutesPerDay;
        var schedule = PlanSchedulingHelper.Schedule(snapshot.Tasks, snapshot.Links);

        var tasks = new List<ProjectFileTask>(snapshot.Tasks.Count);
        foreach (var task in snapshot.Tasks)
        {
            var scheduled = schedule.Tasks[task.DocId];
            DateTime start;
            DateTime finish;
            if (task.IsMilestone)
            {
                start = calendar.MilestoneToDateTime(
                    scheduled.StartWm, task.MilestoneKind ?? MilestoneKind.Start, projectStart);
                finish = start;
            }
            else
            {
                start = calendar.WmToDateTime(scheduled.StartWm, projectStart);
                var lastDayIndex = Math.Max(0, (scheduled.FinishWm / mpd) - 1);
                finish = calendar.EndOfDay(lastDayIndex, projectStart);
            }

            tasks.Add(new ProjectFileTask(
                task.DocId,
                task.DocId,
                task.OutlineLevel,
                task.Name,
                task.IsMilestone ? 0 : task.DurationWm,
                task.IsMilestone,
                task.IsSummary,
                start,
                finish,
                ProjectFileConstraintType.Asap,
                ConstraintDate: null,
                PercentComplete: 0,
                new ProjectFileCustomFields(
                    Quantidade: task.Quantity?.ToString("0.00", CultureInfo.GetCultureInfo("pt-PT")),
                    Unidade: task.Unit,
                    Artigo: task.ArticleCode,
                    RendimentoEquipaDia: null,
                    RendimentoCalculadoDia: null,
                    DurCalc: null,
                    RendCalc: null,
                    // 7-day house calendar ⇒ working days == calendar days; carry the wm equivalent.
                    TrabalhoDiasUteisWm: task.IsMilestone ? null : task.DurationWm)));
        }

        var links = BuildLinks(snapshot, profile);

        var properties = new ProjectFileProperties(
            $"Plano de Trabalhos — revisão {snapshot.RevisionNumber}",
            calendar.StartOfDay(0, projectStart),
            calendar.EndOfDay(Math.Max(0, (schedule.ProjectFinishWm / mpd) - 1), projectStart));

        return new ProjectFileModel(
            properties, HouseCalendar(calendar), tasks, links, resources: [], assignments: []);
    }

    private static List<ProjectFileLink> BuildLinks(PlanSnapshot snapshot, string profile)
    {
        if (!string.Equals(profile, ExportProfiles.House, StringComparison.Ordinal))
        {
            // tipo: preserve links exactly as stored.
            return snapshot.Links
                .Select(l => new ProjectFileLink(l.PredecessorDocId, l.SuccessorDocId, l.Type, l.LagWm, false))
                .ToList();
        }

        // house: re-point links touching a summary onto that chapter's first leaf task.
        var summaries = snapshot.Tasks.Where(t => t.IsSummary).Select(t => t.DocId).ToHashSet();
        var firstLeaf = BuildFirstLeafMap(snapshot);

        var seen = new HashSet<(int, int)>();
        var result = new List<ProjectFileLink>();
        foreach (var link in snapshot.Links)
        {
            var pred = summaries.Contains(link.PredecessorDocId)
                ? firstLeaf.GetValueOrDefault(link.PredecessorDocId, link.PredecessorDocId)
                : link.PredecessorDocId;
            var succ = summaries.Contains(link.SuccessorDocId)
                ? firstLeaf.GetValueOrDefault(link.SuccessorDocId, link.SuccessorDocId)
                : link.SuccessorDocId;
            if (pred != succ && seen.Add((pred, succ)))
            {
                result.Add(new ProjectFileLink(pred, succ, link.Type, link.LagWm, false));
            }
        }

        return result;
    }

    private static Dictionary<int, int> BuildFirstLeafMap(PlanSnapshot snapshot)
    {
        var childrenByParent = snapshot.Tasks
            .Where(t => t.ParentDocId is not null)
            .GroupBy(t => t.ParentDocId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.OrderIndex).ToList());

        var map = new Dictionary<int, int>();
        foreach (var summary in snapshot.Tasks.Where(t => t.IsSummary))
        {
            var current = summary.DocId;
            while (childrenByParent.TryGetValue(current, out var children))
            {
                var next = children.FirstOrDefault(c => !c.IsMilestone) ?? children[0];
                current = next.DocId;
                if (!childrenByParent.ContainsKey(current))
                {
                    break;
                }
            }

            if (current != summary.DocId)
            {
                map[summary.DocId] = current;
            }
        }

        return map;
    }

    private static ProjectFileCalendar HouseCalendar(WorkCalendar calendar)
    {
        var ranges = new[]
        {
            new WorkingTimeRange(calendar.DayStart, calendar.MorningEnd),
            new WorkingTimeRange(calendar.AfternoonStart, calendar.DayEnd),
        };
        var weekDays = Enum.GetValues<DayOfWeek>()
            .Select(day => new ProjectFileWeekDay(day, true, ranges))
            .ToList();
        return new ProjectFileCalendar("Estaleiro — 7 dias", weekDays, []);
    }
}
