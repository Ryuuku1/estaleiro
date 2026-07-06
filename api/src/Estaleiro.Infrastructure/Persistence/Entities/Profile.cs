namespace Estaleiro.Infrastructure.Persistence.Entities;

/// <summary>
/// App-level user data keyed by the Supabase JWT <c>sub</c> UUID (§9); auto-provisioned on the
/// first authenticated request. Authorization roles live in the token, never here.
/// </summary>
public sealed class Profile
{
    /// <summary>The Supabase user id (JWT <c>sub</c>).</summary>
    public Guid Id { get; set; }

    public Guid TenantId { get; set; } = TenantDefaults.DefaultTenantId;

    public required string Email { get; set; }

    public string? DisplayName { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
