namespace SailNexus.Models.Scheduling;

/// <summary>
/// Type of scheduled job - scraper jobs run scrapers, system jobs run maintenance tasks
/// </summary>
public enum JobType
{
    /// <summary>Scraper job - executes a scraper configuration</summary>
    Scraper = 0,
    /// <summary>System job - executes a system maintenance task</summary>
    System = 1
}

/// <summary>
/// System job types for maintenance and background tasks
/// </summary>
public enum SystemJobType
{
    /// <summary>No system job type (for scraper jobs)</summary>
    None = 0,
    /// <summary>Geocode boat listings with missing coordinates</summary>
    Geocoding = 1,

    /// <summary>Generate daily schedule analytics</summary>
    DailyAnalytics = 3,
    /// <summary>Generate weekly schedule analytics</summary>
    WeeklyAnalytics = 4,
    /// <summary>Cleanup orphaned schedule records</summary>
    ScheduleCleanup = 5,
    /// <summary>Recalculate job statistics</summary>
    StatisticsRecalc = 6,
    /// <summary>Cleanup stale scraper runs</summary>
    StaleRunCleanup = 7,
    /// <summary>Cleanup old scraper job history</summary>
    OldJobCleanup = 8,
    /// <summary>Batch enrichment for pending boats</summary>
    BatchEnrichment = 9,
    /// <summary>Image maintenance and cleanup</summary>
    ImageMaintenance = 10,
    /// <summary>Process listing images</summary>
    ImageProcessing = 11,
    /// <summary>Process extraction rejection feedback for adaptive learning</summary>
    FeedbackLearning = 12,
    /// <summary>Cleanup completed jobs older than cutoff date</summary>
    MaintenanceCleanup = 13,
    /// <summary>Archive old job executions to limit history per job</summary>
    ArchiveExecutions = 14,
    /// <summary>Optimize database with UPDATE STATISTICS</summary>
    OptimizeDatabase = 15,
    /// <summary>Check scheduling system health</summary>
    ScheduleHealthCheck = 16,
    /// <summary>Retry failed jobs automatically</summary>
    RetryFailedJobs = 17,
    /// <summary>Generate daily schedule analytics report</summary>
    DailyScheduleAnalytics = 18,
    /// <summary>Generate weekly capacity planning report</summary>
    WeeklyCapacityReport = 19
}

public enum JobStatus
{
    Draft = 0,
    Pending = 1,
    Scheduled = 2,
    Running = 3,
    Completed = 4,
    Failed = 5,
    Cancelled = 6,
    Paused = 7,
    Retrying = 8
}

public enum JobPriority
{
    Low = 1,
    Normal = 2,
    High = 3,
    Critical = 4,
    Emergency = 5
}

public enum ConflictType
{
    TimeOverlap = 1,
    ResourceConflict = 2,
    DependencyConflict = 3,
    CapacityExceeded = 4,
    ResourceOverlap = 5,  // For scraper resource conflicts
    SameTargetSite = 6,   // For same target website
    MaintenanceWindow = 7,
    PeakHours = 8,
    ConcurrencyLimit = 9
}

public enum ConflictSeverity
{
    Minor = 1,
    Medium = 2,
    Major = 3,
    Critical = 4
}

public enum RecurrenceType
{
    None = 0,
    Minutely = 1,
    Hourly = 2,
    Daily = 3,
    Weekly = 4,
    Monthly = 5,
    Yearly = 6,
    Custom = 7
}

public enum OptimizationType
{
    LoadBalancing = 1,
    ResourceUtilization = 2,
    TimeEfficiency = 3,
    CostReduction = 4,
    QualityImprovement = 5
}

public enum ScheduleHealthStatus
{
    Excellent = 1,
    Good = 2,
    Fair = 3,
    Poor = 4,
    Warning = 5,
    Critical = 6,
    Failed = 7
}

public enum ConflictResolutionMethod
{
    Manual = 0,
    AutoReschedule = 1,
    AutoPriorityAdjust = 2,
    AutoCancel = 3,
    AutoSplit = 4,
    AutoMerge = 5
}

public enum OptimizationObjective
{
    MinimizeConflicts = 0,
    MaximizeEfficiency = 1,
    BalanceLoad = 2,
    MinimizeLatency = 3,
    MaximizeThroughput = 4
}

public enum LoadBalancingStrategy
{
    RoundRobin = 0,
    WeightedRoundRobin = 1,
    LeastConnections = 2,
    ResourceBased = 3,
    Performance = 4
}
