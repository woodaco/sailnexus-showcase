using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class ScrapingBehaviorConfigurationMap : IEntityTypeConfiguration<ScrapingBehaviorConfiguration>
{
    public void Configure(EntityTypeBuilder<ScrapingBehaviorConfiguration> builder)
    {
        builder.ToTable("ScrapingBehaviorConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // Page Timeouts
        builder.Property(e => e.DefaultPageTimeoutMs).HasDefaultValue(60000);
        builder.Property(e => e.BoatDataPageTimeoutMs).HasDefaultValue(90000);
        builder.Property(e => e.DiscoveryPageTimeoutMs).HasDefaultValue(60000);
        builder.Property(e => e.ListingPageTimeoutMs).HasDefaultValue(45000);
        builder.Property(e => e.ShortPageTimeoutMs).HasDefaultValue(30000);

        // Request Delays
        builder.Property(e => e.MinRequestDelayMs).HasDefaultValue(1000);
        builder.Property(e => e.MaxRequestDelayMs).HasDefaultValue(3000);
        builder.Property(e => e.PageNavigationDelayMs).HasDefaultValue(2000);
        builder.Property(e => e.ShortDelayMs).HasDefaultValue(500);
        builder.Property(e => e.DiscoveryDelayMs).HasDefaultValue(1500);

        // Template Generation
        builder.Property(e => e.TemplateMaxPages).HasDefaultValue(50);
        builder.Property(e => e.TemplateMinDelayMs).HasDefaultValue(3000);
        builder.Property(e => e.TemplateMaxDelayMs).HasDefaultValue(6000);
        builder.Property(e => e.SessionRotationInterval).HasDefaultValue(25);

        // Performance Defaults
        builder.Property(e => e.DefaultRequestsPerMinute).HasDefaultValue(30);
        builder.Property(e => e.DefaultItemsPerMinute).HasDefaultValue(30);
        builder.Property(e => e.DefaultScrapeTimeSeconds).HasDefaultValue(30);

        // Data Validation
        builder.Property(e => e.MinValidYear).HasDefaultValue(1950);
        builder.Property(e => e.MaxValidLength).HasDefaultValue(200);
        builder.Property(e => e.QualityFlagMissingFieldCount).HasDefaultValue(5);
        builder.Property(e => e.QualityFlagMinScore).HasDefaultValue(70);

        // Image Handling
        builder.Property(e => e.MaxConcurrentImageDownloads).HasDefaultValue(5);
        builder.Property(e => e.MaxImageSizeBytes).HasDefaultValue(10485760L);

        // Audit Fields
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
