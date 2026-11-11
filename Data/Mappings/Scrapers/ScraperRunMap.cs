using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class ScraperRunMap : IEntityTypeConfiguration<ScraperRun>
{
    public void Configure(EntityTypeBuilder<ScraperRun> builder)
    {
        builder.ToTable("ScraperRuns");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.ScraperConfigurationId)
               .IsRequired();

        builder.Property(x => x.StartTime)
               .IsRequired();

        builder.Property(x => x.EndTime);

        builder.Property(x => x.LastHeartbeat);

        builder.Property(x => x.Status)
               .IsRequired()
               .HasConversion<string>()
               .HasDefaultValue(ScraperRunStatus.Running);

        builder.Property(x => x.ItemsFound)
               .HasDefaultValue(0);

        builder.Property(x => x.ItemsProcessed)
               .HasDefaultValue(0);

        builder.Property(x => x.ItemsAdded)
               .HasDefaultValue(0);

        builder.Property(x => x.ItemsUpdated)
               .HasDefaultValue(0);

        builder.Property(x => x.ItemsSkipped)
               .HasDefaultValue(0);

        builder.Property(x => x.ItemsErrored)
               .HasDefaultValue(0);

        builder.Property(x => x.ErrorMessage)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.StackTrace)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.HttpRequests)
               .HasDefaultValue(0);

        builder.Property(x => x.HttpErrors)
               .HasDefaultValue(0);

        builder.Property(x => x.BytesDownloaded)
               .HasDefaultValue(0);

        builder.Property(x => x.AverageResponseTime)
               .HasDefaultValue(0);

        builder.Property(x => x.LogOutput)
               .HasColumnType("nvarchar(max)");

        // Frontier metrics — nullable; populated at completion by the Python
        // scraper's orchestrator. Null on runs that predate the frontier rewrite.
        builder.Property(x => x.FrontierUrlsScored);

        builder.Property(x => x.FrontierLlmCallsUsed);

        builder.Property(x => x.FrontierPatternCacheHitRate)
               .HasPrecision(8, 4);

        // Configure collection of strings for errors using JSON serialization
        // Note: JSON format is required for compatibility with EF Core 9's InMemory provider,
        // which auto-detects primitive collections and conflicts with semicolon-delimited converters.
        builder.Property(x => x.Errors)
               .HasConversion(
                   v => JsonSerializer.Serialize(v ?? new List<string>(), (JsonSerializerOptions?)null),
                   v => !string.IsNullOrEmpty(v)
                       ? JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>()
                       : new List<string>())
               .HasColumnType("nvarchar(max)")
               .Metadata.SetValueComparer(new ValueComparer<List<string>>(
                   (c1, c2) => (c1 == null && c2 == null) || (c1 != null && c2 != null && c1.SequenceEqual(c2)),
                   c => c == null ? 0 : c.Aggregate(0, (a, v) => HashCode.Combine(a, v == null ? 0 : v.GetHashCode())),
                   c => c == null ? new List<string>() : c.ToList()));

        // Computed column for StatusString (read-only)
        // StatusString is a computed property in C# code (NotMapped)
        // No database mapping needed as it's calculated from Status

        // Indexes
        builder.HasIndex(x => x.ScraperConfigurationId)
               .HasDatabaseName("IX_ScraperRuns_ScraperConfigurationId");

        builder.HasIndex(x => x.StartTime)
               .HasDatabaseName("IX_ScraperRuns_StartTime");

        builder.HasIndex(x => x.Status)
               .HasDatabaseName("IX_ScraperRuns_Status");

        builder.HasIndex(x => new { x.ScraperConfigurationId, x.StartTime })
               .HasDatabaseName("IX_ScraperRuns_ConfigId_StartTime");

        // Composite index for querying by status and start time (useful for monitoring dashboards)
        builder.HasIndex(x => new { x.ScraperConfigurationId, x.Status, x.StartTime })
               .HasDatabaseName("IX_ScraperRuns_Config_Status_StartTime");

        // Relationship configured in ScraperConfigurationMap
    }
}
