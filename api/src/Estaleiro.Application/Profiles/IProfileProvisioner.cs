namespace Estaleiro.Application.Profiles;

/// <summary>
/// Auto-provisions the app-level <c>profiles</c> row for a Supabase user (§9): keyed by the JWT
/// <c>sub</c> UUID, created on first authenticated request. Implementations must be idempotent
/// and race-safe (concurrent first requests must not fail).
/// </summary>
public interface IProfileProvisioner
{
    /// <summary>Ensures a profile row exists for <paramref name="userId"/>; never overwrites existing data.</summary>
    Task EnsureProfileAsync(Guid userId, string email, string? displayName, CancellationToken cancellationToken = default);
}
