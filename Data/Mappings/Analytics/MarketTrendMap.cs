using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class MarketTrendMap : IEntityTypeConfiguration<MarketTrend>
{
    public void Configure(EntityTypeBuilder<MarketTrend> builder)
    {
        // Table configuration
        builder.ToTable("MarketTrends");

        // Primary key
        builder.HasKey(mt => mt.Id);
        builder.Property(mt => mt.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(mt => mt.Make)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(mt => mt.Model)
            .IsRequired()
            .HasMaxLength(100);

        // Optional string properties with lengths
        builder.Property(mt => mt.YearRange).HasMaxLength(20);
        builder.Property(mt => mt.LengthRange).HasMaxLength(20);
        builder.Property(mt => mt.Region).HasMaxLength(100);
        builder.Property(mt => mt.PeriodType).HasMaxLength(20).HasDefaultValue("monthly");
        builder.Property(mt => mt.SegmentKey).HasMaxLength(64);

        // Decimal properties with precision
        builder.Property(mt => mt.AveragePrice).HasPrecision(12, 2);
        builder.Property(mt => mt.MedianPrice).HasPrecision(12, 2);
        builder.Property(mt => mt.AveragePricePerFoot).HasPrecision(8, 2);
        builder.Property(mt => mt.MinPrice).HasPrecision(12, 2);
        builder.Property(mt => mt.MaxPrice).HasPrecision(12, 2);
        builder.Property(mt => mt.PriceChangePercent).HasPrecision(6, 2);
        builder.Property(mt => mt.PriceChangeAmount).HasPrecision(12, 2);
        builder.Property(mt => mt.InventoryVelocity).HasPrecision(5, 4);
        builder.Property(mt => mt.PriceVolatility).HasPrecision(12, 2);
        builder.Property(mt => mt.DemandScore).HasPrecision(5, 2);

        // Default values
        builder.Property(mt => mt.TrendDate).HasDefaultValueSql("GETUTCDATE()");

        // Ignore computed properties
        builder.Ignore(mt => mt.MarketSegment);
        builder.Ignore(mt => mt.TrendDirection);
        builder.Ignore(mt => mt.MarketHealth);

        // Indexes for performance
        builder.HasIndex(mt => new { mt.Make, mt.Model })
            .HasDatabaseName("IX_MarketTrends_Make_Model");

        builder.HasIndex(mt => mt.TrendDate)
            .HasDatabaseName("IX_MarketTrends_TrendDate");

        builder.HasIndex(mt => mt.PeriodType)
            .HasDatabaseName("IX_MarketTrends_PeriodType");

        builder.HasIndex(mt => mt.Region)
            .HasDatabaseName("IX_MarketTrends_Region");

        // Composite index for time series queries
        builder.HasIndex(mt => new { mt.Make, mt.Model, mt.TrendDate })
            .HasDatabaseName("IX_MarketTrends_MakeModel_Date");

        // Index for market performance queries
        builder.HasIndex(mt => new { mt.PeriodStart, mt.PeriodEnd })
            .HasDatabaseName("IX_MarketTrends_Period");

        // Index for segment-key lookups (aggregation job and
        // MarketStatisticsCalculator both hit this path).
        builder.HasIndex(mt => new { mt.SegmentKey, mt.PeriodType, mt.TrendDate })
            .HasDatabaseName("IX_MarketTrends_Segment_Period_Date");
    }
}
