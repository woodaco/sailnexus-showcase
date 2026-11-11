namespace SailNexus.Infrastructure;

public interface IPerformanceOptimizationService
{
    Task<PerformanceAuditResult> PerformPerformanceAuditAsync(CancellationToken cancellationToken = default);

    Task<DatabaseOptimizationResult> OptimizeDatabaseQueriesAsync(CancellationToken cancellationToken = default);

    Task<MemoryAnalysisResult> AnalyzeMemoryUsageAsync(CancellationToken cancellationToken = default);

    Task<CacheOptimizationResult> OptimizeCacheUsageAsync(CancellationToken cancellationToken = default);

    Task<ResponseTimeAnalysisResult> AnalyzeResponseTimesAsync(CancellationToken cancellationToken = default);

    Task<BottleneckAnalysisResult> IdentifyBottlenecksAsync(CancellationToken cancellationToken = default);

    Task<List<PerformanceRecommendation>> GenerateRecommendationsAsync(CancellationToken cancellationToken = default);

    Task<SystemPerformanceMetrics> GetSystemPerformanceMetricsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Perform garbage collection optimization
    /// </summary>
    Task<GarbageCollectionOptimizationResult> OptimizeGarbageCollectionAsync(CancellationToken cancellationToken = default);

    Task<ThreadPoolAnalysisResult> AnalyzeThreadPoolUsageAsync(CancellationToken cancellationToken = default);
}

public class PerformanceAuditResult
{
    public DateTime AuditDate { get; set; } = DateTime.UtcNow;
    public PerformanceLevel OverallPerformanceLevel { get; set; }
    public double OverallScore { get; set; }
    public List<PerformanceIssue> CriticalIssues { get; set; } = new();
    public List<PerformanceIssue> HighIssues { get; set; } = new();
    public List<PerformanceIssue> MediumIssues { get; set; } = new();
    public List<PerformanceIssue> LowIssues { get; set; } = new();
    public Dictionary<string, PerformanceModuleResult> ModuleResults { get; set; } = new();
    public List<PerformanceRecommendation> Recommendations { get; set; } = new();
}

public class DatabaseOptimizationResult
{
    public int TotalQueries { get; set; }
    public int SlowQueries { get; set; }
    public int N1Queries { get; set; }
    public List<SlowQuery> SlowQueryDetails { get; set; } = new();
    public List<string> OptimizationSuggestions { get; set; } = new();
    public double AverageQueryTime { get; set; }
    public double P95QueryTime { get; set; }
    public double P99QueryTime { get; set; }
}

public class MemoryAnalysisResult
{
    public long TotalMemoryUsage { get; set; }
    public long WorkingSetMemory { get; set; }
    public long GCMemory { get; set; }
    public long Gen0Collections { get; set; }
    public long Gen1Collections { get; set; }
    public long Gen2Collections { get; set; }
    public double MemoryPressure { get; set; }
    public List<MemoryLeak> PotentialLeaks { get; set; } = new();
    public List<string> MemoryOptimizationSuggestions { get; set; } = new();
}

public class CacheOptimizationResult
{
    public double HitRate { get; set; }
    public double MissRate { get; set; }
    public long TotalCacheSize { get; set; }
    public int ExpiredEntries { get; set; }
    public List<string> UnderutilizedCaches { get; set; } = new();
    public List<string> OverutilizedCaches { get; set; } = new();
    public List<string> OptimizationSuggestions { get; set; } = new();
}

public class ResponseTimeAnalysisResult
{
    public double AverageResponseTime { get; set; }
    public double P50ResponseTime { get; set; }
    public double P95ResponseTime { get; set; }
    public double P99ResponseTime { get; set; }
    public List<SlowEndpoint> SlowEndpoints { get; set; } = new();
    public Dictionary<string, double> ResponseTimesByEndpoint { get; set; } = new();
}

public class BottleneckAnalysisResult
{
    public List<PerformanceBottleneck> Bottlenecks { get; set; } = new();
    public Dictionary<string, double> ComponentPerformanceScores { get; set; } = new();
    public List<string> RecommendedOptimizations { get; set; } = new();
}

