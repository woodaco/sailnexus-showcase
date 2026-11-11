using SailNexus.Models.Enums;
using System.Text.Json;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Concrete impl of <see cref="IPythonScraperWorkerService"/>.
///
/// "Worker" here is a thin compatibility view over Crawl4AI sessions —
/// the legacy worker model was retired but the dashboard / scraper
/// controllers still call worker endpoints. This impl maps each session
/// to a worker shape and forwards lifecycle commands to the
/// session service.
/// </summary>
public sealed class PythonScraperWorkerService : IPythonScraperWorkerService
{
    private readonly PythonScraperServiceHttp _http;
    private readonly IPythonScraperCrawl4AiSessionService _sessions;
    private readonly ILogger<PythonScraperWorkerService> _logger;

    public PythonScraperWorkerService(
        PythonScraperServiceHttp http,
        IPythonScraperCrawl4AiSessionService sessions,
        ILogger<PythonScraperWorkerService> logger)
    {
        _http = http;
        _sessions = sessions;
        _logger = logger;
    }

    public async Task<List<Dictionary<string, object>>> GetPythonWorkersAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var sessions = await _sessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);

            var workers = sessions.Select(session => new Dictionary<string, object>
            {
                ["worker_id"] = session.TryGetValue("session_id", out var sessionId) ? sessionId?.ToString() ?? "" : ((int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % int.MaxValue)).ToString(),
                ["scraper_id"] = session.TryGetValue("scraper_id", out var scraperId) ? scraperId : 0,
                ["status"] = MapSessionStatusToWorkerStatus(session.TryGetValue("status", out var status) ? status?.ToString() ?? "unknown" : "unknown"),
                ["created_at"] = session.TryGetValue("started_at", out var startedAt) ? startedAt : DateTime.UtcNow,
                ["last_used"] = session.TryGetValue("started_at", out var lastUsed) ? lastUsed : DateTime.UtcNow,
                ["total_requests"] = session.TryGetValue("completed", out var completed) ? completed : 0,
                ["successful_requests"] = session.TryGetValue("completed", out var success) ? success : 0,
                ["failed_requests"] = 0,
                ["current_url"] = session.TryGetValue("url", out var url) ? url?.ToString() ?? "" : "",
                ["session_type"] = "crawl4ai",
                ["items_processed_per_minute"] = 30,
                ["average_response_time"] = 1000.0,
                ["success_rate"] = 95.0,
                ["error_count"] = 0
            }).ToList();

            return workers;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Crawl4AI sessions for worker compatibility. " +
                "Worker status will be unavailable until the Python scraper service is reachable");
            return new List<Dictionary<string, object>>();
        }
    }

    private static string MapSessionStatusToWorkerStatus(string sessionStatus)
    {
        return sessionStatus.ToLower() switch
        {
            "scraping" or "processing" => "running",
            "completed" => "idle",
            "failed" => "error",
            "cancelled" => "idle",
            _ => "idle"
        };
    }

    public async Task<bool> StartPythonWorkerAsync(int scraperId, List<string> targetUrls, CancellationToken cancellationToken = default)
    {
        try
        {
            var timestamp = (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % int.MaxValue);
            var sessionId = $"scraper_{scraperId}_{timestamp}";
            var sessionCreated = await _sessions.CreateCrawl4AiSessionAsync(sessionId, new { scraper_id = scraperId }, cancellationToken);
            if (!sessionCreated)
            {
                _logger.LogError("Failed to create Crawl4AI session for scraper {ScraperConfigurationId}", scraperId);
                return false;
            }

            return await _sessions.StartCrawl4AiScrapingAsync(sessionId, targetUrls, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting Crawl4AI session for scraper {ScraperConfigurationId}", scraperId);
            return false;
        }
    }

    public async Task<bool> StopPythonWorkerAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Sending stop request for scraper {ScraperId} to Python service", scraperId);

            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.PostAsync($"api/v1/scraper/{scraperId}/stop", null),
                $"stop-scraper-{scraperId}"
            );

            if (result != null)
            {
                var success = false;
                if (result.TryGetValue("success", out var successObj))
                {
                    if (successObj is JsonElement je && je.ValueKind == JsonValueKind.True)
                        success = true;
                    else if (successObj is bool b)
                        success = b;
                }

                var sessionsStopped = 0;
                if (result.TryGetValue("sessions_stopped", out var stoppedObj))
                {
                    sessionsStopped = PythonScraperJsonHelpers.GetIntFromObject(stoppedObj);
                }

                _logger.LogInformation(
                    "Scraper {ScraperId} stop result: success={Success}, sessions_stopped={SessionsStopped}",
                    scraperId, success, sessionsStopped);

                return success;
            }

            _logger.LogWarning("Scraper-level stop returned null, falling back to session-by-session stop");
            return await StopScraperSessionsIndividuallyAsync(scraperId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping scraper {ScraperId} via dedicated endpoint, trying fallback", scraperId);
            return await StopScraperSessionsIndividuallyAsync(scraperId, cancellationToken);
        }
    }

    /// <summary>
    /// Fallback method to stop scraper sessions individually.
    /// Used when the scraper-level stop endpoint fails.
    /// </summary>
    private async Task<bool> StopScraperSessionsIndividuallyAsync(int scraperId, CancellationToken cancellationToken)
    {
        try
        {
            var sessions = await _sessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);
            var scraperSessions = sessions.Where(s =>
                s.TryGetValue("scraper_id", out var sId) &&
                PythonScraperJsonHelpers.GetIntFromObject(sId) == scraperId).ToList();

            if (!scraperSessions.Any())
            {
                _logger.LogInformation("No active sessions found for scraper {ScraperId}", scraperId);
                return true;
            }

            var stoppedCount = 0;
            foreach (var session in scraperSessions)
            {
                if (session.TryGetValue("session_id", out var sessionId))
                {
                    var sessionIdStr = sessionId?.ToString() ?? "";
                    if (!string.IsNullOrEmpty(sessionIdStr))
                    {
                        var stopped = await _sessions.StopCrawl4AiSessionAsync(sessionIdStr, cancellationToken);
                        if (stopped) stoppedCount++;
                    }
                }
            }

            _logger.LogInformation("Fallback: Stopped {StoppedCount} of {TotalCount} sessions for scraper {ScraperId}",
                stoppedCount, scraperSessions.Count, scraperId);
            return stoppedCount == scraperSessions.Count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in fallback session stopping for scraper {ScraperId}", scraperId);
            return false;
        }
    }

    public async Task<Dictionary<string, object>?> GetPythonWorkerStatusAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            var sessions = await _sessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);
            var scraperSessions = sessions.Where(s =>
                s.TryGetValue("scraper_id", out var sId) &&
                PythonScraperJsonHelpers.GetIntFromObject(sId) == scraperId).ToList();

            if (!scraperSessions.Any())
            {
                return null;
            }

            var activeSessions = scraperSessions.Where(s =>
                s.TryGetValue("status", out var status) &&
                (string.Equals(status?.ToString(), "scraping", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(status?.ToString(), "processing", StringComparison.OrdinalIgnoreCase))).Count();

            var completedSessions = scraperSessions.Where(s =>
                s.TryGetValue("status", out var status) &&
                Enum.TryParse<Models.Scrapers.ScraperRunStatus>(status?.ToString(), true, out var parsed) &&
                parsed == Models.Scrapers.ScraperRunStatus.Completed).Count();

            var failedSessions = scraperSessions.Where(s =>
                s.TryGetValue("status", out var status) &&
                Enum.TryParse<Models.Scrapers.ScraperRunStatus>(status?.ToString(), true, out var parsed) &&
                parsed == Models.Scrapers.ScraperRunStatus.Failed).Count();

            var isRunning = activeSessions > 0;
            var overallStatus = isRunning ? "running" : (failedSessions > 0 ? "failed" : "idle");

            return new Dictionary<string, object>
            {
                ["worker_id"] = scraperId,
                ["status"] = overallStatus,
                ["is_running"] = isRunning,
                ["session_count"] = scraperSessions.Count,
                ["active_sessions"] = activeSessions,
                ["completed_sessions"] = completedSessions,
                ["failed_sessions"] = failedSessions
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Crawl4AI session status for scraper {ScraperConfigurationId}", scraperId);
            return null;
        }
    }

    public Task<bool> PausePythonWorkerAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException($"Pause operation is not supported by the Crawl4AI scraper backend (scraper {scraperId}).");
    }

    public Task<bool> ResumePythonWorkerAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException($"Resume operation is not supported by the Crawl4AI scraper backend (scraper {scraperId}).");
    }

    public Task<bool> UpdatePythonWorkerConfigAsync(int scraperId, object request, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException($"Config update is not supported by the Crawl4AI scraper backend (scraper {scraperId}). Sessions are immutable.");
    }

    public async Task<Dictionary<string, object>?> GetPythonWorkerConfigAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            var sessions = await _sessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);
            var scraperSession = sessions.FirstOrDefault(s =>
                s.TryGetValue("scraper_id", out var sId) &&
                PythonScraperJsonHelpers.GetIntFromObject(sId) == scraperId);

            if (scraperSession != null)
            {
                return new Dictionary<string, object>
                {
                    ["scraper_id"] = scraperId,
                    ["session_type"] = "crawl4ai",
                    ["config"] = scraperSession.TryGetValue("config", out var config) ? config : new Dictionary<string, object>()
                };
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Crawl4AI session config for scraper {ScraperConfigurationId}", scraperId);
            return null;
        }
    }
}
