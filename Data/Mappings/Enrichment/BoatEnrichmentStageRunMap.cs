#nullable enable
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Enrichment;

namespace SailNexus.Data.Mappings.Enrichment;

public sealed class BoatEnrichmentStageRunMap : IEntityTypeConfiguration<BoatEnrichmentStageRun>
{
    public void Configure(EntityTypeBuilder<BoatEnrichmentStageRun> b)
    {
        b.ToTable("BoatEnrichmentStageRuns");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedOnAdd();

        b.Property(r => r.Stage).HasConversion<int>().IsRequired();
        b.Property(r => r.ContentHash).IsRequired().HasMaxLength(64);
        b.Property(r => r.IdempotencyToken).IsRequired().HasMaxLength(64);
        b.Property(r => r.Success).HasDefaultValue(false);
        b.Property(r => r.CreatedUtc).HasDefaultValueSql("GETUTCDATE()");

        b.HasOne(r => r.BoatEnrichmentJob)
            .WithMany()
            .HasForeignKey(r => r.BoatEnrichmentJobId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(r => r.IdempotencyToken)
            .IsUnique()
            .HasDatabaseName("IX_BoatEnrichmentStageRuns_Token");

        b.HasIndex(r => new { r.ListingKey, r.Stage })
            .HasDatabaseName("IX_BoatEnrichmentStageRuns_ListingKey_Stage");

        b.HasIndex(r => r.BoatEnrichmentJobId)
            .HasDatabaseName("IX_BoatEnrichmentStageRuns_JobId");
    }
}
