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
}
