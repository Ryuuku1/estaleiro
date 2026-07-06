using System.ComponentModel.DataAnnotations;

namespace Estaleiro.Api.Options;

/// <summary>
/// Exact-origin CORS allowlist (§6.1, <c>Cors__AllowedOrigins__n</c>). No wildcards; bearer
/// tokens mean credentials are not needed.
/// </summary>
public sealed class CorsSettings
{
    public const string SectionName = "Cors";

    [MinLength(1, ErrorMessage = "At least one allowed origin must be configured (Cors__AllowedOrigins__0).")]
    public string[] AllowedOrigins { get; set; } = [];
}
