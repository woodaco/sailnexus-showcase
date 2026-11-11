using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Repositories.Abstract;
using System.Diagnostics;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// System-monitoring snapshot of the Python scraper subsystem (process
/// metrics, DB health, Python /api/v1/health passthrough). Carved from
/// PythonScraperManager.Health.cs (T-0688 sub-slice 3).
/// </summary>
public sealed class ScraperHealthQueryManager : IScraperHealthQueryManager
{
    private readonly HttpClient _httpClient;
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly ScraperActiveRunsTracker _activeRuns;
    private readonly ILogger<ScraperHealthQueryManager> _logger;

    public ScraperHealthQueryManager(
        HttpClient httpClient,
        IScraperConfigurationRepository scraperRepo,
        ScraperActiveRunsTracker activeRuns,
        ILogger<ScraperHealthQueryManager> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _scraperRepo = scraperRepo ?? throw new ArgumentNullException(nameof(scraperRepo));
        _activeRuns = activeRuns ?? throw new ArgumentNullException(nameof(activeRuns));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<SystemMonitoringDto> GetPythonScraperHealthAsync(CancellationToken cancellationToken = default)
    {
        var result = new SystemMonitoringDto
        {
            Service = "sailboat_nexus",
            Version = "2.0.0",
            Timestamp = DateTime.UtcNow.ToString("o")
        };

        // Get ASP.NET system metrics first (always available)
        var process = Process.GetCurrentProcess();
        var uptime = DateTime.UtcNow - process.StartTime.ToUniversalTime();
        var memoryMB = process.WorkingSet64 / 1024 / 1024;
        var memoryPercent = Math.Round((double)memoryMB / 4096 * 100, 1);
        var cpuTimeSeconds = process.TotalProcessorTime.TotalSeconds;
        var systemLoad = Math.Round(cpuTimeSeconds / uptime.TotalSeconds * 100 / Environment.ProcessorCount, 1);

        result.SystemResources = new SystemResourcesDto
        {
            CpuPercent = systemLoad,
            MemoryPercent = memoryPercent,
            DiskPercent = 0,
            NetworkConnections = process.Threads.Count,
            UptimeSeconds = uptime.TotalSeconds
        };

        try
        {
            var activeScrapers = await _scraperRepo.GetActiveScrapersAsync();
            var activeRunCount = _activeRuns.Count;

            result.Components.Scrapers = new ScraperComponentDto
            {
                Status = activeRunCount > 0 ? "running" : "idle",
                ActiveRuns = activeRunCount,
                Details = $"{activeScrapers.Count} active scrapers, {activeRunCount} runs in progress"
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get scraper status");
            result.Components.Scrapers = new ScraperComponentDto
            {
                Status = "unknown",
                ActiveRuns = 0,
                Details = "Unable to retrieve scraper status"
            };
        }

        try
        {
            var scraperCount = await _scraperRepo.CountAsync(cancellationToken);
            result.Components.Database = new SystemComponentHealthDto
            {
                Status = "healthy",
                Details = $"Connected, {scraperCount} scrapers configured",
                ResponseTime = 0
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Database health check failed");
            result.Components.Database = new SystemComponentHealthDto
            {
                Status = "error",
                Details = ex.Message,
                ResponseTime = null
            };
        }

        try
        {
            var startTime = DateTime.UtcNow;
            var response = await _httpClient.GetAsync("api/v1/health");
            var responseTime = (DateTime.UtcNow - startTime).TotalMilliseconds;

            if (response.IsSuccessStatusCode)
            {
                var healthJson = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(healthJson);
                var root = doc.RootElement;

                if (root.TryGetProperty("overall_status", out var statusProp))
                {
                    result.OverallStatus = statusProp.GetString() ?? "healthy";
                }
                else
                {
                    result.OverallStatus = "healthy";
                }

                if (root.TryGetProperty("system_resources", out var resProp))
                {
                    if (resProp.TryGetProperty("cpu_percent", out var cpuProp))
                        result.SystemResources.CpuPercent = cpuProp.GetDouble();
                    if (resProp.TryGetProperty("memory_percent", out var memProp))
                        result.SystemResources.MemoryPercent = memProp.GetDouble();
                    if (resProp.TryGetProperty("disk_percent", out var diskProp))
                        result.SystemResources.DiskPercent = diskProp.GetDouble();
                }

                if (root.TryGetProperty("performance_stats", out var perfProp))
                {
                    result.PerformanceStats = new PerformanceStatsDto
                    {
                        TotalRequests = perfProp.TryGetProperty("total_requests", out var trProp) ? trProp.GetInt32() : 0,
                        SuccessfulRequests = perfProp.TryGetProperty("successful_requests", out var srProp) ? srProp.GetInt32() : 0,
                        FailedRequests = perfProp.TryGetProperty("failed_requests", out var frProp) ? frProp.GetInt32() : 0,
                        AverageResponseTime = perfProp.TryGetProperty("average_response_time", out var arProp) ? arProp.GetDouble() : 0,
                        ErrorRate = perfProp.TryGetProperty("error_rate", out var erProp) ? erProp.GetDouble() : 0
                    };
                }

                if (root.TryGetProperty("components", out var compProp))
                {
                    if (compProp.TryGetProperty("flaresolverr", out var flareProp))
                    {
                        result.Components.Flaresolverr = new SystemComponentHealthDto
                        {
                            Status = flareProp.TryGetProperty("status", out var sProp) ? sProp.GetString() ?? "unknown" : "unknown",
                            Details = flareProp.TryGetProperty("details", out var dProp) ? dProp.GetString() ?? "" : ""
                        };
                    }
                    if (compProp.TryGetProperty("llm", out var llmProp))
                    {
                        result.Components.Llm = new SystemComponentHealthDto
                        {
                            Status = llmProp.TryGetProperty("status", out var sProp) ? sProp.GetString() ?? "unknown" : "unknown",
                            Details = llmProp.TryGetProperty("details", out var dProp) ? dProp.GetString() ?? "" : ""
                        };
                    }
                }

                result.Components.ApiServer = new ApiServerComponentDto
                {
                    Status = "healthy",
                    RequestsPerMinute = result.PerformanceStats.TotalRequests > 0
                        ? (int)(result.PerformanceStats.TotalRequests / Math.Max(1, uptime.TotalMinutes))
                        : 0,
                    AverageResponseTime = responseTime
                };
            }
            else
            {
                result.OverallStatus = "degraded";
                result.Components.ApiServer = new ApiServerComponentDto
                {
                    Status = "error",
                    RequestsPerMinute = 0,
                    AverageResponseTime = responseTime
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Python service health check failed - returning ASP.NET metrics only");
            result.OverallStatus = "degraded";
            result.Components.ApiServer = new ApiServerComponentDto
            {
                Status = "unavailable",
                RequestsPerMinute = 0,
                AverageResponseTime = 0
            };
            result.Components.Flaresolverr = new SystemComponentHealthDto
            {
                Status = "unknown",
                Details = "Python service unavailable"
            };
            result.Components.Llm = new SystemComponentHealthDto
            {
                Status = "unknown",
                Details = "Python service unavailable"
            };
        }

        if (result.Components.Database.Status == "error")
        {
            result.OverallStatus = "critical";
        }
        else if (result.Components.ApiServer.Status != "healthy" ||
                 result.Components.Flaresolverr.Status == "unavailable")
        {
            result.OverallStatus = "degraded";
        }
        else if (result.OverallStatus != "critical" && result.OverallStatus != "degraded")
        {
            result.OverallStatus = "healthy";
        }

        return result;
    }
}
