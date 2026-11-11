using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class BoatSimilarityScoreMap : IEntityTypeConfiguration<BoatSimilarityScore>
{
    public void Configure(EntityTypeBuilder<BoatSimilarityScore> builder)
    {
        builder.ToTable("BoatSimilarityScores");
        builder.HasKey(e => e.Id);

        // Configure decimal properties with precision
        builder.Property(e => e.InteractionSimilarity)
            .HasPrecision(5, 4)
            .IsRequired();

        builder.Property(e => e.ContentSimilarity)
            .HasPrecision(5, 4)
            .IsRequired();

        builder.Property(e => e.CombinedSimilarity)
            .HasPrecision(5, 4)
            .IsRequired();

        // Configure datetime defaults
        builder.Property(e => e.LastCalculated)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.IsActive)
            .HasDefaultValue(true);

        // Configure relationships with controlled cascade behavior
        builder.HasOne(e => e.BoatListing1)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId1)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.BoatListing2)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId2)
            .OnDelete(DeleteBehavior.Restrict); // Prevent cascade from second boat

        // Unique constraint on boat pair (ensures no duplicate pairs)
        builder.HasIndex(e => new { e.BoatListingId1, e.BoatListingId2 })
            .IsUnique()
            .HasDatabaseName("IX_BoatSimilarityScores_BoatPair");

        // Index for finding similar boats quickly
        builder.HasIndex(e => e.BoatListingId1)
            .HasDatabaseName("IX_BoatSimilarityScores_BoatId1");

        builder.HasIndex(e => e.BoatListingId2)
            .HasDatabaseName("IX_BoatSimilarityScores_BoatId2");

        // Index for combined similarity lookups
        builder.HasIndex(e => e.CombinedSimilarity)
            .HasDatabaseName("IX_BoatSimilarityScores_CombinedScore");

        // Index for co-view count
        builder.HasIndex(e => e.CoViewCount)
            .HasDatabaseName("IX_BoatSimilarityScores_CoViewCount");

        // Composite index for active similarity lookups
        builder.HasIndex(e => new { e.IsActive, e.CombinedSimilarity })
            .HasDatabaseName("IX_BoatSimilarityScores_Active_Score");
    }
}
