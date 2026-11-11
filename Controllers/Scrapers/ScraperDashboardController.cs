using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Infrastructure;
using SailNexus.Infrastructure.Exceptions;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using SailNexus.Services;
using SailNexus.Services.Integration;
using SailNexus.Services.Scrapers;
using System.Text.Json;
using static SailNexus.Controllers.Scrapers.ScraperControllerHelpers;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Read-side endpoints: per-scraper performance metrics, statistics,
/// activity / log / health views, and dashboard-wide aggregations
/// (live stats, system metrics, active runs, diagnostics, exports).
/// Also hosts diagnostic LLM and scraper-access pass-through endpoints
/// so platform/test concerns live in one place.
/// </summary>
[ApiController]
[Route("api/scrapers")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[EnableRateLimiting("ScraperPolicy")]
public class ScraperDashboardController : ControllerBase
{
    private readonly IScraperCrudManager _crud;
    private readonly IScraperRunQueryManager _runQueries;
    private readonly IScraperRunControlManager _runControl;
    private readonly IScraperLifecycleManager _lifecycle;
    private readonly IScraperLogsManager _logsManager;
    private readonly IScraperDataManager _scraperDataManager;
    private readonly IPythonScraperHealthService _pythonHealth;
    private readonly IPythonScraperWorkerService _pythonWorkers;
    private readonly ILogger<ScraperDashboardController> _logger;

    public ScraperDashboardController(
        IScraperCrudManager crud,
        IScraperRunQueryManager runQueries,
        IScraperRunControlManager runControl,
        IScraperLifecycleManager lifecycle,
        IScraperLogsManager logsManager,
        IScraperDataManager scraperDataManager,
        IPythonScraperHealthService pythonHealth,
        IPythonScraperWorkerService pythonWorkers,
        ILogger<ScraperDashboardController> logger)
    {
        _crud = crud ?? throw new ArgumentNullException(nameof(crud));
        _runQueries = runQueries ?? throw new ArgumentNullException(nameof(runQueries));
        _runControl = runControl ?? throw new ArgumentNullException(nameof(runControl));
        _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
        _logsManager = logsManager ?? throw new ArgumentNullException(nameof(logsManager));
        _scraperDataManager = scraperDataManager ?? throw new ArgumentNullException(nameof(scraperDataManager));
        _pythonHealth = pythonHealth ?? throw new ArgumentNullException(nameof(pythonHealth));
        _pythonWorkers = pythonWorkers ?? throw new ArgumentNullException(nameof(pythonWorkers));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet("{id}/metrics")]
    public async Task<ActionResult<ApiResponse<ScraperPerformanceMetricsDto>>> GetPerformanceMetrics(int id, [FromQuery] int days = 30, CancellationToken ct = default)
    {
        try
        {
            var metrics = await _runQueries.GetPerformanceMetricsAsync(id, days, ct);
            var dto = new ScraperPerformanceMetricsDto
            {
                ScraperConfigurationId = metrics.ScraperConfigurationId,
                TotalRuns = metrics.TotalRuns,
                SuccessfulRuns = metrics.SuccessfulRuns,
                FailedRuns = metrics.FailedRuns,
                SuccessRate = metrics.SuccessRate,
                TotalListings = metrics.TotalListings,
                AverageListingsPerRun = metrics.AverageListingsPerRun,
                AverageRunDuration = metrics.AverageRunDuration,
                LastSuccessfulRun = metrics.LastSuccessfulRun,
                ErrorCounts = metrics.ErrorCounts,
            };
            return Ok(ApiResponse<ScraperPerformanceMetricsDto>.Ok(dto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting performance metrics for {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperPerformanceMetricsDto>.InternalError("Failed to retrieve performance metrics"));
        }
    }

    [HttpGet("{id}/statistics")]
    [ProducesResponseType(typeof(ScraperStatisticsDto), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<ScraperStatisticsDto>>> GetScraperStatistics(int id, [FromQuery] int days = 30, CancellationToken ct = default)
    {
        try
        {
            var scraper = await _crud.GetScraperAsync(id, ct);
            if (scraper == null)
            {
                return NotFound(ApiResponse<ScraperStatisticsDto>.NotFound($"Scraper with ID {id} not found"));
            }

            var cutoffDate = DateTime.UtcNow.AddDays(-days);
            var recentRuns = await _runQueries.GetScraperRunStatsAsync(id, cutoffDate, ct);

            var successfulRuns = recentRuns.Count(r =>
                r.Status == ScraperRunStatus.Success ||
                r.Status == ScraperRunStatus.Completed);

            var durations = recentRuns
                .Where(r => r.EndTime.HasValue && r.EndTime.Value >= r.StartTime)
                .Select(r => r.EndTime!.Value - r.StartTime)
                .ToList();

            var statistics = new ScraperStatisticsDto
            {
                ScraperConfigurationId = id,
                TotalRuns = recentRuns.Count,
                SuccessfulRuns = successfulRuns,
                FailedRuns = recentRuns.Count(r => r.Status == ScraperRunStatus.Failed),
                TotalItemsScraped = recentRuns.Sum(r => r.ItemsAdded + r.ItemsUpdated),
                TotalItemsAdded = recentRuns.Sum(r => r.ItemsAdded),
                TotalItemsUpdated = recentRuns.Sum(r => r.ItemsUpdated),
                AverageRunTimeSeconds = durations.Any() ? durations.Average(d => d.TotalSeconds) : 0,
                LastRunTime = recentRuns.MaxBy(r => r.StartTime)?.StartTime,
                SuccessRate = recentRuns.Count > 0 ? (double)successfulRuns / recentRuns.Count * 100 : 0,
                DailyBreakdown = recentRuns
                    .GroupBy(r => r.StartTime.Date)
                    .Select(g => new DailyStatDto
                    {
                        Date = g.Key,
                        Runs = g.Count(),
                        ItemsScraped = g.Sum(r => r.ItemsAdded + r.ItemsUpdated),
                        Errors = g.Count(r => r.Status == ScraperRunStatus.Failed),
                        SuccessRate = (double)g.Count(r => r.Status == ScraperRunStatus.Success ||
                                                          r.Status == ScraperRunStatus.Completed) / g.Count() * 100,
                    })
                    .OrderByDescending(d => d.Date)
                    .Take(days)
                    .ToList(),
            };

            var avgRunTimeMs = durations.Any() ? durations.Average(d => d.TotalMilliseconds) : 0;
            statistics.AverageRunTime = ScraperDurationDto.FromTimeSpan(TimeSpan.FromMilliseconds(avgRunTimeMs));

            var totalRunTimeMs = durations.Sum(d => d.TotalMilliseconds);
            statistics.TotalRunTime = ScraperDurationDto.FromTimeSpan(TimeSpan.FromMilliseconds(totalRunTimeMs));

            return Ok(ApiResponse<ScraperStatisticsDto>.Ok(statistics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting statistics for scraper {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperStatisticsDto>.InternalError("Failed to retrieve scraper statistics"));
        }
    }

    [HttpGet("{id}/activity-logs")]
    [ProducesResponseType(typeof(ScraperActivityLogsResponse), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<ScraperActivityLogsResponse>>> GetActivityLogs(
        int id,
        [FromQuery] int? runId = null,
        [FromQuery] int limit = 100,
        [FromQuery] DateTime? since = null,
        CancellationToken ct = default)
    {
        try
        {
            var scraper = await _crud.GetScraperAsync(id, ct);
            if (scraper == null)
            {
                return NotFound(ApiResponse<ScraperActivityLogsResponse>.NotFound($"Scraper with ID {id} not found"));
            }

            var query = _scraperDataManager.GetActivityLogsQuery()
                .Where(l => l.ScraperConfigurationId == id);

            if (runId.HasValue)
            {
                query = query.Where(l => l.ScraperRunId == runId.Value);
            }
            if (since.HasValue)
            {
                query = query.Where(l => l.Timestamp >= since.Value);
            }

            var totalCount = await query.CountAsync(ct);
            var logs = await query
                .OrderByDescending(l => l.Timestamp)
                .Take(limit)
                .Select(l => new ScraperActivityLogDto
                {
                    Id = l.Id,
                    ScraperRunId = l.ScraperRunId,
                    ScraperConfigurationId = l.ScraperConfigurationId,
                    Timestamp = l.Timestamp,
                    Phase = l.Phase,
                    PhaseDisplayName = l.PhaseDisplayName,
                    SubPhase = l.SubPhase,
                    SubPhaseDisplayName = l.SubPhaseDisplayName,
                    ProgressPercentage = l.ProgressPercentage,
                    PhaseProgress = l.PhaseProgress,
                    ItemsFound = l.ItemsFound,
                    ItemsProcessed = l.ItemsProcessed,
                    ItemsSuccessful = l.ItemsSuccessful,
                    ItemsFailed = l.ItemsFailed,
                    CurrentUrl = l.CurrentUrl,
                    CurrentAction = l.CurrentAction,
                    CurrentElement = l.CurrentElement,
                    PhaseElapsedMs = l.PhaseElapsedMs,
                    EstimatedRemainingMs = l.EstimatedRemainingMs,
                    TotalElapsedMs = l.TotalElapsedMs,
                    AverageQualityScore = l.AverageQualityScore,
                    ExtractionConfidence = l.ExtractionConfidence,
                    PagesLoaded = l.PagesLoaded,
                    BytesDownloaded = l.BytesDownloaded,
                    RequestsMade = l.RequestsMade,
                    ErrorsEncountered = l.ErrorsEncountered,
                })
                .ToListAsync(ct);

            var response = new ScraperActivityLogsResponse
            {
                Logs = logs,
                TotalCount = totalCount,
                HasMore = totalCount > limit,
                Message = logs.Count == 0 ? "No activity logs available. Run the scraper to generate activity logs." : null,
            };
            return Ok(ApiResponse<ScraperActivityLogsResponse>.Ok(response));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting activity logs for scraper {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperActivityLogsResponse>.InternalError("Failed to retrieve activity logs"));
        }
    }

    [HttpGet("{id}/health")]
    public async Task<ActionResult<ApiResponse<ScraperHealthStatusDto>>> GetScraperHealth(int id, CancellationToken ct = default)
    {
        try
        {
            var health = await _lifecycle.GetScraperHealthAsync(id, ct);
            var dto = new ScraperHealthStatusDto
            {
                ScraperConfigurationId = health.ScraperConfigurationId,
                Status = health.Status,
                LastError = health.LastError,
                LastSuccessfulRun = health.LastSuccessfulRun,
                LastRun = health.LastRun,
                ConsecutiveFailures = health.ConsecutiveFailures,
                Issues = health.Issues,
                Recommendations = health.Recommendations,
            };
            return Ok(ApiResponse<ScraperHealthStatusDto>.Ok(dto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper health for {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperHealthStatusDto>.InternalError("Failed to retrieve scraper health"));
        }
    }

    [HttpGet("{id}/logs")]
    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<object>>> GetScraperLogs(
        int id,
        [FromQuery] int limit = 50,
        [FromQuery] string? level = null,
        [FromQuery] DateTime? startTime = null,
        [FromQuery] DateTime? endTime = null,
        CancellationToken ct = default)
    {
        var result = await _logsManager.GetScraperLogsAsync(id, limit, level, startTime, endTime, ct);
        if (!result.Success)
        {
            if (result.Error?.Contains("not found") == true)
            {
                return NotFound(ApiResponse<object>.NotFound(result.Error));
            }
            return StatusCode(500, ApiResponse<object>.InternalError(result.Error ?? "Failed to retrieve scraper logs"));
        }
        return Ok(ApiResponse<object>.Ok(new
        {
            logs = result.Logs,
            totalCount = result.TotalCount,
            scraperId = result.ScraperId,
            scraperName = result.ScraperName,
        }));
    }

    [HttpGet("dashboard/activity")]
    public async Task<ActionResult<ApiResponse<object>>> GetDashboardActivity(CancellationToken ct = default)
    {
        try
        {
            var recentRuns = await _runQueries.GetRecentRunsAsync(24, ct) ?? new List<ScraperRun>();
            var activeScrapers = await _crud.GetActiveScrapersAsync(ct) ?? new List<ScraperConfiguration>();

            var activityItems = recentRuns.Take(10).Select(r => new
            {
                id = r.Id.ToString(),
                type = r.Status == ScraperRunStatus.Failed ? "error" :
                    r.Status == ScraperRunStatus.Running ? "info" : "success",
                title = $"{r.ScraperConfiguration?.Name ?? "Unknown Scraper"}",
                description = r.Status == ScraperRunStatus.Failed ?
                    $"Failed with {r.ItemsErrored} errors" :
                    $"Found {r.ItemsAdded} new listings",
                timestamp = r.StartTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                scraperId = r.ScraperConfigurationId,
                metadata = new
                {
                    status = r.Status.ToString() ?? "Unknown",
                    newListings = r.ItemsAdded,
                    errorCount = r.ItemsErrored,
                    duration = r.Duration?.TotalMinutes.ToString("F1") + " min",
                },
            }).ToList();

            var activity = new
            {
                recentRuns = activityItems,
                activeScrapers = activeScrapers.Count(),
                totalRuns = recentRuns.Count(),
                successfulRuns = recentRuns.Count(r => r.Status == ScraperRunStatus.Completed || r.Status == ScraperRunStatus.Success),
                failedRuns = recentRuns.Count(r => r.Status == ScraperRunStatus.Failed),
            };
            return Ok(ApiResponse<object>.Ok(activity));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting dashboard activity");
            return Ok(ApiResponse<object>.Ok(new
            {
                recentRuns = new List<object>(),
                activeScrapers = 0,
                totalRuns = 0,
                successfulRuns = 0,
                failedRuns = 0,
            }));
        }
    }

    [HttpGet("dashboard/metrics")]
    public async Task<ActionResult<ApiResponse<object>>> GetDashboardMetrics(CancellationToken ct = default)
    {
        try
        {
            var allScrapers = await _crud.GetAllScrapersAsync(ct);
            var recentRuns = (await _runQueries.GetRecentRunsAsync(DashboardWindowHours, ct)).ToList();
            var runsWithDuration = recentRuns.Where(r => r.Duration.HasValue).ToList();

            var metrics = new
            {
                totalScrapers = allScrapers.Count(),
                activeScrapers = allScrapers.Count(s => s.IsActive),
                totalRuns = recentRuns.Count,
                successRate = recentRuns.Count > 0 ?
                    (double)recentRuns.Count(IsSuccessfulRun) / recentRuns.Count * 100 : 0,
                totalListingsFound = recentRuns.Sum(r => r.ItemsFound),
                averageRunTime = runsWithDuration.Count > 0 ?
                    runsWithDuration.Average(r => r.Duration!.Value.TotalMinutes) : 0.0,
                recentErrors = recentRuns.Sum(r => r.ItemsErrored),
                lastRunTime = recentRuns.MaxBy(r => r.StartTime)?.StartTime,
            };
            return Ok(ApiResponse<object>.Ok(metrics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting dashboard metrics");
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to retrieve dashboard metrics"));
        }
    }

    [HttpGet("export")]
    public async Task<ActionResult> ExportScrapers([FromQuery] ExportFormat format = ExportFormat.Json, CancellationToken ct = default)
    {
        try
        {
            var scrapers = await _crud.GetAllScrapersAsync(ct);
            var recentRuns = await _runQueries.GetRecentRunsAsync(DashboardWindowHours, ct);
            var runsByScraper = recentRuns.GroupBy(r => r.ScraperConfigurationId)
                                          .ToDictionary(g => g.Key, g => g.ToList());

            var exportData = scrapers.Select(s =>
            {
                var scraperRuns = runsByScraper.TryGetValue(s.Id, out var rs) ? rs : new List<ScraperRun>();
                return new
                {
                    s.Id,
                    s.Name,
                    s.Description,
                    s.TargetUrl,
                    s.IsActive,
                    s.CreatedAt,
                    s.UpdatedAt,
                    TotalRuns = scraperRuns.Count,
                    SuccessfulRuns = scraperRuns.Count(IsSuccessfulRun),
                    FailedRuns = scraperRuns.Count(r => r.Status == ScraperRunStatus.Failed),
                    ItemsFound = scraperRuns.Sum(r => r.ItemsFound),
                    LastRunTime = scraperRuns.MaxBy(r => r.StartTime)?.StartTime,
                };
            }).ToList();

            if (format == ExportFormat.Csv)
            {
                var csv = new System.Text.StringBuilder();
                csv.AppendLine("Id,Name,Description,TargetUrl,IsActive,CreatedAt,UpdatedAt,TotalRuns,SuccessfulRuns,FailedRuns,ItemsFound,LastRunTime");
                foreach (var item in exportData)
                {
                    csv.AppendLine($"{item.Id},\"{item.Name}\",\"{item.Description}\",\"{item.TargetUrl}\",{item.IsActive},{item.CreatedAt:yyyy-MM-dd HH:mm:ss},{item.UpdatedAt:yyyy-MM-dd HH:mm:ss},{item.TotalRuns},{item.SuccessfulRuns},{item.FailedRuns},{item.ItemsFound},{item.LastRunTime:yyyy-MM-dd HH:mm:ss}");
                }
                var csvBytes = System.Text.Encoding.UTF8.GetBytes(csv.ToString());
                return File(csvBytes, "text/csv", $"scrapers_export_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
            }
            else
            {
                var json = JsonSerializer.Serialize(exportData, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                });
                var jsonBytes = System.Text.Encoding.UTF8.GetBytes(json);
                return File(jsonBytes, "application/json", $"scrapers_export_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting scrapers");
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to export scrapers data"));
        }
    }

    [HttpGet("active-runs")]
    public async Task<ActionResult<ApiResponse<object>>> GetActiveScraperRuns(CancellationToken ct = default)
    {
        try
        {
            var activeRuns = await _pythonHealth.GetActiveScrapingRunsAsync(ct);

            if (activeRuns != null && activeRuns.Count > 0)
            {
                var transformedRuns = activeRuns.Select(run => new
                {
                    runId = run.TryGetValue("run_id", out var runId) ? Convert.ToInt32(runId) : 0,
                    scraperId = run.TryGetValue("scraper_id", out var scraperId) ? Convert.ToInt32(scraperId) : 0,
                    scraperName = run.TryGetValue("scraper_name", out var scraperName) ? scraperName.ToString() : "Unknown",
                    status = run.TryGetValue("status", out var status) ? status.ToString() : "Running",
                    stage = run.TryGetValue("stage", out var stage) ? stage.ToString() : "Processing",
                    progress = run.TryGetValue("progress", out var progress) ? Convert.ToDouble(progress) : 0.0,
                    itemsScraped = run.TryGetValue("items_scraped", out var items) ? Convert.ToInt32(items) : 0,
                    currentUrl = run.TryGetValue("current_url", out var url) ? url.ToString() : "",
                    startTime = run.TryGetValue("start_time", out var startTime) ? startTime.ToString() : DateTime.UtcNow.ToString("O"),
                    estimatedCompletion = run.TryGetValue("estimated_completion", out var completion) ? completion.ToString() : null,
                    error = run.TryGetValue("error", out var error) ? error.ToString() : null,
                    source = "python",
                }).ToList();

                return Ok(ApiResponse<object>.Ok(transformedRuns));
            }

            var dbRuns = await _runControl.GetRunningRunsAsync(ct);
            var dbTransformedRuns = dbRuns.Select(run => new
            {
                runId = run.Id,
                scraperId = run.ScraperConfigurationId,
                scraperName = run.ScraperConfiguration?.Name ?? $"Scraper {run.ScraperConfigurationId}",
                status = "Running",
                stage = "Processing",
                progress = 0.0,
                itemsScraped = run.ItemsProcessed,
                currentUrl = run.ScraperConfiguration?.TargetUrl ?? "",
                startTime = run.StartTime.ToString("O"),
                estimatedCompletion = (string?)null,
                error = (string?)null,
                source = "database",
            }).ToList();

            return Ok(ApiResponse<object>.Ok(dbTransformedRuns));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active scraper runs");
            return StatusCode(503, ApiResponse<object>.ServiceUnavailable("Python service unavailable"));
        }
    }

    [HttpGet("system-metrics")]
    public async Task<ActionResult<ApiResponse<object>>> GetSystemMetrics(CancellationToken ct = default)
    {
        try
        {
            var healthData = await _pythonHealth.GetServiceHealthAsync(ct);
            var workers = await _pythonWorkers.GetPythonWorkersAsync(ct);

            double cpuUsage = 0.0;
            double memoryUsage = 0.0;
            double diskUsage = 0.0;
            double errorRate = 0.0;

            if (healthData?.TryGetValue("components", out var componentsObj) == true &&
                componentsObj is JsonElement componentsElement &&
                componentsElement.TryGetProperty("scrapers", out var scrapersElement))
            {
                var scrapersComponent = JsonSerializer.Deserialize<Dictionary<string, object>>(scrapersElement.GetRawText()) ?? new Dictionary<string, object>();
                if (scrapersComponent.TryGetValue("cpu_usage", out var cpu)) cpuUsage = Convert.ToDouble(cpu);
                if (scrapersComponent.TryGetValue("memory_usage", out var memory)) memoryUsage = Convert.ToDouble(memory);
                if (scrapersComponent.TryGetValue("disk_usage", out var disk)) diskUsage = Convert.ToDouble(disk);
                if (scrapersComponent.TryGetValue("error_rate", out var errors)) errorRate = Convert.ToDouble(errors);
            }

            var activeWorkers = workers?.Where(w => w.TryGetValue("status", out var status) && Enum.TryParse<ScraperRunStatus>(status?.ToString(), true, out var parsed) && parsed == ScraperRunStatus.Running).ToList() ?? new List<Dictionary<string, object>>();
            var idleWorkers = workers?.Where(w => w.TryGetValue("status", out var status) && string.Equals(status?.ToString(), "idle", StringComparison.OrdinalIgnoreCase)).ToList() ?? new List<Dictionary<string, object>>();

            var systemMetrics = new
            {
                cpuUsage,
                memoryUsage,
                diskUsage,
                networkActivity = 0.0,
                activeConnections = activeWorkers.Count,
                queueSize = idleWorkers.Count,
                throughput = activeWorkers.Sum(w => w.TryGetValue("items_processed_per_minute", out var rate) ? Convert.ToInt32(rate) : 0),
                errorRate,
            };
            return Ok(ApiResponse<object>.Ok(systemMetrics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system metrics");
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to retrieve system metrics"));
        }
    }

    [HttpGet("live-stats")]
    public async Task<ActionResult<ApiResponse<object>>> GetLiveStats(CancellationToken ct = default)
    {
        try
        {
            var workers = await _pythonWorkers.GetPythonWorkersAsync(ct);
            var healthData = await _pythonHealth.GetServiceHealthAsync(ct);
            var activeRuns = await _pythonHealth.GetActiveScrapingRunsAsync(ct);

            var runningWorkers = workers?.Where(w => w.TryGetValue("status", out var status) && Enum.TryParse<ScraperRunStatus>(status?.ToString(), true, out var parsed) && parsed == ScraperRunStatus.Running).ToList() ?? new List<Dictionary<string, object>>();

            int totalItemsPerMinute = 0;
            double averageResponseTime = 0.0;
            double successRateToday = 100.0;
            int errorCountToday = 0;
            int peakThroughput = 0;

            if (runningWorkers.Any())
            {
                totalItemsPerMinute = runningWorkers.Sum(w => w.TryGetValue("items_processed_per_minute", out var rate) ? Convert.ToInt32(rate) : 0);
                averageResponseTime = runningWorkers.Average(w => w.TryGetValue("average_response_time", out var time) ? Convert.ToDouble(time) : 0.0);
                successRateToday = runningWorkers.Average(w => w.TryGetValue("success_rate", out var rate) ? Convert.ToDouble(rate) : 100.0);
                errorCountToday = runningWorkers.Sum(w => w.TryGetValue("error_count", out var count) ? Convert.ToInt32(count) : 0);
                peakThroughput = runningWorkers.Max(w => w.TryGetValue("items_processed_per_minute", out var rate) ? Convert.ToInt32(rate) : 0);
            }

            int systemHealthValue = 25;
            string overallStatus = healthData?.TryGetValue("overall_status", out var statusObj) == true ? statusObj?.ToString() ?? "unknown" : "unknown";
            if (EnumExtensions.TryParseInsensitive<HealthStatus>(overallStatus, out var parsedHealth))
            {
                systemHealthValue = parsedHealth switch
                {
                    HealthStatus.Healthy => 100,
                    HealthStatus.Degraded => 75,
                    HealthStatus.Warning => 50,
                    _ => 25,
                };
            }

            var uptime = healthData?.TryGetValue("uptime", out var uptimeObj) == true ? uptimeObj?.ToString() ?? "0:00:00" : "0:00:00";

            var liveStats = new
            {
                totalActiveRuns = activeRuns?.Count ?? 0,
                totalItemsPerMinute,
                averageResponseTime,
                successRateToday,
                errorCountToday,
                peakThroughput,
                systemHealth = systemHealthValue,
                uptime,
            };
            return Ok(ApiResponse<object>.Ok(liveStats));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting live stats");
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to retrieve live statistics"));
        }
    }

    [HttpGet("diagnostics")]
    public async Task<ActionResult<ApiResponse<Dictionary<string, object>>>> GetPipelineDiagnostics(CancellationToken ct = default)
    {
        try
        {
            var diagnostics = new Dictionary<string, object>();

            try
            {
                var health = await _pythonHealth.GetServiceHealthAsync(ct);
                var status = health?.GetValueOrDefault("status")?.ToString() ?? "unknown";
                diagnostics["python_service"] = new
                {
                    reachable = status != "unavailable",
                    status,
                    version = health?.GetValueOrDefault("version")?.ToString() ?? "unknown",
                };
            }
            catch (PythonServiceAuthenticationException)
            {
                diagnostics["python_service"] = new { reachable = true, status = "auth_failed", error = "API key is invalid or missing" };
            }
            catch (PythonServiceUnavailableException)
            {
                diagnostics["python_service"] = new { reachable = false, status = "unreachable", error = "Cannot connect to Python service" };
            }

            try
            {
                var recentRuns = await _runQueries.GetRecentRunsAsync(24, ct);
                var activeRuns = recentRuns?.Count(r => r.Status == ScraperRunStatus.Running) ?? 0;
                var lastSuccessful = recentRuns?.FirstOrDefault(r => r.Status == ScraperRunStatus.Completed);
                diagnostics["active_runs"] = activeRuns;
                diagnostics["last_successful_scrape"] = lastSuccessful?.EndTime?.ToString("o") ?? "never";
                diagnostics["recent_runs_24h"] = recentRuns?.Count ?? 0;
            }
            catch
            {
                diagnostics["active_runs"] = -1;
                diagnostics["last_successful_scrape"] = "unknown";
                diagnostics["recent_runs_24h"] = -1;
            }

            var apiKeyConfigured = !string.IsNullOrEmpty(
                HttpContext.RequestServices.GetService<IConfiguration>()?["PythonScraperService:ApiKey"]);
            diagnostics["api_key_configured"] = apiKeyConfigured;
            diagnostics["timestamp"] = DateTime.UtcNow.ToString("o");
            return Ok(ApiResponse<Dictionary<string, object>>.Ok(diagnostics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating pipeline diagnostics");
            return StatusCode(500, ApiResponse<Dictionary<string, object>>.InternalError("Failed to generate diagnostics"));
        }
    }

    /// <summary>
    /// Test LLM text generation via the Python router. Routes through
    /// <see cref="ILlmGenerationClient"/> so the router owns retry/failover.
    /// </summary>
    [HttpPost("python-llm/generate-text")]
    public async Task<ActionResult<ApiResponse<object>>> TestLlmTextGeneration(
        [FromBody] LlmTextGenerationRequest request,
        [FromServices] ILlmGenerationClient llmGeneration,
        CancellationToken ct = default)
    {
        try
        {
            var result = await llmGeneration.GenerateTextAsync(
                request.Prompt,
                request.MaxTokens,
                request.Temperature,
                ct);
            return Ok(ApiResponse<object>.Ok(new
            {
                success = result.Success,
                text = result.Text,
                error = result.Error,
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing LLM text generation");
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to generate text"));
        }
    }

    /// <summary>
    /// Test LLM data extraction via the Python router.
    /// </summary>
    [HttpPost("python-llm/extract-data")]
    public async Task<ActionResult<ApiResponse<LlmDataExtractionResponse>>> TestLlmDataExtraction(
        [FromBody] LlmDataExtractionRequest request,
        [FromServices] ILlmSearchAndExtractClient llmSearch,
        CancellationToken ct = default)
    {
        try
        {
            var text = await llmSearch.ExtractDataAsync(request.Html, request.ExtractionTemplate);
            return Ok(ApiResponse<LlmDataExtractionResponse>.Ok(new LlmDataExtractionResponse(text ?? "")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing LLM data extraction");
            return StatusCode(500, ApiResponse<LlmDataExtractionResponse>.InternalError("Failed to extract data"));
        }
    }
}

public record LlmDataExtractionResponse(string Extracted);
