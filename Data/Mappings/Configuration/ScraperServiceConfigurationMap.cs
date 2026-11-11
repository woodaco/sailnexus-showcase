using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class ScraperServiceConfigurationMap : IEntityTypeConfiguration<ScraperServiceConfiguration>
{
    public void Configure(EntityTypeBuilder<ScraperServiceConfiguration> builder)
    {
        builder.ToTable("ScraperServiceConfigurations");

        builder.HasKey(x => x.Id);

        // Service Connection Settings
        builder.Property(x => x.PythonServiceUrl)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("http://127.0.0.1:8001");

        builder.Property(x => x.PythonServicePort)
            .IsRequired()
            .HasDefaultValue(8001);

        // Request Handling Settings
        builder.Property(x => x.DelayBetweenRequests)
            .IsRequired()
            .HasDefaultValue(2000);

        builder.Property(x => x.RequestTimeout)
            .IsRequired()
            .HasDefaultValue(30000);

        builder.Property(x => x.RetryAttempts)
            .IsRequired()
            .HasDefaultValue(3);

        // Scraping Limits
        builder.Property(x => x.MaxPagesPerScraper)
            .IsRequired()
            .HasDefaultValue(50);

        builder.Property(x => x.MaxDepth)
            .IsRequired()
            .HasDefaultValue(3);

        builder.Property(x => x.MaxListingsToProcess)
            .IsRequired()
            .HasDefaultValue(200);

        // Content Filtering Thresholds
        builder.Property(x => x.ScoreThreshold)
            .IsRequired()
            .HasDefaultValue(0.3f);

        builder.Property(x => x.RelevanceThreshold)
            .IsRequired()
            .HasDefaultValue(0.4f);

        // Browser Behavior Settings
        builder.Property(x => x.SimulateUser)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.Headless)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.RespectRobotsTxt)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.EnableSessionPersistence)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.UserAgent)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");

        // Proxy Configuration
        builder.Property(x => x.EnableProxies)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.ProxyProvider)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue("iproyal");

        builder.Property(x => x.ProxyEndpoint)
            .IsRequired()
            .HasMaxLength(200)
            .HasDefaultValue("rotating-residential.iproyal.com:32101");

        // Audit Fields
        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();
    }
}
