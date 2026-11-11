using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class MarketSegmentResultMap : IEntityTypeConfiguration<MarketSegmentResult>
{
    public void Configure(EntityTypeBuilder<MarketSegmentResult> builder)
    {
        builder.ToTable("MarketSegmentResults");
        builder.HasKey(e => e.Id);

        // Configure string properties with max lengths
        builder.Property(e => e.SegmentName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(e => e.SegmentType)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasMaxLength(1000);

        builder.Property(e => e.DemandLevel)
            .HasMaxLength(20);

        builder.Property(e => e.SupplyLevel)
            .HasMaxLength(20);

        builder.Property(e => e.CompetitiveIntensity)
            .HasMaxLength(20);

        // Configure decimal properties with precision
        builder.Property(e => e.MarketSharePercentage)
            .HasPrecision(5, 2)
            .IsRequired();

        builder.Property(e => e.AveragePrice)
            .HasPrecision(12, 2);

        builder.Property(e => e.PriceRangeMin)
            .HasPrecision(12, 2);

        builder.Property(e => e.PriceRangeMax)
            .HasPrecision(12, 2);

        builder.Property(e => e.GrowthRate)
            .HasPrecision(6, 2);

        builder.Property(e => e.SegmentScore)
            .HasPrecision(5, 4);

        // Configure datetime defaults
        builder.Property(e => e.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.AnalysisDate)
            .HasDefaultValueSql("GETUTCDATE()");

        // Configure JSON column types
        builder.Property(e => e.CharacteristicsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.OpportunitiesJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.RisksJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.RecommendationsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.MetricsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.MetadataJson)
            .HasColumnType("nvarchar(max)");

        // Configure relationships with controlled cascade behavior
        builder.HasOne(e => e.MarketIntelligenceResult)
            .WithMany(r => r.MarketSegments)
            .HasForeignKey(e => e.MarketIntelligenceResultId)
            .OnDelete(DeleteBehavior.Cascade); // Safe because parent controls lifecycle

        // Indexes for performance
        builder.HasIndex(e => e.SegmentType)
            .HasDatabaseName("IX_MarketSegmentResults_SegmentType");

        builder.HasIndex(e => e.MarketSharePercentage)
            .HasDatabaseName("IX_MarketSegmentResults_MarketShare");

        builder.HasIndex(e => e.GrowthRate)
            .HasDatabaseName("IX_MarketSegmentResults_GrowthRate");

        builder.HasIndex(e => e.AveragePrice)
            .HasDatabaseName("IX_MarketSegmentResults_AveragePrice");

        builder.HasIndex(e => e.CreatedAt)
            .HasDatabaseName("IX_MarketSegmentResults_CreatedAt");

        builder.HasIndex(e => e.AnalysisDate)
            .HasDatabaseName("IX_MarketSegmentResults_AnalysisDate");

        builder.HasIndex(e => e.SegmentScore)
            .HasDatabaseName("IX_MarketSegmentResults_SegmentScore");

        builder.HasIndex(e => e.MarketIntelligenceResultId)
            .HasDatabaseName("IX_MarketSegmentResults_MarketIntelligenceId");

        // Composite indexes for common queries
        builder.HasIndex(e => new { e.SegmentType, e.MarketSharePercentage })
            .HasDatabaseName("IX_MarketSegmentResults_Type_Share");

        builder.HasIndex(e => new { e.MarketIntelligenceResultId, e.SegmentType })
            .HasDatabaseName("IX_MarketSegmentResults_MarketIntelligence_Type");
    }
}
