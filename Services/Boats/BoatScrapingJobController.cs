using SailNexus.Services.Scrapers;

namespace SailNexus.Services.Boats;

/// <summary>
/// Concrete impl of <see cref="IBoatScrapingJobController"/>. Polls the Python
/// scraper service for active-run status and asks the worker layer to stop the
/// run on cancel.
/// </summary>
public sealed class BoatScrapingJobController : IBoatScrapingJobController
{
    private readonly IPythonScraperHealthService _pythonScraperHealth;
    private readonly IPythonScraperWorkerService _pythonScraperWorkers;
    private readonly ILogger<BoatScrapingJobController> _logger;

    public BoatScrapingJobController(
        IPythonScraperHealthService pythonScraperHealth,
        IPythonScraperWorkerService pythonScraperWorkers,
        ILogger<BoatScrapingJobController> logger)
    {
        _pythonScraperHealth = pythonScraperHealth;
        _pythonScraperWorkers = pythonScraperWorkers;
        _logger = logger;
    }

    public async Task<ScrapingJobProgressDto> GetScrapingJobProgressDtoAsync(int jobId)
    {
        try
        {
            _logger.LogDebug("Getting scraping job status for job {JobId}", jobId);

            var activeRuns = await _pythonScraperHealth.GetActiveScrapingRunsAsync();

            var matchingRun = activeRuns.FirstOrDefault(r =>
                r.TryGetValue("run_id", out var runId) &&
                Convert.ToInt32(runId) == jobId);

            if (matchingRun != null)
            {
                var status = matchingRun.TryGetValue("status", out var statusObj) ? statusObj?.ToString() ?? "Unknown" : "Unknown";
                var startTime = matchingRun.TryGetValue("start_time", out var startObj) && startObj is DateTime start
                    ? start
                    : DateTime.UtcNow;
                var progress = matchingRun.TryGetValue("progress", out var progressObj) && progressObj != null
                    ? Convert.ToDecimal(progressObj)
                    : 0m;
                var error = matchingRun.TryGetValue("error", out var errorObj) ? errorObj?.ToString() : null;

                return new ScrapingJobProgressDto
                {
                    JobId = jobId,
                    Status = MapPythonStatusToJobStatus(status),
                    CreatedAt = startTime,
                    StartedAt = startTime,
                    ProgressPercentage = progress,
                    ErrorMessage = error,
                    Metadata = matchingRun.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
                };
            }

            // Job not in active runs — may have completed, failed, or never started.
            _logger.LogInformation("Job {JobId} not found in active runs, assuming completed or not started", jobId);

            return new ScrapingJobProgressDto
            {
                JobId = jobId,
                Status = "Unknown",
                CreatedAt = DateTime.UtcNow,
                ErrorMessage = "Job not found in active runs",
                Metadata = new Dictionary<string, object>
                {
                    ["note"] = "Job may have completed, failed, or never started"
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraping job status for job {JobId}", jobId);
            return new ScrapingJobProgressDto
            {
                JobId = jobId,
                Status = "Failed",
                ErrorMessage = ex.Message,
                CreatedAt = DateTime.UtcNow
            };
        }
    }

    public async Task<bool> CancelScrapingJobAsync(int jobId)
    {
        try
        {
            _logger.LogInformation("Attempting to cancel scraping job {JobId}", jobId);

            var activeRuns = await _pythonScraperHealth.GetActiveScrapingRunsAsync();

            var matchingRun = activeRuns.FirstOrDefault(r =>
                r.TryGetValue("run_id", out var runId) &&
                Convert.ToInt32(runId) == jobId);

            if (matchingRun == null)
            {
                _logger.LogWarning("Job {JobId} not found in active runs, may already be completed or cancelled", jobId);
                return false;
            }

            if (matchingRun.TryGetValue("scraper_id", out var scraperIdObj))
            {
                var scraperId = Convert.ToInt32(scraperIdObj);
                _logger.LogInformation("Stopping scraper {ScraperId} for job {JobId}", scraperId, jobId);

                var stopped = await _pythonScraperWorkers.StopPythonWorkerAsync(scraperId);

                if (stopped)
                {
                    _logger.LogInformation("Successfully cancelled scraping job {JobId}", jobId);
                    return true;
                }

                _logger.LogWarning("Failed to stop scraper {ScraperId} for job {JobId}", scraperId, jobId);
                return false;
            }

            _logger.LogWarning("Job {JobId} found but no scraper_id available for cancellation", jobId);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling scraping job {JobId}", jobId);
            return false;
        }
    }

    private static string MapPythonStatusToJobStatus(string pythonStatus) =>
        pythonStatus.ToLower() switch
        {
            "running" or "scraping" or "processing" => "Running",
            "completed" or "success" => "Completed",
            "failed" or "error" => "Failed",
            "cancelled" or "stopped" => "Cancelled",
            "pending" or "queued" => "Pending",
            _ => "Unknown"
        };
}
