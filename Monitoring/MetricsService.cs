using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text;

namespace SailNexus.Monitoring;

public class MetricsService : IMetricsService, IDisposable
{
    private readonly Meter _meter;
    private readonly ILogger<MetricsService> _logger;

    // Counters
    private readonly Counter<long> _apiRequestCounter;
    private readonly Counter<long> _databaseOperationCounter;
    private readonly Counter<long> _cacheOperationCounter;
    private readonly Counter<long> _scraperOperationCounter;

    // Histograms
    private readonly Histogram<double> _apiRequestDuration;
    private readonly Histogram<double> _databaseOperationDuration;
    private readonly Histogram<double> _cacheOperationDuration;
    private readonly Histogram<double> _scraperOperationDuration;

    // Gauges (using ObservableGauge)
    private readonly ObservableGauge<double> _memoryUsage;
    private readonly ObservableGauge<double> _cpuUsage;

    // Cached instrument dictionaries to avoid creating new instruments per call
    private readonly ConcurrentDictionary<string, Counter<long>> _customCounters = new();
    private readonly ConcurrentDictionary<string, Histogram<double>> _customHistograms = new();

    // In-memory storage for metrics aggregation
    private readonly ConcurrentDictionary<string, MetricAggregator> _aggregators = new();
    private readonly Timer _aggregationTimer;

    // Cached CPU usage: sampled periodically by the aggregation timer to avoid blocking calls
    private double _cachedCpuUsage;
    private DateTime _lastCpuSampleTime = DateTime.MinValue;
    private TimeSpan _lastCpuTime = TimeSpan.Zero;

    // Track service start time for per-minute calculations
    private readonly DateTime _serviceStartTime = DateTime.UtcNow;

    public MetricsService(ILogger<MetricsService> logger)
    {
        _logger = logger;
        _meter = new Meter("SailNexus", "1.0.0");

        // Initialize counters
        _apiRequestCounter = _meter.CreateCounter<long>("api_requests_total", "requests", "Total number of API requests");
        _databaseOperationCounter = _meter.CreateCounter<long>("database_operations_total", "operations", "Total number of database operations");
        _cacheOperationCounter = _meter.CreateCounter<long>("cache_operations_total", "operations", "Total number of cache operations");
        _scraperOperationCounter = _meter.CreateCounter<long>("scraper_operations_total", "operations", "Total number of scraper operations");

        // Initialize histograms
        _apiRequestDuration = _meter.CreateHistogram<double>("api_request_duration_ms", "milliseconds", "Duration of API requests");
        _databaseOperationDuration = _meter.CreateHistogram<double>("database_operation_duration_ms", "milliseconds", "Duration of database operations");
        _cacheOperationDuration = _meter.CreateHistogram<double>("cache_operation_duration_ms", "milliseconds", "Duration of cache operations");
        _scraperOperationDuration = _meter.CreateHistogram<double>("scraper_operation_duration_ms", "milliseconds", "Duration of scraper operations");

        // Initialize gauges
        _memoryUsage = _meter.CreateObservableGauge<double>("memory_usage_bytes",
            () => GC.GetTotalMemory(false),
            "bytes",
            "Current memory usage");
        _cpuUsage = _meter.CreateObservableGauge<double>("cpu_usage_percent",
            () => _cachedCpuUsage,
            "percent",
            "Current CPU usage (sampled periodically)");

        // Take initial CPU sample
        try
        {
            var process = Process.GetCurrentProcess();
            _lastCpuTime = process.TotalProcessorTime;
            _lastCpuSampleTime = DateTime.UtcNow;
        }
        catch (Exception ex) { _logger.LogDebug(ex, "Metrics collection failed during startup"); }

        // Start aggregation timer
        _aggregationTimer = new Timer(AggregateMetrics, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

        _logger.LogDebug("Metrics service initialized");
    }

    public void RecordApiRequest(string endpoint, string method, int statusCode, double durationMs)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("endpoint", endpoint),
            new("method", method),
            new("status_code", statusCode.ToString())
        };

        _apiRequestCounter.Add(1, tags);
        _apiRequestDuration.Record(durationMs, tags);

