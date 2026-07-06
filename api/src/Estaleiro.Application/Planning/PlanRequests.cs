using FluentValidation;

namespace Estaleiro.Application.Planning;

/// <summary>Body of <c>PUT /plan/revisions/{id}/chapters/{taskId}/window</c> (FR-3.2).</summary>
public sealed record ChapterWindowRequest(int StartDay, int DurationDays);

public sealed class ChapterWindowRequestValidator : AbstractValidator<ChapterWindowRequest>
{
    public ChapterWindowRequestValidator()
    {
        RuleFor(r => r.StartDay).GreaterThanOrEqualTo(0);
        RuleFor(r => r.DurationDays).GreaterThan(0).LessThanOrEqualTo(10_000);
    }
}

/// <summary>Body of <c>POST /plan/revisions/{id}/distribute</c> (FR-3.3).</summary>
public sealed record DistributeRequest(string? WeightStrategy = null);

public sealed class DistributeRequestValidator : AbstractValidator<DistributeRequest>
{
    /// <summary>Only the field-validated default is available at MVP (FR-3.3 lists the roadmap).</summary>
    public static readonly IReadOnlyList<string> KnownStrategies = ["leafCount"];

    public DistributeRequestValidator()
        => RuleFor(r => r.WeightStrategy)
            .Must(s => s is null || KnownStrategies.Contains(s))
            .WithMessage($"WeightStrategy must be one of: {string.Join(", ", KnownStrategies)}.");
}

/// <summary>
/// Body of <c>PUT /plan/revisions/{id}/tasks/{taskId}</c>. Null fields stay unchanged; an empty
/// string clears the article code or unit.
/// </summary>
public sealed record UpdateTaskRequest(
    string? Name = null,
    double? DurationDays = null,
    double? StartDay = null,
    bool? Pinned = null,
    string? ArticleCode = null,
    decimal? Quantity = null,
    string? Unit = null,
    decimal? UnitPrice = null);

public sealed class UpdateTaskRequestValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(1024).When(r => r.Name is not null);
        RuleFor(r => r.DurationDays)
            .GreaterThanOrEqualTo(0).LessThanOrEqualTo(10_000)
            .When(r => r.DurationDays is not null);
        RuleFor(r => r.StartDay)
            .GreaterThanOrEqualTo(0).LessThanOrEqualTo(10_000)
            .When(r => r.StartDay is not null);
        RuleFor(r => r.ArticleCode).MaximumLength(64).When(r => r.ArticleCode is not null);
        RuleFor(r => r.Unit).MaximumLength(16).When(r => r.Unit is not null);
        RuleFor(r => r.Quantity).GreaterThanOrEqualTo(0).When(r => r.Quantity is not null);
        RuleFor(r => r.UnitPrice).GreaterThanOrEqualTo(0).When(r => r.UnitPrice is not null);
    }
}

/// <summary>
/// Body of <c>POST /plan/revisions/{id}/reorder</c> (FR-3.1): the complete new document order of the
/// revision's task ids. Must be a permutation of the existing ids that keeps every parent before its
/// descendants.
/// </summary>
public sealed record ReorderRequest(IReadOnlyList<int> OrderedIds);

public sealed class ReorderRequestValidator : AbstractValidator<ReorderRequest>
{
    public ReorderRequestValidator()
        => RuleFor(r => r.OrderedIds).NotNull().Must(ids => ids.Count > 0)
            .WithMessage("OrderedIds must contain the full task order.");
}

/// <summary>Body of <c>POST /plan/revisions/{id}/links</c> (FR-3.4). Ids are doc ids.</summary>
public sealed record CreateLinkRequest(int PredecessorId, int SuccessorId, string Type, double LagDays = 0);

public sealed class CreateLinkRequestValidator : AbstractValidator<CreateLinkRequest>
{
    private static readonly string[] KnownTypes = ["FS", "SS", "FF", "SF"];

    public CreateLinkRequestValidator()
    {
        RuleFor(r => r.PredecessorId).GreaterThanOrEqualTo(1);
        RuleFor(r => r.SuccessorId).GreaterThanOrEqualTo(1);
        RuleFor(r => r.SuccessorId)
            .Must((request, successorId) => successorId != request.PredecessorId)
            .WithMessage("A task cannot depend on itself.");
        RuleFor(r => r.Type)
            .Must(KnownTypes.Contains)
            .WithMessage($"Type must be one of: {string.Join(", ", KnownTypes)}.");
        RuleFor(r => r.LagDays).GreaterThanOrEqualTo(-1_000).LessThanOrEqualTo(1_000);
    }
}
