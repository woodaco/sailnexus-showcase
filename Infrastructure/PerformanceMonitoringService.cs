using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Monitoring;
using StackExchange.Redis;
using Microsoft.Data.SqlClient;
using System.Diagnostics;

namespace SailNexus.Infrastructure;

public class PerformanceMonitoringService : IPerformanceOptimizationService, IDisposable
{
    private readonly ILogger<PerformanceMonitoringService> _logger;
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly IMetricsService _metricsService;
    private readonly ICacheService _cacheService;
    private readonly IConfiguration _configuration;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConnectionMultiplexer _redis;
    private readonly IServiceProvider _serviceProvider;
    private readonly Timer _backgroundAnalysisTimer;

    // Performance data collectors
    private readonly PerformanceCounter? _cpuCounter;
    private readonly PerformanceCounter? _memoryCounter;
    private readonly Dictionary<string, DatabaseQueryTracker> _queryTrackers = new();
    private readonly Dictionary<string, ApiEndpointTracker> _endpointTrackers = new();
    private readonly CachePerformanceTracker? _cacheTracker;
    private readonly object _trackingLock = new object();

    // Configuration
    private readonly TimeSpan _analysisInterval;
    private readonly int _maxTrackedQueries;
    private readonly int _maxTrackedEndpoints;
    private readonly bool _enableDetailedTracking;

    public PerformanceMonitoringService(
        ILogger<PerformanceMonitoringService> logger,
        IStructuredLoggingService structuredLogging,
        IMetricsService metricsService,
        ICacheService cacheService,
        IConfiguration configuration,
        IServiceScopeFactory scopeFactory,
        IConnectionMultiplexer redis,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _structuredLogging = structuredLogging;
        _metricsService = metricsService;
        _cacheService = cacheService;
        _configuration = configuration;
        _scopeFactory = scopeFactory;
        _redis = redis;
        _serviceProvider = serviceProvider;

        // Load configuration
        _analysisInterval = TimeSpan.FromMinutes(_configuration.GetValue<int>("PerformanceMonitoring:AnalysisIntervalMinutes", 5));
        _maxTrackedQueries = _configuration.GetValue<int>("PerformanceMonitoring:MaxTrackedQueries", 1000);
        _maxTrackedEndpoints = _configuration.GetValue<int>("PerformanceMonitoring:MaxTrackedEndpoints", 500);
        _enableDetailedTracking = _configuration.GetValue<bool>("PerformanceMonitoring:EnableDetailedTracking", true);

        // Initialize performance counters
        try
        {
            if (OperatingSystem.IsWindows())
            {
                _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _memoryCounter = new PerformanceCounter("Memory", "Available MBytes");
            }
            _cacheTracker = new CachePerformanceTracker();

            _logger.LogInformation("PerformanceMonitoringService initialized with analysis interval: {Interval}min",
                _analysisInterval.TotalMinutes);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Performance counters not available, using alternative metrics");
            // Fallback to Process-based metrics if performance counters are not available
        }

        // Start background analysis
        _backgroundAnalysisTimer = new Timer(BackgroundAnalysis, null, _analysisInterval, _analysisInterval);
    }

    public async Task<PerformanceAuditResult> PerformPerformanceAuditAsync(CancellationToken cancellationToken = default)
    {
        var correlationId = _structuredLogging.GetCurrentCorrelationId();
        _structuredLogging.LogBusinessOperation("PerformanceAudit", "PerformanceMonitoringService",
            LogLevel.Information, "Starting performance audit", correlationId: correlationId);

        var stopwatch = Stopwatch.StartNew();
        var result = new PerformanceAuditResult();

        try
        {
            // Run analysis sequentially — DbContext is not thread-safe,
            // and Task.Run on shared DbContext causes concurrency crashes
            var dbResult = await AnalyzeDatabasePerformance(cancellationToken);
            var memoryResult = await AnalyzeMemoryUsage(cancellationToken);
            var cacheResult = await AnalyzeCachePerformance(cancellationToken);
            var responseTimeResult = await AnalyzeApiResponseTimes(cancellationToken);
            var bottleneckResult = await IdentifySystemBottlenecks(cancellationToken);
            var gcResult = await AnalyzeGarbageCollectionMetrics(cancellationToken);
            var threadPoolResult = await AnalyzeThreadPoolMetrics(cancellationToken);

            // Build audit result
            result.ModuleResults["Database"] = BuildModuleResult("Database", dbResult);
            result.ModuleResults["Memory"] = BuildModuleResult("Memory", memoryResult);
            result.ModuleResults["Cache"] = BuildModuleResult("Cache", cacheResult);
            result.ModuleResults["ResponseTime"] = BuildModuleResult("ResponseTime", responseTimeResult);
            result.ModuleResults["GarbageCollection"] = BuildModuleResult("GarbageCollection", gcResult);
            result.ModuleResults["ThreadPool"] = BuildModuleResult("ThreadPool", threadPoolResult);

            // Calculate overall performance metrics
            var scores = result.ModuleResults.Values.Select(m => m.Score).ToList();
            result.OverallScore = scores.Any() ? scores.Average() : 0;
            result.OverallPerformanceLevel = DeterminePerformanceLevel(result.OverallScore);

            // Categorize issues by severity
            CategorizePerformanceIssues(result, dbResult, memoryResult, cacheResult, responseTimeResult, bottleneckResult, gcResult, threadPoolResult);

            // Generate actionable recommendations
            result.Recommendations = await GenerateComprehensiveRecommendations(cancellationToken);

            stopwatch.Stop();

            // Record audit metrics
            _metricsService.RecordHistogram("performance_audit_duration", stopwatch.ElapsedMilliseconds);
            await _metricsService.RecordGaugeAsync("performance_overall_score", result.OverallScore);
            await _metricsService.IncrementCounterAsync("performance_audits_completed");

            _structuredLogging.LogBusinessOperation("PerformanceAudit", "PerformanceMonitoringService",
                LogLevel.Information,
                $"Performance audit completed in {stopwatch.ElapsedMilliseconds}ms. Level: {result.OverallPerformanceLevel}, Score: {result.OverallScore:F2}",
                correlationId: correlationId);

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            await _metricsService.IncrementCounterAsync("performance_audit_errors");
            _structuredLogging.LogError(ex, "PerformanceAudit", "PerformanceMonitoringService", "Error during performance audit");

            // Return partial result with error information
            result.CriticalIssues.Add(new PerformanceIssue
            {
                Id = Guid.NewGuid().ToString(),
                Title = "Performance Audit Failed",
                Description = $"Performance audit encountered an error: {ex.Message}",
                Severity = PerformanceSeverity.Critical,
                Category = "System",
                Impact = "Unable to assess system performance",
                ImpactScore = 1.0
            });

            return result;
        }
    }

