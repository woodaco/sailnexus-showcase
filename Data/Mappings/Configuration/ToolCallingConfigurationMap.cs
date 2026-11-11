using SailNexus.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity Framework mapping configuration for ToolCallingConfiguration
/// </summary>
public class ToolCallingConfigurationMap : IEntityTypeConfiguration<ToolCallingConfiguration>
{
    public void Configure(EntityTypeBuilder<ToolCallingConfiguration> builder)
    {
        builder.ToTable("ToolCallingConfigurations");
        builder.HasKey(x => x.Id);

        // Global Settings
        builder.Property(x => x.IsEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.MaxIterations)
            .IsRequired()
            .HasDefaultValue(5);

        builder.Property(x => x.MaxToolCallsPerIteration)
            .IsRequired()
            .HasDefaultValue(5);

        builder.Property(x => x.MaxToolResultLength)
            .IsRequired()
            .HasDefaultValue(8000);

        builder.Property(x => x.VisionMaxTokens)
            .IsRequired()
            .HasDefaultValue(1024);

        builder.Property(x => x.ToolTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(30);

        builder.Property(x => x.RateLimitDelayMs)
            .IsRequired()
            .HasDefaultValue(1000);

        builder.Property(x => x.MaxResultsPerTool)
            .IsRequired()
            .HasDefaultValue(5);

        // Individual Tool Enable/Disable
        builder.Property(x => x.WebSearchEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.ForumsSearchEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.ReviewsSearchEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.ManufacturerSearchEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.HistorySearchEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.MarketDataSearchEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        // Configurable Sources
        builder.Property(x => x.ForumDomains)
            .IsRequired()
            .HasMaxLength(1000)
            .HasDefaultValue("cruisersforum.com,sailnet.com,sailinganarchy.com,goodoldboat.com");

        builder.Property(x => x.ForumSourcesJson)
            .HasMaxLength(4000);

        builder.Property(x => x.PublicationDomains)
            .IsRequired()
            .HasMaxLength(1000)
            .HasDefaultValue("practical-sailor.com,sailmagazine.com,cruisingworld.com,yachtingworld.com,goodoldboat.com,sailingtoday.co.uk");

        builder.Property(x => x.PublicationSourcesJson)
            .HasMaxLength(4000);

        builder.Property(x => x.MarketDomains)
            .IsRequired()
            .HasMaxLength(1000)
            .HasDefaultValue("yachtworld.com,boats.com,sailboatlistings.com,boattrader.com");

        // Search Engine
        builder.Property(x => x.SearxngBaseUrl)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue(SearxngDefaults.PlaceholderBaseUrl);

        // Search Behavior
        builder.Property(x => x.UserAgent)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");

        builder.Property(x => x.FetchPageContent)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.MaxPageContentLength)
            .IsRequired()
            .HasDefaultValue(5000);

        // Model Settings
        builder.Property(x => x.ToolCallingModelPatterns)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("llama3,mistral,mixtral,qwen2,qwen3,command-r,firefunction,granite,hermes");

        builder.Property(x => x.RequireCompatibleModel)
            .IsRequired()
            .HasDefaultValue(true);

        // Logging
        builder.Property(x => x.DetailedLoggingEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.LogToolArguments)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.LogToolResults)
            .IsRequired()
            .HasDefaultValue(false);

        // Timestamps
        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(100);
    }
}
