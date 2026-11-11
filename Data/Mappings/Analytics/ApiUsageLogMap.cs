using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class ApiUsageLogMap : IEntityTypeConfiguration<ApiUsageLog>
{
    public void Configure(EntityTypeBuilder<ApiUsageLog> builder)
    {
        // Table configuration
        builder.ToTable("ApiUsageLogs");

        // Primary key
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(a => a.UserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(a => a.Endpoint)
            .IsRequired()
            .HasMaxLength(500);

        // String properties with max lengths
        builder.Property(a => a.RequestMethod)
            .HasMaxLength(10);

        builder.Property(a => a.ClientIpAddress)
            .HasMaxLength(45);

        builder.Property(a => a.UserAgent)
            .HasMaxLength(500);

        // Default values
        builder.Property(a => a.Timestamp)
            .HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(a => a.UserId)
            .HasDatabaseName("IX_ApiUsageLogs_UserId");

        builder.HasIndex(a => a.Endpoint)
            .HasDatabaseName("IX_ApiUsageLogs_Endpoint");

        builder.HasIndex(a => a.Timestamp)
            .HasDatabaseName("IX_ApiUsageLogs_Timestamp");

        // Composite index for quota lookups (user + time range)
        builder.HasIndex(a => new { a.UserId, a.Timestamp })
            .HasDatabaseName("IX_ApiUsageLogs_UserId_Timestamp");

        // Composite index for endpoint analytics
        builder.HasIndex(a => new { a.Endpoint, a.Timestamp })
            .HasDatabaseName("IX_ApiUsageLogs_Endpoint_Timestamp");

        // Composite index for user endpoint usage tracking
        builder.HasIndex(a => new { a.UserId, a.Endpoint, a.Timestamp })
            .HasDatabaseName("IX_ApiUsageLogs_UserId_Endpoint_Timestamp");
    }
}
