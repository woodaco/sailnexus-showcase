using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scheduling;

namespace SailNexus.Data.Mappings.Scheduling;

public class ScheduleAnalyticsMap : IEntityTypeConfiguration<ScheduleAnalytics>
{
    public void Configure(EntityTypeBuilder<ScheduleAnalytics> builder)
    {
        builder.ToTable("ScheduleAnalytics");

        builder.HasKey(x => x.Id);

        // Basic properties
        builder.Property(x => x.AnalysisDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.PeriodStartDate).IsRequired();
        builder.Property(x => x.PeriodEndDate).IsRequired();

        // Job execution metrics
        builder.Property(x => x.TotalJobsScheduled);
        builder.Property(x => x.TotalJobsExecuted);
        builder.Property(x => x.TotalJobsCompleted);
        builder.Property(x => x.TotalJobsFailed);
        builder.Property(x => x.TotalJobsCancelled);
        builder.Property(x => x.OverallSuccessRate).HasPrecision(5, 2);
        builder.Property(x => x.AverageExecutionTimeMinutes).HasPrecision(8, 2);
        builder.Property(x => x.MedianExecutionTimeMinutes).HasPrecision(8, 2);

        // Resource utilization metrics
        builder.Property(x => x.AverageCpuUtilization).HasPrecision(5, 2);
        builder.Property(x => x.PeakCpuUtilization).HasPrecision(5, 2);
        builder.Property(x => x.AverageMemoryUtilizationMB).HasPrecision(10, 2);
        builder.Property(x => x.PeakMemoryUtilizationMB).HasPrecision(10, 2);
        builder.Property(x => x.AverageNetworkUtilizationKB).HasPrecision(10, 2);
        builder.Property(x => x.PeakNetworkUtilizationKB).HasPrecision(10, 2);

        // Scheduling efficiency metrics
        builder.Property(x => x.TotalConflictsDetected);
        builder.Property(x => x.TotalConflictsResolved);
        builder.Property(x => x.ConflictResolutionRate).HasPrecision(5, 2);
        builder.Property(x => x.ScheduleUtilizationRate).HasPrecision(5, 2);
        builder.Property(x => x.LoadBalancingScore).HasPrecision(5, 2);

        // Performance trends
        builder.Property(x => x.PerformanceTrendScore).HasPrecision(5, 2);
        builder.Property(x => x.ReliabilityScore).HasPrecision(5, 2);
        builder.Property(x => x.EfficiencyScore).HasPrecision(5, 2);

        // Quality metrics
        builder.Property(x => x.AverageDataQualityScore).HasPrecision(5, 4);
        builder.Property(x => x.TotalRecordsProcessed);
        builder.Property(x => x.TotalRecordsCreated);
        builder.Property(x => x.TotalRecordsUpdated);
        builder.Property(x => x.TotalRecordsSkipped);
        builder.Property(x => x.TotalErrorsEncountered);

        // Cost analysis
        builder.Property(x => x.EstimatedResourceCostUSD).HasPrecision(12, 2);
        builder.Property(x => x.CostPerCompletedJob).HasPrecision(8, 2);
        builder.Property(x => x.CostEfficiencyScore).HasPrecision(5, 2);

        // Optimization opportunities
        builder.Property(x => x.OptimizationOpportunities).HasMaxLength(2000);
        builder.Property(x => x.PerformanceBottlenecks).HasMaxLength(1000);
        builder.Property(x => x.RecommendedActions).HasMaxLength(1000);

        // Health status
        builder.Property(x => x.OverallHealthStatus).HasConversion<int>();
        builder.Property(x => x.HealthStatusReason).HasMaxLength(500);

        // Detailed breakdowns (JSON objects)
        builder.Property(x => x.HourlyDistribution).HasMaxLength(2000);
        builder.Property(x => x.DailyDistribution).HasMaxLength(2000);
        builder.Property(x => x.ScraperPerformance).HasMaxLength(2000);
        builder.Property(x => x.PriorityDistribution).HasMaxLength(2000);

        // Predictive insights
        builder.Property(x => x.CapacityForecast).HasMaxLength(1000);
        builder.Property(x => x.FailurePredictions).HasMaxLength(1000);
        builder.Property(x => x.OptimalSchedulingSuggestions).HasMaxLength(1000);

        // Indexes
        builder.HasIndex(x => x.AnalysisDate);
        builder.HasIndex(x => x.PeriodStartDate);
        builder.HasIndex(x => x.PeriodEndDate);
        builder.HasIndex(x => x.OverallHealthStatus);
        builder.HasIndex(x => new { x.PeriodStartDate, x.PeriodEndDate });
    }
}
