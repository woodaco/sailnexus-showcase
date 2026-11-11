using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Admin;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Services.Integration;

namespace SailNexus.Managers.Concrete.Admin;

/// <summary>
/// Targeted cache / data clears and maintenance triggers. Each method clears
/// one cache or one table family, or kicks off one job — composable building
/// blocks for recovery flows that don't need a full reset.
/// </summary>
public class AdminDatabaseClearManager : IAdminDatabaseClearManager
{
    private readonly SailboatNexusContext _context;
    private readonly ICacheService _cacheService;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IHealthManager _healthManager;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AdminDatabaseClearManager> _logger;

    public AdminDatabaseClearManager(
        SailboatNexusContext context,
        ICacheService cacheService,
        IPythonScraperHttpClient pythonClient,
        IHealthManager healthManager,
        IHttpClientFactory httpClientFactory,
        ILogger<AdminDatabaseClearManager> logger)
    {
        _context = context;
        _cacheService = cacheService;
        _pythonClient = pythonClient;
        _healthManager = healthManager;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<PythonServiceClearResultDto> ClearVisitedUrlsAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Clearing visited URLs to allow re-scraping...");

        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(30));

            var response = await client.PostAsync(
                _pythonClient.BuildUrl("/api/v1/admin/clear-visited-urls"),
                new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
                ct);

            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync(ct);
                _logger.LogInformation("Visited URLs cleared");

