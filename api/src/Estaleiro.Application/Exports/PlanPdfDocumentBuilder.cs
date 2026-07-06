using Estaleiro.Application.Planning;
using Estaleiro.Application.Tenders;
using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Application.Exports;

/// <summary>Assembles the <see cref="PlanPdfDocument"/> from a plan snapshot + tender facts (FR-8.3).</summary>
public static class PlanPdfDocumentBuilder
{
    public static PlanPdfDocument Build(PlanSnapshot snapshot, TenderDto tender, DateOnly projectStart)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(tender);

        var mpd = WorkCalendar.SevenDayHouse().MinutesPerDay;
        var schedule = PlanSchedulingHelper.Schedule(snapshot.Tasks, snapshot.Links);
        var predecessorsByDocId = BuildPredecessorNotation(snapshot);

        var rows = new List<PlanPdfRow>(snapshot.Tasks.Count);
        foreach (var task in snapshot.Tasks)
        {
            var scheduled = schedule.Tasks[task.DocId];
            var startDay = scheduled.StartWm / mpd;
            var finishDay = Math.Max(startDay, (scheduled.FinishWm / mpd) - (task.IsMilestone ? 0 : 1));
            rows.Add(new PlanPdfRow(
                task.DocId,
                task.OutlineLevel,
                task.Name,
                task.ArticleCode,
                task.IsSummary,
                task.IsMilestone,
                scheduled.IsCritical,
                startDay,
                finishDay,
                (double)task.DurationWm / mpd,
                predecessorsByDocId.GetValueOrDefault(task.DocId, string.Empty)));
        }

        var totalDays = Math.Max(1, schedule.ProjectFinishWm / mpd);
        return new PlanPdfDocument(
            tender.Reference,
            tender.Title,
            tender.DonoDaObra,
            snapshot.RevisionNumber,
            projectStart,
            totalDays,
            rows);
    }

    /// <summary>MS Project PT notation (§6): "12" (FS), "12II+7 d" (SS+7), FF="CC", SF="IC".</summary>
    private static Dictionary<int, string> BuildPredecessorNotation(PlanSnapshot snapshot)
    {
        var mpd = WorkCalendar.SevenDayHouse().MinutesPerDay;
        return snapshot.Links
            .GroupBy(l => l.SuccessorDocId)
            .ToDictionary(
                g => g.Key,
                g => string.Join("; ", g.Select(l =>
                {
                    var notation = l.Type.ToPtNotation();
                    var lagDays = (double)l.LagWm / mpd;
                    var lag = lagDays switch
                    {
                        > 0 => $"+{lagDays:0.##} d",
                        < 0 => $"{lagDays:0.##} d",
                        _ => string.Empty,
                    };
                    return $"{l.PredecessorDocId}{notation}{lag}";
                })));
    }
}
