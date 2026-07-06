using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Estaleiro.Infrastructure.Persistence.Configurations;

public sealed class TaskLinkConfiguration : IEntityTypeConfiguration<TaskLink>
{
    public void Configure(EntityTypeBuilder<TaskLink> builder)
    {
        builder.ToTable("task_links");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Id).HasColumnName("id");
        builder.Property(l => l.RevisionId).HasColumnName("revision_id");
        builder.Property(l => l.PredecessorTaskId).HasColumnName("predecessor_task_id");
        builder.Property(l => l.SuccessorTaskId).HasColumnName("successor_task_id");
        builder.Property(l => l.Type)
            .HasColumnName("type")
            .HasConversion(EnumConverters.LinkType)
            .HasMaxLength(2);
        builder.Property(l => l.LagWm).HasColumnName("lag_wm");

        // MS Project allows a single link per predecessor/successor pair.
        builder.HasIndex(l => new { l.PredecessorTaskId, l.SuccessorTaskId }).IsUnique();
        builder.HasIndex(l => l.RevisionId);

        // NO ACTION (not RESTRICT) so the revision cascade can delete tasks and links in one
        // statement; deleting a task with surviving links is still a constraint violation.
        builder.HasOne(l => l.Predecessor)
            .WithMany()
            .HasForeignKey(l => l.PredecessorTaskId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(l => l.Successor)
            .WithMany()
            .HasForeignKey(l => l.SuccessorTaskId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
