using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Scheduling;

public class ScheduleAnalytics
{
    public int Id { get; set; }

    [Required]
    public DateTime PeriodEnd { get; set; }

    [Required]
    public DateTime PeriodStart { get; set; }

    [Required]
    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;

    [Required]
    public DateTime PeriodStartDate { get; set; }

    [Required]
    public DateTime PeriodEndDate { get; set; }

    // Additional required properties
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int TotalJobs { get; set; }
    public int CompletedJobs { get; set; }
    public int FailedJobs { get; set; }
    public int RunningJobs { get; set; }
    public int PendingJobs { get; set; }
    public double SuccessRate { get; set; }
    public TimeSpan AverageExecutionTime { get; set; }
    public TimeSpan TotalExecutionTime { get; set; }
    public double TotalExecutionTimeMinutes { get; set; }
    public int ConflictCount { get; set; }
    public int ResolvedConflictCount { get; set; }
    public double ResourceUtilization { get; set; }

    // Job execution metrics
    public int TotalJobsScheduled { get; set; }

    public int TotalJobsExecuted { get; set; }

    public int TotalJobsCompleted { get; set; }

    public int TotalJobsFailed { get; set; }

    public int TotalJobsCancelled { get; set; }

    public double OverallSuccessRate { get; set; }

    public double AverageExecutionTimeMinutes { get; set; }

    public double MedianExecutionTimeMinutes { get; set; }

    // Resource utilization metrics
    public double AverageCpuUtilization { get; set; }

    public double PeakCpuUtilization { get; set; }

    public double AverageMemoryUtilizationMB { get; set; }

    public double PeakMemoryUtilizationMB { get; set; }

    public double AverageNetworkUtilizationKB { get; set; }

    public double PeakNetworkUtilizationKB { get; set; }

    // Scheduling efficiency metrics
    public int TotalConflictsDetected { get; set; }

    public int TotalConflictsResolved { get; set; }

    public double ConflictResolutionRate { get; set; }

    public double ScheduleUtilizationRate { get; set; } // Percentage of available time slots used

    public double LoadBalancingScore { get; set; } // How evenly distributed the load is

    // Performance trends
    public double PerformanceTrendScore { get; set; } // Positive = improving, negative = declining

    public double ReliabilityScore { get; set; } // Based on success rates and consistency

    public double EfficiencyScore { get; set; } // Based on resource utilization and execution times

    // Quality metrics
    public double AverageDataQualityScore { get; set; }

    public int TotalRecordsProcessed { get; set; }

    public int TotalRecordsCreated { get; set; }

    public int TotalRecordsUpdated { get; set; }

    public int TotalRecordsSkipped { get; set; }

    public int TotalErrorsEncountered { get; set; }

    // Cost analysis
    public double EstimatedResourceCostUSD { get; set; }

    public double CostPerCompletedJob { get; set; }

    public double CostEfficiencyScore { get; set; }

    // Optimization opportunities
    [StringLength(2000)]
    public string? OptimizationOpportunities { get; set; } // JSON array of optimization suggestions

    [StringLength(1000)]
    public string? PerformanceBottlenecks { get; set; } // JSON array of identified bottlenecks

    [StringLength(1000)]
    public string? RecommendedActions { get; set; } // JSON array of recommended actions

    // Health status
    public ScheduleHealthStatus OverallHealthStatus { get; set; }

    [StringLength(500)]
    public string? HealthStatusReason { get; set; }

    // Detailed breakdowns (JSON objects)
    [StringLength(2000)]
    public string? HourlyDistribution { get; set; } // Job execution by hour

    [StringLength(2000)]
    public string? DailyDistribution { get; set; } // Job execution by day

    [StringLength(2000)]
    public string? ScraperPerformance { get; set; } // Performance by scraper type

    [StringLength(2000)]
    public string? PriorityDistribution { get; set; } // Job distribution by priority

    // Predictive insights
    [StringLength(1000)]
    public string? CapacityForecast { get; set; } // Predicted capacity needs

    [StringLength(1000)]
    public string? FailurePredictions { get; set; } // Predicted failure patterns

    [StringLength(1000)]
    public string? OptimalSchedulingSuggestions { get; set; } // AI-powered scheduling suggestions

    // Helper properties
    public TimeSpan AnalysisPeriod => PeriodEnd - PeriodStart;

    public double JobCompletionRate => TotalJobsScheduled == 0 ? 0 : (double)TotalJobsCompleted / TotalJobsScheduled * 100;

    public double AverageJobsPerDay => AnalysisPeriod.Days == 0 ? 0 : (double)TotalJobsExecuted / AnalysisPeriod.Days;
}