    public async Task<DatabaseOptimizationResult> OptimizeDatabaseQueriesAsync(CancellationToken cancellationToken = default)
    {
        return await AnalyzeDatabasePerformance(cancellationToken);
    }

    public async Task<MemoryAnalysisResult> AnalyzeMemoryUsageAsync(CancellationToken cancellationToken = default)
    {
        return await AnalyzeMemoryUsage(cancellationToken);
    }

    public async Task<CacheOptimizationResult> OptimizeCacheUsageAsync(CancellationToken cancellationToken = default)
    {
        return await AnalyzeCachePerformance(cancellationToken);
    }

    public async Task<ResponseTimeAnalysisResult> AnalyzeResponseTimesAsync(CancellationToken cancellationToken = default)
    {
        return await AnalyzeApiResponseTimes(cancellationToken);
    }

    public async Task<BottleneckAnalysisResult> IdentifyBottlenecksAsync(CancellationToken cancellationToken = default)
    {
        return await IdentifySystemBottlenecks(cancellationToken);
    }

    public async Task<List<PerformanceRecommendation>> GenerateRecommendationsAsync(CancellationToken cancellationToken = default)
    {
        return await GenerateComprehensiveRecommendations(cancellationToken);
    }

    public async Task<SystemPerformanceMetrics> GetSystemPerformanceMetricsAsync(CancellationToken cancellationToken = default)
    {
        var metrics = new SystemPerformanceMetrics();

        try
        {
            var process = Process.GetCurrentProcess();

            // CPU metrics
            metrics.CpuUsage = await GetCpuUsageAsync();

            // Memory metrics
            metrics.MemoryUsage = process.WorkingSet64;
            metrics.WorkingSet = process.WorkingSet64;
            metrics.PrivateMemory = process.PrivateMemorySize64;
            metrics.VirtualMemory = process.VirtualMemorySize64;

            // Thread metrics
            metrics.ThreadCount = process.Threads.Count;
            metrics.HandleCount = process.HandleCount;

            // Application metrics from metrics service
            var apiMetrics = await _metricsService.GetMetricsSummaryAsync();
            metrics.ResponseTime = apiMetrics.Api.AverageResponseTime;
            metrics.Throughput = apiMetrics.Api.RequestsPerMinute;

            return metrics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error collecting system performance metrics");
            return metrics;
        }
    }

    public async Task<GarbageCollectionOptimizationResult> OptimizeGarbageCollectionAsync(CancellationToken cancellationToken = default)
    {
        return await AnalyzeGarbageCollectionMetrics(cancellationToken);
    }

    public async Task<ThreadPoolAnalysisResult> AnalyzeThreadPoolUsageAsync(CancellationToken cancellationToken = default)
    {
        return await AnalyzeThreadPoolMetrics(cancellationToken);
    }

    // Private implementation methods

    private async Task<DatabaseOptimizationResult> AnalyzeDatabasePerformance(CancellationToken cancellationToken)
    {
        var result = new DatabaseOptimizationResult();

        try
        {
            // Analyze query performance from tracked queries
            lock (_trackingLock)
            {
                var allQueries = _queryTrackers.Values.SelectMany(t => t.GetSlowQueries()).ToList();
                result.SlowQueryDetails = allQueries;
                result.SlowQueries = allQueries.Count;
                result.TotalQueries = _queryTrackers.Values.Sum(t => t.TotalQueries);

                if (allQueries.Any())
                {
                    result.AverageQueryTime = allQueries.Average(q => q.ExecutionTime);
                    result.P95QueryTime = CalculatePercentile(allQueries.Select(q => q.ExecutionTime).ToList(), 0.95);
                    result.P99QueryTime = CalculatePercentile(allQueries.Select(q => q.ExecutionTime).ToList(), 0.99);
                }
            }

            // Check database connection pool status
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var connectionInfo = context.Database.GetDbConnection();
            if (connectionInfo is SqlConnection sqlConnection)
            {
                // Add SQL Server specific optimizations
                result.OptimizationSuggestions.AddRange(await GetSqlServerOptimizationSuggestions());
            }

            // Add Entity Framework specific suggestions
            result.OptimizationSuggestions.AddRange(new[]
            {
                "Use AsSplitQuery() for queries with multiple includes to prevent cartesian explosion",
                "Apply AsNoTracking() for read-only operations to reduce memory usage",
                "Implement query result caching for frequently accessed data",
                "Use pagination (Skip/Take) for large result sets",
                "Consider using raw SQL queries for complex reporting queries",
                "Add database indexes for frequently queried columns",
                "Use compiled queries for repeated operations with parameters",
                "Implement database connection pooling optimization"
            });

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing database performance");
            result.OptimizationSuggestions.Add("Unable to analyze database performance due to error: " + ex.Message);
            return result;
        }
    }

