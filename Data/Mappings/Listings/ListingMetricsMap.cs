using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class ListingMetricsMap : IEntityTypeConfiguration<ListingMetrics>
{
    public void Configure(EntityTypeBuilder<ListingMetrics> builder)
    {
        // Table configuration
        builder.ToTable("ListingMetrics");

        // Primary key
        builder.HasKey(lm => lm.Id);
        builder.Property(lm => lm.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(lm => lm.BoatListingId)
            .IsRequired();

        // Decimal properties with precision
        builder.Property(lm => lm.ConversionScore).HasPrecision(5, 2);
        builder.Property(lm => lm.EngagementScore).HasPrecision(5, 2);

        // Default values
        builder.Property(lm => lm.ViewCount).HasDefaultValue(0);
        builder.Property(lm => lm.FavoriteCount).HasDefaultValue(0);
        builder.Property(lm => lm.ShareCount).HasDefaultValue(0);
        builder.Property(lm => lm.ContactBrokerCount).HasDefaultValue(0);
        builder.Property(lm => lm.ImageViewCount).HasDefaultValue(0);
        builder.Property(lm => lm.ComparisonCount).HasDefaultValue(0);
        builder.Property(lm => lm.WeeklyViews).HasDefaultValue(0);
        builder.Property(lm => lm.MonthlyViews).HasDefaultValue(0);
        builder.Property(lm => lm.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(lm => lm.LastUpdatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Foreign key relationships
        builder.HasOne(lm => lm.BoatListing)
            .WithMany()
            .HasForeignKey(lm => lm.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(lm => lm.BoatListingId)
            .HasDatabaseName("IX_ListingMetrics_BoatListingId")
            .IsUnique();

        builder.HasIndex(lm => lm.ViewCount)
            .HasDatabaseName("IX_ListingMetrics_ViewCount");

        builder.HasIndex(lm => lm.FavoriteCount)
            .HasDatabaseName("IX_ListingMetrics_FavoriteCount");

        builder.HasIndex(lm => lm.LastViewedAt)
            .HasDatabaseName("IX_ListingMetrics_LastViewedAt");

        builder.HasIndex(lm => lm.EngagementScore)
            .HasDatabaseName("IX_ListingMetrics_EngagementScore");

        builder.HasIndex(lm => lm.ConversionScore)
            .HasDatabaseName("IX_ListingMetrics_ConversionScore");

        // Composite indexes for analytics
        builder.HasIndex(lm => new { lm.ViewCount, lm.FavoriteCount })
            .HasDatabaseName("IX_ListingMetrics_Views_Favorites");
    }
}
