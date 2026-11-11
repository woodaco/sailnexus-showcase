using Hangfire;
using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Analytics.SystemMetrics;
using SailNexus.DTOs.Common;
using SailNexus.Filters;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Monitoring;
using SailNexus.Services.Analytics;
using SailNexus.Services.SystemMetrics;
using System.Diagnostics;

namespace SailNexus.Controllers.Admin;

[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/analytics")]
[AnalyticsMetrics]
public class AdminAnalyticsController : ControllerBase
{
    private readonly IAdminAnalyticsManager _adminAnalyticsManager;
    private readonly IScraperCrudManager _scraperCrud;
    private readonly IScraperRunQueryManager _scraperRunQueries;
    private readonly IBackgroundJobClient _backgroundJobs;
    private readonly ISystemMetricsProvider _systemMetricsProvider;
    private readonly ICacheService _cacheService;
    private readonly ILogger<AdminAnalyticsController> _logger;

    public AdminAnalyticsController(
        IAdminAnalyticsManager adminAnalyticsManager,
        IScraperCrudManager scraperCrud,
        IScraperRunQueryManager scraperRunQueries,
        IBackgroundJobClient backgroundJobs,
        ISystemMetricsProvider systemMetricsProvider,
        ICacheService cacheService,
        ILogger<AdminAnalyticsController> logger)
    {
        _adminAnalyticsManager = adminAnalyticsManager ?? throw new ArgumentNullException(nameof(adminAnalyticsManager));
        _scraperCrud = scraperCrud ?? throw new ArgumentNullException(nameof(scraperCrud));
        _scraperRunQueries = scraperRunQueries ?? throw new ArgumentNullException(nameof(scraperRunQueries));
        _backgroundJobs = backgroundJobs ?? throw new ArgumentNullException(nameof(backgroundJobs));
        _systemMetricsProvider = systemMetricsProvider ?? throw new ArgumentNullException(nameof(systemMetricsProvider));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// W7-14: async demo warm-up. Returns 202 Accepted immediately with a
    /// Hangfire job id; the actual fan-out (DailyMetrics → MarketTrends →
    /// DealScores → PriceModelRetrain) runs on the maintenance queue and
    /// publishes progress to Redis. Clients poll
    /// <see cref="GetWarmupStatus"/> to see per-step completion.
    /// </summary>
    [HttpPost("warmup")]
    [ProducesResponseType(typeof(ApiResponse<AnalyticsWarmupAcceptedResponse>), 202)]
    public ActionResult<ApiResponse<AnalyticsWarmupAcceptedResponse>> WarmupAnalytics()
    {
        _logger.LogInformation("Analytics warm-up triggered by admin (async)");

        // Two-phase enqueue: stable jobId first, then enqueue with that id so
        // the job can persist its own status under a deterministic Redis key.
        var jobId = Guid.NewGuid().ToString("N");
        var hangfireJobId = _backgroundJobs.Enqueue<AnalyticsWarmupJob>(
            j => j.RunAsync(jobId, CancellationToken.None));

        var accepted = new AnalyticsWarmupAcceptedResponse
        {
            JobId = jobId,
            HangfireJobId = hangfireJobId,
            StatusUrl = Url.Action(nameof(GetWarmupStatus), new { jobId }) ?? $"/api/admin/analytics/warmup/{jobId}/status",
            EnqueuedAt = DateTime.UtcNow,
        };

        Response.Headers["Location"] = accepted.StatusUrl;
        return StatusCode(202, ApiResponse<AnalyticsWarmupAcceptedResponse>.Ok(accepted, "Warm-up enqueued"));
    }

    /// <summary>
    /// W7-14: returns the per-step progress + lifecycle state for an async
    /// warm-up run. The SPA polls this until State reaches Succeeded,
    /// CompletedWithErrors, or Failed.
    /// </summary>
    [HttpGet("warmup/{jobId}/status")]
    [ProducesResponseType(typeof(ApiResponse<AnalyticsWarmupStatus>), 200)]
    [ProducesResponseType(typeof(ApiResponse<AnalyticsWarmupStatus>), 404)]
    public async Task<ActionResult<ApiResponse<AnalyticsWarmupStatus>>> GetWarmupStatus(
        string jobId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(jobId))
        {
            return BadRequest(ApiResponse<AnalyticsWarmupStatus>.ValidationError("jobId is required."));
        }

        var snapshot = await _cacheService.GetAsync<AnalyticsWarmupStatus>(
            AnalyticsWarmupJob.StatusCacheKey(jobId), cancellationToken);

        if (snapshot is null)
        {
            return NotFound(ApiResponse<AnalyticsWarmupStatus>.NotFound(
                $"No warm-up run found for jobId {jobId} — it may have expired or never started."));
        }

        return Ok(ApiResponse<AnalyticsWarmupStatus>.Ok(snapshot));
    }

    [HttpGet("overview")]
    [ProducesResponseType(typeof(ApiResponse<AdminAnalyticsOverview>), 200)]
    [ProducesResponseType(typeof(ApiResponse<AdminAnalyticsOverview>), 500)]
    public async Task<ActionResult<ApiResponse<AdminAnalyticsOverview>>> GetOverview(
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Retrieving admin analytics overview");

            var overview = await _adminAnalyticsManager.GetOverviewAsync(cancellationToken);

            if (overview == null)
            {
                _logger.LogWarning("Analytics overview returned null from admin manager");
                return StatusCode(500, new ApiResponse<AdminAnalyticsOverview>
                {
                    Success = false,
                    Message = "Failed to retrieve analytics overview",
                    Error = new ApiError { Code = "OVERVIEW_NULL", Message = "Analytics overview data is unavailable" }
                });
            }

            _logger.LogInformation("Successfully retrieved analytics overview");
            return Ok(new ApiResponse<AdminAnalyticsOverview>
            {
                Success = true,
                Data = overview,
                Message = "Analytics overview retrieved successfully"
            });
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for analytics overview");
            return BadRequest(new ApiResponse<AdminAnalyticsOverview>
            {
                Success = false,
                Message = "Invalid request parameters",
                Error = new ApiError { Code = "INVALID_ARGUMENTS", Message = ex.Message }
            });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for analytics overview");
            return StatusCode(503, new ApiResponse<AdminAnalyticsOverview>
            {
                Success = false,
                Message = "Analytics service temporarily unavailable",
                Error = new ApiError { Code = "SERVICE_UNAVAILABLE", Message = "Please try again later" }
            });
        }
        catch (TimeoutException ex)
        {
            _logger.LogError(ex, "Timeout retrieving analytics overview");
            return StatusCode(504, new ApiResponse<AdminAnalyticsOverview>
            {
                Success = false,
                Message = "Request timeout",
                Error = new ApiError { Code = "TIMEOUT", Message = "Analytics processing took too long" }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error retrieving analytics overview");

            // Return different error details based on environment
            var errorMessage = _logger.IsEnabled(LogLevel.Debug)
                ? ex.Message
                : "An unexpected error occurred";

            return StatusCode(500, new ApiResponse<AdminAnalyticsOverview>
            {
                Success = false,
                Message = "Error retrieving analytics overview",
                Error = new ApiError { Code = "ANALYTICS_OVERVIEW_ERROR", Message = errorMessage }
            });
        }
    }

    [HttpGet("scrapers")]
    [ProducesResponseType(typeof(ApiResponse<List<ScraperAnalyticsDto>>), 200)]
    [ProducesResponseType(typeof(ApiResponse<List<ScraperAnalyticsDto>>), 500)]
    public async Task<ActionResult<ApiResponse<List<ScraperAnalyticsDto>>>> GetScraperStatistics(
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Retrieving scraper statistics");

            var statistics = await _adminAnalyticsManager.GetScraperStatisticsAsync(cancellationToken);

            if (statistics == null)
            {
                _logger.LogWarning("Scraper statistics returned null");
                statistics = new List<ScraperAnalyticsDto>();
            }

            _logger.LogInformation("Successfully retrieved {Count} scraper statistics", statistics.Count);
            return Ok(new ApiResponse<List<ScraperAnalyticsDto>>
            {
                Success = true,
                Data = statistics,
                Message = $"Retrieved statistics for {statistics.Count} scrapers"
            });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for scraper statistics");
            return StatusCode(503, new ApiResponse<List<ScraperAnalyticsDto>>
            {
                Success = false,
                Message = "Scraper statistics service temporarily unavailable",
                Error = new ApiError { Code = "SERVICE_UNAVAILABLE", Message = "Please try again later" }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error retrieving scraper statistics");

            var errorMessage = _logger.IsEnabled(LogLevel.Debug)
                ? ex.Message
                : "An unexpected error occurred";

            return StatusCode(500, new ApiResponse<List<ScraperAnalyticsDto>>
            {
                Success = false,
                Message = "Error retrieving scraper statistics",
                Error = new ApiError { Code = "SCRAPER_STATS_ERROR", Message = errorMessage }
            });
        }
    }

    [HttpGet("quality")]
    [ProducesResponseType(typeof(ApiResponse<DataQualityAnalyticsDto>), 200)]
    [ProducesResponseType(typeof(ApiResponse<DataQualityAnalyticsDto>), 500)]
    public async Task<ActionResult<ApiResponse<DataQualityAnalyticsDto>>> GetDataQuality(
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Retrieving data quality metrics");

            var result = await _adminAnalyticsManager.GetDataQualityAsync(cancellationToken);

            if (result == null)
            {
                _logger.LogWarning("Data quality metrics returned null");
                return StatusCode(500, new ApiResponse<DataQualityAnalyticsDto>
                {
                    Success = false,
                    Message = "Failed to retrieve data quality metrics",
                    Error = new ApiError { Code = "QUALITY_NULL", Message = "Data quality metrics are unavailable" }
                });
            }

            _logger.LogInformation("Successfully retrieved data quality metrics");
            return Ok(new ApiResponse<DataQualityAnalyticsDto>
            {
                Success = true,
                Data = result,
                Message = "Data quality metrics retrieved successfully"
            });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for data quality metrics");
            return StatusCode(503, new ApiResponse<DataQualityAnalyticsDto>
            {
                Success = false,
                Message = "Data quality service temporarily unavailable",
                Error = new ApiError { Code = "SERVICE_UNAVAILABLE", Message = "Please try again later" }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error retrieving data quality metrics");

            var errorMessage = _logger.IsEnabled(LogLevel.Debug)
                ? ex.Message
                : "An unexpected error occurred";

            return StatusCode(500, new ApiResponse<DataQualityAnalyticsDto>
            {
                Success = false,
                Message = "Error retrieving data quality metrics",
                Error = new ApiError { Code = "DATA_QUALITY_ERROR", Message = errorMessage }
            });
        }
    }

    [HttpGet("performance")]
    [ProducesResponseType(typeof(ApiResponse<PerformanceMetrics>), 200)]
    [ProducesResponseType(typeof(ApiResponse<PerformanceMetrics>), 500)]
    public async Task<ActionResult<ApiResponse<PerformanceMetrics>>> GetPerformanceMetrics(
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Retrieving performance metrics");

            var performanceMetrics = await _adminAnalyticsManager.GetPerformanceMetricsAsync(cancellationToken);

            if (performanceMetrics == null)
            {
                _logger.LogWarning("Performance metrics returned null");
                return StatusCode(500, new ApiResponse<PerformanceMetrics>
                {
                    Success = false,
                    Message = "Failed to retrieve performance metrics",
                    Error = new ApiError { Code = "METRICS_NULL", Message = "Performance metrics are unavailable" }
                });
            }

            _logger.LogInformation("Successfully retrieved performance metrics");
            return Ok(new ApiResponse<PerformanceMetrics>
            {
                Success = true,
                Data = performanceMetrics,
                Message = "Performance metrics retrieved successfully"
            });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for performance metrics");
            return StatusCode(503, new ApiResponse<PerformanceMetrics>
            {
                Success = false,
                Message = "Performance metrics service temporarily unavailable",
                Error = new ApiError { Code = "SERVICE_UNAVAILABLE", Message = "Please try again later" }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error retrieving performance metrics");

            var errorMessage = _logger.IsEnabled(LogLevel.Debug)
                ? ex.Message
                : "An unexpected error occurred";

            return StatusCode(500, new ApiResponse<PerformanceMetrics>
            {
                Success = false,
                Message = "Error retrieving performance metrics",
                Error = new ApiError { Code = "PERFORMANCE_METRICS_ERROR", Message = errorMessage }
            });
        }
    }

    [HttpGet("scrapers/{scraperId}/performance")]
    [ProducesResponseType(typeof(ApiResponse<ScraperPerformanceData>), 200)]
    public async Task<ActionResult<ApiResponse<ScraperPerformanceData>>> GetScraperPerformance(
        int scraperId,
        [FromQuery] int hours = 24,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Retrieving performance data for scraper {ScraperId} over {Hours} hours", scraperId, hours);

            var result = await _adminAnalyticsManager.GetScraperPerformanceAsync(scraperId, hours, cancellationToken);

            _logger.LogInformation("Retrieved performance data for scraper {ScraperId}", scraperId);
            return Ok(new ApiResponse<ScraperPerformanceData>
            {
                Success = true,
                Data = result,
                Message = $"Retrieved performance data from {result.Summary.TotalRuns} runs"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper performance for {ScraperId}", scraperId);
            return StatusCode(500, new ApiResponse<ScraperPerformanceData>
            {
                Success = false,
                Message = "Failed to retrieve performance data",
                Error = new ApiError { Code = "PERFORMANCE_ERROR", Message = "An internal error occurred." }
            });
        }
    }

    [HttpGet("scrapers/metrics")]
    [ProducesResponseType(typeof(ApiResponse<ScrapingMetricsDto>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ScrapingMetricsDto>), 500)]
    public async Task<ActionResult<ApiResponse<ScrapingMetricsDto>>> GetScrapingMetrics(
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Retrieving scraping metrics for monitoring dashboard");

            // Get all scrapers and runs
            cancellationToken.ThrowIfCancellationRequested();
            var allScrapers = await _scraperCrud.GetAllScrapersAsync();
            var recentRuns = await _scraperRunQueries.GetRecentRunsAsync(24); // Last 24 hours

            // Calculate metrics
            var activeScrapers = allScrapers.Count(s => s.Status == ScraperStatus.Running);
            var todayStart = DateTime.UtcNow.Date;
            var runsToday = recentRuns.Where(r => r.StartTime >= todayStart).ToList();

            var totalRunsToday = runsToday.Count;
            var totalItemsScraped = runsToday.Sum(r => r.ItemsAdded + r.ItemsUpdated);

            var completedRuns = runsToday.Where(r => r.EndTime.HasValue).ToList();
            var successfulRuns = completedRuns.Count(r => r.Status == ScraperRunStatus.Completed || r.Status == ScraperRunStatus.Success);
            var successRate = completedRuns.Count > 0
                ? (double)successfulRuns / completedRuns.Count
                : 1.0;

            var averageRunTime = completedRuns.Count > 0
                ? completedRuns
                    .Where(r => r.EndTime.HasValue)
                    .Average(r => (r.EndTime!.Value - r.StartTime).TotalMinutes)
                : 0;

            // Get recent errors
            var recentErrors = recentRuns
                .Where(r => r.Status == ScraperRunStatus.Failed)
                .OrderByDescending(r => r.StartTime)
                .Take(10)
                .Select(r => new ScrapingErrorDto
                {
                    ScraperName = allScrapers.FirstOrDefault(s => s.Id == r.ScraperConfigurationId)?.Name ?? "Unknown",
                    ErrorMessage = r.ErrorMessage ?? "Unknown error",
                    Timestamp = r.StartTime.ToString("O")
                })
                .ToList();

            var metrics = new ScrapingMetricsDto
            {
                ActiveScrapers = activeScrapers,
                TotalRunsToday = totalRunsToday,
                TotalItemsScraped = totalItemsScraped,
                SuccessRate = successRate,
                AverageRunTime = averageRunTime,
                RecentErrors = recentErrors
            };

            _logger.LogInformation("Successfully retrieved scraping metrics: {ActiveScrapers} active, {RunsToday} runs today",
                activeScrapers, totalRunsToday);

            return Ok(new ApiResponse<ScrapingMetricsDto>
            {
                Success = true,
                Data = metrics,
                Message = "Scraping metrics retrieved successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving scraping metrics");
            return StatusCode(500, new ApiResponse<ScrapingMetricsDto>
            {
                Success = false,
                Message = "Failed to retrieve scraping metrics",
                Error = new ApiError { Code = "METRICS_ERROR", Message = "An internal error occurred." }
            });
        }
    }

    [HttpGet("system/metrics")]
    [ProducesResponseType(typeof(ApiResponse<SystemMetricsSnapshot>), 200)]
    public async Task<ActionResult<ApiResponse<SystemMetricsSnapshot>>> GetSystemMetrics(
        CancellationToken cancellationToken)
    {
        try
        {
            var snapshot = await _cacheService.GetOrSetAsync(
                AnalyticsCacheKeys.SystemMetrics(),
                () => _systemMetricsProvider.GetSnapshotAsync(cancellationToken),
                AnalyticsCachePolicy.SystemMetrics,
                cancellationToken);

            return Ok(new ApiResponse<SystemMetricsSnapshot>
            {
                Success = true,
                Data = snapshot,
                Message = "System metrics retrieved successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving system metrics");
            return StatusCode(500, new ApiResponse<SystemMetricsSnapshot>
            {
                Success = false,
                Message = "Failed to retrieve system metrics",
                Error = new ApiError { Code = "SYSTEM_METRICS_ERROR", Message = "An internal error occurred." }
            });
        }
    }

    /// <summary>
    /// W7-5: latest training snapshot of the Python price-prediction model.
    /// The snapshot is written by <see cref="PriceModelRetrainJob"/> after each
    /// successful retrain and stays in Redis until the next retrain. A
    /// freshly-booted stack with no retrain yet returns an empty status (all
    /// fields null).
    /// </summary>
    [HttpGet("price-model/status")]
    [ProducesResponseType(typeof(ApiResponse<PriceModelStatus>), 200)]
    public async Task<ActionResult<ApiResponse<PriceModelStatus>>> GetPriceModelStatus(
        CancellationToken cancellationToken)
    {
        try
        {
            var snapshot = await _cacheService.GetAsync<PriceModelStatus>(
                PriceModelRetrainJob.StatusCacheKey, cancellationToken)
                ?? new PriceModelStatus();

            return Ok(ApiResponse<PriceModelStatus>.Ok(snapshot, "Price-model status retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving price-model status");
            return StatusCode(500, ApiResponse<PriceModelStatus>.InternalError("Failed to retrieve price-model status."));
        }
    }

    [HttpGet("volume-stats")]
    [ProducesResponseType(typeof(ApiResponse<VolumeStatsDto>), 200)]
    [ProducesResponseType(typeof(ApiResponse<VolumeStatsDto>), 500)]
    public async Task<ActionResult<ApiResponse<VolumeStatsDto>>> GetVolumeStats(
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Retrieving volume statistics for past 7 days");

            var result = await _adminAnalyticsManager.GetVolumeStatsAsync(cancellationToken);

            _logger.LogInformation("Successfully retrieved volume statistics");

            return Ok(new ApiResponse<VolumeStatsDto>
            {
                Success = true,
                Data = result,
                Message = "Volume statistics retrieved successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving volume statistics");
            return StatusCode(500, new ApiResponse<VolumeStatsDto>
            {
                Success = false,
                Message = "Failed to retrieve volume statistics",
                Error = new ApiError { Code = "VOLUME_STATS_ERROR", Message = "An internal error occurred." }
            });
        }
    }

    /// <summary>
    /// Paginated scraper-run history for a window of recent days. T-0276
    /// replaced the previous unbounded list endpoint with a PagedResult
    /// shape; callers pass page/pageSize and read the .Items collection.
    /// pageSize is clamped to [1, 1000] server-side.
    /// </summary>
    [HttpGet("scraper-runs")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ScraperRunSummaryDto>>), 200)]
    public async Task<ActionResult<ApiResponse<PagedResult<ScraperRunSummaryDto>>>> GetAllScraperRuns(
        [FromQuery] int days = 7,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 1000,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 1;
            if (pageSize > 1000) pageSize = 1000;

            _logger.LogInformation(
                "Retrieving scraper runs page {Page} (size {PageSize}) for past {Days} days",
                page, pageSize, days);

            var paged = await _adminAnalyticsManager.GetAllScraperRunsAsync(
                days, page, pageSize, cancellationToken);

            _logger.LogInformation(
                "Retrieved {Count} of {Total} scraper runs", paged.Items.Count, paged.TotalCount);
            return Ok(new ApiResponse<PagedResult<ScraperRunSummaryDto>>
            {
                Success = true,
                Data = paged,
                Message = $"Retrieved {paged.Items.Count} of {paged.TotalCount} scraper runs"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving all scraper runs");
            return StatusCode(500, new ApiResponse<PagedResult<ScraperRunSummaryDto>>
            {
                Success = false,
                Message = "Failed to retrieve scraper runs",
                Error = new ApiError { Code = "SCRAPER_RUNS_ERROR" }
            });
        }
    }

}
