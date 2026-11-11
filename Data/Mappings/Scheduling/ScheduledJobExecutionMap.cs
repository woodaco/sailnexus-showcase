using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scheduling;

namespace SailNexus.Data.Mappings.Scheduling;

public class ScheduledJobExecutionMap : IEntityTypeConfiguration<ScheduledJobExecution>
{
    public void Configure(EntityTypeBuilder<ScheduledJobExecution> builder)
    {
        builder.ToTable("ScheduledJobExecutions");

        builder.HasKey(x => x.Id);

        // Basic properties
        builder.Property(x => x.ScheduledJobId).IsRequired();
        builder.Property(x => x.StartedAt).IsRequired();
        builder.Property(x => x.CompletedAt);
        builder.Property(x => x.Status).IsRequired().HasConversion<int>();
        builder.Property(x => x.Result).HasMaxLength(1000);
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);
        builder.Property(x => x.LogFilePath).HasMaxLength(500);

        // Performance metrics
        builder.Property(x => x.DurationSeconds).HasPrecision(10, 3);
        builder.Property(x => x.CpuUsagePercent).HasPrecision(5, 2);
        builder.Property(x => x.MemoryUsageMB).HasPrecision(10, 2);
        builder.Property(x => x.NetworkUsageKB).HasPrecision(10, 2);

        // Scraper-specific metrics
        builder.Property(x => x.RecordsProcessed);
        builder.Property(x => x.RecordsCreated);
        builder.Property(x => x.RecordsUpdated);
        builder.Property(x => x.RecordsSkipped);
        builder.Property(x => x.ErrorsEncountered);

        // Quality metrics
        builder.Property(x => x.DataQualityScore).HasPrecision(5, 4);
        builder.Property(x => x.CompletionPercentage).HasPrecision(5, 2);

        // Additional metadata
        builder.Property(x => x.AdditionalMetrics).HasMaxLength(1000);
        builder.Property(x => x.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // Relationships
        builder.HasOne(x => x.ScheduledJob)
            .WithMany(x => x.Executions)
            .HasForeignKey(x => x.ScheduledJobId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes
        builder.HasIndex(x => x.ScheduledJobId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.StartedAt);
        builder.HasIndex(x => x.CompletedAt);
        builder.HasIndex(x => new { x.ScheduledJobId, x.Status });
        builder.HasIndex(x => new { x.Status, x.StartedAt });
    }
}
