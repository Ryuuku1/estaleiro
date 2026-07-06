using System.Security.Claims;
using Estaleiro.Api.Auth;

namespace Estaleiro.Application.Tests.Auth;

public sealed class SupabaseClaimsTransformerTests
{
    private readonly SupabaseClaimsTransformer _transformer = new();

    private static ClaimsPrincipal AuthenticatedPrincipal(params Claim[] claims)
        => new(new ClaimsIdentity(claims, authenticationType: "TestAuth"));

    [Theory]
    [InlineData("admin", Roles.Admin)]
    [InlineData("Admin", Roles.Admin)]
    [InlineData("ADMIN", Roles.Admin)]
    [InlineData("planner", Roles.Planner)]
    [InlineData("viewer", Roles.Viewer)]
    public async Task Maps_app_metadata_user_role_to_canonical_role_claim(string rawRole, string expectedRole)
    {
        var principal = AuthenticatedPrincipal(
            new Claim("app_metadata", $$"""{"user_role":"{{rawRole}}","provider":"email"}"""));

        var transformed = await _transformer.TransformAsync(principal);

        Assert.True(transformed.IsInRole(expectedRole));
        Assert.Single(transformed.FindAll(ClaimTypes.Role));
    }

    [Fact]
    public async Task Never_reads_user_metadata()
    {
        // user_metadata is user-editable (§6 Auth) — a role planted there must be ignored.
        var principal = AuthenticatedPrincipal(
            new Claim("user_metadata", """{"user_role":"admin"}"""));

        var transformed = await _transformer.TransformAsync(principal);

        Assert.False(transformed.IsInRole(Roles.Admin));
        Assert.Empty(transformed.FindAll(ClaimTypes.Role));
    }

    [Fact]
    public async Task User_metadata_cannot_escalate_over_app_metadata()
    {
        var principal = AuthenticatedPrincipal(
            new Claim("app_metadata", """{"user_role":"viewer"}"""),
            new Claim("user_metadata", """{"user_role":"admin"}"""));

        var transformed = await _transformer.TransformAsync(principal);

        Assert.True(transformed.IsInRole(Roles.Viewer));
        Assert.False(transformed.IsInRole(Roles.Admin));
    }

    [Theory]
    [InlineData("""{"provider":"email"}""")] // no user_role
    [InlineData("""{"user_role":42}""")] // wrong JSON type
    [InlineData("""{"user_role":"superuser"}""")] // unknown role
    [InlineData("not json at all")] // malformed
    [InlineData("""["array"]""")] // not an object
    [InlineData("")] // empty
    public async Task Invalid_or_unknown_app_metadata_yields_no_role(string appMetadataJson)
    {
        var principal = AuthenticatedPrincipal(new Claim("app_metadata", appMetadataJson));

        var transformed = await _transformer.TransformAsync(principal);

        Assert.Empty(transformed.FindAll(ClaimTypes.Role));
    }

    [Fact]
    public async Task Missing_app_metadata_yields_no_role()
    {
        var principal = AuthenticatedPrincipal(new Claim("sub", Guid.NewGuid().ToString()));

        var transformed = await _transformer.TransformAsync(principal);

        Assert.Empty(transformed.FindAll(ClaimTypes.Role));
    }

    [Fact]
    public async Task Unauthenticated_principal_passes_through_untouched()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("app_metadata", """{"user_role":"admin"}""")], authenticationType: null));

        var transformed = await _transformer.TransformAsync(principal);

        Assert.Same(principal, transformed);
        Assert.Empty(transformed.FindAll(ClaimTypes.Role));
    }

    [Fact]
    public async Task Is_idempotent_when_run_twice_per_request()
    {
        var principal = AuthenticatedPrincipal(
            new Claim("app_metadata", """{"user_role":"planner"}"""));

        var once = await _transformer.TransformAsync(principal);
        var twice = await _transformer.TransformAsync(once);

        Assert.Single(twice.FindAll(ClaimTypes.Role));
        Assert.True(twice.IsInRole(Roles.Planner));
    }
}
