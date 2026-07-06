using Microsoft.AspNetCore.Authorization;

namespace Estaleiro.Api.Auth;

/// <summary>
/// Role policies with the Admin ⊇ Planner ⊇ Viewer hierarchy (§6 Auth): each policy accepts
/// its own role plus every superior role.
/// </summary>
public static class AuthorizationPolicies
{
    /// <summary>Policy name: requires the Admin role.</summary>
    public const string Admin = "Admin";

    /// <summary>Policy name: requires Planner or above.</summary>
    public const string Planner = "Planner";

    /// <summary>Policy name: requires Viewer or above.</summary>
    public const string Viewer = "Viewer";

    /// <summary>Roles satisfying each policy — the hierarchy, made explicit.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> RolesByPolicy =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [Admin] = [Roles.Admin],
            [Planner] = [Roles.Admin, Roles.Planner],
            [Viewer] = [Roles.Admin, Roles.Planner, Roles.Viewer],
        };

    /// <summary>Adds the three policies to <paramref name="options"/>.</summary>
    public static void Configure(AuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        foreach (var (policy, roles) in RolesByPolicy)
        {
            options.AddPolicy(policy, builder => builder.RequireRole(roles));
        }
    }
}
