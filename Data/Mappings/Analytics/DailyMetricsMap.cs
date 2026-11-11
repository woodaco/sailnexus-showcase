using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class DailyMetricsMap : IEntityTypeConfiguration<DailyMetrics>
{
    public void Configure(EntityTypeBuilder<DailyMetrics> builder)
    {
        // Table configuration
        builder.ToTable("DailyMetrics");

        // Primary key
        builder.HasKey(dm => dm.Id);
        builder.Property(dm => dm.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(dm => dm.Date)
            .IsRequired();

        // Decimal properties with precision
        builder.Property(dm => dm.AveragePrice).HasPrecision(18, 2);
        builder.Property(dm => dm.AverageLength).HasPrecision(8, 2);

        // Default values
        builder.Property(dm => dm.CreatedDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(dm => dm.UpdatedDate).HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(dm => dm.Date)
            .HasDatabaseName("IX_DailyMetrics_Date")
            .IsUnique();

        builder.HasIndex(dm => dm.CreatedDate)
            .HasDatabaseName("IX_DailyMetrics_CreatedDate");
    }
}
