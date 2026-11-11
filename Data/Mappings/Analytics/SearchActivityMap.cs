using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class SearchActivityMap : IEntityTypeConfiguration<SearchActivity>
{
    public void Configure(EntityTypeBuilder<SearchActivity> builder)
    {
        // Table configuration
        builder.ToTable("SearchActivities");

        // Primary key
        builder.HasKey(sa => sa.Id);
        builder.Property(sa => sa.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(sa => sa.SearchQuery)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(sa => sa.SearchType)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("Basic");

        // Optional string properties with lengths
        builder.Property(sa => sa.UserId).HasMaxLength(450);
        builder.Property(sa => sa.UserAgent).HasMaxLength(500);
        builder.Property(sa => sa.IpAddress).HasMaxLength(45);

        // JSON properties
        builder.Property(sa => sa.SearchFilters).HasColumnType("nvarchar(max)");

        // Default values
        builder.Property(sa => sa.SearchDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(sa => sa.IsAuthenticated).HasDefaultValue(false);

        // Indexes for performance
        builder.HasIndex(sa => sa.UserId)
            .HasDatabaseName("IX_SearchActivities_UserId");

        builder.HasIndex(sa => sa.SearchDate)
            .HasDatabaseName("IX_SearchActivities_SearchDate");

        builder.HasIndex(sa => sa.SearchType)
            .HasDatabaseName("IX_SearchActivities_SearchType");

        builder.HasIndex(sa => sa.IsAuthenticated)
            .HasDatabaseName("IX_SearchActivities_IsAuthenticated");

        // Composite index for analytics
        builder.HasIndex(sa => new { sa.SearchDate, sa.SearchType })
            .HasDatabaseName("IX_SearchActivities_Date_Type");
    }
}
