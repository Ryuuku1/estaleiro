using System.ComponentModel.DataAnnotations;

namespace Estaleiro.Api.Options;

/// <summary>
/// Supabase wiring (§6.1 env matrix, <c>Supabase__*</c>). Validated at startup — required
/// values must come from configuration/environment; <see cref="ServiceRoleKey"/> is a secret
/// and is intentionally optional in files (env var / user-secrets only, never committed).
/// </summary>
public sealed class SupabaseOptions
{
    public const string SectionName = "Supabase";

    /// <summary>Supabase project URL, e.g. <c>http://127.0.0.1:54321</c> locally.</summary>
    [Required(AllowEmptyStrings = false)]
    public string Url { get; set; } = string.Empty;

    /// <summary>JWT issuer, pinned explicitly: <c>{Url}/auth/v1</c>.</summary>
    [Required(AllowEmptyStrings = false)]
    public string Issuer { get; set; } = string.Empty;

    /// <summary>Always <c>authenticated</c> for Supabase access tokens.</summary>
    [Required(AllowEmptyStrings = false)]
    public string Audience { get; set; } = "authenticated";

    /// <summary>Server-side only; never shipped to the browser and never stored in files.</summary>
    public string ServiceRoleKey { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string ExportsBucket { get; set; } = "exports";

    [Required(AllowEmptyStrings = false)]
    public string ImportsBucket { get; set; } = "imports";
}
