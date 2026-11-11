#nullable enable
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Enrichment;

namespace SailNexus.Data.Mappings.Enrichment;

public sealed class BoatEnrichmentJobMap : IEntityTypeConfiguration<BoatEnrichmentJob>
{
    public void Configure(EntityTypeBuilder<BoatEnrichmentJob> b)
    {
        b.ToTable("BoatEnrichmentJobs");
        b.HasKey(j => j.Id);
        b.Property(j => j.Id).ValueGeneratedOnAdd();

        b.Property(j => j.Scope).HasConversion<int>().IsRequired();
        b.Property(j => j.Status).HasConversion<int>().IsRequired()
            .HasDefaultValue(EnrichmentStatus.Pending);
        b.Property(j => j.Priority).HasConversion<int>().IsRequired()
            .HasDefaultValue(EnrichmentPriority.Normal);
        b.Property(j => j.CurrentStage).HasConversion<int?>();
        b.Property(j => j.Moderation).HasConversion<int?>();

        b.Property(j => j.CreatedUtc).HasDefaultValueSql("GETUTCDATE()");
        b.Property(j => j.AttemptCount).HasDefaultValue(0);
        b.Property(j => j.MaxAttempts).HasDefaultValue(3);
        b.Property(j => j.IsRetryable).HasDefaultValue(false);
        b.Property(j => j.ForceRefresh).HasDefaultValue(false);

        b.HasOne(j => j.Boat)
            .WithMany()
            .HasForeignKey(j => j.BoatId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(j => j.BoatListing)
            .WithMany()
            .HasForeignKey(j => j.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(j => j.ParentJob)
            .WithMany(j => j.ChildJobs)
            .HasForeignKey(j => j.ParentJobId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasOne(j => j.SelectedMatch)
            .WithMany()
            .HasForeignKey(j => j.SelectedMatchId)
            .OnDelete(DeleteBehavior.NoAction);

        b.HasMany(j => j.Matches)
            .WithOne(m => m.BoatEnrichmentJob)
            .HasForeignKey(m => m.BoatEnrichmentJobId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(j => new { j.Status, j.Priority, j.CreatedUtc })
            .HasDatabaseName("IX_BoatEnrichmentJobs_Status_Priority_Created");
        b.HasIndex(j => new { j.Scope, j.Status })
            .HasDatabaseName("IX_BoatEnrichmentJobs_Scope_Status");
        b.HasIndex(j => j.BoatListingId).HasDatabaseName("IX_BoatEnrichmentJobs_BoatListingId");
        b.HasIndex(j => j.BoatId).HasDatabaseName("IX_BoatEnrichmentJobs_BoatId");
        b.HasIndex(j => j.ParentJobId).HasDatabaseName("IX_BoatEnrichmentJobs_ParentJobId");
        b.HasIndex(j => j.CorrelationId)
            .IsUnique()
            .HasDatabaseName("IX_BoatEnrichmentJobs_CorrelationId")
            .HasFilter("[CorrelationId] IS NOT NULL");
        b.HasIndex(j => new { j.Make, j.Model }).HasDatabaseName("IX_BoatEnrichmentJobs_Make_Model");
    }
}
