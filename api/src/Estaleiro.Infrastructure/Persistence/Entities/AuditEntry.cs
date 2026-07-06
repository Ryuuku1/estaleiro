namespace Estaleiro.Infrastructure.Persistence.Entities;

/// <summary>
/// Append-only audit trail (NFR-5): who did what, when, to which entity. Rows are never
/// updated or deleted — legal evidence for multas/claims (art. 403.º CCP).
/// </summary>
public sealed class AuditEntry
{
    public long Id { get; set; }

    public Guid TenantId { get; set; } = TenantDefaults.DefaultTenantId;

    public DateTimeOffset At { get; set; }

    /// <summary>Acting user (JWT <c>sub</c>); null for system actions.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Verb, e.g. "tender.created".</summary>
    public required string Action { get; set; }

    public required string EntityType { get; set; }

    public Guid EntityId { get; set; }

    /// <summary>JSON diff of the mutation (jsonb).</summary>
    public string? Diff { get; set; }
}
