using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Estaleiro.Infrastructure.Persistence.Configurations;

public sealed class PlanRevisionConfiguration : IEntityTypeConfiguration<PlanRevision>
{
    public void Configure(EntityTypeBuilder<PlanRevision> builder)
    {
        builder.ToTable("plan_revisions");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Id).HasColumnName("id");
        builder.Property(r => r.TenantId)
            .HasColumnName("tenant_id")
            .HasDefaultValue(TenantDefaults.DefaultTenantId);
        builder.Property(r => r.TenderId).HasColumnName("tender_id");
        builder.Property(r => r.Number).HasColumnName("number");
        builder.Property(r => r.Cause)
            .HasColumnName("cause")
            .HasConversion<string>()
            .HasMaxLength(32);
        builder.Property(r => r.CreatedAt).HasColumnName("created_at");
        builder.Property(r => r.ApprovedAt).HasColumnName("approved_at");

        builder.HasIndex(r => new { r.TenderId, r.Number }).IsUnique();

        builder.HasMany(r => r.Tasks)
            .WithOne(t => t.Revision)
            .HasForeignKey(t => t.RevisionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(r => r.Links)
            .WithOne(l => l.Revision)
            .HasForeignKey(l => l.RevisionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
