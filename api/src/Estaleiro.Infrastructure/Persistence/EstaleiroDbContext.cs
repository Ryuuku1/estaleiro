using System.Text;
using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Estaleiro.Infrastructure.Persistence;

/// <summary>
/// Application schema (EF-owned <c>public.*</c> tables, §6.1 schema-ownership split).
/// All mapping lives in explicit <see cref="IEntityTypeConfiguration{TEntity}"/> classes.
/// </summary>
public sealed class EstaleiroDbContext(DbContextOptions<EstaleiroDbContext> options) : DbContext(options)
{
    public DbSet<Tender> Tenders => Set<Tender>();

    public DbSet<PlanRevision> PlanRevisions => Set<PlanRevision>();

    public DbSet<PlanTask> PlanTasks => Set<PlanTask>();

    public DbSet<TaskLink> TaskLinks => Set<TaskLink>();

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<Profile> Profiles => Set<Profile>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<DurationTemplate> DurationTemplates => Set<DurationTemplate>();

    public DbSet<DurationTemplateChapter> DurationTemplateChapters => Set<DurationTemplateChapter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(EstaleiroDbContext).Assembly);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ScrubInvalidUtf16();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ScrubInvalidUtf16();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Belt-and-suspenders guarantee (§NFR): no string column ever persists invalid UTF-16. Some
    /// .mpp text arrives from MPXJ.Net with unpaired surrogates (irrecoverable decode loss); left in
    /// place they crash System.Text.Json on any later read. We replace unpaired surrogates and the
    /// replacement char with '?' across every modified string property before the write.
    /// </summary>
    private void ScrubInvalidUtf16()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            foreach (var property in entry.Properties)
            {
                if (property.CurrentValue is string value
                    && NeedsScrub(value)
                    && (entry.State == EntityState.Added || property.IsModified))
                {
                    property.CurrentValue = Scrub(value);
                }
            }
        }
    }

    private static bool NeedsScrub(string value)
    {
        foreach (var c in value)
        {
            if (char.IsSurrogate(c) || c == '�')
            {
                return true;
            }
        }

        return false;
    }

    private static string Scrub(string value)
    {
        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                builder.Append(c).Append(value[++i]);
            }
            else if (char.IsSurrogate(c) || c == '�')
            {
                builder.Append('?');
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
