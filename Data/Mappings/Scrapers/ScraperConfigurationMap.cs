using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;
using System.Text.Json;

namespace SailNexus.Data.Mappings.Scrapers;

public class ScraperConfigurationMap : IEntityTypeConfiguration<ScraperConfiguration>
{
    // JSON options that match the DTOs with snake_case property names and enum converters
    // ResilientExtractionModeConverter MUST come before JsonStringEnumConverter to handle ExtractionMode
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new ResilientExtractionModeConverter(),  // Handle ExtractionMode with fallback to Llm
            new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)
        }
    };

    public void Configure(EntityTypeBuilder<ScraperConfiguration> builder)
    {
        builder.ToTable("ScraperConfigurations");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.Name)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.Description)
               .IsRequired()
               .HasMaxLength(500);

        builder.Property(x => x.TargetUrl)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(x => x.IsActive)
               .HasDefaultValue(true);

        builder.Property(x => x.ScheduleCron)
               .HasMaxLength(100);

        builder.Property(x => x.IntervalMinutes)
               .HasDefaultValue(60);

        builder.Property(x => x.LastRun);

        builder.Property(x => x.NextRun);

        builder.Property(x => x.Status)
               .IsRequired()
               .HasConversion<string>()
               .HasDefaultValue(ScraperStatus.Idle);

        builder.Property(x => x.LastError)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.SuccessfulRuns)
               .HasDefaultValue(0);

        builder.Property(x => x.FailedRuns)
               .HasDefaultValue(0);

        builder.Property(x => x.TotalItemsScraped)
               .HasDefaultValue(0);

        // Strongly-typed Crawl4AI configuration as JSON with proper snake_case serialization
        builder.Property(x => x.BrowserConfig)
               .HasConversion(
                   v => JsonSerializer.Serialize(v, JsonOptions),
                   v => JsonSerializer.Deserialize<BrowserConfig>(v, JsonOptions))
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.Config)
               .HasConversion(
                   v => JsonSerializer.Serialize(v, JsonOptions),
                   v => JsonSerializer.Deserialize<CrawlerRunConfig>(v, JsonOptions))
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.DiscoveryConfig)
               .HasConversion(
                   v => JsonSerializer.Serialize(v, JsonOptions),
                   v => JsonSerializer.Deserialize<DiscoveryConfig>(v, JsonOptions))
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.DomainConfig)
               .HasConversion(
                   v => JsonSerializer.Serialize(v, JsonOptions),
                   v => JsonSerializer.Deserialize<DomainConfig>(v, JsonOptions))
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ExtractionConfig)
               .HasConversion(
                   v => JsonSerializer.Serialize(v, JsonOptions),
                   v => JsonSerializer.Deserialize<ExtractionConfig>(v, JsonOptions))
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.IntelligentScrapingEnabled)
               .HasDefaultValue(true);

        builder.Property(x => x.DataType)
               .IsRequired()
               .HasMaxLength(50)
               .HasDefaultValue("intelligent_dual");

        builder.Property(x => x.AutoCreateBoatModels)
               .HasDefaultValue(true);

        builder.Property(x => x.ScraperTemplateId);

        builder.Property(x => x.TimeZone)
               .HasMaxLength(100);

        builder.Property(x => x.CreatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
               .IsRequired()
               .HasMaxLength(450);

        builder.Property(x => x.UpdatedBy)
               .HasMaxLength(450);

        builder.Property(x => x.LlmGeneratedTemplateId);

        builder.Property(x => x.BoatSpecsEnabled)
               .HasDefaultValue(false);

        builder.Property(x => x.SpecsTargetSites)
               .HasMaxLength(2000);

        builder.Property(x => x.BoatSpecsSchema)
               .HasConversion(
                   v => JsonSerializer.Serialize(v, JsonOptions),
                   v => JsonSerializer.Deserialize<BoatListingSchema>(v, JsonOptions))
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.BoatSpecsDataType)
               .HasMaxLength(100);

        // Indexes
        builder.HasIndex(x => x.Name)
               .IsUnique()
               .HasDatabaseName("IX_ScraperConfigurations_Name");

        builder.HasIndex(x => x.IsActive)
               .HasDatabaseName("IX_ScraperConfigurations_IsActive");

        builder.HasIndex(x => x.Status)
               .HasDatabaseName("IX_ScraperConfigurations_Status");

        builder.HasIndex(x => x.NextRun)
               .HasDatabaseName("IX_ScraperConfigurations_NextRun");

        builder.HasIndex(x => x.CreatedAt)
               .HasDatabaseName("IX_ScraperConfigurations_CreatedAt");

        builder.HasIndex(x => x.ScraperTemplateId)
               .HasDatabaseName("IX_ScraperConfigurations_ScraperTemplateId");

        builder.HasIndex(x => x.LlmGeneratedTemplateId)
               .HasDatabaseName("IX_ScraperConfigurations_LlmGeneratedTemplateId");

        // Foreign key relationships
        builder.HasOne(x => x.ScraperTemplate)
               .WithMany(x => x.CreatedScrapers)
               .HasForeignKey(x => x.ScraperTemplateId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.LlmGeneratedTemplate)
               .WithMany(x => x.CreatedScrapers)
               .HasForeignKey(x => x.LlmGeneratedTemplateId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(x => x.ScraperRuns)
               .WithOne(x => x.ScraperConfiguration)
               .HasForeignKey(x => x.ScraperConfigurationId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
