using FluentValidation;

namespace Estaleiro.Application.Templates;

/// <summary>An inter-chapter link within a duration template (predecessor by chapter name).</summary>
public sealed record TemplateLinkDto(string PredecessorName, string Type, double LagDays);

/// <summary>One chapter of a duration template (FR-2.4).</summary>
public sealed record DurationTemplateChapterDto(
    string Name, int StartDay, int DurationDays, IReadOnlyList<TemplateLinkDto> Links);

/// <summary>REST contract representation of a reusable duration template.</summary>
public sealed record DurationTemplateDto(
    Guid Id, string Name, int TotalDays, IReadOnlyList<DurationTemplateChapterDto> Chapters);

/// <summary>One fuzzy match of a template chapter to a plan chapter row (FR-2.4).</summary>
public sealed record TemplateChapterMatchDto(
    string TemplateChapter, int? TaskId, string? TaskName, double Confidence);

/// <summary>Result of <c>POST /plan/revisions/{id}/template-match</c>.</summary>
public sealed record TemplateMatchResultDto(IReadOnlyList<TemplateChapterMatchDto> Matches);

/// <summary>Body of <c>POST /plan/revisions/{id}/template-match</c>.</summary>
public sealed record TemplateMatchRequest(Guid TemplateId);

/// <summary>A confirmed template-chapter → plan-chapter mapping for apply-template.</summary>
public sealed record TemplateApplyMatch(string TemplateChapter, int TaskId);

/// <summary>Body of <c>POST /plan/revisions/{id}/apply-template</c>.</summary>
public sealed record ApplyTemplateRequest(Guid TemplateId, IReadOnlyList<TemplateApplyMatch> Matches);

public sealed class ApplyTemplateRequestValidator : AbstractValidator<ApplyTemplateRequest>
{
    public ApplyTemplateRequestValidator()
    {
        RuleFor(r => r.TemplateId).NotEmpty();
        RuleFor(r => r.Matches).NotNull();
    }
}
