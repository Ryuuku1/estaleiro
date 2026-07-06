namespace Estaleiro.Infrastructure.Persistence;

/// <summary>
/// TenantId discipline (§9): every aggregate root carries a <c>tenant_id</c> from day one.
/// Single-tenant today — all rows use this constant — SaaS-ready later.
/// </summary>
public static class TenantDefaults
{
    /// <summary>The single-tenant constant used as the column default.</summary>
    public static readonly Guid DefaultTenantId = Guid.Parse("00000000-0000-0000-0000-000000000001");
}
