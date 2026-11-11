using SailNexus.Models.Scrapers;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Concrete impl of <see cref="IPythonScraperWorkerAdminService"/>.
/// </summary>
public sealed class PythonScraperWorkerAdminService : IPythonScraperWorkerAdminService
{
    private readonly PythonScraperServiceHttp _http;
    private readonly IPythonScraperCrawl4AiSessionService _sessions;
    private readonly ILogger<PythonScraperWorkerAdminService> _logger;

    public PythonScraperWorkerAdminService(
        PythonScraperServiceHttp http,
        IPythonScraperCrawl4AiSessionService sessions,
        ILogger<PythonScraperWorkerAdminService> logger)
    {
        _http = http;
        _sessions = sessions;
        _logger = logger;
    }

    public Task<Dictionary<string, object>> BulkPythonWorkerActionAsync(object request, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Bulk worker operations are not supported by the Crawl4AI scraper backend.");
    }

    public async Task<Dictionary<string, object>> GetPythonWorkerPerformanceMetricsAsync(int? scraperId, int hours, CancellationToken cancellationToken = default)
    {
        try
        {
            var sessions = await _sessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);
            if (scraperId.HasValue)
            {
                sessions = sessions.Where(s =>
                    s.TryGetValue("scraper_id", out var sId) &&
                    PythonScraperJsonHelpers.GetIntFromObject(sId) == scraperId.Value).ToList();
            }

            return new Dictionary<string, object>
            {
                ["total_sessions"] = sessions.Count,
                ["active_sessions"] = sessions.Count(s => s.TryGetValue("status", out var status) &&
                    (string.Equals(status?.ToString(), "scraping", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(status?.ToString(), "processing", StringComparison.OrdinalIgnoreCase))),
                ["completed_sessions"] = sessions.Count(s => s.TryGetValue("status", out var status) &&
                    Enum.TryParse<ScraperRunStatus>(status?.ToString(), true, out var parsed) &&
                    parsed == ScraperRunStatus.Completed),
                ["hours"] = hours,
                ["scraper_id"] = scraperId ?? (object)0
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Crawl4AI performance metrics");
            return new Dictionary<string, object> { { "error", ex.Message } };
        }
    }

    public async Task<Dictionary<string, object>> GetPythonWorkersSummaryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var sessions = await _sessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);
            return new Dictionary<string, object>
            {
                ["total_sessions"] = sessions.Count,
                ["active_sessions"] = sessions.Count(s => s.TryGetValue("status", out var status) &&
                    (string.Equals(status?.ToString(), "scraping", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(status?.ToString(), "processing", StringComparison.OrdinalIgnoreCase))),
                ["completed_sessions"] = sessions.Count(s => s.TryGetValue("status", out var status) &&
                    Enum.TryParse<ScraperRunStatus>(status?.ToString(), true, out var parsed) &&
                    parsed == ScraperRunStatus.Completed),
                ["failed_sessions"] = sessions.Count(s => s.TryGetValue("status", out var status) &&
                    Enum.TryParse<ScraperRunStatus>(status?.ToString(), true, out var parsedFailed) &&
                    parsedFailed == ScraperRunStatus.Failed),
                ["session_type"] = "crawl4ai"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Crawl4AI sessions summary");
            return new Dictionary<string, object> { { "error", ex.Message } };
        }
    }

    public Task<bool> PauseAllPythonWorkersAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Pause all operation not supported by Crawl4AI");
        return Task.FromResult(false);
    }

    public Task<bool> ResumeAllPythonWorkersAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Resume all operation not supported by Crawl4AI");
        return Task.FromResult(false);
    }

    public async Task<bool> StopAllPythonWorkersAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var sessions = await _sessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);
            var stoppedCount = 0;

            foreach (var session in sessions)
            {
                if (session.TryGetValue("session_id", out var sessionId))
                {
                    var stopped = await _sessions.StopCrawl4AiSessionAsync(sessionId?.ToString() ?? string.Empty, cancellationToken);
                    if (stopped) stoppedCount++;
                }
            }

            _logger.LogInformation("Stopped {StoppedCount} of {TotalCount} Crawl4AI sessions", stoppedCount, sessions.Count);
            return stoppedCount == sessions.Count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping all Crawl4AI sessions");
            return false;
        }
    }

    public async Task<Dictionary<string, object>> ExploreWebsiteAsync(string url, int maxPages, bool analyzeStructure, bool extractSample, int timeout, CancellationToken cancellationToken = default)
    {
        var request = new
        {
            url,
            max_pages = maxPages,
            analyze_structure = analyzeStructure,
            extract_sample = extractSample,
            timeout
        };

        var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        var content = new StringContent(json, Encoding.UTF8, MediaTypeHeaderValue.Parse("application/json"));

        var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
            () => _http.HttpClient.PostAsync("api/v1/explore", content),
            "explore-website"
        );

        return result ?? new Dictionary<string, object>();
    }
}
