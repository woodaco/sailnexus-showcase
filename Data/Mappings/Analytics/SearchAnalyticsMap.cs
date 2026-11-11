using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class SearchAnalyticsMap : IEntityTypeConfiguration<SearchAnalytics>
{
    public void Configure(EntityTypeBuilder<SearchAnalytics> builder)
    {
        // Table configuration
        builder.ToTable("SearchAnalytics");

        // Primary key
        builder.HasKey(sa => sa.Id);
        builder.Property(sa => sa.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(sa => sa.SearchQuery)
            .IsRequired()
            .HasMaxLength(1000);

        // Optional string properties with lengths
        builder.Property(sa => sa.UserId).HasMaxLength(450);
        builder.Property(sa => sa.IpAddress).HasMaxLength(45);
        builder.Property(sa => sa.UserAgent).HasMaxLength(500);
        builder.Property(sa => sa.Source).HasMaxLength(100);

        // Decimal properties with precision
        builder.Property(sa => sa.ClickThroughRate).HasPrecision(5, 4);

        // JSON properties
        builder.Property(sa => sa.FiltersCriteria).HasColumnType("nvarchar(max)");

        // Default values
        builder.Property(sa => sa.SearchTimestamp).HasDefaultValueSql("GETUTCDATE()");

        // Foreign key relationships
        builder.HasOne(sa => sa.Session)
            .WithMany()
            .HasForeignKey(sa => sa.SessionId)
            .OnDelete(DeleteBehavior.SetNull);

        // Indexes for performance
        builder.HasIndex(sa => sa.UserId)
            .HasDatabaseName("IX_SearchAnalytics_UserId");

        builder.HasIndex(sa => sa.SearchTimestamp)
            .HasDatabaseName("IX_SearchAnalytics_SearchTimestamp");

        builder.HasIndex(sa => sa.SessionId)
            .HasDatabaseName("IX_SearchAnalytics_SessionId");

        builder.HasIndex(sa => sa.Source)
            .HasDatabaseName("IX_SearchAnalytics_Source");

        // Composite index for user analytics
        builder.HasIndex(sa => new { sa.UserId, sa.SearchTimestamp })
            .HasDatabaseName("IX_SearchAnalytics_User_Timestamp");
    }
}
