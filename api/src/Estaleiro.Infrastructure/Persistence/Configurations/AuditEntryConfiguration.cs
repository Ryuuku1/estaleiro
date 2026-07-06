using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Estaleiro.Infrastructure.Persistence.Configurations;

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_entries");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Id).HasColumnName("id");
        builder.Property(a => a.TenantId)
            .HasColumnName("tenant_id")
            .HasDefaultValue(TenantDefaults.DefaultTenantId);
        builder.Property(a => a.At).HasColumnName("at");
        builder.Property(a => a.UserId).HasColumnName("user_id");
        builder.Property(a => a.Action).HasColumnName("action").HasMaxLength(128);
        builder.Property(a => a.EntityType).HasColumnName("entity_type").HasMaxLength(128);
        builder.Property(a => a.EntityId).HasColumnName("entity_id");
        builder.Property(a => a.Diff).HasColumnName("diff").HasColumnType("jsonb");

        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasIndex(a => a.At);
    }
}
