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

/// <summary>Body of <c>PUT /plan/revisions/{id}/tasks/{taskId}</c>. Null fields stay unchanged.</summary>
public sealed record UpdateTaskRequest(string? Name = null, double? DurationDays = null, bool? Pinned = null);

public sealed class UpdateTaskRequestValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(1024).When(r => r.Name is not null);
        RuleFor(r => r.DurationDays)
            .GreaterThanOrEqualTo(0).LessThanOrEqualTo(10_000)
            .When(r => r.DurationDays is not null);
    }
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