public class SystemPerformanceMetrics
{
    public double CpuUsage { get; set; }
    public long MemoryUsage { get; set; }
    public double DiskUsage { get; set; }
    public double NetworkUsage { get; set; }
    public int ThreadCount { get; set; }
    public int HandleCount { get; set; }
    public long WorkingSet { get; set; }
    public long PrivateMemory { get; set; }
    public long VirtualMemory { get; set; }
    public double ResponseTime { get; set; }
    public double Throughput { get; set; }
    public DateTime MeasurementTime { get; set; } = DateTime.UtcNow;
}

public class GarbageCollectionOptimizationResult
{
    public long Gen0Collections { get; set; }
    public long Gen1Collections { get; set; }
    public long Gen2Collections { get; set; }
    public double GCPressure { get; set; }
    public List<string> GCOptimizationSuggestions { get; set; } = new();
    public double TimeSpentInGC { get; set; }
    public long TotalMemoryAllocated { get; set; }
    public long LargeObjectHeapSize { get; set; }
}

public class ThreadPoolAnalysisResult
{
    public int WorkerThreads { get; set; }
    public int CompletionPortThreads { get; set; }
    public int MaxWorkerThreads { get; set; }
    public int MaxCompletionPortThreads { get; set; }
    public double ThreadPoolUtilization { get; set; }
    public List<string> ThreadPoolOptimizationSuggestions { get; set; } = new();
    public int QueuedWorkItems { get; set; }
    public double AverageTaskExecutionTime { get; set; }
}

// Supporting classes
public class PerformanceIssue
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public PerformanceSeverity Severity { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Impact { get; set; } = string.Empty;
    public double ImpactScore { get; set; }
    public List<string> Remediation { get; set; } = new();
    public string Location { get; set; } = string.Empty;
}

public class PerformanceRecommendation
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public PerformancePriority Priority { get; set; }
    public string Category { get; set; } = string.Empty;
    public List<string> Steps { get; set; } = new();
    public string ExpectedImprovement { get; set; } = string.Empty;
    public string EstimatedEffort { get; set; } = string.Empty;
    public double ImpactScore { get; set; }
}

public class PerformanceModuleResult
{
    public string ModuleName { get; set; } = string.Empty;
    public bool IsOptimal { get; set; }
    public double Score { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public Dictionary<string, double> Metrics { get; set; } = new();
}

public class SlowQuery
{
    public string QueryText { get; set; } = string.Empty;
    public double ExecutionTime { get; set; }
    public int ExecutionCount { get; set; }
    public string Table { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public List<string> OptimizationSuggestions { get; set; } = new();
}

public class MemoryLeak
{
    public string Type { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public long MemoryUsage { get; set; }
    public string Location { get; set; } = string.Empty;
    public MemoryLeakSeverity Severity { get; set; }
    public List<string> Remediation { get; set; } = new();
}

public class SlowEndpoint
{
    public string Path { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public double AverageResponseTime { get; set; }
    public double P95ResponseTime { get; set; }
    public double P99ResponseTime { get; set; }
    public int RequestCount { get; set; }
    public List<string> OptimizationSuggestions { get; set; } = new();
}

public class PerformanceBottleneck
{
    public string Component { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public BottleneckType Type { get; set; }
    public double ImpactScore { get; set; }
    public List<string> Causes { get; set; } = new();
    public List<string> Solutions { get; set; } = new();
}

// Enums
public enum PerformanceLevel
{
    Critical,
    Poor,
    Fair,
    Good,
    Excellent
}

public enum PerformanceSeverity
{
    Critical,
    High,
    Medium,
    Low,
    Info
}

public enum PerformancePriority
{
    Critical,
    High,
    Medium,
    Low
}

public enum MemoryLeakSeverity
{
    Critical,
    High,
    Medium,
    Low
}

public enum BottleneckType
{
    Database,
    Memory,
    CPU,
    Network,
    IO,
    Cache,
    ThreadPool,
    GarbageCollection
}
