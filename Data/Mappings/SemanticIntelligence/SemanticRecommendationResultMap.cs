using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class SemanticRecommendationResultMap : IEntityTypeConfiguration<SemanticRecommendationResult>
{
    public void Configure(EntityTypeBuilder<SemanticRecommendationResult> builder)
    {
        builder.ToTable("SemanticRecommendationResults");
        builder.HasKey(e => e.Id);

        // Configure relationship with User (for personalized recommendations)
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        // Configure relationship with scraper run (optional for user-specific recommendations)
        // Using NoAction to avoid cascade cycles in SQL Server
        builder.HasOne(e => e.ScraperRun)
            .WithMany()
            .HasForeignKey(e => e.ScraperRunId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);

        // Configure relationship with scraper configuration (optional for user-specific recommendations)
        // Using NoAction to avoid cascade cycles in SQL Server
        builder.HasOne(e => e.ScraperConfiguration)
            .WithMany()
            .HasForeignKey(e => e.ScraperId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);

        // Snapshot columns — JSON payloads preserved verbatim from Python callback
        builder.Property(e => e.PersonalizationFactorsSnapshot)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.MarketContextSnapshot)
            .HasColumnType("nvarchar(max)");

        // Configure recommendation items collection
        builder.HasMany(e => e.RecommendationItems)
            .WithOne(i => i.SemanticRecommendationResult)
            .HasForeignKey(i => i.SemanticRecommendationResultId)
            .OnDelete(DeleteBehavior.Cascade);

        // Add index for efficient user-based queries
        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_SemanticRecommendationResults_UserId");

        builder.HasIndex(e => e.ScraperRunId)
            .HasDatabaseName("IX_SemanticRecommendationResults_ScraperRunId");

        builder.HasIndex(e => e.RecommendationType)
            .HasDatabaseName("IX_SemanticRecommendationResults_RecommendationType");

        builder.HasIndex(e => e.CreatedAt)
            .HasDatabaseName("IX_SemanticRecommendationResults_CreatedAt");

        builder.HasIndex(e => new { e.UserId, e.RecommendationType, e.CreatedAt })
            .HasDatabaseName("IX_SemanticRecommendationResults_User_Type_Created");
    }
}