                return new PythonServiceClearResultDto
                {
                    Success = true,
                    Details = responseBody,
                    Timestamp = DateTime.UtcNow
                };
            }

            var errorBody = await response.Content.ReadAsStringAsync(ct);
            return new PythonServiceClearResultDto
            {
                Success = false,
                Error = errorBody,
                Timestamp = DateTime.UtcNow
            };
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("Python service not available - cannot clear visited URLs");
            return new PythonServiceClearResultDto { Success = false, Error = "Python service unavailable" };
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Python service request timed out");
            return new PythonServiceClearResultDto { Success = false, Error = "Request timeout" };
        }
    }

    /// <inheritdoc />
    public async Task<RedisClearResultDto> ClearRedisCacheAsync(CancellationToken ct = default)
    {
        var results = new Dictionary<string, ResetComponentResultDto>();
        var aspnetSuccess = false;

        _logger.LogInformation("Clearing Redis cache...");

        try
        {
            await _cacheService.FlushDatabaseAsync();
            results["aspnetRedis"] = new ResetComponentResultDto { Success = true, Message = "ASP.NET Redis cache cleared" };
            aspnetSuccess = true;
            _logger.LogInformation("ASP.NET Redis cache cleared");
        }
        catch (Exception ex)
        {
            results["aspnetRedis"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
            _logger.LogWarning(ex, "Failed to clear ASP.NET Redis cache - is Redis running?");
        }

        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(10));

            var requestBody = new { clear_qdrant = false, clear_redis = true, clear_patterns = false, clear_visited_urls = false };
            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await client.PostAsync(_pythonClient.BuildUrl("/api/v1/admin/reset"), content, ct);

            if (response.IsSuccessStatusCode)
            {
                results["pythonRedis"] = new ResetComponentResultDto { Success = true, Message = "Python service Redis cleared" };
                _logger.LogInformation("Python service Redis cleared");
            }
            else
            {
                var errorBody = await response.Content.ReadAsStringAsync(ct);
                results["pythonRedis"] = new ResetComponentResultDto { Success = false, Error = $"HTTP {(int)response.StatusCode}: {errorBody}" };
            }
        }
        catch (HttpRequestException)
        {
            results["pythonRedis"] = new ResetComponentResultDto { Success = false, Error = "Python service unavailable (this is OK if service isn't running)" };
            _logger.LogInformation("Python service not available - skipping Python Redis clear");
        }
        catch (TaskCanceledException)
        {
            results["pythonRedis"] = new ResetComponentResultDto { Success = false, Error = "Request timed out - Python service may be unavailable" };
            _logger.LogInformation("Python service timed out - skipping Python Redis clear");
        }
        catch (Exception ex)
        {
            results["pythonRedis"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
            _logger.LogWarning(ex, "Failed to clear Python service Redis");
        }

        var overallMessage = aspnetSuccess
            ? "ASP.NET Redis cache cleared successfully"
            : "Failed to clear Redis cache - is Redis service running?";

        return new RedisClearResultDto
        {
            Success = aspnetSuccess,
            Message = overallMessage,
            Details = results,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public async Task<PythonServiceClearResultDto> ClearQdrantAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Clearing Qdrant vector database...");

        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(60));

            var requestBody = new { clear_qdrant = true, clear_redis = false, clear_patterns = true, clear_visited_urls = true };
            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await client.PostAsync(_pythonClient.BuildUrl("/api/v1/admin/reset"), content, ct);

            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync(ct);
                _logger.LogInformation("Qdrant cleared");

                return new PythonServiceClearResultDto
                {
                    Success = true,
                    Details = responseBody,
                    Timestamp = DateTime.UtcNow
                };
            }

            var errorBody = await response.Content.ReadAsStringAsync(ct);
            return new PythonServiceClearResultDto
            {
                Success = false,
                Error = errorBody,
                Timestamp = DateTime.UtcNow
            };
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("Python service not available - clearing Qdrant directly");
            return await ClearQdrantDirectResultAsync("Python service unavailable");
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Python service request timed out - clearing Qdrant directly");
            return await ClearQdrantDirectResultAsync("Python request timed out");
        }
    }

    private async Task<PythonServiceClearResultDto> ClearQdrantDirectResultAsync(string pythonError)
    {
        var (ok, deleted, qdrantError) = await AdminDatabaseHelpers.ClearQdrantDirectAsync(_healthManager, _httpClientFactory, _logger);
        return new PythonServiceClearResultDto
        {
            Success = ok,
            Details = ok ? $"{pythonError}; {deleted} Qdrant collections cleared directly via HTTP API" : null,
            Error = ok ? null : $"{pythonError}; direct Qdrant clear also failed: {qdrantError ?? "unknown"}",
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public async Task<PythonServiceClearResultDto> ClearPatternsAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Clearing learned patterns...");

        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(30));

            var response = await client.PostAsync(
                _pythonClient.BuildUrl("/api/v1/admin/clear-patterns"),
                new StringContent("{}", System.Text.Encoding.UTF8, "application/json"),
                ct);

            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync(ct);
                _logger.LogInformation("Patterns cleared");

                return new PythonServiceClearResultDto
                {
                    Success = true,
                    Details = responseBody,
                    Timestamp = DateTime.UtcNow
                };
            }

            var errorBody = await response.Content.ReadAsStringAsync(ct);
            return new PythonServiceClearResultDto
            {
                Success = false,
                Error = errorBody,
                Timestamp = DateTime.UtcNow
            };
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("Python service not available - cannot clear patterns");
            return new PythonServiceClearResultDto { Success = false, Error = "Python service unavailable" };
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Python service request timed out");
            return new PythonServiceClearResultDto { Success = false, Error = "Request timeout" };
        }
    }

    /// <inheritdoc />
    public async Task<ClearResultDto> ClearAnalyticsAsync(CancellationToken ct = default)
    {
        var clearedCounts = new Dictionary<string, int>();

        _logger.LogInformation("Clearing analytics and metrics data...");

        clearedCounts["SearchAnalytics"] = await _context.SearchAnalytics.CountAsync(ct);
        _context.SearchAnalytics.RemoveRange(_context.SearchAnalytics);

        clearedCounts["SearchActivities"] = await _context.SearchActivities.CountAsync(ct);
        _context.SearchActivities.RemoveRange(_context.SearchActivities);

        clearedCounts["ApiUsageLogs"] = await _context.ApiUsageLogs.CountAsync(ct);
        _context.ApiUsageLogs.RemoveRange(_context.ApiUsageLogs);

        clearedCounts["DataQualityMetrics"] = await _context.DataQualityMetrics.CountAsync(ct);
        _context.DataQualityMetrics.RemoveRange(_context.DataQualityMetrics);

        clearedCounts["DataQualityReports"] = await _context.DataQualityReports.CountAsync(ct);
        _context.DataQualityReports.RemoveRange(_context.DataQualityReports);

        clearedCounts["DataQualityIssues"] = await _context.DataQualityIssues.CountAsync(ct);
        _context.DataQualityIssues.RemoveRange(_context.DataQualityIssues);

        clearedCounts["DailyMetrics"] = await _context.DailyMetrics.CountAsync(ct);
        _context.DailyMetrics.RemoveRange(_context.DailyMetrics);

        clearedCounts["LlmRequestLogs"] = await _context.LlmRequestLogs.CountAsync(ct);
        _context.LlmRequestLogs.RemoveRange(_context.LlmRequestLogs);

        clearedCounts["LlmServerHealthLogs"] = await _context.LlmServerHealthLogs.CountAsync(ct);
        _context.LlmServerHealthLogs.RemoveRange(_context.LlmServerHealthLogs);

        clearedCounts["UserSessions"] = await _context.UserSessions.CountAsync(ct);
        _context.UserSessions.RemoveRange(_context.UserSessions);

        clearedCounts["UserInteractions"] = await _context.UserInteractions.CountAsync(ct);
        _context.UserInteractions.RemoveRange(_context.UserInteractions);

        await _context.SaveChangesAsync(ct);

        var totalCleared = clearedCounts.Values.Sum();
        _logger.LogInformation("Cleared {Count} analytics/metrics records", totalCleared);

        return new ClearResultDto
        {
            Success = true,
            Message = $"Analytics data cleared ({totalCleared} records)",
            ClearedCounts = clearedCounts,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public async Task<ClearResultDto> ClearScraperDataAsync(CancellationToken ct = default)
    {
        var clearedCounts = new Dictionary<string, int>();

        _logger.LogInformation("Clearing scraper-related data...");

        clearedCounts["ExtractionPipelineSteps"] = await _context.ExtractionPipelineSteps.CountAsync(ct);
        _context.ExtractionPipelineSteps.RemoveRange(_context.ExtractionPipelineSteps);

        clearedCounts["ExtractedElements"] = await _context.ExtractedElements.CountAsync(ct);
        _context.ExtractedElements.RemoveRange(_context.ExtractedElements);

        await _context.SaveChangesAsync(ct);

        clearedCounts["ExtractionPipelineCaptures"] = await _context.ExtractionPipelineCaptures.CountAsync(ct);
        _context.ExtractionPipelineCaptures.RemoveRange(_context.ExtractionPipelineCaptures);

        clearedCounts["DomReplayCaptures"] = await _context.DomReplayCaptures.CountAsync(ct);
        _context.DomReplayCaptures.RemoveRange(_context.DomReplayCaptures);

        clearedCounts["ExtractionReviews"] = await _context.ExtractionReviews.CountAsync(ct);
        _context.ExtractionReviews.RemoveRange(_context.ExtractionReviews);

        clearedCounts["ScraperActivityLogs"] = await _context.ScraperActivityLogs.CountAsync(ct);
        _context.ScraperActivityLogs.RemoveRange(_context.ScraperActivityLogs);

        clearedCounts["ScraperStatistics"] = await _context.ScraperStatistics.CountAsync(ct);
        _context.ScraperStatistics.RemoveRange(_context.ScraperStatistics);

        clearedCounts["AlertHistory"] = await _context.AlertHistory.CountAsync(ct);
        _context.AlertHistory.RemoveRange(_context.AlertHistory);

        clearedCounts["ScraperAlerts"] = await _context.ScraperAlerts.CountAsync(ct);
        _context.ScraperAlerts.RemoveRange(_context.ScraperAlerts);

        clearedCounts["ScraperRuns"] = await _context.ScraperRuns.CountAsync(ct);
        _context.ScraperRuns.RemoveRange(_context.ScraperRuns);

        clearedCounts["FixturePipelineRuns"] = await _context.FixturePipelineRuns.CountAsync(ct);
        _context.FixturePipelineRuns.RemoveRange(_context.FixturePipelineRuns);

        await _context.SaveChangesAsync(ct);

        clearedCounts["LlmTemplateValidationResults"] = await _context.LlmTemplateValidationResults.CountAsync(ct);
        _context.LlmTemplateValidationResults.RemoveRange(_context.LlmTemplateValidationResults);

        clearedCounts["LlmTemplateRefinements"] = await _context.LlmTemplateRefinements.CountAsync(ct);
        _context.LlmTemplateRefinements.RemoveRange(_context.LlmTemplateRefinements);

        clearedCounts["LlmTemplateMetrics"] = await _context.LlmTemplateMetrics.CountAsync(ct);
        _context.LlmTemplateMetrics.RemoveRange(_context.LlmTemplateMetrics);

        clearedCounts["LlmGeneratedTemplates"] = await _context.LlmGeneratedTemplates.CountAsync(ct);
        _context.LlmGeneratedTemplates.RemoveRange(_context.LlmGeneratedTemplates);

        clearedCounts["WebsiteFieldMappings"] = await _context.WebsiteFieldMappings.CountAsync(ct);
        _context.WebsiteFieldMappings.RemoveRange(_context.WebsiteFieldMappings);

        clearedCounts["WebsiteAnalyses"] = await _context.WebsiteAnalyses.CountAsync(ct);
        _context.WebsiteAnalyses.RemoveRange(_context.WebsiteAnalyses);

        await _context.SaveChangesAsync(ct);

        var totalCleared = clearedCounts.Values.Sum();
        _logger.LogInformation("Cleared {Count} scraper-related records", totalCleared);

        return new ClearResultDto
        {
            Success = true,
            Message = $"Scraper data cleared ({totalCleared} records)",
            ClearedCounts = clearedCounts,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public async Task<GeocodingTriggerResultDto> TriggerGeocodingAsync(int batchSize, CancellationToken ct = default)
    {
        var boatsToGeocode = await _context.BoatListings
            .Where(b => b.IsActive &&
                       (!b.Latitude.HasValue || !b.Longitude.HasValue ||
                        b.Latitude == 0 || b.Longitude == 0) &&
                       (!string.IsNullOrEmpty(b.City) || !string.IsNullOrEmpty(b.State)))
            .CountAsync(ct);

        Hangfire.BackgroundJob.Enqueue<SailNexus.Jobs.GeocodingBackgroundJob>(
            job => job.GeocodeBoatsWithMissingCoordinatesAsync(batchSize));

        _logger.LogInformation("Triggered geocoding job for up to {BatchSize} of {Total} listings needing coordinates",
            batchSize, boatsToGeocode);

        return new GeocodingTriggerResultDto
        {
            Message = "Geocoding job triggered",
            ListingsNeedingCoordinates = boatsToGeocode,
            BatchSize = batchSize
        };
    }
}