        // Update aggregators
        UpdateAggregator("api_requests", 1, tags);
        UpdateAggregator("api_duration", durationMs, tags);
    }

    public void RecordDatabaseOperation(string operation, string table, double durationMs, bool success)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("operation", operation),
            new("table", table),
            new("success", success.ToString())
        };

        _databaseOperationCounter.Add(1, tags);
        _databaseOperationDuration.Record(durationMs, tags);

        UpdateAggregator("database_operations", 1, tags);
        UpdateAggregator("database_duration", durationMs, tags);
    }

    public void RecordCacheOperation(string operation, bool hit, double durationMs)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("operation", operation),
            new("hit", hit.ToString())
        };

        _cacheOperationCounter.Add(1, tags);
        _cacheOperationDuration.Record(durationMs, tags);

        UpdateAggregator("cache_operations", 1, tags);
        UpdateAggregator("cache_duration", durationMs, tags);
    }

    public void RecordScraperOperation(string scraperId, string operation, bool success, double durationMs, int itemsProcessed = 0)
    {
        var tags = new KeyValuePair<string, object?>[]
        {
            new("scraper_id", scraperId),
            new("operation", operation),
            new("success", success.ToString())
        };

        _scraperOperationCounter.Add(1, tags);
        _scraperOperationDuration.Record(durationMs, tags);

        UpdateAggregator("scraper_operations", 1, tags);
        UpdateAggregator("scraper_duration", durationMs, tags);

        if (itemsProcessed > 0)
        {
            UpdateAggregator("scraper_items_processed", itemsProcessed, tags);
        }
    }

    public void IncrementCounter(string name, string[]? tags = null)
    {
        var tagPairs = ConvertTags(tags);
        var counterName = $"custom_{name}_total";
        var counter = _customCounters.GetOrAdd(counterName, n => _meter.CreateCounter<long>(n));
        counter.Add(1, tagPairs);

        UpdateAggregator($"custom_{name}", 1, tagPairs);
    }

    public void RecordGauge(string name, double value, string[]? tags = null)
    {
        var tagPairs = ConvertTags(tags);
        UpdateAggregator($"custom_gauge_{name}", value, tagPairs);
    }

    public void RecordHistogram(string name, double value, string[]? tags = null)
    {
        var tagPairs = ConvertTags(tags);
        var histogramName = $"custom_{name}";
        var histogram = _customHistograms.GetOrAdd(histogramName, n => _meter.CreateHistogram<double>(n));
        histogram.Record(value, tagPairs);

        UpdateAggregator($"custom_histogram_{name}", value, tagPairs);
    }

    public Task<MetricsSummary> GetMetricsSummaryAsync()
    {
        var summary = new MetricsSummary();

        try
        {
            // Get current process info
            var process = Process.GetCurrentProcess();

            // API Metrics
            summary.Api = GetApiMetrics();

            // Database Metrics
            summary.Database = GetDatabaseMetrics();

            // Cache Metrics
            summary.Cache = GetCacheMetrics();

            // Scraper Metrics
            summary.Scrapers = GetScraperMetrics();

            // System Metrics
            summary.System = new SystemMetrics
            {
                MemoryUsage = process.WorkingSet64,
                CpuUsage = GetCpuUsage(),
                ActiveThreads = process.Threads.Count,
                GarbageCollections = GC.CollectionCount(0) + GC.CollectionCount(1) + GC.CollectionCount(2),
                Resilience = GetResilienceMetrics()
            };

            return Task.FromResult(summary);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating metrics summary");
            return Task.FromResult(summary);
        }
    }

    public Task<MetricsData> GetMetricsAsync(TimeSpan period)
    {
        var endTime = DateTime.UtcNow;
        var startTime = endTime - period;

        var metricsData = new MetricsData
        {
            StartTime = startTime,
            EndTime = endTime,
            Period = period
        };

        // Get metrics from aggregators within the time period
        foreach (var aggregator in _aggregators)
        {
            var points = aggregator.Value.GetDataPoints(startTime, endTime);
            metricsData.DataPoints.AddRange(points);
        }

        return Task.FromResult(metricsData);
    }

    public async Task<string> ExportPrometheusMetricsAsync()
    {
        var sb = new StringBuilder();
        var summary = await GetMetricsSummaryAsync();

        // API Metrics
        AppendPrometheusMetric(sb, "api_requests_total", summary.Api.TotalRequests, "Total API requests");
        AppendPrometheusMetric(sb, "api_requests_successful", summary.Api.SuccessfulRequests, "Successful API requests");
        AppendPrometheusMetric(sb, "api_requests_failed", summary.Api.FailedRequests, "Failed API requests");
        AppendPrometheusMetric(sb, "api_response_time_avg", summary.Api.AverageResponseTime, "Average API response time");
        AppendPrometheusMetric(sb, "api_requests_per_minute", summary.Api.RequestsPerMinute, "API requests per minute");

        // Database Metrics
        AppendPrometheusMetric(sb, "database_queries_total", summary.Database.TotalQueries, "Total database queries");
        AppendPrometheusMetric(sb, "database_queries_successful", summary.Database.SuccessfulQueries, "Successful database queries");
        AppendPrometheusMetric(sb, "database_queries_failed", summary.Database.FailedQueries, "Failed database queries");
        AppendPrometheusMetric(sb, "database_query_time_avg", summary.Database.AverageQueryTime, "Average database query time");
        AppendPrometheusMetric(sb, "database_connections_active", summary.Database.ActiveConnections, "Active database connections");

        // Cache Metrics
        AppendPrometheusMetric(sb, "cache_operations_total", summary.Cache.TotalOperations, "Total cache operations");
        AppendPrometheusMetric(sb, "cache_hits", summary.Cache.CacheHits, "Cache hits");
        AppendPrometheusMetric(sb, "cache_misses", summary.Cache.CacheMisses, "Cache misses");
        AppendPrometheusMetric(sb, "cache_hit_ratio", summary.Cache.HitRatio, "Cache hit ratio");
        AppendPrometheusMetric(sb, "cache_memory_usage", summary.Cache.MemoryUsage, "Cache memory usage");

        // Scraper Metrics
        AppendPrometheusMetric(sb, "scraper_runs_total", summary.Scrapers.TotalRuns, "Total scraper runs");
        AppendPrometheusMetric(sb, "scraper_runs_successful", summary.Scrapers.SuccessfulRuns, "Successful scraper runs");
        AppendPrometheusMetric(sb, "scraper_runs_failed", summary.Scrapers.FailedRuns, "Failed scraper runs");
        AppendPrometheusMetric(sb, "scraper_items_processed", summary.Scrapers.TotalItemsProcessed, "Total items processed");
        AppendPrometheusMetric(sb, "scraper_items_per_minute", summary.Scrapers.ItemsPerMinute, "Items processed per minute");

        // System Metrics
        AppendPrometheusMetric(sb, "system_memory_usage", summary.System.MemoryUsage, "System memory usage");
        AppendPrometheusMetric(sb, "system_cpu_usage", summary.System.CpuUsage, "System CPU usage");
        AppendPrometheusMetric(sb, "system_threads_active", summary.System.ActiveThreads, "Active threads");
        AppendPrometheusMetric(sb, "system_garbage_collections", summary.System.GarbageCollections, "Garbage collections");

        // Resilience Metrics
        AppendPrometheusMetric(sb, "resilience_circuit_breaker_trips_total", summary.System.Resilience.TotalCircuitBreakerTrips, "Total circuit breaker trips");
        AppendPrometheusMetric(sb, "resilience_retries_total", summary.System.Resilience.TotalRetries, "Total retry attempts");
        AppendPrometheusMetric(sb, "resilience_timeouts_total", summary.System.Resilience.TotalTimeouts, "Total timeout failures");
        AppendPrometheusMetric(sb, "resilience_fallbacks_total", summary.System.Resilience.TotalFallbacks, "Total fallback executions");
        AppendPrometheusMetric(sb, "resilience_retry_delay_avg", summary.System.Resilience.AverageRetryDelay, "Average retry delay");

        return sb.ToString();
    }

    public Task IncrementCounterAsync(string name, Dictionary<string, string>? tags = null)
    {
        try
        {
            var tagPairs = ConvertDictionaryTags(tags);
            var counterName = $"{name}_total";
            var counter = _customCounters.GetOrAdd(counterName, n => _meter.CreateCounter<long>(n));
            counter.Add(1, tagPairs);

            UpdateAggregator(name, 1, tagPairs);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to increment counter: {CounterName}", name);
        }

        return Task.CompletedTask;
    }

    public Task RecordTimerAsync(string name, double durationSeconds, Dictionary<string, string>? tags = null)
    {
        try
        {
            var tagPairs = ConvertDictionaryTags(tags);
            var histogramName = $"{name}_duration";
            var histogram = _customHistograms.GetOrAdd(histogramName, n => _meter.CreateHistogram<double>(n));
            histogram.Record(durationSeconds, tagPairs);

            UpdateAggregator($"{name}_duration", durationSeconds, tagPairs);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to record timer: {TimerName}", name);
        }

        return Task.CompletedTask;
    }

    public Task RecordGaugeAsync(string name, double value, Dictionary<string, string>? tags = null)
    {
        try
        {
            var tagPairs = ConvertDictionaryTags(tags);
            UpdateAggregator($"gauge_{name}", value, tagPairs);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to record gauge: {GaugeName}", name);
        }

        return Task.CompletedTask;
    }

    public async Task RecordResilienceEventAsync(string eventType, string serviceName, bool success, TimeSpan duration, Dictionary<string, string>? additionalTags = null)
    {
        try
        {
            var tags = new Dictionary<string, string>
            {
                ["event_type"] = eventType,
                ["service_name"] = serviceName,
                ["success"] = success.ToString().ToLower()
            };

            if (additionalTags != null)
            {
                foreach (var tag in additionalTags)
                {
                    tags[tag.Key] = tag.Value;
                }
            }

            await IncrementCounterAsync($"resilience_events", tags);
            await RecordTimerAsync($"resilience_{eventType}_duration", duration.TotalSeconds, tags);

            // Update specific resilience metrics
            var metricName = $"resilience_{eventType}_{serviceName}";
            var tagPairs = ConvertDictionaryTags(tags);
            UpdateAggregator(metricName, success ? 1 : 0, tagPairs);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to record resilience event: {EventType} for service: {ServiceName}", eventType, serviceName);
        }
    }

    private void UpdateAggregator(string metricName, double value, KeyValuePair<string, object?>[] tags)
    {
        var key = $"{metricName}_{string.Join("_", tags.Select(t => $"{t.Key}_{t.Value}"))}";
        var aggregator = _aggregators.GetOrAdd(key, _ => new MetricAggregator(metricName, tags));
        aggregator.AddValue(value);
    }

    private KeyValuePair<string, object?>[] ConvertTags(string[]? tags)
    {
        if (tags == null || tags.Length == 0)
            return Array.Empty<KeyValuePair<string, object?>>();

        var result = new List<KeyValuePair<string, object?>>();
        for (int i = 0; i < tags.Length - 1; i += 2)
        {
            if (i + 1 < tags.Length)
            {
                result.Add(new KeyValuePair<string, object?>(tags[i], tags[i + 1]));
            }
        }

        return result.ToArray();
    }

    private KeyValuePair<string, object?>[] ConvertDictionaryTags(Dictionary<string, string>? tags)
    {
        if (tags == null || !tags.Any())
            return Array.Empty<KeyValuePair<string, object?>>();

        return tags.Select(kvp => new KeyValuePair<string, object?>(kvp.Key, kvp.Value)).ToArray();
    }

    private ApiMetrics GetApiMetrics()
    {
        var apiAggregators = _aggregators.Where(a => a.Key.StartsWith("api_"));
        var metrics = new ApiMetrics();

        foreach (var agg in apiAggregators)
        {
            if (agg.Key.Contains("requests"))
            {
                metrics.TotalRequests += (long)agg.Value.Total;

                if (agg.Key.Contains("status_code_2"))
                    metrics.SuccessfulRequests += (long)agg.Value.Total;
                else if (agg.Key.Contains("status_code_4") || agg.Key.Contains("status_code_5"))
                    metrics.FailedRequests += (long)agg.Value.Total;
            }
            else if (agg.Key.Contains("duration"))
            {
                metrics.AverageResponseTime = agg.Value.Average;
            }
        }

        var uptimeMinutes = Math.Max(1, (DateTime.UtcNow - _serviceStartTime).TotalMinutes);
        metrics.RequestsPerMinute = (long)Math.Round(metrics.TotalRequests / uptimeMinutes);

        return metrics;
    }

    private DatabaseMetrics GetDatabaseMetrics()
    {
        var dbAggregators = _aggregators.Where(a => a.Key.StartsWith("database_"));
        var metrics = new DatabaseMetrics();

        foreach (var agg in dbAggregators)
        {
            if (agg.Key.Contains("operations"))
            {
                metrics.TotalQueries += (long)agg.Value.Total;

                if (agg.Key.Contains("success_True"))
                    metrics.SuccessfulQueries += (long)agg.Value.Total;
                else if (agg.Key.Contains("success_False"))
                    metrics.FailedQueries += (long)agg.Value.Total;
            }
            else if (agg.Key.Contains("duration"))
            {
                metrics.AverageQueryTime = agg.Value.Average;
            }
        }

        return metrics;
    }

    private CacheMetrics GetCacheMetrics()
    {
        var cacheAggregators = _aggregators.Where(a => a.Key.StartsWith("cache_"));
        var metrics = new CacheMetrics();

        foreach (var agg in cacheAggregators)
        {
            if (agg.Key.Contains("operations"))
            {
                metrics.TotalOperations += (long)agg.Value.Total;

                if (agg.Key.Contains("hit_True"))
                    metrics.CacheHits += (long)agg.Value.Total;
                else if (agg.Key.Contains("hit_False"))
                    metrics.CacheMisses += (long)agg.Value.Total;
            }
            else if (agg.Key.Contains("duration"))
            {
                metrics.AverageOperationTime = agg.Value.Average;
            }
        }

        metrics.HitRatio = metrics.TotalOperations > 0 ? (double)metrics.CacheHits / metrics.TotalOperations : 0;

        return metrics;
    }

    private ScraperMetrics GetScraperMetrics()
    {
        var scraperAggregators = _aggregators.Where(a => a.Key.StartsWith("scraper_"));
        var metrics = new ScraperMetrics();

        foreach (var agg in scraperAggregators)
        {
            if (agg.Key.Contains("operations"))
            {
                metrics.TotalRuns += (long)agg.Value.Total;

                if (agg.Key.Contains("success_True"))
                    metrics.SuccessfulRuns += (long)agg.Value.Total;
                else if (agg.Key.Contains("success_False"))
                    metrics.FailedRuns += (long)agg.Value.Total;
            }
            else if (agg.Key.Contains("duration"))
            {
                metrics.AverageRunTime = agg.Value.Average;
            }
            else if (agg.Key.Contains("items_processed"))
            {
                metrics.TotalItemsProcessed += (long)agg.Value.Total;
            }
        }

        var scraperUptimeMinutes = Math.Max(1, (DateTime.UtcNow - _serviceStartTime).TotalMinutes);
        metrics.ItemsPerMinute = (long)Math.Round(metrics.TotalItemsProcessed / scraperUptimeMinutes);

        return metrics;
    }

    private ResilienceMetrics GetResilienceMetrics()
    {
        var resilienceAggregators = _aggregators.Where(a => a.Key.StartsWith("resilience_"));
        var metrics = new ResilienceMetrics();

        foreach (var agg in resilienceAggregators)
        {
            if (agg.Key.Contains("circuit_breaker"))
            {
                metrics.TotalCircuitBreakerTrips += (long)agg.Value.Total;
            }
            else if (agg.Key.Contains("retry"))
            {
                metrics.TotalRetries += (long)agg.Value.Total;
                if (agg.Key.Contains("delay"))
                {
                    metrics.AverageRetryDelay = agg.Value.Average;
                }
            }
            else if (agg.Key.Contains("timeout"))
            {
                metrics.TotalTimeouts += (long)agg.Value.Total;
            }
            else if (agg.Key.Contains("fallback"))
            {
                metrics.TotalFallbacks += (long)agg.Value.Total;
            }
        }

        return metrics;
    }

    /// <summary>
    /// Samples CPU usage by comparing total processor time against wall clock time since the last sample.
    /// Called by the aggregation timer (every 60s) so no blocking is needed.
    /// </summary>
    private void SampleCpuUsage()
    {
        try
        {
            var now = DateTime.UtcNow;
            var process = Process.GetCurrentProcess();
            var currentCpuTime = process.TotalProcessorTime;

            if (_lastCpuSampleTime > DateTime.MinValue)
            {
                var elapsedMs = (now - _lastCpuSampleTime).TotalMilliseconds;
                if (elapsedMs > 0)
                {
                    var cpuUsedMs = (currentCpuTime - _lastCpuTime).TotalMilliseconds;
                    _cachedCpuUsage = cpuUsedMs / (Environment.ProcessorCount * elapsedMs) * 100;
                }
            }

            _lastCpuTime = currentCpuTime;
            _lastCpuSampleTime = now;
        }
        catch
        {
            // Leave cached value unchanged on error
        }
    }

    /// <summary>
    /// Returns the most recently sampled CPU usage percentage without blocking.
    /// The value is updated every 60 seconds by the aggregation timer.
    /// </summary>
    private double GetCpuUsage()
    {
        return _cachedCpuUsage;
    }

    private void AggregateMetrics(object? state)
    {
        try
        {
            // Sample CPU usage on each tick (non-blocking, uses time delta since last sample)
            SampleCpuUsage();

            // Clean up old data points (older than 24 hours)
            var cutoff = DateTime.UtcNow.AddHours(-24);

            foreach (var aggregator in _aggregators.Values)
            {
                aggregator.CleanupOldData(cutoff);
            }

            _logger.LogDebug("Metrics aggregation completed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during metrics aggregation");
        }
    }

    private void AppendPrometheusMetric(StringBuilder sb, string name, double value, string help)
    {
        sb.AppendLine($"# HELP {name} {help}");
        sb.AppendLine($"# TYPE {name} gauge");
        sb.AppendLine($"{name} {value}");
        sb.AppendLine();
    }

    public void Dispose()
    {
        _aggregationTimer?.Dispose();
        _meter?.Dispose();
    }
}

