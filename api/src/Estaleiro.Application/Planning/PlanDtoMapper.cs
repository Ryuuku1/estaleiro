using Estaleiro.Domain.Scheduling;

namespace Estaleiro.Application.Planning;

/// <summary>Maps persistence snapshots to REST contract DTOs (durations in days = wm / 480).</summary>
public static class PlanDtoMapper
{
    private static int MinutesPerDay => WorkCalendar.SevenDayHouse().MinutesPerDay;

    public static PlanDto ToDto(PlanSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new PlanDto(
            snapshot.RevisionId,
            snapshot.RevisionNumber,
            snapshot.Cause,
            snapshot.ProjectStart,
            snapshot.Tasks.Select(ToDto).ToList(),
            snapshot.Links.Select(ToDto).ToList());
    }

    public static TaskDto ToDto(PlanTaskSnapshot task)
    {
        ArgumentNullException.ThrowIfNull(task);
        var mpd = MinutesPerDay;
        return new TaskDto(
            task.DocId,
            task.Uid,
            task.ParentDocId,
            task.OutlineLevel,
            task.OrderIndex,
            task.Name,
            task.ArticleCode,
            task.Quantity,
            task.Unit,
            task.UnitPrice,
            task.Quantity is decimal quantity && task.UnitPrice is decimal unitPrice
                ? decimal.Round(quantity * unitPrice, 2)
                : null,
            (double)task.DurationWm / mpd,
            task.IsMilestone,
            task.IsSummary,
            task.Pinned,
            task.ScheduledStartWm is int start ? start / mpd : null,
            task.ScheduledFinishWm is int finish ? CeilDiv(finish, mpd) : null,
            task.TotalSlackWm is int slack ? (double)slack / mpd : null,
            task.IsCritical,
            task.WindowStartDay,
            task.WindowDurationDays);
    }

    public static LinkDto ToDto(PlanLinkSnapshot link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return new LinkDto(
            link.PredecessorDocId,
            link.SuccessorDocId,
            link.Type.ToAbbreviation(),
            (double)link.LagWm / MinutesPerDay);
    }

    /// <summary>Whole working days to working minutes, rounding half-days to the nearest minute.</summary>
    public static int DaysToWm(double days) => (int)Math.Round(days * MinutesPerDay, MidpointRounding.AwayFromZero);

    private static int CeilDiv(int value, int divisor) => (value + divisor - 1) / divisor;
}
