using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class AlertPollingConfigurationMap : IEntityTypeConfiguration<AlertPollingConfiguration>
{
    public void Configure(EntityTypeBuilder<AlertPollingConfiguration> builder)
    {
        builder.ToTable("AlertPollingConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // Alert Check Intervals
        builder.Property(e => e.PriceAlertCheckIntervalMinutes).HasDefaultValue(5);
        builder.Property(e => e.UserAlertCheckIntervalMinutes).HasDefaultValue(5);
        builder.Property(e => e.SmartAlertCheckIntervalMinutes).HasDefaultValue(15);
        builder.Property(e => e.AlertTriggerCheckIntervalMinutes).HasDefaultValue(5);

        // Startup Delays
        builder.Property(e => e.PriceAlertStartupDelaySeconds).HasDefaultValue(30);
        builder.Property(e => e.UserAlertStartupDelaySeconds).HasDefaultValue(30);
        builder.Property(e => e.SmartAlertStartupDelaySeconds).HasDefaultValue(60);
        builder.Property(e => e.AlertTriggerStartupDelaySeconds).HasDefaultValue(10);

        // Notification Digest
        builder.Property(e => e.DigestBatchIntervalMinutes).HasDefaultValue(1);
        builder.Property(e => e.DigestStartupDelayMinutes).HasDefaultValue(1);
        builder.Property(e => e.DigestErrorRetryMinutes).HasDefaultValue(5);

        // Monitoring Intervals
        builder.Property(e => e.ScraperHealthCheckIntervalMinutes).HasDefaultValue(15);
        builder.Property(e => e.ScraperHealthErrorRetryMinutes).HasDefaultValue(5);
        builder.Property(e => e.HeartbeatCheckIntervalMinutes).HasDefaultValue(1);
        builder.Property(e => e.HeartbeatStaleThresholdMinutes).HasDefaultValue(5);
        builder.Property(e => e.HeartbeatStartupDelaySeconds).HasDefaultValue(30);
        builder.Property(e => e.HeartbeatWarningThresholdMinutes).HasDefaultValue(10);

        // Quality Monitoring
        builder.Property(e => e.QualityMonitoringIntervalMinutes).HasDefaultValue(30);
        builder.Property(e => e.QualityAlertCooldownMinutes).HasDefaultValue(5);
        builder.Property(e => e.QualityMonitoringMaxEventsInQueue).HasDefaultValue(1000);
        builder.Property(e => e.QualityMonitoringMaxPerCycle).HasDefaultValue(100);

        // Metrics Aggregation
        builder.Property(e => e.MetricsAggregationIntervalMinutes).HasDefaultValue(1);
        builder.Property(e => e.RateLimitStatsIntervalMinutes).HasDefaultValue(1);
        builder.Property(e => e.LogMetricsAggregationIntervalMinutes).HasDefaultValue(1);

        // Scraper Status Polling
        builder.Property(e => e.StatusPollingStartDelaySeconds).HasDefaultValue(30);
        builder.Property(e => e.StatusPollingIntervalSeconds).HasDefaultValue(10);

        // Audit Fields
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
