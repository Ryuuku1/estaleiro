using System.Security.Claims;
using Estaleiro.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Estaleiro.Application.Tests.Auth;

/// <summary>
/// Verifies the Admin ⊇ Planner ⊇ Viewer hierarchy (§6 Auth) through the real
/// <see cref="IAuthorizationService"/> evaluating the policies registered by
/// <see cref="AuthorizationPolicies.Configure"/>.
/// </summary>
public sealed class AuthorizationPolicyTests
{
    private static async Task<bool> AuthorizeAsync(string? role, string policyName)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization(AuthorizationPolicies.Configure);
        await using var provider = services.BuildServiceProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();

        var claims = new List<Claim> { new("sub", Guid.NewGuid().ToString()) };
        if (role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "TestAuth"));
        var result = await authorization.AuthorizeAsync(user, resource: null, policyName);
        return result.Succeeded;
    }

    [Theory]
    // Admin satisfies everything.
    [InlineData(Roles.Admin, AuthorizationPolicies.Admin, true)]
    [InlineData(Roles.Admin, AuthorizationPolicies.Planner, true)]
    [InlineData(Roles.Admin, AuthorizationPolicies.Viewer, true)]
    // Planner satisfies Planner and Viewer, never Admin.
    [InlineData(Roles.Planner, AuthorizationPolicies.Admin, false)]
    [InlineData(Roles.Planner, AuthorizationPolicies.Planner, true)]
    [InlineData(Roles.Planner, AuthorizationPolicies.Viewer, true)]
    // Viewer satisfies only Viewer.
    [InlineData(Roles.Viewer, AuthorizationPolicies.Admin, false)]
    [InlineData(Roles.Viewer, AuthorizationPolicies.Planner, false)]
    [InlineData(Roles.Viewer, AuthorizationPolicies.Viewer, true)]
    public async Task Role_hierarchy_is_admin_superset_planner_superset_viewer(
        string role, string policy, bool expected)
        => Assert.Equal(expected, await AuthorizeAsync(role, policy));

    [Theory]
    [InlineData(AuthorizationPolicies.Admin)]
    [InlineData(AuthorizationPolicies.Planner)]
    [InlineData(AuthorizationPolicies.Viewer)]
    public async Task Authenticated_user_without_role_fails_every_policy(string policy)
        => Assert.False(await AuthorizeAsync(role: null, policy));

    [Theory]
    [InlineData(AuthorizationPolicies.Admin)]
    [InlineData(AuthorizationPolicies.Planner)]
    [InlineData(AuthorizationPolicies.Viewer)]
    public async Task Unknown_role_fails_every_policy(string policy)
        => Assert.False(await AuthorizeAsync("superuser", policy));

    [Fact]
    public void Hierarchy_table_is_consistent()
    {
        Assert.Equal(
            new[] { Roles.Admin },
            AuthorizationPolicies.RolesByPolicy[AuthorizationPolicies.Admin]);
        Assert.Equal(
            new[] { Roles.Admin, Roles.Planner },
            AuthorizationPolicies.RolesByPolicy[AuthorizationPolicies.Planner]);
        Assert.Equal(
            new[] { Roles.Admin, Roles.Planner, Roles.Viewer },
            AuthorizationPolicies.RolesByPolicy[AuthorizationPolicies.Viewer]);
    }
}
