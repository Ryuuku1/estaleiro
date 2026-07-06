using Estaleiro.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Estaleiro.Infrastructure.Persistence.Configurations;

public sealed class TenderConfiguration : IEntityTypeConfiguration<Tender>
{
    public void Configure(EntityTypeBuilder<Tender> builder)
    {
        builder.ToTable("tenders");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id).HasColumnName("id");
        builder.Property(t => t.TenantId)
            .HasColumnName("tenant_id")
            .HasDefaultValue(TenantDefaults.DefaultTenantId);
        builder.Property(t => t.Reference).HasColumnName("reference").HasMaxLength(64);
        builder.Property(t => t.Title).HasColumnName("title").HasMaxLength(512);
        builder.Property(t => t.DonoDaObra).HasColumnName("dono_da_obra").HasMaxLength(256);
        builder.Property(t => t.Municipality).HasColumnName("municipality").HasMaxLength(128);
        builder.Property(t => t.PrazoDays).HasColumnName("prazo_days");
        builder.Property(t => t.PrazoKind)
            .HasColumnName("prazo_kind")
            .HasConversion(EnumConverters.PrazoKind)
            .HasMaxLength(16);
        builder.Property(t => t.ContractPrice).HasColumnName("contract_price").HasPrecision(18, 2);
        builder.Property(t => t.ProposalDeadline).HasColumnName("proposal_deadline");
        builder.Property(t => t.Adjudicacao).HasColumnName("adjudicacao");
        builder.Property(t => t.Consignacao).HasColumnName("consignacao");
        builder.Property(t => t.PssApproval).HasColumnName("pss_approval");
        builder.Property(t => t.Status)
            .HasColumnName("status")
            .HasConversion(EnumConverters.TenderStatus)
            .HasMaxLength(32);
        builder.Property(t => t.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(t => new { t.TenantId, t.Reference }).IsUnique();

        builder.HasMany(t => t.Revisions)
            .WithOne(r => r.Tender)
            .HasForeignKey(r => r.TenderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