    private Task<MemoryAnalysisResult> AnalyzeMemoryUsage(CancellationToken cancellationToken)
    {
        var result = new MemoryAnalysisResult();

        try
        {
            var process = Process.GetCurrentProcess();

            // Basic memory metrics
            result.TotalMemoryUsage = process.WorkingSet64;
            result.WorkingSetMemory = process.WorkingSet64;
            result.GCMemory = GC.GetTotalMemory(false);

            // GC metrics
            result.Gen0Collections = GC.CollectionCount(0);
            result.Gen1Collections = GC.CollectionCount(1);
            result.Gen2Collections = GC.CollectionCount(2);

            // Memory pressure calculation
            var memoryInfo = GC.GetGCMemoryInfo();
            result.MemoryPressure = memoryInfo.MemoryLoadBytes / (double)memoryInfo.TotalAvailableMemoryBytes;

            // Detect potential memory issues
            if (result.Gen2Collections > 50)
            {
                result.PotentialLeaks.Add(new MemoryLeak
                {
                    Type = "Excessive Gen2 Collections",
                    Description = $"High number of Gen2 collections ({result.Gen2Collections}) indicates memory pressure or potential leaks",
                    MemoryUsage = result.GCMemory,
                    Location = "Managed Heap",
                    Severity = MemoryLeakSeverity.High,
                    Remediation = new List<string>
                    {
                        "Review object lifetime management and disposal patterns",
                        "Implement object pooling for frequently created objects",
                        "Check for event handler memory leaks",
                        "Use memory profiling tools to identify specific leak sources"
                    }
                });
            }

            if (result.MemoryPressure > 0.8)
            {
                result.PotentialLeaks.Add(new MemoryLeak
                {
                    Type = "High Memory Pressure",
                    Description = $"Memory pressure is {result.MemoryPressure:P2}, indicating system is low on available memory",
                    MemoryUsage = memoryInfo.MemoryLoadBytes,
                    Location = "System Memory",
                    Severity = MemoryLeakSeverity.Critical,
                    Remediation = new List<string>
                    {
                        "Reduce memory allocation in hot paths",
                        "Implement more aggressive caching eviction policies",
                        "Consider increasing system memory",
                        "Optimize data structures to use less memory"
                    }
                });
            }

            // Memory optimization suggestions
            result.MemoryOptimizationSuggestions.AddRange(new[]
            {
                "Use ArrayPool<T> for temporary array allocations",
                "Implement object pooling for frequently created objects (StringBuilder, HttpClient, etc.)",
                "Use ReadOnlySpan<T> and Memory<T> for string operations to avoid allocations",
                "Apply proper disposal patterns with using statements and IDisposable",
                "Consider using ValueTask<T> instead of Task<T> for synchronous or cached results",
                "Avoid boxing/unboxing operations in hot paths",
                "Use struct instead of class for small, immutable data types",
                "Implement lazy loading for large objects that may not be accessed"
            });

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing memory usage");
            return Task.FromResult(result);
        }
    }

    private async Task<CacheOptimizationResult> AnalyzeCachePerformance(CancellationToken cancellationToken)
    {
        var result = new CacheOptimizationResult();

        try
        {
            // Get cache statistics
            var cacheStats = await _cacheService.GetStatisticsAsync();
            var cacheHealth = await _cacheService.GetHealthAsync();

            result.HitRate = cacheStats.HitRate;
            result.MissRate = 1 - cacheStats.HitRate;
            result.TotalCacheSize = cacheStats.MemoryUsageBytes;

            // Get Redis-specific metrics if available
            if (_redis.IsConnected)
            {
                var server = _redis.GetServer(_redis.GetEndPoints().First());
                var info = await server.InfoAsync();

                // Parse Redis info for additional metrics
                var memorySection = info.FirstOrDefault(section => section.Key == "memory");
                if (memorySection.Key != null)
                {
                    foreach (var item in memorySection)
                    {
                        if (item.Key == "used_memory" && long.TryParse(item.Value, out var usedMemory))
                        {
                            result.TotalCacheSize = usedMemory;
                        }
                    }
                }
            }

            // Analyze cache performance
            if (result.HitRate < 0.6)
            {
                result.OptimizationSuggestions.Add($"Cache hit rate is low ({result.HitRate:P2}). Consider increasing cache TTL for stable data or implementing cache warming strategies.");
            }

            if (result.TotalCacheSize > 512 * 1024 * 1024) // 512MB
            {
                result.OptimizationSuggestions.Add($"Cache size is large ({result.TotalCacheSize / 1024 / 1024}MB). Consider implementing LRU eviction policies or cache compression.");
            }

            // Cache optimization recommendations
            result.OptimizationSuggestions.AddRange(new[]
            {
                "Implement cache warming for frequently accessed data during application startup",
                "Use cache tags for efficient bulk invalidation of related items",
                "Consider implementing distributed caching for multi-instance deployments",
                "Monitor and optimize cache key expiration strategies based on data volatility",
                "Implement cache compression for large objects to reduce memory usage",
                "Use cache-aside pattern with circuit breaker for cache failures",
                "Implement cache metrics and alerting for performance monitoring"
            });

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing cache performance");
            result.OptimizationSuggestions.Add("Unable to analyze cache performance: " + ex.Message);
            return result;
        }
    }

