using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using System.Text.Json;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Concrete impl of <see cref="IPythonScraperHealthService"/>.
/// Owns health-check + active-run discovery (which is sourced from the
/// Crawl4AI session list).
/// </summary>
public sealed class PythonScraperHealthService : IPythonScraperHealthService
{
    private readonly PythonScraperServiceHttp _http;
    private readonly IPythonScraperCrawl4AiSessionService _sessions;
    private readonly ILogger<PythonScraperHealthService> _logger;

    public PythonScraperHealthService(
        PythonScraperServiceHttp http,
        IPythonScraperCrawl4AiSessionService sessions,
        ILogger<PythonScraperHealthService> logger)
    {
        _http = http;
        _sessions = sessions;
        _logger = logger;
    }

    public async Task<Dictionary<string, object>> GetServiceHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.GetAsync("health"),
                "health-check"
            );

            if (result == null)
            {
                return new Dictionary<string, object>
                {
                    ["status"] = "unavailable",
                    ["message"] = "Python service is not available (may still be starting)"
                };
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Python service health check failed (service may still be starting): {Message}", ex.Message);
            return new Dictionary<string, object>
            {
                ["status"] = "unavailable",
                ["message"] = "Python service is not available (may still be starting)",
                ["error"] = ex.Message
            };
        }
    }

    public async Task<ScraperHealthCheckResult?> HealthCheckScraperAsync(
        int scraperId,
        string targetUrl,
        string? userAgent = null,
        int timeoutMs = 10_000,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(targetUrl))
        {
            throw new ArgumentException("targetUrl is required", nameof(targetUrl));
        }

        var queryParts = new List<string>
        {
            $"target_url={Uri.EscapeDataString(targetUrl)}",
            $"timeout_ms={timeoutMs}"
        };
        if (!string.IsNullOrWhiteSpace(userAgent))
        {
            queryParts.Add($"user_agent={Uri.EscapeDataString(userAgent)}");
        }
        var path = $"api/v1/scrapers/{scraperId}/health?{string.Join('&', queryParts)}";

        try
        {
            using var response = await _http.HttpClient.GetAsync(path, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Python scraper health endpoint returned {StatusCode} for scraper {ScraperId}",
                    response.StatusCode, scraperId);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<ScraperHealthCheckResult>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return result;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to invoke Python scraper health endpoint for scraper {ScraperId} at {TargetUrl}",
                scraperId, targetUrl);
            return null;
        }
    }

    public async Task<List<Dictionary<string, object>>> GetActiveScrapingRunsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var sessions = await _sessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);

            var activeRuns = sessions.Where(s =>
                s.TryGetValue("status", out var status) &&
                (string.Equals(status?.ToString(), "scraping", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(status?.ToString(), "processing", StringComparison.OrdinalIgnoreCase)))
                .Select(session => new Dictionary<string, object>
                {
                    ["run_id"] = session.TryGetValue("session_id", out var sessionId) ? sessionId?.ToString()?.GetHashCode() ?? 0 : 0,
                    ["scraper_id"] = session.TryGetValue("scraper_id", out var scraperId) ? scraperId : 0,
                    ["scraper_name"] = $"Crawl4AI Session",
                    ["status"] = session.TryGetValue("status", out var sessionStatus) ? sessionStatus?.ToString() ?? "unknown" : "unknown",
                    ["stage"] = "Processing",
                    ["progress"] = PythonScraperJsonHelpers.CalculateSessionProgress(session),
                    ["items_scraped"] = session.TryGetValue("completed", out var completed) ? completed : 0,
                    ["current_url"] = session.TryGetValue("url", out var url) ? url?.ToString() ?? "" : "",
                    ["start_time"] = session.TryGetValue("started_at", out var startedAt) ? startedAt : DateTime.UtcNow,
                    ["estimated_completion"] = (object?)null,
                    ["error"] = session.TryGetValue("error", out var error) ? error : (object?)null,
                    ["average_response_time"] = session.TryGetValue("avg_response_time", out var avgRt) ? avgRt : 0.0,
                    ["requests_per_minute"] = session.TryGetValue("requests_per_minute", out var rpm) ? rpm : 0,
                    ["success_rate"] = PythonScraperJsonHelpers.CalculateSessionSuccessRate(session),
                    ["bytes_downloaded"] = session.TryGetValue("bytes_downloaded", out var bytes) ? bytes : 0L
                }).ToList();

            return activeRuns.Cast<Dictionary<string, object>>().ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active scraping runs from Crawl4AI. " +
                "This may indicate the Python scraper service is down or unreachable");
            return new List<Dictionary<string, object>>();
        }
    }
}
