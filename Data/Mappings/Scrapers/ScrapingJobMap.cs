using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class ScrapingJobMap : IEntityTypeConfiguration<ScrapingJob>
{
    public void Configure(EntityTypeBuilder<ScrapingJob> builder)
    {
        // Table configuration
        builder.ToTable("ScrapingJobs");

        // Primary key
        builder.HasKey(sj => sj.Id);
        builder.Property(sj => sj.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(sj => sj.Source)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(sj => sj.BaseUrl)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(sj => sj.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasDefaultValue(ScrapingJobStatus.Pending);

        // Date properties
        builder.Property(sj => sj.CreatedDate)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        // Optional string properties with lengths
        builder.Property(sj => sj.SearchParameters).HasMaxLength(1000);
        builder.Property(sj => sj.ErrorMessage).HasColumnType("nvarchar(max)");
        builder.Property(sj => sj.LogMessages).HasColumnType("nvarchar(max)");
        builder.Property(sj => sj.RunBy).HasMaxLength(100);
        builder.Property(sj => sj.RecurrencePattern).HasMaxLength(50);

        // Default values for integer properties
        builder.Property(sj => sj.TotalPages).HasDefaultValue(0);
        builder.Property(sj => sj.ProcessedPages).HasDefaultValue(0);
        builder.Property(sj => sj.NewListingsFound).HasDefaultValue(0);
        builder.Property(sj => sj.UpdatedListings).HasDefaultValue(0);
        builder.Property(sj => sj.RemovedListings).HasDefaultValue(0);
        builder.Property(sj => sj.ErrorCount).HasDefaultValue(0);
        builder.Property(sj => sj.MaxPages).HasDefaultValue(100);
        builder.Property(sj => sj.DelayBetweenRequests).HasDefaultValue(1000);
        builder.Property(sj => sj.RequestCount).HasDefaultValue(0);
        builder.Property(sj => sj.CacheHits).HasDefaultValue(0);
        builder.Property(sj => sj.CacheMisses).HasDefaultValue(0);
        builder.Property(sj => sj.BytesDownloaded).HasDefaultValue(0L);

        // Default values for boolean properties
        builder.Property(sj => sj.DownloadImages).HasDefaultValue(true);
        builder.Property(sj => sj.UpdateExistingListings).HasDefaultValue(true);
        builder.Property(sj => sj.IsRecurring).HasDefaultValue(false);

        // Ignore computed properties
        builder.Ignore(sj => sj.Duration);

        // Indexes for performance
        builder.HasIndex(sj => sj.Source)
            .HasDatabaseName("IX_ScrapingJobs_Source");

        builder.HasIndex(sj => sj.Status)
            .HasDatabaseName("IX_ScrapingJobs_Status");

        builder.HasIndex(sj => sj.CreatedDate)
            .HasDatabaseName("IX_ScrapingJobs_CreatedDate");

        builder.HasIndex(sj => sj.StartedDate)
            .HasDatabaseName("IX_ScrapingJobs_StartedDate");

        builder.HasIndex(sj => sj.CompletedDate)
            .HasDatabaseName("IX_ScrapingJobs_CompletedDate");

        builder.HasIndex(sj => sj.NextScheduledRun)
            .HasDatabaseName("IX_ScrapingJobs_NextScheduledRun");

        builder.HasIndex(sj => sj.IsRecurring)
            .HasDatabaseName("IX_ScrapingJobs_IsRecurring")
            .HasFilter("[IsRecurring] = 1");

        // Composite indexes for common queries
        builder.HasIndex(sj => new { sj.Status, sj.CreatedDate })
            .HasDatabaseName("IX_ScrapingJobs_Status_CreatedDate");

        builder.HasIndex(sj => new { sj.Source, sj.Status })
            .HasDatabaseName("IX_ScrapingJobs_Source_Status");

        builder.HasIndex(sj => new { sj.IsRecurring, sj.NextScheduledRun })
            .HasDatabaseName("IX_ScrapingJobs_Recurring_NextRun")
            .HasFilter("[IsRecurring] = 1");
    }
}
