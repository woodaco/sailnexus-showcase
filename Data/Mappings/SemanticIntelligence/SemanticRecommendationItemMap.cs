using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class SemanticRecommendationItemMap : IEntityTypeConfiguration<SemanticRecommendationItem>
{
    public void Configure(EntityTypeBuilder<SemanticRecommendationItem> builder)
    {
        builder.ToTable("SemanticRecommendationItems");
        builder.HasKey(e => e.Id);

        // Configure decimal properties with precision (using actual properties)
        builder.Property(e => e.SimilarityScore)
            .HasPrecision(5, 4)
            .IsRequired();

        builder.Property(e => e.RelevanceScore)
            .HasPrecision(5, 4)
            .IsRequired();

        builder.Property(e => e.InvestmentScore)
            .HasPrecision(5, 4);

        builder.Property(e => e.UserFeedbackScore)
            .HasPrecision(3, 2);

        // Configure string properties with max lengths
        builder.Property(e => e.ItemId)
            .HasMaxLength(100)
            .IsRequired();

        // Configure datetime defaults
        builder.Property(e => e.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Configure relationships with controlled cascade behavior
        builder.HasOne(e => e.SemanticRecommendationResult)
            .WithMany(r => r.RecommendationItems)
            .HasForeignKey(e => e.SemanticRecommendationResultId)
            .OnDelete(DeleteBehavior.Cascade); // Safe because parent recommendation result

        builder.HasOne(e => e.BoatListing)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId)
            .OnDelete(DeleteBehavior.Restrict); // Preserve recommendation when listing deleted

        // Indexes for performance
        builder.HasIndex(e => e.SemanticRecommendationResultId)
            .HasDatabaseName("IX_SemanticRecommendationItems_ResultId");

        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_SemanticRecommendationItems_BoatListingId");

        builder.HasIndex(e => e.RankingPosition)
            .HasDatabaseName("IX_SemanticRecommendationItems_Position");

        builder.HasIndex(e => e.RelevanceScore)
            .HasDatabaseName("IX_SemanticRecommendationItems_Score");

        // Composite index for recommendation ranking
        builder.HasIndex(e => new { e.SemanticRecommendationResultId, e.RelevanceScore })
            .HasDatabaseName("IX_SemanticRecommendationItems_Result_Score");
    }
}
