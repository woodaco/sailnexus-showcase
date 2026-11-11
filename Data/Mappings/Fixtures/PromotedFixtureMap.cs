using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Fixtures;

namespace SailNexus.Data.Mappings.Fixtures;

/// <summary>
/// EF mapping for <see cref="PromotedFixture"/>. Explicit DeleteBehavior.SetNull
/// on every foreign key so cleanup of listings / extraction captures / reviews
/// never cascades into the promotion row (the files on disk are the durable
/// artifact; the row must outlive its referents).
/// </summary>
public class PromotedFixtureMap : IEntityTypeConfiguration<PromotedFixture>
{
    public void Configure(EntityTypeBuilder<PromotedFixture> builder)
    {
        builder.ToTable("PromotedFixtures");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.BoatListingId);
        builder.Property(x => x.ExtractionCaptureId);
        builder.Property(x => x.ExtractionReviewId);

        builder.Property(x => x.Site)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.FixtureName)
               .IsRequired()
               .HasMaxLength(300);

        builder.Property(x => x.SourceUrl)
               .IsRequired()
               .HasMaxLength(2048);

        builder.Property(x => x.Status)
               .IsRequired()
               .HasConversion<int>();

        builder.Property(x => x.HtmlSizeBytes)
               .IsRequired()
               .HasDefaultValue(0L);

        builder.Property(x => x.PromotedAt)
               .IsRequired();

        builder.Property(x => x.PromotedByUserId);

        builder.Property(x => x.InvalidatedAt);

        builder.Property(x => x.InvalidationReason)
               .HasMaxLength(500);

        builder.Property(x => x.LastCaptureError)
               .HasMaxLength(2000);

        builder.Property(x => x.CreatedAt)
               .IsRequired();

        builder.Property(x => x.UpdatedAt)
               .IsRequired();

        // ========== Indexes ==========

        // Prevent name collisions within a site
        builder.HasIndex(x => new { x.Site, x.FixtureName })
               .IsUnique()
               .HasDatabaseName("IX_PromotedFixtures_Site_FixtureName");

        // At most one active promotion per listing. A listing that gets
        // invalidated can be re-promoted later (that starts a new row in
        // Status=Pending → Captured); the filter permits that flow.
        builder.HasIndex(x => x.BoatListingId)
               .IsUnique()
               .HasFilter("[BoatListingId] IS NOT NULL AND [Status] IN (0, 1)")
               .HasDatabaseName("IX_PromotedFixtures_BoatListingId_Active");

        // Queue queries for the background job
        builder.HasIndex(x => new { x.Status, x.PromotedAt })
               .HasDatabaseName("IX_PromotedFixtures_Status_PromotedAt");

        // Invalidation lookups
        builder.HasIndex(x => new { x.BoatListingId, x.Status })
               .HasDatabaseName("IX_PromotedFixtures_BoatListingId_Status");

        builder.HasIndex(x => x.Site)
               .HasDatabaseName("IX_PromotedFixtures_Site");

        // ========== Foreign Keys ==========

        // FKs use SetNull — the promotion row (and its files on disk) must
        // survive deletes of the referents. Intentionally NO FK on
        // ExtractionReviewId: deleting an ExtractionCapture cascades to its
        // one-to-one ExtractionReview, and if that also SetNulled
        // PromotedFixture.ExtractionReviewId there would be two cascade paths
        // from a single ExtractionCapture delete to the same PromotedFixture
        // row — which SQL Server rejects ("Introducing FOREIGN KEY constraint
        // ... may cause cycles or multiple cascade paths"). We keep
        // ExtractionReviewId as a loose reference for audit traceability.
        builder.HasOne(x => x.BoatListing)
               .WithMany()
               .HasForeignKey(x => x.BoatListingId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.ExtractionCapture)
               .WithMany()
               .HasForeignKey(x => x.ExtractionCaptureId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.PromotedByUser)
               .WithMany()
               .HasForeignKey(x => x.PromotedByUserId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
