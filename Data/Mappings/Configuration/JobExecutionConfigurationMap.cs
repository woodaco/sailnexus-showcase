using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class JobExecutionConfigurationMap : IEntityTypeConfiguration<JobExecutionConfiguration>
{
    public void Configure(EntityTypeBuilder<JobExecutionConfiguration> builder)
    {
        builder.ToTable("JobExecutionConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // Stale Job Detection
        builder.Property(e => e.MaxRunningExecutionMinutes).HasDefaultValue(15);
        builder.Property(e => e.StaleRunCleanupThresholdMinutes).HasDefaultValue(5);
        builder.Property(e => e.StaleEnrichmentJobThresholdMinutes).HasDefaultValue(30);
        builder.Property(e => e.ForceCleanupThresholdHours).HasDefaultValue(1);

        // Batch Processing
        builder.Property(e => e.AiAnalysisBatchSize).HasDefaultValue(50);
        builder.Property(e => e.BatchProcessingDelaySeconds).HasDefaultValue(5);
        builder.Property(e => e.DelayBetweenEnrichmentJobsSeconds).HasDefaultValue(30);
        builder.Property(e => e.LogIntegrityBatchSize).HasDefaultValue(1000);
        builder.Property(e => e.DatabaseCommandTimeoutSeconds).HasDefaultValue(300);

        // Service Readiness
        builder.Property(e => e.PythonScraperReadyTimeoutMinutes).HasDefaultValue(5);
        builder.Property(e => e.LlmServiceReadyTimeoutMinutes).HasDefaultValue(5);

        // Retry Settings
        builder.Property(e => e.MaxRetryAttempts).HasDefaultValue(3);
        builder.Property(e => e.MaxRetryDelayMs).HasDefaultValue(30000);

        // Audit Fields
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