public class MetricAggregator
{
    private readonly string _metricName;
    private readonly KeyValuePair<string, object?>[] _tags;
    private readonly List<(DateTime timestamp, double value)> _dataPoints = new();
    private readonly object _lock = new object();

    public MetricAggregator(string metricName, KeyValuePair<string, object?>[] tags)
    {
        _metricName = metricName;
        _tags = tags;
    }

    public double Total { get; private set; }
    public double Average { get; private set; }
    public double Minimum { get; private set; } = double.MaxValue;
    public double Maximum { get; private set; } = double.MinValue;
    public int Count { get; private set; }

    public void AddValue(double value)
    {
        lock (_lock)
        {
            _dataPoints.Add((DateTime.UtcNow, value));

            Total += value;
            Count++;
            Average = Total / Count;

            if (value < Minimum) Minimum = value;
            if (value > Maximum) Maximum = value;
        }
    }

    public List<MetricDataPoint> GetDataPoints(DateTime start, DateTime end)
    {
        lock (_lock)
        {
            return _dataPoints
                .Where(dp => dp.timestamp >= start && dp.timestamp <= end)
                .Select(dp => new MetricDataPoint
                {
                    Timestamp = dp.timestamp,
                    MetricName = _metricName,
                    Value = dp.value,
                    Tags = _tags.ToDictionary(t => t.Key, t => t.Value?.ToString() ?? "")
                })
                .ToList();
        }
    }

    public void CleanupOldData(DateTime cutoff)
    {
        lock (_lock)
        {
            var pointsToRemove = _dataPoints.Where(dp => dp.timestamp < cutoff).ToList();
            foreach (var point in pointsToRemove)
            {
                _dataPoints.Remove(point);
            }
        }
    }
}