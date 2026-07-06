namespace Estaleiro.Application.Planning;

/// <summary>REST contract task row. Durations/slack in days (= wm / 480); day fields are indexes from project start.</summary>
public sealed record TaskDto(
    int Id,
    Guid Uid,
    int? ParentId,
    int OutlineLevel,
    int OrderIndex,
    string Name,
    string? ArticleCode,
    decimal? Quantity,
    string? Unit,
    decimal? UnitPrice,
    decimal? TotalPrice,
    double DurationDays,
    bool IsMilestone,
    bool IsSummary,
    bool Pinned,
    int? StartDay,
    int? FinishDay,
    double? TotalSlackDays,
    bool IsCritical,
    int? WindowStartDay,
    int? WindowDurationDays);

/// <summary>REST contract link: <c>FS|SS|FF|SF</c> with lag in days.</summary>
public sealed record LinkDto(int PredecessorId, int SuccessorId, string Type, double LagDays);

/// <summary>REST contract plan revision graph.</summary>
public sealed record PlanDto(
    Guid RevisionId,
    int RevisionNumber,
    string Cause,
    DateOnly? ProjectStart,
    IReadOnlyList<TaskDto> Tasks,
    IReadOnlyList<LinkDto> Links);

/// <summary>REST contract validation finding (severity: <c>error|warning|info</c>).</summary>
public sealed record ValidationFindingDto(string Severity, string Code, string Message, int? TaskId);

/// <summary>REST contract result of <c>POST /plan/revisions/{id}/validate</c>.</summary>
public sealed record PlanValidationResultDto(int Score, IReadOnlyList<ValidationFindingDto> Findings);
