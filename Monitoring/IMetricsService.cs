namespace SailNexus.Monitoring;

public interface IMetricsService
{
    void RecordApiRequest(string endpoint, string method, int statusCode, double durationMs);

    void RecordDatabaseOperation(string operation, string table, double durationMs, bool success);

    void RecordCacheOperation(string operation, bool hit, double durationMs);

    void RecordScraperOperation(string scraperId, string operation, bool success, double durationMs, int itemsProcessed = 0);

    /// <summary>
    /// Record custom counter metric
    /// </summary>
    void IncrementCounter(string name, string[]? tags = null);

    void RecordGauge(string name, double value, string[]? tags = null);

    void RecordHistogram(string name, double value, string[]? tags = null);

    Task<MetricsSummary> GetMetricsSummaryAsync();

    Task<MetricsData> GetMetricsAsync(TimeSpan period);

    Task<string> ExportPrometheusMetricsAsync();

    Task IncrementCounterAsync(string name, Dictionary<string, string>? tags = null);

    Task RecordTimerAsync(string name, double durationSeconds, Dictionary<string, string>? tags = null);

    Task RecordGaugeAsync(string name, double value, Dictionary<string, string>? tags = null);

    /// <summary>
    /// Record resilience event (circuit breaker, retry, etc.)
    /// </summary>
    Task RecordResilienceEventAsync(string eventType, string serviceName, bool success, TimeSpan duration, Dictionary<string, string>? additionalTags = null);
}

public class MetricsSummary
{
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public ApiMetrics Api { get; set; } = new();
    public DatabaseMetrics Database { get; set; } = new();
    public CacheMetrics Cache { get; set; } = new();
    public ScraperMetrics Scrapers { get; set; } = new();
    public SystemMetrics System { get; set; } = new();
}

public class ApiMetrics
{
    public long TotalRequests { get; set; }
    public long SuccessfulRequests { get; set; }
    public long FailedRequests { get; set; }
    public double AverageResponseTime { get; set; }
    public Dictionary<string, long> RequestsByEndpoint { get; set; } = new();
    public Dictionary<int, long> RequestsByStatusCode { get; set; } = new();
    public double RequestsPerMinute { get; set; }
}

public class DatabaseMetrics
{
    public long TotalQueries { get; set; }
    public long SuccessfulQueries { get; set; }
    public long FailedQueries { get; set; }
    public double AverageQueryTime { get; set; }
    public Dictionary<string, long> QueriesByTable { get; set; } = new();
    public Dictionary<string, long> QueriesByOperation { get; set; } = new();
    public long ActiveConnections { get; set; }
}

public class CacheMetrics
{
    public long TotalOperations { get; set; }
    public long CacheHits { get; set; }
    public long CacheMisses { get; set; }
    public double HitRatio { get; set; }
    public double AverageOperationTime { get; set; }
    public Dictionary<string, long> OperationsByType { get; set; } = new();
    public long MemoryUsage { get; set; }
}

public class ScraperMetrics
{
    public long TotalRuns { get; set; }
    public long SuccessfulRuns { get; set; }
    public long FailedRuns { get; set; }
    public double AverageRunTime { get; set; }
    public Dictionary<string, long> RunsByScraper { get; set; } = new();
    public long TotalItemsProcessed { get; set; }
    public double ItemsPerMinute { get; set; }
}

public class SystemMetrics
{
    public double CpuUsage { get; set; }
    public long MemoryUsage { get; set; }
    public long DiskUsage { get; set; }
    public double NetworkInBytes { get; set; }
    public double NetworkOutBytes { get; set; }
    public int ActiveThreads { get; set; }
    public long GarbageCollections { get; set; }
    public ResilienceMetrics Resilience { get; set; } = new();

    // Richer operator-facing fields used by the admin dashboard.
    public double MemoryUsageMB { get; set; }
    public double CpuTimeSeconds { get; set; }
    public float CpuUsagePercent { get; set; }
    public int ThreadCount { get; set; }
    public double UptimeSeconds { get; set; }
    public string UptimeFormatted { get; set; } = string.Empty;
    public float MemoryUsagePercent { get; set; }
    public float DiskUsagePercent { get; set; }
    public int QueuedJobs { get; set; }
    public int FailedJobs { get; set; }
    public DateTime CollectedAt { get; set; }

    public static string FormatUptime(double seconds)
    {
        var ts = TimeSpan.FromSeconds(seconds);
        if (ts.TotalDays >= 1)
        {
            return $"{(int)ts.TotalDays}d {ts.Hours}h {ts.Minutes}m";
        }
        if (ts.TotalHours >= 1)
        {
            return $"{(int)ts.TotalHours}h {ts.Minutes}m";
        }
        return $"{(int)ts.TotalMinutes}m {ts.Seconds}s";
    }
}

public class ResilienceMetrics
{
    public long TotalCircuitBreakerTrips { get; set; }
    public long TotalRetries { get; set; }
    public long TotalTimeouts { get; set; }
    public long TotalFallbacks { get; set; }
    public double AverageRetryDelay { get; set; }
    public Dictionary<string, CircuitBreakerState> CircuitBreakerStates { get; set; } = new();
    public Dictionary<string, ServiceResilienceMetrics> ServiceMetrics { get; set; } = new();
}

public class ServiceResilienceMetrics
{
    public string ServiceName { get; set; } = string.Empty;
    public long SuccessfulRequests { get; set; }
    public long FailedRequests { get; set; }
    public long RetryAttempts { get; set; }
    public long CircuitBreakerTrips { get; set; }
    public long TimeoutFailures { get; set; }
    public double SuccessRate => (SuccessfulRequests + FailedRequests) > 0 ? (double)SuccessfulRequests / (SuccessfulRequests + FailedRequests) : 0.0;
    public TimeSpan AverageResponseTime { get; set; }
    public DateTime LastFailure { get; set; }
    public string CurrentState { get; set; } = "Unknown";
}

public class CircuitBreakerState
{
    public string State { get; set; } = "Closed";
    public DateTime LastTripped { get; set; }
    public DateTime LastReset { get; set; }
    public long TotalTrips { get; set; }
    public TimeSpan CurrentTimeout { get; set; }
}

public class MetricsData
{
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public TimeSpan Period { get; set; }
    public List<MetricDataPoint> DataPoints { get; set; } = new();
}

public class MetricDataPoint
{
    public DateTime Timestamp { get; set; }
    public string MetricName { get; set; } = string.Empty;
    public double Value { get; set; }
    public Dictionary<string, string> Tags { get; set; } = new();
}