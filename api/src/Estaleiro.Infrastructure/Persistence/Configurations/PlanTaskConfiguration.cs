using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Estaleiro.Infrastructure.Persistence.Configurations;

public sealed class PlanTaskConfiguration : IEntityTypeConfiguration<PlanTask>
{
    public void Configure(EntityTypeBuilder<PlanTask> builder)
    {
        builder.ToTable("plan_tasks");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id).HasColumnName("id");
        builder.Property(t => t.RevisionId).HasColumnName("revision_id");
        builder.Property(t => t.DocId).HasColumnName("doc_id");
        builder.Property(t => t.ParentId).HasColumnName("parent_id");
        builder.Property(t => t.OrderIndex).HasColumnName("order_index");
        builder.Property(t => t.OutlineLevel).HasColumnName("outline_level");
        builder.Property(t => t.Name).HasColumnName("name").HasMaxLength(1024);
        builder.Property(t => t.ArticleCode).HasColumnName("article_code").HasMaxLength(64);
        builder.Property(t => t.Quantity).HasColumnName("quantity").HasPrecision(18, 3);
        builder.Property(t => t.Unit).HasColumnName("unit").HasMaxLength(16);
        builder.Property(t => t.UnitPrice).HasColumnName("unit_price").HasPrecision(18, 2);
        builder.Property(t => t.DurationWm).HasColumnName("duration_wm");
        builder.Property(t => t.IsMilestone).HasColumnName("is_milestone");
        builder.Property(t => t.MilestoneKind)
            .HasColumnName("milestone_kind")
            .HasConversion<string>()
            .HasMaxLength(16);
        builder.Property(t => t.IsSummary).HasColumnName("is_summary");
        builder.Property(t => t.Pinned).HasColumnName("pinned");
        builder.Property(t => t.WindowStartDay).HasColumnName("window_start_day");
        builder.Property(t => t.WindowDurationDays).HasColumnName("window_duration_days");
        builder.Property(t => t.ScheduledStartWm).HasColumnName("scheduled_start_wm");
        builder.Property(t => t.ScheduledFinishWm).HasColumnName("scheduled_finish_wm");
        builder.Property(t => t.TotalSlackWm).HasColumnName("total_slack_wm");
        builder.Property(t => t.IsCritical).HasColumnName("is_critical");

        builder.HasIndex(t => new { t.RevisionId, t.OrderIndex });
        builder.HasIndex(t => new { t.RevisionId, t.DocId }).IsUnique();

        // NO ACTION (not RESTRICT): Postgres checks NO ACTION at end of statement, so the
        // revision → tasks cascade can delete parents and children in one statement while the
        // constraint still blocks orphaning deletes issued directly against parent rows.
        builder.HasOne(t => t.Parent)
            .WithMany(t => t.Children)
            .HasForeignKey(t => t.ParentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
