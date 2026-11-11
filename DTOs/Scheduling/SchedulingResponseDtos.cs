using SailNexus.Models.Scheduling;

namespace SailNexus.DTOs.Scheduling;

public class ScheduleConflictAnalysisDto
{
    public DateTime AnalysisDate { get; set; }
    public DateTime PeriodStartDate { get; set; }
    public DateTime PeriodEndDate { get; set; }
    public int TotalJobs { get; set; }
    public int TotalConflicts { get; set; }
    public Dictionary<string, int> ConflictsByType { get; set; } = new();
    public Dictionary<string, int> ConflictsBySeverity { get; set; } = new();
    public List<string> RecommendedActions { get; set; } = new();
}

public class ConflictResolutionSuggestionDto
{
    public int ConflictId { get; set; }
    public ConflictResolutionMethod SuggestedMethod { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime? SuggestedNewTime { get; set; }
    public JobPriority? SuggestedNewPriority { get; set; }
    public double ImpactScore { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsAutomatable { get; set; }
}

public class ScheduleOptimizationResultDto
{
    public DateTime OptimizationDate { get; set; }
    public OptimizationObjective Objective { get; set; }
    public int OriginalJobCount { get; set; }
    public int OptimizedJobCount { get; set; }
    public double ImprovementScore { get; set; }
    public List<ScheduleOptimizationActionDto> OptimizationsApplied { get; set; } = new();
    public TimeSpan OptimizationDuration { get; set; }
    public string Summary { get; set; } = string.Empty;
    public Dictionary<string, object> Metrics { get; set; } = new();
}

public class ScheduleOptimizationActionDto
{
    public string ActionType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int AffectedJobCount { get; set; }
    public double ImpactScore { get; set; }
    public DateTime AppliedAt { get; set; }
}

public class CapacityAnalysisDto
{
    public DateTime AnalysisDate { get; set; }
    public DateTime PeriodStartDate { get; set; }
    public DateTime PeriodEndDate { get; set; }
    public Dictionary<int, double> ResourceUtilization { get; set; } = new();
    public double AvailableCapacity { get; set; }
    public double OptimalUtilizationThreshold { get; set; }
    public List<string> CapacityWarnings { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}

public class LoadBalancingResultDto
{
    public LoadBalancingStrategy Strategy { get; set; }
    public DateTime BalancingDate { get; set; }
    public int JobsRebalanced { get; set; }
    public double ImprovementScore { get; set; }
    public Dictionary<int, int> ResourceJobCounts { get; set; } = new();
    public List<string> ActionsPerformed { get; set; } = new();
    public string Summary { get; set; } = string.Empty;
}

public class BatchOperationResultDto
{
    public string OperationType { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int TotalItems { get; set; }
    public int SuccessfulItems { get; set; }
    public int FailedItems { get; set; }
    public List<BatchOperationErrorDto> Errors { get; set; } = new();
    public TimeSpan? Duration => CompletedAt?.Subtract(StartedAt);
    public double SuccessRate => TotalItems > 0 ? (double)SuccessfulItems / TotalItems * 100 : 0;
}

public class BatchOperationErrorDto
{
    public string ItemIdentifier { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string? ErrorCode { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class ScheduleHealthStatusDto
{
    public ScheduleHealthStatus OverallHealth { get; set; }
    public int ActiveJobs { get; set; }
    public int FailedJobsLast24h { get; set; }
    public int OverdueJobs { get; set; }
    public decimal SuccessRateLast24h { get; set; }
    public decimal AverageExecutionTimeMinutes { get; set; }
    public DateTime LastHealthCheck { get; set; }
    public string SystemStatus { get; set; } = string.Empty;
    public IEnumerable<JobAlertDto> Alerts { get; set; } = new List<JobAlertDto>();
}

public class SchedulingSystemPerformanceDto
{
    public DateTime Timestamp { get; set; }
    public double CpuUtilization { get; set; }
    public double MemoryUtilizationMB { get; set; }
    public int ActiveJobCount { get; set; }
    public int QueueDepth { get; set; }
    public double ThroughputJobsPerHour { get; set; }
    public Dictionary<string, double> ResourceMetrics { get; set; } = new();
}

public class JobAlertDto
{
    public int? JobId { get; set; }
    public string AlertType { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsResolved { get; set; }
    public string? Resolution { get; set; }
}

public class ScraperResourceUtilizationDto
{
    public DateTime AnalysisDate { get; set; }
    public DateTime PeriodStartDate { get; set; }
    public DateTime PeriodEndDate { get; set; }
    public Dictionary<int, double> ScraperUtilization { get; set; } = new();
    public double AverageUtilization { get; set; }
    public double PeakUtilization { get; set; }
    public List<int> OverutilizedResources { get; set; } = new();
    public List<int> UnderutilizedResources { get; set; } = new();
}

public class ResourceBottleneckDto
{
    public int ResourceId { get; set; }
    public string ResourceName { get; set; } = string.Empty;
    public string BottleneckType { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public double ImpactScore { get; set; }
    public DateTime DetectedAt { get; set; } = DateTime.UtcNow;
}

public class ResourceOptimizationResultDto
{
    public DateTime OptimizationDate { get; set; }
    public int TotalResources { get; set; }
    public List<string> OptimizationsApplied { get; set; } = new();
    public double EfficiencyGain { get; set; }
    public Dictionary<string, object> OptimizationMetrics { get; set; } = new();
    public string Summary { get; set; } = string.Empty;
}

public class ScheduleForecastDto
{
    public DateTime ForecastDate { get; set; }
    public TimeSpan ForecastPeriod { get; set; }
    public int PredictedJobCount { get; set; }
    public decimal PredictedSuccessRate { get; set; }
    public decimal PredictedAverageExecutionTime { get; set; }
    public IEnumerable<string> CapacityWarnings { get; set; } = new List<string>();
    public IEnumerable<string> Recommendations { get; set; } = new List<string>();
    public Dictionary<string, object> ForecastMetrics { get; set; } = new();
}

public class CapacityPlanningDto
{
    public DateTime PlanningHorizon { get; set; }
    public decimal CurrentCapacityUtilization { get; set; }
    public int PredictedDemandIncrease { get; set; }
    public int RecommendedCapacityIncrease { get; set; }
    public IEnumerable<string> BottleneckPredictions { get; set; } = new List<string>();
    public IEnumerable<string> InvestmentRecommendations { get; set; } = new List<string>();
    public Dictionary<string, object> PlanningMetrics { get; set; } = new();
}

public class PredictiveAlertDto
{
    public string AlertType { get; set; } = string.Empty;
    public double Probability { get; set; }
    public string PredictedImpact { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public DateTime PredictedDate { get; set; }
    public Dictionary<string, object> PredictionMetrics { get; set; } = new();
}

public class JobEstimationDto
{
    public int EstimatedDurationMinutes { get; set; }
    public double EstimatedCpuUsage { get; set; }
    public double EstimatedMemoryUsageMB { get; set; }
    public double EstimatedNetworkUsageKB { get; set; }
    public int ReliabilityScore { get; set; }
    public Dictionary<string, object> EstimationMetrics { get; set; } = new();
    public string Methodology { get; set; } = "Historical analysis";
    public double ConfidenceLevel { get; set; }
}

