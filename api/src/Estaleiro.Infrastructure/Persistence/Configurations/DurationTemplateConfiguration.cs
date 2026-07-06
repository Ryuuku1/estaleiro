using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Estaleiro.Infrastructure.Persistence.Configurations;

public sealed class DurationTemplateConfiguration : IEntityTypeConfiguration<DurationTemplate>
{
    public void Configure(EntityTypeBuilder<DurationTemplate> builder)
    {
        builder.ToTable("duration_templates");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id).HasColumnName("id");
        builder.Property(t => t.TenantId)
            .HasColumnName("tenant_id")
            .HasDefaultValue(TenantDefaults.DefaultTenantId);
        builder.Property(t => t.Name).HasColumnName("name").HasMaxLength(256);
        builder.Property(t => t.TotalDays).HasColumnName("total_days");
        builder.Property(t => t.CreatedAt).HasColumnName("created_at");

        builder.HasMany(t => t.Chapters)
            .WithOne(c => c.Template)
            .HasForeignKey(c => c.TemplateId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class DurationTemplateChapterConfiguration : IEntityTypeConfiguration<DurationTemplateChapter>
{
    public void Configure(EntityTypeBuilder<DurationTemplateChapter> builder)
    {
        builder.ToTable("duration_template_chapters");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Id).HasColumnName("id");
        builder.Property(c => c.TemplateId).HasColumnName("template_id");
        builder.Property(c => c.OrderIndex).HasColumnName("order_index");
        builder.Property(c => c.Name).HasColumnName("name").HasMaxLength(256);
        builder.Property(c => c.StartDay).HasColumnName("start_day");
        builder.Property(c => c.DurationDays).HasColumnName("duration_days");
        builder.Property(c => c.LinksJson).HasColumnName("links").HasColumnType("jsonb");

        builder.HasIndex(c => new { c.TemplateId, c.OrderIndex });
    }
}
