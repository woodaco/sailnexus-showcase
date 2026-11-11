using SailNexus.Models.Scheduling;

namespace SailNexus.DTOs.Scheduling;

public class ScheduleAnalyticsDto
{
    public int Id { get; set; }
    public DateTime ReportDate { get; set; }
    public DateTime AnalysisDate { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodStartDate { get; set; }
    public DateTime PeriodEnd { get; set; }
    public DateTime PeriodEndDate { get; set; }
    public int TotalJobs { get; set; }
    public int CompletedJobs { get; set; }
    public int FailedJobs { get; set; }
    public int RunningJobs { get; set; }
    public int PendingJobs { get; set; }
    public double SuccessRate { get; set; }
    public double OverallSuccessRate { get; set; }
    public TimeSpan AverageExecutionTime { get; set; }
    public TimeSpan TotalExecutionTime { get; set; }
    public double AverageExecutionTimeMinutes { get; set; }
    public double MedianExecutionTimeMinutes { get; set; }
    public int ConflictCount { get; set; }
    public int ResolvedConflictCount { get; set; }
    public double ResourceUtilization { get; set; }
    public double AverageCpuUtilization { get; set; }
    public double PeakCpuUtilization { get; set; }
    public double AverageMemoryUtilizationMB { get; set; }
    public double PeakMemoryUtilizationMB { get; set; }
    public double AverageNetworkUtilizationKB { get; set; }
    public double PeakNetworkUtilizationKB { get; set; }
    public double ConflictResolutionRate { get; set; }
    public double ScheduleUtilizationRate { get; set; }
    public double LoadBalancingScore { get; set; }
    public double PerformanceTrendScore { get; set; }
    public double ReliabilityScore { get; set; }
    public double EfficiencyScore { get; set; }
    public double AverageDataQualityScore { get; set; }
    public double EstimatedResourceCostUSD { get; set; }
    public double CostPerCompletedJob { get; set; }
    public double CostEfficiencyScore { get; set; }
    public ScheduleHealthStatus OverallHealthStatus { get; set; }
    public string? HealthStatusReason { get; set; }
    public string? OptimizationOpportunities { get; set; }
    public string? PerformanceBottlenecks { get; set; }
    public string? RecommendedActions { get; set; }
    public string? HourlyDistribution { get; set; }
    public string? DailyDistribution { get; set; }
    public string? ScraperPerformance { get; set; }
    public string? PriorityDistribution { get; set; }
    public string? CapacityForecast { get; set; }
    public string? FailurePredictions { get; set; }
    public string? OptimalSchedulingSuggestions { get; set; }
    public DateTime CreatedAt { get; set; }
}