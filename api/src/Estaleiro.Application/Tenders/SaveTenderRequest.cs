using FluentValidation;

namespace Estaleiro.Application.Tenders;

/// <summary>Body of <c>POST /tenders</c> and <c>PUT /tenders/{id}</c> (FR-1.1).</summary>
public sealed record SaveTenderRequest
{
    public required string Reference { get; init; }

    public required string Title { get; init; }

    public string? DonoDaObra { get; init; }

    public string? Municipality { get; init; }

    public int PrazoDays { get; init; }

    /// <summary><c>corridos</c> | <c>uteis</c>; defaults to <c>corridos</c>.</summary>
    public string PrazoKind { get; init; } = PrazoKinds.Corridos;

    public decimal? ContractPrice { get; init; }

    public DateOnly? ProposalDeadline { get; init; }

    public DateOnly? Adjudicacao { get; init; }

    public DateOnly? Consignacao { get; init; }

    public DateOnly? PssApproval { get; init; }

    /// <summary>Lifecycle status; defaults to <c>proposta</c>.</summary>
    public string Status { get; init; } = TenderStatuses.Proposta;
}

public sealed class SaveTenderRequestValidator : AbstractValidator<SaveTenderRequest>
{
    public SaveTenderRequestValidator()
    {
        RuleFor(r => r.Reference).NotEmpty().MaximumLength(64);
        RuleFor(r => r.Title).NotEmpty().MaximumLength(512);
        RuleFor(r => r.DonoDaObra).MaximumLength(256);
        RuleFor(r => r.Municipality).MaximumLength(128);
        RuleFor(r => r.PrazoDays).GreaterThan(0).LessThanOrEqualTo(10_000);
        RuleFor(r => r.PrazoKind)
            .Must(PrazoKinds.All.Contains)
            .WithMessage($"PrazoKind must be one of: {string.Join(", ", PrazoKinds.All)}.");
        RuleFor(r => r.ContractPrice).GreaterThanOrEqualTo(0).When(r => r.ContractPrice is not null);
        RuleFor(r => r.Status)
            .Must(TenderStatuses.All.Contains)
            .WithMessage($"Status must be one of: {string.Join(", ", TenderStatuses.All)}.");
    }
}
