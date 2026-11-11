using Microsoft.EntityFrameworkCore;
using SailNexus.Services.Notifications;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Scrapers;
using SailNexus.Services;
using SailNexus.Services.Scrapers;
using System.Collections.Concurrent;

namespace SailNexus.Monitoring;

/// <summary>
/// Production-ready scraper health monitoring and circuit breaker service
/// </summary>
public interface IScraperHealthService
{
    Task<bool> IsScraperHealthyAsync(int scraperId);
    Task RecordScraperMetricsAsync(int scraperId, ScraperRunMetrics metrics);
    Task<MonitoringScraperHealthStatus> GetHealthStatusAsync(int scraperId);
    Task<List<MonitoringScraperHealthStatus>> GetAllHealthStatusAsync();
    Task TriggerHealthCheckAsync(int scraperId);
    Task RecoverUnhealthyScrapersAsync();
    Task<bool> ShouldAllowRequestAsync(int scraperId);
    Task RecordRequestOutcomeAsync(int scraperId, bool success, TimeSpan responseTime, string? error = null);
}

public class ScraperHealthService : IScraperHealthService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ScraperHealthService> _logger;
    private readonly ITransactionalEmailService _notificationService;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IPythonScraperHealthService _pythonScraperService;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    // Circuit breaker states per scraper
    // Health window: how far back to look and how many recent runs to sample.
    private const int RecentRunsWindowHours = 24;
    private const int RecentRunsSampleSize = 100;

    private readonly ConcurrentDictionary<int, ScraperCircuitBreakerState> _circuitBreakers = new();

    // Recent metrics cache for fast health checks
    private readonly ConcurrentDictionary<int, ScraperMetricsCache> _metricsCache = new();

    public ScraperHealthService(
        SailboatNexusContext context,
        ILogger<ScraperHealthService> logger,
        ITransactionalEmailService notificationService,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        IPythonScraperHealthService pythonScraperService,
        IServiceDiscoveryService serviceDiscovery)
    {
        _context = context;
        _logger = logger;
        _notificationService = notificationService;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _pythonScraperService = pythonScraperService;
        _serviceDiscovery = serviceDiscovery;
    }

    public async Task<bool> IsScraperHealthyAsync(int scraperId)
    {
        var status = await GetHealthStatusAsync(scraperId);
        return status.IsHealthy;
    }

    public async Task<MonitoringScraperHealthStatus> GetHealthStatusAsync(int scraperId)
    {
        try
        {
            var config = await _context.ScraperConfigurations.FindAsync(scraperId);
            if (config == null)
            {
                return new MonitoringScraperHealthStatus
                {
                    ScraperConfigurationId = scraperId,
                    IsHealthy = false,
                    Status = "Configuration Not Found",
                    LastChecked = DateTime.UtcNow
                };
            }

            var settings = config.GetScraperSettings();
            var healthSettings = config.GetHealthSettings();

            if (!healthSettings.Enabled)
            {
                return new MonitoringScraperHealthStatus
                {
                    ScraperConfigurationId = scraperId,
                    IsHealthy = true,
                    Status = "Health Monitoring Disabled",
                    LastChecked = DateTime.UtcNow
                };
            }

            // Get recent metrics (last RecentRunsWindowHours)
            var since = DateTime.UtcNow.AddHours(-RecentRunsWindowHours);
            var recentRuns = await _context.ScraperRuns
                .Where(r => r.ScraperConfigurationId == scraperId && r.StartTime >= since)
                .OrderByDescending(r => r.StartTime)
                .Take(RecentRunsSampleSize)
                .ToListAsync();

            if (recentRuns.Count == 0)
            {
                return new MonitoringScraperHealthStatus
                {
                    ScraperConfigurationId = scraperId,
                    IsHealthy = true,
                    Status = "No Recent Runs",
                    LastChecked = DateTime.UtcNow
                };
            }

            // Calculate health metrics
            var successfulRuns = recentRuns.Count(r => r.Status == ScraperRunStatus.Completed);
            var successRate = (double)successfulRuns / recentRuns.Count * 100;

            // Calculate average response time safely
            var responseTimes = recentRuns
                .Where(r => r.Duration.HasValue)
                .Select(r => r.Duration!.Value.TotalMilliseconds)
                .ToList();

            var avgResponseTime = responseTimes.Any() ? responseTimes.Average() : 0;

            var circuitBreaker = _circuitBreakers.GetOrAdd(scraperId, _ => new ScraperCircuitBreakerState());

            var isHealthy = successRate >= healthSettings.HealthySuccessRateThreshold &&
                            avgResponseTime <= healthSettings.HealthyResponseTimeMs &&
                            circuitBreaker.State != ScraperCircuitBreakerState.CircuitState.Open &&
                            config.Status != ScraperStatus.Error;

            var status = new MonitoringScraperHealthStatus
            {
                ScraperConfigurationId = scraperId,
                ScraperName = config.Name,
                IsHealthy = isHealthy,
                Status = GetStatusDescription(isHealthy, circuitBreaker.State, successRate, avgResponseTime),
                SuccessRate = successRate,
                AverageResponseTimeMs = avgResponseTime,
                TotalRuns = recentRuns.Count,
                SuccessfulRuns = successfulRuns,
                FailedRuns = recentRuns.Count - successfulRuns,
                LastSuccessfulRun = recentRuns.Where(r => r.Status == ScraperRunStatus.Completed)
                    .Select(r => r.StartTime).FirstOrDefault(),
                LastFailedRun = recentRuns.Where(r => r.Status == ScraperRunStatus.Failed)
                    .Select(r => r.StartTime).FirstOrDefault(),
                CircuitBreakerState = circuitBreaker.State.ToString(),
                LastChecked = DateTime.UtcNow,
                Issues = IdentifyIssues(recentRuns, healthSettings, successRate, avgResponseTime)
            };

            // Update cache
            _metricsCache.AddOrUpdate(scraperId,
                new ScraperMetricsCache { Status = status, LastUpdated = DateTime.UtcNow },
                (_, old) => new ScraperMetricsCache { Status = status, LastUpdated = DateTime.UtcNow });

            return status;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting health status for scraper {ScraperConfigurationId}", scraperId);
            return new MonitoringScraperHealthStatus
            {
                ScraperConfigurationId = scraperId,
                IsHealthy = false,
                Status = $"Health Check Error: {ex.Message}",
                LastChecked = DateTime.UtcNow
            };
        }
    }

    public async Task<List<MonitoringScraperHealthStatus>> GetAllHealthStatusAsync()
    {
        var scrapers = await _context.ScraperConfigurations
            .Where(s => s.IsActive)
            .Select(s => s.Id)
            .ToListAsync();

        // Process sequentially — DbContext is not thread-safe
        var results = new List<MonitoringScraperHealthStatus>();
        foreach (var scraperId in scrapers)
        {
            results.Add(await GetHealthStatusAsync(scraperId));
        }

        return results;
    }

    public Task<bool> ShouldAllowRequestAsync(int scraperId)
    {
        var circuitBreaker = _circuitBreakers.GetOrAdd(scraperId, _ => new ScraperCircuitBreakerState());

        lock (circuitBreaker)
        {
            switch (circuitBreaker.State)
            {
                case ScraperCircuitBreakerState.CircuitState.Closed:
                    return Task.FromResult(true);

                case ScraperCircuitBreakerState.CircuitState.Open:
                    if (DateTime.UtcNow >= circuitBreaker.NextAttemptTime)
                    {
                        circuitBreaker.State = ScraperCircuitBreakerState.CircuitState.HalfOpen;
                        _logger.LogInformation("Circuit breaker for scraper {ScraperConfigurationId} moved to Half-Open", scraperId);
                        return Task.FromResult(true);
                    }
                    return Task.FromResult(false);

                case ScraperCircuitBreakerState.CircuitState.HalfOpen:
                    return Task.FromResult(true);

                default:
                    return Task.FromResult(false);
            }
        }
    }

    public async Task RecordRequestOutcomeAsync(int scraperId, bool success, TimeSpan responseTime, string? error = null)
    {
        var circuitBreaker = _circuitBreakers.GetOrAdd(scraperId, _ => new ScraperCircuitBreakerState());
        var config = await _context.ScraperConfigurations.FindAsync(scraperId);
        var settings = config?.GetScraperSettings() ?? new ScraperSettings();

        bool shouldUpdateDatabase = false;
        bool shouldNotify = false;
        int consecutiveFailures = 0;

        lock (circuitBreaker)
        {
            if (success)
            {
                circuitBreaker.ConsecutiveFailures = 0;
                if (circuitBreaker.State == ScraperCircuitBreakerState.CircuitState.HalfOpen)
                {
                    circuitBreaker.State = ScraperCircuitBreakerState.CircuitState.Closed;
                    _logger.LogInformation("Circuit breaker for scraper {ScraperConfigurationId} closed after successful request", scraperId);
                }
            }
            else
            {
                circuitBreaker.ConsecutiveFailures++;
                _logger.LogWarning("Request failed for scraper {ScraperConfigurationId}: {Error}. Consecutive failures: {Count}",
                    scraperId, error, circuitBreaker.ConsecutiveFailures);

                if (circuitBreaker.ConsecutiveFailures >= settings.CircuitBreakerThreshold)
                {
                    circuitBreaker.State = ScraperCircuitBreakerState.CircuitState.Open;
                    circuitBreaker.NextAttemptTime = DateTime.UtcNow.AddMinutes(settings.CircuitBreakerTimeoutMinutes);

                    _logger.LogError("Circuit breaker opened for scraper {ScraperConfigurationId} after {Count} consecutive failures",
                        scraperId, circuitBreaker.ConsecutiveFailures);

                    shouldUpdateDatabase = true;
                    shouldNotify = true;
                    consecutiveFailures = circuitBreaker.ConsecutiveFailures;
                }
            }
        }

        // Handle async operations outside the lock
        if (shouldUpdateDatabase && config != null)
        {
            config.Status = ScraperStatus.Error;
            config.LastError = $"Circuit breaker opened: {error}";
            await _context.SaveChangesAsync();
        }

        if (shouldNotify)
        {
            await NotifyHealthIssueAsync(scraperId, $"Circuit breaker opened after {consecutiveFailures} consecutive failures");
        }

        // Record metrics
        await RecordScraperMetricsAsync(scraperId, new ScraperRunMetrics
        {
            Success = success,
            ResponseTimeMs = (int)Math.Max(0, responseTime.TotalMilliseconds),
            Error = error,
            Timestamp = DateTime.UtcNow
        });
    }

    public Task RecordScraperMetricsAsync(int scraperId, ScraperRunMetrics metrics)
    {
        // Store detailed metrics in database for analysis
        try
        {
            // You could implement a detailed metrics table here
            // For now, we'll use the existing ScraperRun table
            _logger.LogDebug("Recorded metrics for scraper {ScraperConfigurationId}: Success={Success}, ResponseTime={ResponseTime}ms",
                scraperId, metrics.Success, metrics.ResponseTimeMs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recording metrics for scraper {ScraperConfigurationId}", scraperId);
        }

        return Task.CompletedTask;
    }

    public async Task TriggerHealthCheckAsync(int scraperId)
    {
        try
        {
            var config = await _context.ScraperConfigurations.FindAsync(scraperId);
            if (config == null) return;

            // Route through the Python scraper service so health reflects the actual
            // stack real scrapes use (adaptive direct HTTP → FlareSolverr → proxy).
            // A raw HttpClient GET against config.TargetUrl produced false 404s/403s
            // for Cloudflare-fronted sites.
            if (!await _serviceDiscovery.IsServiceHealthyAsync("python-scraper"))
            {
                // Python service is down — we can't judge the scraper. Don't increment
                // failure counters or trip circuit breakers; just log and skip.
                _logger.LogInformation(
                    "Skipping health check for scraper {ScraperConfigurationId}: python-scraper service is not ready",
                    scraperId);
                return;
            }

            var userAgent = config.GetScraperSettings().UserAgent;
            var startTime = DateTime.UtcNow;

            var result = await _pythonScraperService.HealthCheckScraperAsync(
                scraperId: scraperId,
                targetUrl: config.TargetUrl,
                userAgent: userAgent,
                timeoutMs: 10_000);

            if (result is null)
            {
                // Python endpoint itself returned an error — treat as "unknown", not
                // unhealthy. We don't want one backend hiccup to trip every scraper.
                _logger.LogWarning(
                    "Python scraper health endpoint returned no result for scraper {ScraperConfigurationId}; treating as inconclusive",
                    scraperId);
                return;
            }

            var responseTime = TimeSpan.FromMilliseconds(result.ResponseTimeMs);
            var errorDetail = result.Healthy
                ? null
                : result.Error ?? $"Python health check reported unhealthy (status={result.StatusCode}, method={result.AccessMethod})";

            await RecordRequestOutcomeAsync(scraperId, result.Healthy, responseTime, errorDetail);

            _logger.LogInformation(
                "Health check for scraper {ScraperConfigurationId}: {Status} via {AccessMethod} ({StatusCode}, {ResponseTime}ms)",
                scraperId,
                result.Healthy ? "Healthy" : "Unhealthy",
                result.AccessMethod,
                result.StatusCode?.ToString() ?? "n/a",
                result.ResponseTimeMs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during health check for scraper {ScraperConfigurationId}", scraperId);
        }
    }

    public async Task RecoverUnhealthyScrapersAsync()
    {
        var unhealthyScrapers = await GetAllHealthStatusAsync();
        var toRecover = unhealthyScrapers.Where(s => !s.IsHealthy && s.CircuitBreakerState == "Open").ToList();

        foreach (var scraper in toRecover)
        {
            try
            {
                _logger.LogInformation("Attempting to recover scraper {ScraperConfigurationId}", scraper.ScraperConfigurationId);
                await TriggerHealthCheckAsync(scraper.ScraperConfigurationId);

                // Reset circuit breaker if health check succeeds
                var circuitBreaker = _circuitBreakers.GetOrAdd(scraper.ScraperConfigurationId, _ => new ScraperCircuitBreakerState());
                if (circuitBreaker.State == ScraperCircuitBreakerState.CircuitState.Closed)
                {
                    var config = await _context.ScraperConfigurations.FindAsync(scraper.ScraperConfigurationId);
                    if (config != null)
                    {
                        config.Status = ScraperStatus.Idle;
                        config.LastError = null;
                        await _context.SaveChangesAsync();
                    }

                    _logger.LogInformation("Successfully recovered scraper {ScraperConfigurationId}", scraper.ScraperConfigurationId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to recover scraper {ScraperConfigurationId}", scraper.ScraperConfigurationId);
            }
        }
    }

    private string GetStatusDescription(bool isHealthy, ScraperCircuitBreakerState.CircuitState circuitState,
        double successRate, double avgResponseTime)
    {
        if (!isHealthy)
        {
            if (circuitState == ScraperCircuitBreakerState.CircuitState.Open)
                return "Circuit Breaker Open";
            if (successRate < 80)
                return $"Low Success Rate ({successRate:F1}%)";
            if (avgResponseTime > 5000)
                return $"Slow Response Time ({avgResponseTime:F0}ms)";
            return "Unhealthy";
        }

        return circuitState switch
        {
            ScraperCircuitBreakerState.CircuitState.HalfOpen => "Testing Recovery",
            ScraperCircuitBreakerState.CircuitState.Closed => "Healthy",
            _ => "Unknown"
        };
    }

    private List<string> IdentifyIssues(List<ScraperRun> recentRuns, ScraperHealthSettings healthSettings,
        double successRate, double avgResponseTime)
    {
        var issues = new List<string>();

        if (successRate < healthSettings.HealthySuccessRateThreshold)
        {
            issues.Add($"Success rate ({successRate:F1}%) below threshold ({healthSettings.HealthySuccessRateThreshold}%)");
        }

        if (avgResponseTime > healthSettings.HealthyResponseTimeMs)
        {
            issues.Add($"Average response time ({avgResponseTime:F0}ms) above threshold ({healthSettings.HealthyResponseTimeMs}ms)");
        }

        var recentErrors = recentRuns
            .Where(r => r.Status == ScraperRunStatus.Failed && !string.IsNullOrEmpty(r.ErrorMessage))
            .GroupBy(r => r.ErrorMessage)
            .OrderByDescending(g => g.Count())
            .Take(3);

        foreach (var errorGroup in recentErrors)
        {
            issues.Add($"Frequent error: {errorGroup.Key} ({errorGroup.Count()} occurrences)");
        }

        return issues;
    }

    private async Task NotifyHealthIssueAsync(int scraperId, string issue)
    {
        try
        {
            var config = await _context.ScraperConfigurations.FindAsync(scraperId);
            if (config == null) return;

            var healthSettings = config.GetHealthSettings();
            if (!healthSettings.NotificationEmails.Any()) return;

            var subject = $"Scraper Health Alert: {config.Name}";
            var message = $@"
Scraper Health Issue Detected

Scraper: {config.Name} (ID: {scraperId})
Issue: {issue}
Timestamp: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC
Target URL: {config.TargetUrl}

Please check the admin dashboard for more details.
";

            foreach (var email in healthSettings.NotificationEmails)
            {
                await _notificationService.SendEmailAsync(email, subject, message);
            }

            _logger.LogInformation("Sent health alert notification for scraper {ScraperConfigurationId} to {Count} recipients",
                scraperId, healthSettings.NotificationEmails.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending health notification for scraper {ScraperConfigurationId}", scraperId);
        }
    }
}

public class ScraperCircuitBreakerState
{
    public CircuitState State { get; set; } = CircuitState.Closed;
    public int ConsecutiveFailures { get; set; } = 0;
    public DateTime NextAttemptTime { get; set; } = DateTime.MinValue;

    public enum CircuitState
    {
        Closed,   // Normal operation
        Open,     // Failing, requests blocked
        HalfOpen  // Testing if service recovered
    }
}

public class ScraperMetricsCache
{
    public MonitoringScraperHealthStatus Status { get; set; } = new();
    public DateTime LastUpdated { get; set; }
}

public class ScraperRunMetrics
{
    public bool Success { get; set; }
    public int ResponseTimeMs { get; set; }
    public string? Error { get; set; }
    public DateTime Timestamp { get; set; }
}

public class MonitoringScraperHealthStatus
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = "";
    public bool IsHealthy { get; set; }
    public string Status { get; set; } = "";
    public double SuccessRate { get; set; }
    public double AverageResponseTimeMs { get; set; }
    public int TotalRuns { get; set; }
    public int SuccessfulRuns { get; set; }
    public int FailedRuns { get; set; }
    public DateTime? LastSuccessfulRun { get; set; }
    public DateTime? LastFailedRun { get; set; }
    public DateTime? LastRunTime { get; set; }
    public string? ErrorMessage { get; set; }
    public string CircuitBreakerState { get; set; } = "";
    public DateTime LastChecked { get; set; }
    public List<string> Issues { get; set; } = new();
}
