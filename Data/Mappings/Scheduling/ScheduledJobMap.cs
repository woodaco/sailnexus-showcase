using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scheduling;

namespace SailNexus.Data.Mappings.Scheduling;

public class ScheduledJobMap : IEntityTypeConfiguration<ScheduledJob>
{
    public void Configure(EntityTypeBuilder<ScheduledJob> builder)
    {
        builder.ToTable("ScheduledJobs");

        builder.HasKey(x => x.Id);

        // Basic properties
        // ScraperConfigurationId is nullable - system jobs don't have an associated scraper
        builder.Property(x => x.ScraperConfigurationId).IsRequired(false);
        builder.Property(x => x.StartTime).IsRequired();
        builder.Property(x => x.EndTime).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<int>();
        builder.Property(x => x.Priority).IsRequired().HasConversion<int>();
        builder.Property(x => x.Description).HasMaxLength(1000);

        // Enhanced scheduling properties
        builder.Property(x => x.RecurrenceType).HasConversion<int>();
        builder.Property(x => x.CronExpression).HasMaxLength(100);
        builder.Property(x => x.ScheduledTime);
        builder.Property(x => x.StartedTime);
        builder.Property(x => x.CompletedTime);

        // Retry and performance properties
        builder.Property(x => x.RetryCount).HasDefaultValue(0);
        builder.Property(x => x.MaxRetries).HasDefaultValue(3);
        builder.Property(x => x.RetryDelayMinutes).HasDefaultValue(5);
        builder.Property(x => x.SuccessCount).HasDefaultValue(0);
        builder.Property(x => x.FailureCount).HasDefaultValue(0);

        // Performance metrics
        builder.Property(x => x.DataQualityScore).HasPrecision(5, 4);
        builder.Property(x => x.PerformanceScore).HasPrecision(5, 4);
        builder.Property(x => x.ReliabilityScore).HasPrecision(5, 4);

        // Configuration and customization
        builder.Property(x => x.ConfigurationOverrides).HasMaxLength(1000);
        builder.Property(x => x.Tags).HasMaxLength(500);
        builder.Property(x => x.TimeoutMinutes).HasDefaultValue(60);
        builder.Property(x => x.AllowConcurrentExecution).HasDefaultValue(false);
        builder.Property(x => x.SendNotificationOnFailure).HasDefaultValue(true);
        builder.Property(x => x.SendNotificationOnSuccess).HasDefaultValue(false);

        // Dependency management
        builder.Property(x => x.DependsOnJobIds).HasMaxLength(1000);
        builder.Property(x => x.PrerequisiteConditions).HasMaxLength(1000);

        // Resource management
        builder.Property(x => x.ResourceWeight).HasDefaultValue(1);
        builder.Property(x => x.ResourceTags).HasMaxLength(200);

        // Audit trail
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.UpdatedAt);
        builder.Property(x => x.CreatedBy).IsRequired();
        builder.Property(x => x.UpdatedBy);
        builder.Property(x => x.LastErrorMessage).HasMaxLength(1000);

        // Archive properties
        builder.Property(x => x.IsArchived).HasDefaultValue(false);

        // Relationships
        builder.HasOne(x => x.ScraperConfiguration)
            .WithMany()
            .HasForeignKey(x => x.ScraperConfigurationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Executions)
            .WithOne(x => x.ScheduledJob)
            .HasForeignKey(x => x.ScheduledJobId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.PrimaryConflicts)
            .WithOne(x => x.PrimaryJob)
            .HasForeignKey(x => x.PrimaryJobId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.SecondaryConflicts)
            .WithOne(x => x.ConflictingJob)
            .HasForeignKey(x => x.ConflictingJobId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.ScheduledTime);
        builder.HasIndex(x => x.CreatedBy);
        builder.HasIndex(x => x.ScraperConfigurationId);
        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => new { x.Status, x.ScheduledTime });
        builder.HasIndex(x => new { x.CreatedBy, x.Status });
    }
}