    private async Task<ResponseTimeAnalysisResult> AnalyzeApiResponseTimes(CancellationToken cancellationToken)
    {
        var result = new ResponseTimeAnalysisResult();

        try
        {
            // Get metrics from the metrics service
            var apiMetrics = await _metricsService.GetMetricsSummaryAsync();
            result.AverageResponseTime = apiMetrics.Api.AverageResponseTime;

            // Analyze tracked endpoint performance
            lock (_trackingLock)
            {
                var allResponseTimes = new List<double>();

                foreach (var tracker in _endpointTrackers.Values)
                {
                    var endpointMetrics = tracker.GetMetrics();
                    allResponseTimes.AddRange(endpointMetrics.ResponseTimes);

                    result.ResponseTimesByEndpoint[tracker.Endpoint] = endpointMetrics.AverageResponseTime;

                    if (endpointMetrics.AverageResponseTime > 2000) // Slow endpoint threshold
                    {
                        result.SlowEndpoints.Add(new SlowEndpoint
                        {
                            Path = tracker.Endpoint,
                            Method = tracker.Method,
                            AverageResponseTime = endpointMetrics.AverageResponseTime,
                            P95ResponseTime = CalculatePercentile(endpointMetrics.ResponseTimes, 0.95),
                            P99ResponseTime = CalculatePercentile(endpointMetrics.ResponseTimes, 0.99),
                            RequestCount = endpointMetrics.RequestCount,
                            OptimizationSuggestions = GenerateEndpointOptimizationSuggestions(tracker.Endpoint, endpointMetrics)
                        });
                    }
                }

                if (allResponseTimes.Any())
                {
                    result.P50ResponseTime = CalculatePercentile(allResponseTimes, 0.50);
                    result.P95ResponseTime = CalculatePercentile(allResponseTimes, 0.95);
                    result.P99ResponseTime = CalculatePercentile(allResponseTimes, 0.99);
                }
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing API response times");
            return result;
        }
    }

    private async Task<BottleneckAnalysisResult> IdentifySystemBottlenecks(CancellationToken cancellationToken)
    {
        var result = new BottleneckAnalysisResult();

        try
        {
            var systemMetrics = await GetSystemPerformanceMetricsAsync(cancellationToken);

            // CPU bottleneck analysis
            if (systemMetrics.CpuUsage > 80)
            {
                result.Bottlenecks.Add(new PerformanceBottleneck
                {
                    Component = "CPU",
                    Description = $"High CPU utilization detected ({systemMetrics.CpuUsage:F1}%)",
                    Type = BottleneckType.CPU,
                    ImpactScore = Math.Min(systemMetrics.CpuUsage / 100.0, 1.0),
                    Causes = new List<string>
                    {
                        "CPU-intensive operations in request processing",
                        "Inefficient algorithms or loops",
                        "Synchronous operations blocking threads",
                        "Excessive JSON serialization/deserialization"
                    },
                    Solutions = new List<string>
                    {
                        "Profile code to identify CPU hotspots",
                        "Implement async/await patterns for I/O operations",
                        "Use more efficient algorithms and data structures",
                        "Consider caching computed results",
                        "Implement request queuing and throttling"
                    }
                });
            }

            // Memory bottleneck analysis
            if (systemMetrics.MemoryUsage > 2L * 1024 * 1024 * 1024) // 2GB threshold
            {
                result.Bottlenecks.Add(new PerformanceBottleneck
                {
                    Component = "Memory",
                    Description = $"High memory usage detected ({systemMetrics.MemoryUsage / 1024 / 1024}MB)",
                    Type = BottleneckType.Memory,
                    ImpactScore = Math.Min(systemMetrics.MemoryUsage / (4L * 1024 * 1024 * 1024), 1.0),
                    Causes = new List<string>
                    {
                        "Memory leaks in application code",
                        "Large object retention in memory",
                        "Inefficient data structures",
                        "Excessive caching without proper eviction"
                    },
                    Solutions = new List<string>
                    {
                        "Implement object pooling for frequently used objects",
                        "Use memory profiling tools to identify leaks",
                        "Optimize data structures and reduce object lifetime",
                        "Implement proper cache eviction policies"
                    }
                });
            }

            // Response time bottleneck analysis
            if (systemMetrics.ResponseTime > 2000)
            {
                result.Bottlenecks.Add(new PerformanceBottleneck
                {
                    Component = "Response Time",
                    Description = $"Slow response times detected ({systemMetrics.ResponseTime}ms average)",
                    Type = BottleneckType.Database, // Often database-related
                    ImpactScore = Math.Min(systemMetrics.ResponseTime / 5000.0, 1.0),
                    Causes = new List<string>
                    {
                        "Slow database queries without proper indexing",
                        "N+1 query problems in ORM operations",
                        "Network latency to external services",
                        "Inefficient data processing logic"
                    },
                    Solutions = new List<string>
                    {
                        "Optimize database queries and add appropriate indexes",
                        "Implement query result caching",
                        "Use database query profiling tools",
                        "Implement async operations for external service calls",
                        "Add CDN for static content delivery"
                    }
                });
            }

            // Thread pool bottleneck analysis
            ThreadPool.GetAvailableThreads(out int workerThreads, out int completionPortThreads);
            ThreadPool.GetMaxThreads(out int maxWorkerThreads, out int maxCompletionPortThreads);

            var threadUtilization = 1.0 - (double)workerThreads / maxWorkerThreads;
            if (threadUtilization > 0.9)
            {
                result.Bottlenecks.Add(new PerformanceBottleneck
                {
                    Component = "ThreadPool",
                    Description = $"High thread pool utilization ({threadUtilization:P2})",
                    Type = BottleneckType.ThreadPool,
                    ImpactScore = threadUtilization,
                    Causes = new List<string>
                    {
                        "Blocking synchronous operations on thread pool threads",
                        "Long-running operations consuming thread pool threads",
                        "Inefficient async/await usage",
                        "Deadlocks or thread contention"
                    },
                    Solutions = new List<string>
                    {
                        "Use ConfigureAwait(false) in library code",
                        "Avoid blocking on async operations (use await instead of .Result)",
                        "Use Task.Run for CPU-bound work",
                        "Implement proper async patterns throughout the application"
                    }
                });
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error identifying system bottlenecks");
            return result;
        }
    }

    private Task<GarbageCollectionOptimizationResult> AnalyzeGarbageCollectionMetrics(CancellationToken cancellationToken)
    {
        var result = new GarbageCollectionOptimizationResult();

        try
        {
            result.Gen0Collections = GC.CollectionCount(0);
            result.Gen1Collections = GC.CollectionCount(1);
            result.Gen2Collections = GC.CollectionCount(2);
            result.TotalMemoryAllocated = GC.GetTotalMemory(false);

            var gcInfo = GC.GetGCMemoryInfo();
            result.LargeObjectHeapSize = gcInfo.HeapSizeBytes;
            result.GCPressure = gcInfo.MemoryLoadBytes / (double)gcInfo.TotalAvailableMemoryBytes;

            // Calculate GC efficiency metrics
            var totalCollections = result.Gen0Collections + result.Gen1Collections + result.Gen2Collections;
            if (totalCollections > 0)
            {
                var gen2Ratio = (double)result.Gen2Collections / totalCollections;
                if (gen2Ratio > 0.1) // More than 10% Gen2 collections indicates issues
                {
                    result.GCOptimizationSuggestions.Add($"High ratio of Gen2 collections ({gen2Ratio:P2}). This indicates objects are living too long or there are memory leaks.");
                }
            }

            if (result.GCPressure > 0.7)
            {
                result.GCOptimizationSuggestions.Add($"High GC pressure ({result.GCPressure:P2}) indicates the system is low on memory and GC is working hard to free space.");
            }

            // GC optimization suggestions
            result.GCOptimizationSuggestions.AddRange(new[]
            {
                "Use object pooling (ObjectPool<T>) to reduce allocations in hot paths",
                "Implement proper disposal patterns for all IDisposable objects",
                "Avoid large object allocations (>85KB) where possible",
                "Use struct instead of class for small, immutable data types",
                "Implement streaming for large data processing instead of loading everything into memory",
                "Use ArrayPool<T> for temporary array allocations",
                "Consider using unsafe code for performance-critical operations that require manual memory management",
                "Monitor GC metrics in production and set up alerts for anomalies"
            });

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing garbage collection metrics");
            return Task.FromResult(result);
        }
    }

    private Task<ThreadPoolAnalysisResult> AnalyzeThreadPoolMetrics(CancellationToken cancellationToken)
    {
        var result = new ThreadPoolAnalysisResult();

        try
        {
            ThreadPool.GetAvailableThreads(out int workerThreads, out int completionPortThreads);
            ThreadPool.GetMaxThreads(out int maxWorkerThreads, out int maxCompletionPortThreads);
            ThreadPool.GetMinThreads(out int minWorkerThreads, out int minCompletionPortThreads);

            result.WorkerThreads = workerThreads;
            result.CompletionPortThreads = completionPortThreads;
            result.MaxWorkerThreads = maxWorkerThreads;
            result.MaxCompletionPortThreads = maxCompletionPortThreads;
            result.ThreadPoolUtilization = 1.0 - (double)workerThreads / maxWorkerThreads;

            // Analyze thread pool health
            if (result.ThreadPoolUtilization > 0.8)
            {
                result.ThreadPoolOptimizationSuggestions.Add($"High thread pool utilization ({result.ThreadPoolUtilization:P2}). This may cause request queuing and increased latency.");
            }

            if (workerThreads < minWorkerThreads * 1.5)
            {
                result.ThreadPoolOptimizationSuggestions.Add("Low number of available worker threads. Consider investigating blocked or long-running operations.");
            }

            // Thread pool optimization suggestions
            result.ThreadPoolOptimizationSuggestions.AddRange(new[]
            {
                "Use ConfigureAwait(false) in library code to avoid unnecessary context switching",
                "Avoid blocking on async operations (use await instead of .Result or .Wait())",
                "Use Task.Run for CPU-bound work to avoid blocking I/O threads",
                "Consider using dedicated threads for long-running background operations",
                "Monitor thread pool queue length using performance counters",
                "Implement proper cancellation tokens for long-running operations",
                "Use async/await patterns consistently throughout the application",
                "Avoid creating threads manually when the thread pool can be used"
            });

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing thread pool metrics");
            return Task.FromResult(result);
        }
    }

    // Helper methods and background processing

    private void BackgroundAnalysis(object? state)
    {
        _ = BackgroundAnalysisInternalAsync();
    }

    private async Task BackgroundAnalysisInternalAsync()
    {
        try
        {
            // Perform lightweight background analysis
            var metrics = await GetSystemPerformanceMetricsAsync();

            // Record metrics
            await _metricsService.RecordGaugeAsync("system_cpu_usage", metrics.CpuUsage);
            await _metricsService.RecordGaugeAsync("system_memory_usage", metrics.MemoryUsage);
            await _metricsService.RecordGaugeAsync("system_response_time", metrics.ResponseTime);
            await _metricsService.RecordGaugeAsync("system_thread_count", metrics.ThreadCount);

            // Check for performance alerts
            await CheckPerformanceAlerts(metrics);

        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in background performance analysis");
        }
    }

    private async Task CheckPerformanceAlerts(SystemPerformanceMetrics metrics)
    {
        var alerts = new List<string>();

        if (metrics.CpuUsage > 90)
            alerts.Add($"Critical: CPU usage is {metrics.CpuUsage:F1}%");

        if (metrics.MemoryUsage > 3L * 1024 * 1024 * 1024) // 3GB
            alerts.Add($"Critical: Memory usage is {metrics.MemoryUsage / 1024 / 1024}MB");

        if (metrics.ResponseTime > 5000)
            alerts.Add($"Critical: Average response time is {metrics.ResponseTime}ms");

        foreach (var alert in alerts)
        {
            _structuredLogging.LogError(null, "PerformanceAlert", "PerformanceMonitoringService", alert);
            await _metricsService.IncrementCounterAsync("performance_alerts_triggered");
        }
    }

    private async Task<double> GetCpuUsageAsync()
    {
        if (OperatingSystem.IsWindows() && _cpuCounter != null)
        {
            try
            {
                return _cpuCounter.NextValue();
            }
            catch
            {
                // Fallback to process-based measurement
            }
        }

        // Fallback CPU measurement using Process
        var process = Process.GetCurrentProcess();
        var startTime = DateTime.UtcNow;
        var startCpuUsage = process.TotalProcessorTime;

        await Task.Delay(1000);

        var endTime = DateTime.UtcNow;
        var endCpuUsage = process.TotalProcessorTime;

        var cpuUsedMs = (endCpuUsage - startCpuUsage).TotalMilliseconds;
        var totalMsPassed = (endTime - startTime).TotalMilliseconds;
        var cpuUsageTotal = cpuUsedMs / (Environment.ProcessorCount * totalMsPassed);

        return Math.Min(cpuUsageTotal * 100, 100); // Cap at 100%
    }

    private double CalculatePercentile(List<double> values, double percentile)
    {
        if (!values.Any()) return 0;

        values.Sort();
        var index = (int)Math.Ceiling(values.Count * percentile) - 1;
        index = Math.Max(0, Math.Min(index, values.Count - 1));

        return values[index];
    }

    private PerformanceLevel DeterminePerformanceLevel(double score)
    {
        return score switch
        {
            >= 95 => PerformanceLevel.Excellent,
            >= 85 => PerformanceLevel.Good,
            >= 70 => PerformanceLevel.Fair,
            >= 50 => PerformanceLevel.Poor,
            _ => PerformanceLevel.Critical
        };
    }

    private Task<List<PerformanceRecommendation>> GenerateComprehensiveRecommendations(CancellationToken cancellationToken)
    {
        var recommendations = new List<PerformanceRecommendation>();

        // Database optimization recommendations
        recommendations.Add(new PerformanceRecommendation
        {
            Title = "Optimize Entity Framework Queries",
            Description = "Implement query optimization patterns to reduce database load and improve response times",
            Priority = PerformancePriority.High,
            Category = "Database",
            Steps = new List<string>
            {
                "Review all Entity Framework queries with multiple Include() statements",
                "Add AsSplitQuery() to prevent cartesian product issues",
                "Apply AsNoTracking() for read-only operations",
                "Implement selective field projection instead of loading full entities",
                "Add appropriate database indexes for frequently queried columns",
                "Use compiled queries for repeated operations with parameters"
            },
            ExpectedImprovement = "30-50% reduction in database response times",
            EstimatedEffort = "2-4 hours per major query optimization",
            ImpactScore = 0.8
        });

        // Memory optimization recommendations
        recommendations.Add(new PerformanceRecommendation
        {
            Title = "Implement Memory Optimization Patterns",
            Description = "Reduce memory allocations and GC pressure through modern .NET optimization techniques",
            Priority = PerformancePriority.Medium,
            Category = "Memory",
            Steps = new List<string>
            {
                "Implement ObjectPool<T> for frequently created objects (StringBuilder, MemoryStream)",
                "Use ArrayPool<T> for temporary array allocations in hot paths",
                "Replace string concatenation with StringBuilder or span-based operations",
                "Implement proper IDisposable patterns with using statements",
                "Use ReadOnlySpan<T> and Memory<T> for string operations",
                "Profile memory usage to identify specific allocation hotspots"
            },
            ExpectedImprovement = "20-35% reduction in memory allocations and GC overhead",
            EstimatedEffort = "3-5 hours implementation across codebase",
            ImpactScore = 0.6
        });

        // Caching recommendations
        recommendations.Add(new PerformanceRecommendation
        {
            Title = "Enhanced Distributed Caching Strategy",
            Description = "Optimize caching patterns for better hit rates and reduced latency",
            Priority = PerformancePriority.Medium,
            Category = "Cache",
            Steps = new List<string>
            {
                "Implement cache warming strategies for frequently accessed data",
                "Add cache tags for efficient bulk invalidation",
                "Implement cache compression for large objects",
                "Set up cache metrics and monitoring dashboards",
                "Optimize cache key expiration based on data volatility patterns",
                "Implement cache-aside pattern with circuit breaker for resilience"
            },
            ExpectedImprovement = "15-25% improvement in response times for cached endpoints",
            EstimatedEffort = "4-6 hours for caching improvements",
            ImpactScore = 0.5
        });

        // API optimization recommendations
        recommendations.Add(new PerformanceRecommendation
        {
            Title = "API Response Optimization",
            Description = "Optimize API responses through compression, pagination, and async patterns",
            Priority = PerformancePriority.Medium,
            Category = "API",
            Steps = new List<string>
            {
                "Enable response compression (Gzip/Brotli) for JSON responses",
                "Implement consistent pagination across all list endpoints",
                "Add response caching headers for static or semi-static content",
                "Use async/await patterns consistently in all controllers",
                "Implement request/response middleware for performance logging",
                "Add API rate limiting to prevent abuse and resource exhaustion"
            },
            ExpectedImprovement = "10-20% reduction in response sizes and improved scalability",
            EstimatedEffort = "2-3 hours for API-wide improvements",
            ImpactScore = 0.4
        });

        // Background processing recommendations
        recommendations.Add(new PerformanceRecommendation
        {
            Title = "Background Processing Optimization",
            Description = "Optimize background jobs and scheduled tasks for better resource utilization",
            Priority = PerformancePriority.Low,
            Category = "Background",
            Steps = new List<string>
            {
                "Review and optimize Hangfire job configurations",
                "Implement job queues with appropriate concurrency limits",
                "Add job monitoring and failure handling",
                "Use cancellation tokens for long-running background operations",
                "Implement job batching for bulk operations",
                "Set up job performance metrics and alerting"
            },
            ExpectedImprovement = "Better resource utilization and reduced job failure rates",
            EstimatedEffort = "3-4 hours for background job optimization",
            ImpactScore = 0.3
        });

        return Task.FromResult(recommendations);
    }

    private PerformanceModuleResult BuildModuleResult(string moduleName, object analysisResult)
    {
        var result = new PerformanceModuleResult { ModuleName = moduleName };

        switch (analysisResult)
        {
            case DatabaseOptimizationResult dbResult:
                result.Score = CalculateDatabaseScore(dbResult);
                result.IsOptimal = dbResult.SlowQueries < 5 && dbResult.AverageQueryTime < 100;
                result.Issues = dbResult.SlowQueryDetails.Select(q => $"Slow query: {q.QueryText.Substring(0, Math.Min(50, q.QueryText.Length))}...").ToList();
                result.Recommendations = dbResult.OptimizationSuggestions;
                break;

            case MemoryAnalysisResult memResult:
                result.Score = CalculateMemoryScore(memResult);
                result.IsOptimal = memResult.MemoryPressure < 0.7 && memResult.PotentialLeaks.Count == 0;
                result.Issues = memResult.PotentialLeaks.Select(l => l.Description).ToList();
                result.Recommendations = memResult.MemoryOptimizationSuggestions;
                break;

            case CacheOptimizationResult cacheResult:
                result.Score = cacheResult.HitRate * 100;
                result.IsOptimal = cacheResult.HitRate > 0.8;
                result.Issues = cacheResult.UnderutilizedCaches.Select(c => $"Underutilized cache: {c}").ToList();
                result.Recommendations = cacheResult.OptimizationSuggestions;
                break;

            default:
                result.Score = 50; // Default neutral score
                result.IsOptimal = false;
                break;
        }

        return result;
    }

    private double CalculateDatabaseScore(DatabaseOptimizationResult result)
    {
        var score = 100.0;

        // Penalize for slow queries
        if (result.AverageQueryTime > 50) score -= 10;
        if (result.AverageQueryTime > 100) score -= 20;
        if (result.AverageQueryTime > 500) score -= 30;

        // Penalize for number of slow queries
        score -= Math.Min(result.SlowQueries * 5, 40);

        return Math.Max(0, score);
    }

    private double CalculateMemoryScore(MemoryAnalysisResult result)
    {
        var score = 100.0;

        // Penalize for memory pressure
        if (result.MemoryPressure > 0.5) score -= 10;
        if (result.MemoryPressure > 0.7) score -= 25;
        if (result.MemoryPressure > 0.9) score -= 40;

        // Penalize for GC collections
        if (result.Gen2Collections > 20) score -= 10;
        if (result.Gen2Collections > 50) score -= 20;

        // Penalize for potential leaks
        score -= result.PotentialLeaks.Count * 5;

        return Math.Max(0, score);
    }

    private void CategorizePerformanceIssues(PerformanceAuditResult result, params object[] analysisResults)
    {
        foreach (var analysisResult in analysisResults)
        {
            switch (analysisResult)
            {
                case DatabaseOptimizationResult dbResult:
                    foreach (var slowQuery in dbResult.SlowQueryDetails)
                    {
                        var severity = slowQuery.ExecutionTime switch
                        {
                            > 2000 => PerformanceSeverity.Critical,
                            > 1000 => PerformanceSeverity.High,
                            > 500 => PerformanceSeverity.Medium,
                            _ => PerformanceSeverity.Low
                        };

                        var issue = new PerformanceIssue
                        {
                            Id = Guid.NewGuid().ToString(),
                            Title = "Slow Database Query",
                            Description = $"Query executing in {slowQuery.ExecutionTime}ms: {slowQuery.QueryText.Substring(0, Math.Min(100, slowQuery.QueryText.Length))}",
                            Severity = severity,
                            Category = "Database",
                            Impact = $"Query performance impact: {slowQuery.ExecutionTime}ms execution time",
                            ImpactScore = Math.Min(slowQuery.ExecutionTime / 1000.0, 1.0),
                            Remediation = slowQuery.OptimizationSuggestions,
                            Location = $"Table: {slowQuery.Table}, Operation: {slowQuery.Operation}"
                        };

                        AddIssueToCategory(result, issue);
                    }
                    break;

                case MemoryAnalysisResult memResult:
                    foreach (var leak in memResult.PotentialLeaks)
                    {
                        var severity = leak.Severity switch
                        {
                            MemoryLeakSeverity.Critical => PerformanceSeverity.Critical,
                            MemoryLeakSeverity.High => PerformanceSeverity.High,
                            MemoryLeakSeverity.Medium => PerformanceSeverity.Medium,
                            _ => PerformanceSeverity.Low
                        };

                        var issue = new PerformanceIssue
                        {
                            Id = Guid.NewGuid().ToString(),
                            Title = $"Memory Issue: {leak.Type}",
                            Description = leak.Description,
                            Severity = severity,
                            Category = "Memory",
                            Impact = $"Memory usage: {leak.MemoryUsage / 1024 / 1024}MB",
                            ImpactScore = Math.Min(leak.MemoryUsage / (1024.0 * 1024 * 1024), 1.0),
                            Remediation = leak.Remediation,
                            Location = leak.Location
                        };

                        AddIssueToCategory(result, issue);
                    }
                    break;
            }
        }
    }

    private void AddIssueToCategory(PerformanceAuditResult result, PerformanceIssue issue)
    {
        switch (issue.Severity)
        {
            case PerformanceSeverity.Critical:
                result.CriticalIssues.Add(issue);
                break;
            case PerformanceSeverity.High:
                result.HighIssues.Add(issue);
                break;
            case PerformanceSeverity.Medium:
                result.MediumIssues.Add(issue);
                break;
            default:
                result.LowIssues.Add(issue);
                break;
        }
    }

    private List<string> GenerateEndpointOptimizationSuggestions(string endpoint, EndpointMetrics metrics)
    {
        var suggestions = new List<string>();

        if (metrics.AverageResponseTime > 2000)
        {
            suggestions.Add("Implement response caching for GET requests");
            suggestions.Add("Optimize database queries used in this endpoint");
            suggestions.Add("Consider implementing pagination for large result sets");
        }

        if (metrics.RequestCount > 1000)
        {
            suggestions.Add("This is a high-traffic endpoint - consider additional caching strategies");
            suggestions.Add("Implement rate limiting to prevent abuse");
        }

        suggestions.Add("Add async/await patterns if not already implemented");
        suggestions.Add("Consider using ETags for conditional requests");

        return suggestions;
    }

    private Task<List<string>> GetSqlServerOptimizationSuggestions()
    {
        var suggestions = new List<string>();

        try
        {
            // SQL Server optimization suggestions based on common patterns
            suggestions.AddRange(new[]
            {
                "Review query execution plans to identify missing indexes",
                "Consider adding covering indexes for frequently queried columns",
                "Update table statistics regularly for optimal query plans",
                "Monitor SQL Server wait statistics to identify resource bottlenecks"
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not retrieve SQL Server specific optimization suggestions");
        }

        return Task.FromResult(suggestions);
    }

    public void Dispose()
    {
        _backgroundAnalysisTimer?.Dispose();
        _cpuCounter?.Dispose();
        _memoryCounter?.Dispose();
        _logger.LogInformation("PerformanceMonitoringService disposed");
    }
}

// Supporting classes for tracking

public class DatabaseQueryTracker
{
    private readonly List<SlowQuery> _slowQueries = new();
    private readonly object _lock = new object();
    private int _totalQueries;

    public int TotalQueries => _totalQueries;

    public void RecordQuery(string queryText, double executionTime, string table = "", string operation = "")
    {
        Interlocked.Increment(ref _totalQueries);

        if (executionTime > 100) // Only track slow queries
        {
            lock (_lock)
            {
                _slowQueries.Add(new SlowQuery
                {
                    QueryText = queryText,
                    ExecutionTime = executionTime,
                    ExecutionCount = 1,
                    Table = table,
                    Operation = operation,
                    OptimizationSuggestions = new List<string>
                    {
                        "Consider adding appropriate indexes",
                        "Review query execution plan",
                        "Consider query result caching"
                    }
                });

                // Keep only recent slow queries
                if (_slowQueries.Count > 100)
                {
                    _slowQueries.RemoveAt(0);
                }
            }
        }
    }

    public List<SlowQuery> GetSlowQueries()
    {
        lock (_lock)
        {
            return new List<SlowQuery>(_slowQueries);
        }
    }
}

public class ApiEndpointTracker
{
    private readonly List<double> _responseTimes = new();
    private readonly object _lock = new object();
    private int _requestCount;

    public string Endpoint { get; }
    public string Method { get; }
    public int RequestCount => _requestCount;

    public ApiEndpointTracker(string endpoint, string method)
    {
        Endpoint = endpoint;
        Method = method;
    }

    public void RecordRequest(double responseTime)
    {
        Interlocked.Increment(ref _requestCount);

        lock (_lock)
        {
            _responseTimes.Add(responseTime);

            // Keep only recent response times
            if (_responseTimes.Count > 1000)
            {
                _responseTimes.RemoveAt(0);
            }
        }
    }

    public EndpointMetrics GetMetrics()
    {
        lock (_lock)
        {
            return new EndpointMetrics
            {
                AverageResponseTime = _responseTimes.Any() ? _responseTimes.Average() : 0,
                ResponseTimes = new List<double>(_responseTimes),
                RequestCount = RequestCount
            };
        }
    }
}

public class EndpointMetrics
{
    public double AverageResponseTime { get; set; }
    public List<double> ResponseTimes { get; set; } = new();
    public int RequestCount { get; set; }
}

public class CachePerformanceTracker
{
    // Implementation for cache-specific performance tracking
    // This would integrate with the actual cache service to collect metrics
}
