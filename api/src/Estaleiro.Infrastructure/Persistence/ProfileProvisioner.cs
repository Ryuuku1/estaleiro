using Estaleiro.Application.Abstractions;
using Estaleiro.Application.Profiles;
using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Persistence;

/// <summary>
/// Race-safe profile auto-provisioning: a parameterized
/// <c>INSERT … ON CONFLICT (id) DO NOTHING</c>, so concurrent first requests and repeat calls
/// are both no-ops. Existing rows are never overwritten.
/// </summary>
public sealed class ProfileProvisioner(EstaleiroDbContext dbContext, IClock clock) : IProfileProvisioner
{
    public async Task EnsureProfileAsync(
        Guid userId, string email, string? displayName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);
        var createdAt = clock.UtcNow;
        await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO profiles (id, tenant_id, email, display_name, created_at)
             VALUES ({userId}, {TenantDefaults.DefaultTenantId}, {email}, {displayName}, {createdAt})
             ON CONFLICT (id) DO NOTHING
             """,
            cancellationToken);
    }
}
