using SailNexus.Monitoring;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace SailNexus.Infrastructure;

public class StructuredLoggingService : IStructuredLoggingService
{
    private readonly ILogger<StructuredLoggingService> _logger;
    private readonly IMetricsService _metricsService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly JsonSerializerOptions _jsonOptions;

    // In-memory storage for log aggregation
    private readonly ConcurrentDictionary<string, LogAggregator> _logAggregators = new();
    private readonly Timer _aggregationTimer;

    private const string CorrelationIdKey = "CorrelationId";
    private const string UserIdKey = "UserId";
    private const string IpAddressKey = "IpAddress";
    private const string UserAgentKey = "UserAgent";

    public StructuredLoggingService(
        ILogger<StructuredLoggingService> logger,
        IMetricsService metricsService,
        IHttpContextAccessor httpContextAccessor)
    {
        _logger = logger;
        _metricsService = metricsService;
        _httpContextAccessor = httpContextAccessor;

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        // Start aggregation timer for log analysis
        _aggregationTimer = new Timer(AggregateLogMetrics, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    public void LogApiRequest(string method, string path, int statusCode, double durationMs, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "API",
            Operation = "Request",
            CorrelationId = correlationId,
            DurationMs = durationMs,
            Success = statusCode >= 200 && statusCode < 400,
            Properties = new Dictionary<string, object>
            {
                ["Method"] = method,
                ["Path"] = path,
                ["StatusCode"] = statusCode,
                ["ResponseTime"] = durationMs
            }
        };

        AddContextualInfo(logEntry);

        var level = statusCode >= 500 ? LogLevel.Error :
            statusCode >= 400 ? LogLevel.Warning :
            LogLevel.Information;

        _logger.Log(level, "{Component} {Operation} - {Method} {Path} returned {StatusCode} in {Duration}ms {@LogEntry}",
            logEntry.Component, logEntry.Operation, method, path, statusCode, durationMs, logEntry);

        // Record metrics
        _metricsService.RecordApiRequest(path, method, statusCode, durationMs);

        // Update aggregators
        UpdateAggregator("api_requests", 1, level.ToString(), logEntry.Component);
    }

    public void LogDatabaseOperation(string operation, string entity, double durationMs, bool success, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "Database",
            Operation = operation,
            CorrelationId = correlationId,
            DurationMs = durationMs,
            Success = success,
            Properties = new Dictionary<string, object>
            {
                ["Entity"] = entity,
                ["QueryTime"] = durationMs,
                ["Success"] = success
            }
        };

        AddContextualInfo(logEntry);

        var level = success ? LogLevel.Debug : LogLevel.Error;

        _logger.Log(level, "{Component} {Operation} - {Entity} completed in {Duration}ms (Success: {Success}) {@LogEntry}",
            logEntry.Component, logEntry.Operation, entity, durationMs, success, logEntry);

        // Record metrics
        _metricsService.RecordDatabaseOperation(operation, entity, durationMs, success);

        // Update aggregators
        UpdateAggregator("database_operations", 1, level.ToString(), logEntry.Component);
    }

    public void LogScraperOperation(string scraperId, string operation, string status, double durationMs, int itemsProcessed = 0, string? errorMessage = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "Scraper",
            Operation = operation,
            CorrelationId = correlationId,
            DurationMs = durationMs,
            Success = status == "Success",
            ErrorMessage = errorMessage,
            Properties = new Dictionary<string, object>
            {
                ["ScraperConfigurationId"] = scraperId,
                ["Status"] = status,
                ["ItemsProcessed"] = itemsProcessed,
                ["ProcessingTime"] = durationMs
            }
        };

        AddContextualInfo(logEntry);

        var level = status == "Success" ? LogLevel.Information : LogLevel.Error;

        _logger.Log(level, "{Component} {Operation} - Scraper {ScraperConfigurationId} {Status} in {Duration}ms, processed {Items} items {@LogEntry}",
            logEntry.Component, logEntry.Operation, scraperId, status, durationMs, itemsProcessed, logEntry);

        // Record metrics
        _metricsService.RecordScraperOperation(scraperId, operation, status == "Success", durationMs, itemsProcessed);

