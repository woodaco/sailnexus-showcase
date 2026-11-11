using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Assembles <see cref="ScraperLogEntry"/> results from
/// <see cref="ScraperActivityLog"/> rows, falling back to raw
/// <c>ScraperRun.LogOutput</c> when no activity entries exist. Carved from
/// PythonScraperManager.Logs.cs (T-0688 sub-slice 3).
/// </summary>
public sealed class ScraperLogsManager : IScraperLogsManager
{
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly IScraperRunRepository _runRepo;
    private readonly IScraperActivityLogRepository _activityLogRepo;
    private readonly ILogger<ScraperLogsManager> _logger;

    public ScraperLogsManager(
        IScraperConfigurationRepository scraperRepo,
        IScraperRunRepository runRepo,
        IScraperActivityLogRepository activityLogRepo,
        ILogger<ScraperLogsManager> logger)
    {
        _scraperRepo = scraperRepo ?? throw new ArgumentNullException(nameof(scraperRepo));
        _runRepo = runRepo ?? throw new ArgumentNullException(nameof(runRepo));
        _activityLogRepo = activityLogRepo ?? throw new ArgumentNullException(nameof(activityLogRepo));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ScraperLogsResult> GetScraperLogsAsync(int scraperId, int limit = 50, string? level = null, DateTime? startTime = null, DateTime? endTime = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var scraper = await _scraperRepo.GetByIdAsync(scraperId);
            if (scraper == null)
            {
                return new ScraperLogsResult
                {
                    Success = false,
                    Error = $"Scraper with ID {scraperId} not found",
                    ScraperId = scraperId
                };
            }

            var logs = new List<ScraperLogEntry>();

            // First, try to get activity logs from ScraperActivityLog table
            var activityLogs = await _activityLogRepo.GetByScraperIdAsync(scraperId, startTime);

            if (activityLogs.Any())
            {
                // Filter by end time if specified
                if (endTime.HasValue)
                {
                    activityLogs = activityLogs.Where(l => l.Timestamp <= endTime.Value).ToList();
                }

                // Map activity logs to the expected format
                foreach (var log in activityLogs)
                {
                    var logLevel = DeriveLogLevel(log);

                    // Apply level filter
                    if (!string.IsNullOrEmpty(level) && !string.Equals(logLevel, level, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    logs.Add(new ScraperLogEntry
                    {
                        Id = $"activity-{log.Id}",
                        Timestamp = log.Timestamp.ToString("o"),
                        Level = logLevel,
                        Message = BuildLogMessage(log),
                        Source = $"Scraper-{scraperId}",
                        Phase = log.Phase,
                        SubPhase = log.SubPhase,
                        ItemsProcessed = log.ItemsProcessed,
                        ItemsFailed = log.ItemsFailed,
                        ProgressPercentage = log.ProgressPercentage
                    });
                }
            }

            // If no activity logs, fallback to ScraperRun.LogOutput
            if (!logs.Any())
            {
                var runs = await _runRepo.GetByScraperConfigurationIdAsync(scraperId);

                // Filter runs by time range
                if (startTime.HasValue)
                {
                    runs = runs.Where(r => r.StartTime >= startTime.Value).ToList();
                }
                if (endTime.HasValue)
                {
                    runs = runs.Where(r => r.StartTime <= endTime.Value).ToList();
                }

                foreach (var run in runs.OrderByDescending(r => r.StartTime))
                {
                    if (!string.IsNullOrWhiteSpace(run.LogOutput))
                    {
                        var logLines = run.LogOutput.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (var line in logLines)
                        {
                            var parsedLog = ParseLogLine(line, run);

                            if (!string.IsNullOrEmpty(level) && !string.Equals(parsedLog.Level, level, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            logs.Add(new ScraperLogEntry
                            {
                                Id = parsedLog.Id,
                                Timestamp = parsedLog.Timestamp,
                                Level = parsedLog.Level,
                                Message = parsedLog.Message,
                                Source = parsedLog.Source
                            });

                            if (logs.Count >= limit)
                                break;
                        }
                    }

                    // Add run status as a log entry
                    var runLevel = run.Status == ScraperRunStatus.Failed ? "ERROR" : "INFO";

                    if (string.IsNullOrEmpty(level) || string.Equals(runLevel, level, StringComparison.OrdinalIgnoreCase))
                    {
                        logs.Add(new ScraperLogEntry
                        {
                            Id = $"run-{run.Id}",
                            Timestamp = run.StartTime.ToString("o"),
                            Level = runLevel,
                            Message = $"Run {run.Status}: {run.ItemsProcessed} items processed, {run.ItemsAdded} added, {run.ItemsUpdated} updated" +
                                     (run.Status == ScraperRunStatus.Failed && !string.IsNullOrEmpty(run.ErrorMessage) ? $" - Error: {run.ErrorMessage}" : ""),
                            Source = $"Scraper-{scraperId}"
                        });
                    }

                    if (logs.Count >= limit)
                        break;
                }
            }

            // Apply limit
            logs = logs.Take(limit).ToList();

            return new ScraperLogsResult
            {
                Success = true,
                ScraperId = scraperId,
                ScraperName = scraper.Name,
                Logs = logs,
                TotalCount = logs.Count
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting logs for scraper {ScraperId}", scraperId);
            return new ScraperLogsResult
            {
                Success = false,
                Error = "Failed to retrieve scraper logs",
                ScraperId = scraperId
            };
        }
    }

    private static string DeriveLogLevel(ScraperActivityLog log)
    {
        if (log.ErrorsEncountered > 0 || log.ItemsFailed > 0)
            return "ERROR";
        if (log.Phase?.Contains("error", StringComparison.OrdinalIgnoreCase) == true)
            return "ERROR";
        if (log.Phase?.Contains("warn", StringComparison.OrdinalIgnoreCase) == true)
            return "WARN";
        if (log.Phase?.Contains("debug", StringComparison.OrdinalIgnoreCase) == true)
            return "DEBUG";
        return "INFO";
    }

    private static string BuildLogMessage(ScraperActivityLog log)
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(log.PhaseDisplayName))
            parts.Add($"[{log.PhaseDisplayName}]");
        else if (!string.IsNullOrEmpty(log.Phase))
            parts.Add($"[{log.Phase}]");

        if (!string.IsNullOrEmpty(log.CurrentAction))
            parts.Add(log.CurrentAction);

        if (log.ItemsProcessed > 0)
            parts.Add($"- {log.ItemsProcessed} items processed");

        if (log.ItemsFailed > 0)
            parts.Add($"({log.ItemsFailed} failed)");

        if (log.ProgressPercentage > 0)
            parts.Add($"[{log.ProgressPercentage}%]");

        if (!string.IsNullOrEmpty(log.CurrentUrl))
            parts.Add($"- {log.CurrentUrl}");

        return parts.Count > 0 ? string.Join(" ", parts) : "Activity log entry";
    }

    private record ParsedLogEntry(string Id, string Timestamp, string Level, string Message, string Source);

    private static ParsedLogEntry ParseLogLine(string line, ScraperRun run)
    {
        var level = "INFO";
        var message = line;

        if (line.Contains("[ERROR]", StringComparison.OrdinalIgnoreCase) || line.Contains("ERROR:", StringComparison.OrdinalIgnoreCase))
            level = "ERROR";
        else if (line.Contains("[WARN]", StringComparison.OrdinalIgnoreCase) || line.Contains("WARNING:", StringComparison.OrdinalIgnoreCase))
            level = "WARN";
        else if (line.Contains("[DEBUG]", StringComparison.OrdinalIgnoreCase) || line.Contains("DEBUG:", StringComparison.OrdinalIgnoreCase))
            level = "DEBUG";
        else if (line.Contains("[INFO]", StringComparison.OrdinalIgnoreCase) || line.Contains("INFO:", StringComparison.OrdinalIgnoreCase))
            level = "INFO";

        return new ParsedLogEntry(
            $"log-{run.Id}-{Guid.NewGuid():N}",
            run.StartTime.ToString("o"),
            level,
            message.Trim(),
            $"Run-{run.Id}"
        );
    }
}
