namespace Estaleiro.Infrastructure.Persistence.Entities;

/// <summary>
/// A reusable chapter-level duration plan (FR-2.4), extracted from a tender-issued "PT tipo":
/// chapter windows + inter-chapter links, applied to a plan to seed its chapter windows.
/// </summary>
public sealed class DurationTemplate
{
    public Guid Id { get; set; }

    public Guid TenantId { get; set; } = TenantDefaults.DefaultTenantId;

    public required string Name { get; set; }

    /// <summary>Total plan span in days (max chapter finish).</summary>
    public int TotalDays { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<DurationTemplateChapter> Chapters { get; } = [];
}

/// <summary>One chapter of a <see cref="DurationTemplate"/> with its window and inter-chapter links.</summary>
public sealed class DurationTemplateChapter
{
    public Guid Id { get; set; }

    public Guid TemplateId { get; set; }

    public DurationTemplate? Template { get; set; }

    public int OrderIndex { get; set; }

    public required string Name { get; set; }

    public int StartDay { get; set; }

    public int DurationDays { get; set; }

    /// <summary>Predecessor links as JSON: <c>[{"predecessorName","type","lagDays"}]</c> (jsonb).</summary>
    public string LinksJson { get; set; } = "[]";
}
