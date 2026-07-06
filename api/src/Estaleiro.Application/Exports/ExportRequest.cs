using FluentValidation;

namespace Estaleiro.Application.Exports;

/// <summary>Export formats (PO decision: free path — MSPDI XML + PDF; no binary .mpp).</summary>
public static class ExportFormats
{
    public const string Mspdi = "mspdi";
    public const string Pdf = "pdf";

    public static readonly IReadOnlyList<string> All = [Mspdi, Pdf];
}

/// <summary>Export profiles (FR-8.5): §5 house style vs the 058/25 chapter-links-on-summaries style.</summary>
public static class ExportProfiles
{
    public const string House = "house";
    public const string Tipo = "tipo";

    public static readonly IReadOnlyList<string> All = [House, Tipo];
}

/// <summary>Body of <c>POST /plan/revisions/{id}/export</c> (FR-8.1/8.3/8.6).</summary>
public sealed record ExportRequest(string Format, string Profile, DateOnly ProjectStart);

public sealed class ExportRequestValidator : AbstractValidator<ExportRequest>
{
    public ExportRequestValidator()
    {
        RuleFor(r => r.Format)
            .Must(ExportFormats.All.Contains)
            .WithMessage($"Format must be one of: {string.Join(", ", ExportFormats.All)}.");
        RuleFor(r => r.Profile)
            .Must(ExportProfiles.All.Contains)
            .WithMessage($"Profile must be one of: {string.Join(", ", ExportProfiles.All)}.");
    }
}
