using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace Estaleiro.Api.Auth;

/// <summary>
/// Maps the Supabase <c>app_metadata.user_role</c> claim (set by the custom access token auth
/// hook) to an ASP.NET role claim. Authorization data is NEVER read from <c>user_metadata</c>
/// (user-editable, §6 Auth). Idempotent — safe to run multiple times per request.
/// </summary>
public sealed class SupabaseClaimsTransformer : IClaimsTransformation
{
    internal const string AppMetadataClaimType = "app_metadata";
    internal const string UserRoleProperty = "user_role";

    private static readonly string[] KnownRoles = [Roles.Admin, Roles.Planner, Roles.Viewer];

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        if (principal.Identity is not ClaimsIdentity { IsAuthenticated: true })
        {
            return Task.FromResult(principal);
        }

        var role = ExtractRole(principal);
        // Note: Supabase tokens always carry a top-level role="authenticated" claim, so the guard
        // must check for THIS app role specifically (idempotency), not for any role claim at all.
        if (role is null || principal.IsInRole(role))
        {
            return Task.FromResult(principal);
        }

        var transformed = principal.Clone();
        var transformedIdentity = (ClaimsIdentity)transformed.Identity!;
        transformedIdentity.AddClaim(new Claim(transformedIdentity.RoleClaimType, role));
        return Task.FromResult(transformed);
    }

    /// <summary>
    /// Reads <c>app_metadata.user_role</c> and normalizes it (case-insensitively) to a canonical
    /// role. Unknown roles, malformed JSON and missing claims yield no role.
    /// </summary>
    internal static string? ExtractRole(ClaimsPrincipal principal)
    {
        var appMetadataJson = principal.FindFirst(AppMetadataClaimType)?.Value;
        if (string.IsNullOrWhiteSpace(appMetadataJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(appMetadataJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty(UserRoleProperty, out var roleElement)
                || roleElement.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var rawRole = roleElement.GetString();
            return KnownRoles.FirstOrDefault(
                known => string.Equals(known, rawRole, StringComparison.OrdinalIgnoreCase));
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
