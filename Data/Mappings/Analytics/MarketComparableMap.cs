using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class MarketComparableMap : IEntityTypeConfiguration<MarketComparable>
{
    public void Configure(EntityTypeBuilder<MarketComparable> builder)
    {
        // Table configuration
        builder.ToTable("MarketComparables");

        // Composite primary key
        builder.HasKey(mc => new { mc.BoatListingId, mc.ComparableListingId });

        // Decimal properties with precision
        builder.Property(mc => mc.SimilarityScore).HasPrecision(5, 2);
        builder.Property(mc => mc.PriceDifference).HasPrecision(12, 2);
        builder.Property(mc => mc.PricePerFootDifference).HasPrecision(10, 2);

        // String properties with lengths
        builder.Property(mc => mc.AlgorithmVersion).HasMaxLength(20).HasDefaultValue("1.0");

        // JSON properties
        builder.Property(mc => mc.ComparisonFactors).HasColumnType("nvarchar(max)");

        // Default values
        builder.Property(mc => mc.AnalysisDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(mc => mc.IsValid).HasDefaultValue(true);

        // Foreign key relationships
        builder.HasOne(mc => mc.BoatListing)
            .WithMany(bl => bl.MarketComparables)
            .HasForeignKey(mc => mc.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(mc => mc.ComparableListing)
            .WithMany()
            .HasForeignKey(mc => mc.ComparableListingId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes for performance
        builder.HasIndex(mc => mc.BoatListingId)
            .HasDatabaseName("IX_MarketComparables_BoatListingId");

        builder.HasIndex(mc => mc.ComparableListingId)
            .HasDatabaseName("IX_MarketComparables_ComparableListingId");

        builder.HasIndex(mc => mc.SimilarityScore)
            .HasDatabaseName("IX_MarketComparables_SimilarityScore");

        builder.HasIndex(mc => mc.AnalysisDate)
            .HasDatabaseName("IX_MarketComparables_AnalysisDate");

        builder.HasIndex(mc => mc.IsValid)
            .HasDatabaseName("IX_MarketComparables_IsValid")
            .HasFilter("[IsValid] = 1");
    }
}
