namespace SailNexus.Infrastructure;

public interface IStructuredLoggingService
{
    void LogApiRequest(string method, string path, int statusCode, double durationMs, string? correlationId = null);

    void LogDatabaseOperation(string operation, string entity, double durationMs, bool success, string? correlationId = null);

    void LogScraperOperation(string scraperId, string operation, string status, double durationMs, int itemsProcessed = 0, string? errorMessage = null, string? correlationId = null);

    /// <summary>
    /// Log cache operation with hit/miss information
    /// </summary>
    void LogCacheOperation(string operation, string key, bool hit, double durationMs, string? correlationId = null);

    void LogBusinessOperation(string operation, string component, LogLevel level, string message, Exception? exception = null, string? correlationId = null);

    void LogSecurityEvent(string eventType, string userId, string ipAddress, string userAgent, bool success, string? details = null, string? correlationId = null);

    void LogAuthenticationEvent(string eventType, string userId, string ipAddress, bool success, string? errorMessage = null, string? correlationId = null);

    void LogExternalServiceCall(string serviceName, string operation, double durationMs, bool success, int? statusCode = null, string? errorMessage = null, string? correlationId = null);

    void LogError(Exception? exception, string operation, string component, string? additionalContext = null, string? correlationId = null);

    void LogPerformanceMetric(string metricName, double value, string unit, string? component = null, string? correlationId = null);

    string CreateCorrelationId();

    string? GetCurrentCorrelationId();

    void SetCorrelationId(string correlationId);

    /// <summary>
    /// Log user action for analytics and audit purposes
    /// </summary>
    Task LogUserActionAsync(string userId, string component, string action, object? data = null, string? correlationId = null);

    /// <summary>
    /// Log a structured entry with specified log level
    /// </summary>
    void LogStructuredEntry(StructuredLogEntry logEntry, LogLevel level, string category = "StructuredLog");

    Task LogErrorAsync(Exception exception, string message, Dictionary<string, object>? context = null, string? correlationId = null);

    Task LogWarningAsync(string message, Dictionary<string, object>? context = null, string? correlationId = null);

    Task LogInformationAsync(string message, Dictionary<string, object>? context = null, string? correlationId = null);

    /// <summary>
    /// Log resilience events (circuit breakers, retries, etc.)
    /// </summary>
    Task LogResilienceEventAsync(string eventType, string serviceName, bool success, TimeSpan duration, Dictionary<string, object>? additionalContext = null, string? correlationId = null);
}

public class StructuredLogEntry
{
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string Level { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Component { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string? CorrelationId { get; set; }
    public string? UserId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public double? DurationMs { get; set; }
    public bool? Success { get; set; }
    public string? ErrorMessage { get; set; }
    public Dictionary<string, object> Properties { get; set; } = new();
}

public class LogAggregationSummary
{
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public TimeSpan Period { get; set; }
    public long TotalLogs { get; set; }
    public Dictionary<string, long> LogsByLevel { get; set; } = new();
    public Dictionary<string, long> LogsByComponent { get; set; } = new();
    public Dictionary<string, long> ErrorsByComponent { get; set; } = new();
    public List<TopError> TopErrors { get; set; } = new();
    public double AverageResponseTime { get; set; }
    public long TotalRequests { get; set; }
    public long SuccessfulRequests { get; set; }
    public long FailedRequests { get; set; }
}

public class TopError
{
    public string Message { get; set; } = string.Empty;
    public string Component { get; set; } = string.Empty;
    public long Count { get; set; }
    public DateTime FirstOccurrence { get; set; }
    public DateTime LastOccurrence { get; set; }
}