        // Update aggregators
        UpdateAggregator("scraper_operations", 1, level.ToString(), logEntry.Component);
    }

    public void LogCacheOperation(string operation, string key, bool hit, double durationMs, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "Cache",
            Operation = operation,
            CorrelationId = correlationId,
            DurationMs = durationMs,
            Success = true,
            Properties = new Dictionary<string, object>
            {
                ["Key"] = key,
                ["Hit"] = hit,
                ["OperationTime"] = durationMs
            }
        };

        AddContextualInfo(logEntry);

        _logger.LogDebug("{Component} {Operation} - Key {Key} {HitMiss} in {Duration}ms {@LogEntry}",
            logEntry.Component, logEntry.Operation, key, hit ? "HIT" : "MISS", durationMs, logEntry);

        // Record metrics
        _metricsService.RecordCacheOperation(operation, hit, durationMs);

        // Update aggregators
        UpdateAggregator("cache_operations", 1, "Debug", logEntry.Component);
    }

    public void LogBusinessOperation(string operation, string component, LogLevel level, string message, Exception? exception = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = component,
            Operation = operation,
            CorrelationId = correlationId,
            Message = message,
            Success = exception == null,
            ErrorMessage = exception?.Message,
            Properties = new Dictionary<string, object>
            {
                ["HasException"] = exception != null
            }
        };

        if (exception != null)
        {
            logEntry.Properties["ExceptionType"] = exception.GetType().Name;
            logEntry.Properties["StackTrace"] = exception.StackTrace ?? "";
        }

        AddContextualInfo(logEntry);

        _logger.Log(level, "{Component} {Operation} - {Message} {@LogEntry}",
            logEntry.Component, logEntry.Operation, message, logEntry);

        // Update aggregators
        UpdateAggregator("business_operations", 1, level.ToString(), logEntry.Component);
    }

    public void LogSecurityEvent(string eventType, string userId, string ipAddress, string userAgent, bool success, string? details = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "Security",
            Operation = eventType,
            CorrelationId = correlationId,
            UserId = userId,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            Success = success,
            Properties = new Dictionary<string, object>
            {
                ["EventType"] = eventType,
                ["Success"] = success,
                ["Details"] = details ?? ""
            }
        };

        var level = success ? LogLevel.Information : LogLevel.Warning;

        _logger.Log(level, "{Component} {Operation} - User {UserId} from {IpAddress} {Status} {@LogEntry}",
            logEntry.Component, logEntry.Operation, userId, ipAddress, success ? "SUCCESS" : "FAILED", logEntry);

        // Update aggregators
        UpdateAggregator("security_events", 1, level.ToString(), logEntry.Component);
    }

    public void LogAuthenticationEvent(string eventType, string userId, string ipAddress, bool success, string? errorMessage = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "Authentication",
            Operation = eventType,
            CorrelationId = correlationId,
            UserId = userId,
            IpAddress = ipAddress,
            Success = success,
            ErrorMessage = errorMessage,
            Properties = new Dictionary<string, object>
            {
                ["EventType"] = eventType,
                ["Success"] = success
            }
        };

        var level = success ? LogLevel.Information : LogLevel.Warning;

        _logger.Log(level, "{Component} {Operation} - User {UserId} authentication {Status} {@LogEntry}",
            logEntry.Component, logEntry.Operation, userId, success ? "SUCCESS" : "FAILED", logEntry);

        // Update aggregators
        UpdateAggregator("authentication_events", 1, level.ToString(), logEntry.Component);
    }

    public void LogExternalServiceCall(string serviceName, string operation, double durationMs, bool success, int? statusCode = null, string? errorMessage = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "ExternalService",
            Operation = operation,
            CorrelationId = correlationId,
            DurationMs = durationMs,
            Success = success,
            ErrorMessage = errorMessage,
            Properties = new Dictionary<string, object>
            {
                ["ServiceName"] = serviceName,
                ["ResponseTime"] = durationMs,
                ["Success"] = success
            }
        };

        if (statusCode.HasValue)
        {
            logEntry.Properties["StatusCode"] = statusCode.Value;
        }

        AddContextualInfo(logEntry);

        var level = success ? LogLevel.Information : LogLevel.Error;

        _logger.Log(level, "{Component} {Operation} - {ServiceName} call {Status} in {Duration}ms {@LogEntry}",
            logEntry.Component, logEntry.Operation, serviceName, success ? "SUCCESS" : "FAILED", durationMs, logEntry);

        // Update aggregators
        UpdateAggregator("external_service_calls", 1, level.ToString(), logEntry.Component);
    }

    public void LogError(Exception? exception, string operation, string component, string? additionalContext = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = component,
            Operation = operation,
            CorrelationId = correlationId,
            Success = false,
            ErrorMessage = exception.Message,
            Properties = new Dictionary<string, object>
            {
                ["ExceptionType"] = exception.GetType().Name,
                ["StackTrace"] = exception.StackTrace ?? "",
                ["AdditionalContext"] = additionalContext ?? ""
            }
        };

        AddContextualInfo(logEntry);

        _logger.LogError(exception, "{Component} {Operation} - Error occurred {@LogEntry}",
            logEntry.Component, logEntry.Operation, logEntry);

        // Update aggregators
        UpdateAggregator("errors", 1, "Error", logEntry.Component);
        UpdateErrorTracker(exception.Message, component);
    }

    public void LogPerformanceMetric(string metricName, double value, string unit, string? component = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = component ?? "Performance",
            Operation = "Metric",
            CorrelationId = correlationId,
            Properties = new Dictionary<string, object>
            {
                ["MetricName"] = metricName,
                ["Value"] = value,
                ["Unit"] = unit
            }
        };

        AddContextualInfo(logEntry);

        _logger.LogInformation("{Component} {Operation} - {MetricName}: {Value} {Unit} {@LogEntry}",
            logEntry.Component, logEntry.Operation, metricName, value, unit, logEntry);

        // Update aggregators
        UpdateAggregator("performance_metrics", 1, "Information", logEntry.Component);
    }

    public string CreateCorrelationId()
    {
        return Guid.NewGuid().ToString("N")[..12]; // Short correlation ID
    }

    public string? GetCurrentCorrelationId()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context?.Items.ContainsKey(CorrelationIdKey) == true)
        {
            return context.Items[CorrelationIdKey]?.ToString();
        }

        // Try to get from Activity (for background tasks)
        return Activity.Current?.Id;
    }

    public void SetCorrelationId(string correlationId)
    {
        var context = _httpContextAccessor.HttpContext;
        if (context != null)
        {
            context.Items[CorrelationIdKey] = correlationId;
        }
    }

    private void AddContextualInfo(StructuredLogEntry logEntry)
    {
        var context = _httpContextAccessor.HttpContext;
        if (context != null)
        {
            logEntry.UserId = context.Items[UserIdKey]?.ToString();
            logEntry.IpAddress = context.Items[IpAddressKey]?.ToString() ??
                                 context.Connection.RemoteIpAddress?.ToString();
            logEntry.UserAgent = context.Items[UserAgentKey]?.ToString() ??
                                 context.Request.Headers["User-Agent"].FirstOrDefault();
        }
    }

    private void UpdateAggregator(string operationType, long count, string level, string component)
    {
        var key = $"{operationType}_{level}_{component}";
        var aggregator = _logAggregators.GetOrAdd(key, _ => new LogAggregator(operationType, level, component));
        aggregator.AddCount(count);
    }

    private void UpdateErrorTracker(string errorMessage, string component)
    {
        var key = $"error_{component}_{errorMessage.GetHashCode()}";
        var aggregator = _logAggregators.GetOrAdd(key, _ => new LogAggregator("error", "Error", component));
        aggregator.AddError(errorMessage);
    }

    private void AggregateLogMetrics(object? state)
    {
        try
        {
            // Clean up old aggregators (older than 24 hours)
            var cutoff = DateTime.UtcNow.AddHours(-24);
            var keysToRemove = _logAggregators
                .Where(kvp => kvp.Value.LastUpdated < cutoff)
                .Select(kvp => kvp.Key)
                .ToList();

            foreach (var key in keysToRemove)
            {
                _logAggregators.TryRemove(key, out _);
            }

            _logger.LogDebug("Log aggregation completed. Removed {Count} old aggregators", keysToRemove.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during log aggregation");
        }
    }

    public async Task LogUserActionAsync(string userId, string component, string action, object? data = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = component,
            Operation = action,
            Message = $"User action: {action}",
            UserId = userId,
            CorrelationId = correlationId,
            Success = true
        };

        if (data != null)
        {
            logEntry.Properties["ActionData"] = data;
        }

        LogStructuredEntry(logEntry, LogLevel.Information);

        // Track metrics
        _metricsService.IncrementCounter("user_actions_total", new[]
        {
            $"component:{component}",
            $"action:{action}"
        });

        await Task.CompletedTask;
    }

    public void LogStructuredEntry(StructuredLogEntry logEntry, LogLevel level, string category = "StructuredLog")
    {
        var logMessage = JsonSerializer.Serialize(logEntry, _jsonOptions);

        switch (level)
        {
            case LogLevel.Trace:
                _logger.LogTrace("{StructuredLog}", logMessage);
                break;
            case LogLevel.Debug:
                _logger.LogDebug("{StructuredLog}", logMessage);
                break;
            case LogLevel.Information:
                _logger.LogInformation("{StructuredLog}", logMessage);
                break;
            case LogLevel.Warning:
                _logger.LogWarning("{StructuredLog}", logMessage);
                break;
            case LogLevel.Error:
                _logger.LogError("{StructuredLog}", logMessage);
                break;
            case LogLevel.Critical:
                _logger.LogCritical("{StructuredLog}", logMessage);
                break;
        }

        // Update aggregators
        UpdateAggregator(logEntry.Operation, 1, level.ToString(), logEntry.Component);

        if (!logEntry.Success.HasValue || !logEntry.Success.Value)
        {
            UpdateErrorTracker(logEntry.ErrorMessage ?? "Unknown error", logEntry.Component);
        }

        // Record metrics for structured logs
        try
        {
            _metricsService.IncrementCounter("structured_log", new[]
            {
                $"level:{level}",
                $"category:{category}"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recording structured log metrics");
        }
    }

    public async Task LogErrorAsync(Exception exception, string message, Dictionary<string, object>? context = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "Error",
            Operation = "Exception",
            Message = message,
            CorrelationId = correlationId,
            Success = false,
            ErrorMessage = exception.Message,
            Properties = context ?? new Dictionary<string, object>()
        };

        logEntry.Properties["ExceptionType"] = exception.GetType().Name;
        logEntry.Properties["StackTrace"] = exception.StackTrace ?? "";

        if (exception.InnerException != null)
        {
            logEntry.Properties["InnerException"] = exception.InnerException.Message;
        }

        AddContextualInfo(logEntry);

        _logger.LogError(exception, "{Message} {@LogEntry}", message, logEntry);

        UpdateAggregator("errors", 1, "Error", "Error");
        UpdateErrorTracker(exception.Message, "Error");

        await Task.CompletedTask;
    }

    public async Task LogWarningAsync(string message, Dictionary<string, object>? context = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "Warning",
            Operation = "Alert",
            Message = message,
            CorrelationId = correlationId,
            Success = true,
            Properties = context ?? new Dictionary<string, object>()
        };

        AddContextualInfo(logEntry);

        _logger.LogWarning("{Message} {@LogEntry}", message, logEntry);

        UpdateAggregator("warnings", 1, "Warning", "Warning");

        await Task.CompletedTask;
    }

    public async Task LogInformationAsync(string message, Dictionary<string, object>? context = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var logEntry = new StructuredLogEntry
        {
            Component = "Information",
            Operation = "Info",
            Message = message,
            CorrelationId = correlationId,
            Success = true,
            Properties = context ?? new Dictionary<string, object>()
        };

        AddContextualInfo(logEntry);

        _logger.LogInformation("{Message} {@LogEntry}", message, logEntry);

        UpdateAggregator("information", 1, "Information", "Information");

        await Task.CompletedTask;
    }

    public async Task LogResilienceEventAsync(string eventType, string serviceName, bool success, TimeSpan duration, Dictionary<string, object>? additionalContext = null, string? correlationId = null)
    {
        correlationId ??= GetCurrentCorrelationId();

        var context = additionalContext ?? new Dictionary<string, object>();
        context["EventType"] = eventType;
        context["ServiceName"] = serviceName;
        context["Success"] = success;
        context["DurationMs"] = duration.TotalMilliseconds;

        var logEntry = new StructuredLogEntry
        {
            Component = "Resilience",
            Operation = eventType,
            Message = $"Resilience event: {eventType} for service {serviceName}",
            CorrelationId = correlationId,
            DurationMs = duration.TotalMilliseconds,
            Success = success,
            Properties = context
        };

        AddContextualInfo(logEntry);

        var level = success ? LogLevel.Information : LogLevel.Warning;
        _logger.Log(level, "{Component} {Operation} - {ServiceName} {EventType} {Status} in {Duration}ms {@LogEntry}",
            logEntry.Component, logEntry.Operation, serviceName, eventType,
            success ? "SUCCESS" : "FAILED", duration.TotalMilliseconds, logEntry);

        UpdateAggregator("resilience_events", 1, level.ToString(), "Resilience");

        await Task.CompletedTask;
    }

    public void Dispose()
    {
        _aggregationTimer?.Dispose();
    }
}

public class LogAggregator
{
    public string OperationType { get; }
    public string Level { get; }
    public string Component { get; }
    public long Count { get; private set; }
    public DateTime LastUpdated { get; private set; } = DateTime.UtcNow;
    public List<string> RecentErrors { get; } = new();

    public LogAggregator(string operationType, string level, string component)
    {
        OperationType = operationType;
        Level = level;
        Component = component;
    }

    public void AddCount(long count)
    {
        Count += count;
        LastUpdated = DateTime.UtcNow;
    }

    public void AddError(string errorMessage)
    {
        RecentErrors.Add(errorMessage);
        if (RecentErrors.Count > 100) // Keep only last 100 errors
        {
            RecentErrors.RemoveAt(0);
        }
        LastUpdated = DateTime.UtcNow;
    }
}
