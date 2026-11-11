using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Hubs;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Scrapers;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Operator/admin start/stop/pause/force-reset for whole scraper
/// configurations, plus admin worker status + heartbeat snapshots, plus
/// the audit-log entry point used by every scraper-area controller.
/// Carved from PythonScraperManager.Admin.cs + the Callbacks audit-log
/// shim (T-0688 sub-slice 3). Internal worker-stop hops use the narrow
/// <see cref="IPythonScraperWorkerService"/> from T-0688 Wave D — no
/// dependency on the dead Workers partial that used to live on the
/// god-class.
/// </summary>
public sealed class ScraperAdminManager : IScraperAdminManager
{
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly IScraperRunRepository _runRepo;
    private readonly IPythonScraperCrawl4AiSessionService _pythonSessions;
    private readonly IPythonScraperWorkerService _pythonWorkers;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<ScraperAdminManager> _logger;

    public ScraperAdminManager(
        IScraperConfigurationRepository scraperRepo,
        IScraperRunRepository runRepo,
        IPythonScraperCrawl4AiSessionService pythonSessions,
        IPythonScraperWorkerService pythonWorkers,
        IHubContext<ScraperHub> hubContext,
        IAuditLogService auditLogService,
        ILogger<ScraperAdminManager> logger)
    {
        _scraperRepo = scraperRepo ?? throw new ArgumentNullException(nameof(scraperRepo));
        _runRepo = runRepo ?? throw new ArgumentNullException(nameof(runRepo));
        _pythonSessions = pythonSessions ?? throw new ArgumentNullException(nameof(pythonSessions));
        _pythonWorkers = pythonWorkers ?? throw new ArgumentNullException(nameof(pythonWorkers));
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _auditLogService = auditLogService ?? throw new ArgumentNullException(nameof(auditLogService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AdminStartScraperResult> StartScraperAdminAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            var scraper = await _scraperRepo.GetByIdAsync(scraperId);
            if (scraper == null)
            {
                return new AdminStartScraperResult
                {
                    Success = false,
                    ScraperId = scraperId,
                    Error = $"Scraper {scraperId} not found"
                };
            }

            if (!scraper.IsActive)
            {
                return new AdminStartScraperResult
                {
                    Success = false,
                    ScraperId = scraperId,
                    ScraperName = scraper.Name,
                    Error = "Cannot start inactive scraper"
                };
            }

            if (scraper.Status == ScraperStatus.Running)
            {
                return new AdminStartScraperResult
                {
                    Success = false,
                    ScraperId = scraperId,
                    ScraperName = scraper.Name,
                    Error = "Scraper is already running"
                };
            }

            // Create Crawl4AI session with numeric ID
            var timestamp = (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % int.MaxValue);
            var sessionId = timestamp.ToString();
            var scraperConfig = new
            {
                scraper_id = scraper.Id,
                session_id = sessionId,
                target_url = scraper.TargetUrl,
                extraction_type = "llm",
                use_anti_detection = true,
                simulate_user = true
            };

            var sessionCreated = await _pythonSessions.CreateCrawl4AiSessionAsync(sessionId, scraperConfig, cancellationToken);
            if (!sessionCreated)
            {
                return new AdminStartScraperResult
                {
                    Success = false,
                    ScraperId = scraperId,
                    ScraperName = scraper.Name,
                    Error = "Failed to create scraping session"
                };
            }

            // Start scraping
            var targetUrls = new List<string> { scraper.TargetUrl };
            var started = await _pythonSessions.StartCrawl4AiScrapingAsync(sessionId, targetUrls, cancellationToken);

            if (started)
            {
                scraper.Status = ScraperStatus.Running;
                scraper.UpdatedAt = DateTime.UtcNow;
                await _scraperRepo.UpdateAsync(scraper);

                return new AdminStartScraperResult
                {
                    Success = true,
                    Message = $"Scraper {scraper.Name} started successfully",
                    SessionId = sessionId,
                    ScraperId = scraperId,
                    ScraperName = scraper.Name
                };
            }
            else
            {
                await _pythonSessions.DestroyCrawl4AiSessionAsync(sessionId, cancellationToken);
                return new AdminStartScraperResult
                {
                    Success = false,
                    ScraperId = scraperId,
                    ScraperName = scraper.Name,
                    Error = "Failed to start scraping session"
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting scraper {ScraperId}", scraperId);
            return new AdminStartScraperResult
            {
                Success = false,
                ScraperId = scraperId,
                Error = $"Internal error: {ex.Message}"
            };
        }
    }

    public async Task<AdminStopScraperResult> StopScraperAdminAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            var scraper = await _scraperRepo.GetByIdAsync(scraperId);
            if (scraper == null)
            {
                return new AdminStopScraperResult
                {
                    Success = false,
                    ScraperId = scraperId,
                    Error = $"Scraper {scraperId} not found"
                };
            }

            // Cancel all running/cancelling runs for this scraper in the database
            var runningRuns = await _runRepo.GetRunningRunsAsync();
            var scraperRuns = runningRuns.Where(r => r.ScraperConfigurationId == scraperId).ToList();
            var cancelledRunCount = 0;

            foreach (var run in scraperRuns)
            {
                run.Status = ScraperRunStatus.Cancelled;
                run.EndTime = DateTime.UtcNow;
                run.LastHeartbeat = DateTime.UtcNow;
                if (run.Errors == null) run.Errors = new List<string>();
                run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Force cancelled via admin stop");
                await _runRepo.UpdateAsync(run);
                cancelledRunCount++;
            }

            // Get active sessions for this scraper and destroy them
            var sessions = await _pythonSessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);
            var scraperSessions = sessions?.Where(s =>
                s.TryGetValue("scraper_id", out var sId) &&
                ScraperManagerJsonHelpers.GetIntFromObject(sId) == scraperId).ToList() ?? new List<Dictionary<string, object>>();

            var sessionsDestroyed = 0;
            var sessionsStopped = 0;
            foreach (var session in scraperSessions)
            {
                if (session.TryGetValue("session_id", out var sessionId))
                {
                    var sessionIdStr = sessionId?.ToString() ?? "";
                    if (!string.IsNullOrEmpty(sessionIdStr))
                    {
                        var stopped = await _pythonSessions.StopCrawl4AiSessionAsync(sessionIdStr, cancellationToken);
                        if (stopped) sessionsStopped++;

                        var destroyed = await _pythonSessions.DestroyCrawl4AiSessionAsync(sessionIdStr, cancellationToken);
                        if (destroyed) sessionsDestroyed++;
                    }
                }
            }

            // Also call the direct stop endpoint on the narrow worker service
            // (was an internal `StopPythonWorkerAsync` call on the pre-split god-class).
            await _pythonWorkers.StopPythonWorkerAsync(scraperId, cancellationToken);

            scraper.Status = ScraperStatus.Idle;
            scraper.UpdatedAt = DateTime.UtcNow;
            await _scraperRepo.UpdateAsync(scraper);

            _logger.LogInformation(
                "Scraper {ScraperId} ({ScraperName}) stopped: {CancelledRuns} runs cancelled, {SessionsStopped} sessions stopped, {SessionsDestroyed} sessions destroyed",
                scraperId, scraper.Name, cancelledRunCount, sessionsStopped, sessionsDestroyed);

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScraperStopped, new
            {
                scraperId,
                scraperName = scraper.Name,
                cancelledRuns = cancelledRunCount,
                sessionsStopped,
                sessionsDestroyed,
                timestamp = DateTime.UtcNow
            });

            return new AdminStopScraperResult
            {
                Success = true,
                Message = $"Scraper {scraper.Name} stopped successfully",
                ScraperId = scraperId,
                ScraperName = scraper.Name,
                RunsCancelled = cancelledRunCount,
                SessionsStopped = sessionsStopped,
                SessionsDestroyed = sessionsDestroyed
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping scraper {ScraperId}", scraperId);
            return new AdminStopScraperResult
            {
                Success = false,
                ScraperId = scraperId,
                Error = $"Internal error: {ex.Message}"
            };
        }
    }

    public async Task<AdminPauseScraperResult> PauseScraperAdminAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            var scraper = await _scraperRepo.GetByIdAsync(scraperId);
            if (scraper == null)
            {
                return new AdminPauseScraperResult
                {
                    Success = false,
                    ScraperId = scraperId,
                    Error = $"Scraper {scraperId} not found"
                };
            }

            if (scraper.Status != ScraperStatus.Running)
            {
                return new AdminPauseScraperResult
                {
                    Success = false,
                    ScraperId = scraperId,
                    ScraperName = scraper.Name,
                    Error = "Scraper is not running"
                };
            }

            scraper.Status = ScraperStatus.Paused;
            scraper.UpdatedAt = DateTime.UtcNow;
            await _scraperRepo.UpdateAsync(scraper);

            return new AdminPauseScraperResult
            {
                Success = true,
                Message = $"Scraper {scraper.Name} paused successfully",
                ScraperId = scraperId,
                ScraperName = scraper.Name
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error pausing scraper {ScraperId}", scraperId);
            return new AdminPauseScraperResult
            {
                Success = false,
                ScraperId = scraperId,
                Error = $"Internal error: {ex.Message}"
            };
        }
    }

    public async Task<ForceResetResult> ForceResetScraperAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            var scraper = await _scraperRepo.GetByIdAsync(scraperId);
            if (scraper == null)
            {
                return new ForceResetResult
                {
                    Success = false,
                    ScraperId = scraperId,
                    Error = $"Scraper {scraperId} not found"
                };
            }

            scraper.Status = ScraperStatus.Idle;
            await _scraperRepo.UpdateAsync(scraper);

            var latestRun = await _runRepo.GetLatestRunForScraperAsync(scraperId);
            if (latestRun != null && latestRun.Status == ScraperRunStatus.Running)
            {
                latestRun.Status = ScraperRunStatus.Failed;
                latestRun.EndTime = DateTime.UtcNow;
                latestRun.ErrorMessage = "Force reset by user";
                await _runRepo.UpdateAsync(latestRun);
            }

            // Try to stop the Python process via the narrow worker service
            // (was an internal `StopPythonWorkerAsync` call on the pre-split god-class).
            try
            {
                await _pythonWorkers.StopPythonWorkerAsync(scraperId, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to stop Python scraper {ScraperId}, but status reset", scraperId);
            }

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScraperResetNotification, scraperId.ToString(), new
            {
                scraperId,
                scraperName = scraper.Name,
                timestamp = DateTime.UtcNow,
                resetBy = "user"
            });

            _logger.LogInformation("Force reset scraper {ScraperId} ({ScraperName})", scraperId, scraper.Name);

            return new ForceResetResult
            {
                Success = true,
                Message = "Scraper reset successfully",
                ScraperId = scraperId,
                ScraperName = scraper.Name
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error force resetting scraper {ScraperId}", scraperId);
            return new ForceResetResult
            {
                Success = false,
                ScraperId = scraperId,
                Error = $"Failed to reset scraper: {ex.Message}"
            };
        }
    }

    public async Task<List<AdminWorkerStatus>> GetAdminWorkersStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var sessions = await _pythonSessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);
            var scrapers = await _scraperRepo.GetAllAsync();

            var workerStatuses = new List<AdminWorkerStatus>();

            if (sessions != null && sessions.Any())
            {
                foreach (var session in sessions)
                {
                    var scraperId = 0;
                    if (session.TryGetValue("scraper_id", out var sId))
                    {
                        scraperId = ScraperManagerJsonHelpers.GetIntFromObject(sId);
                    }
                    var scraper = scrapers.FirstOrDefault(s => s.Id == scraperId);

                    var workerId = session.TryGetValue("session_id", out var sessionId) ? sessionId?.ToString() ?? "" : ((int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % int.MaxValue)).ToString();
                    var statusStr = session.TryGetValue("status", out var statusVal) ? statusVal?.ToString() ?? "unknown" : "unknown";
                    var isRunning = string.Equals(statusStr, "scraping", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(statusStr, "processing", StringComparison.OrdinalIgnoreCase);
                    var hasParsedStatus = Enum.TryParse<ScraperRunStatus>(statusStr, true, out var parsedStatus);

                    var workerStatus = new AdminWorkerStatus
                    {
                        WorkerId = workerId,
                        Status = isRunning ? nameof(ScraperRunStatus.Running).ToLowerInvariant()
                            : (hasParsedStatus && parsedStatus == ScraperRunStatus.Completed ? nameof(ScraperRunStatus.Completed).ToLowerInvariant() : statusStr),
                        IsRunning = isRunning,
                        StartTime = session.TryGetValue("started_at", out var startedAt) ? startedAt?.ToString() : DateTime.UtcNow.ToString("o"),
                        Config = new AdminWorkerConfig
                        {
                            ScraperId = scraperId,
                            Name = scraper?.Name ?? $"Scraper {scraperId}",
                            TargetDomain = scraper?.TargetUrl != null ? new Uri(scraper.TargetUrl).Host : "unknown",
                            ScraperType = "Crawl4AI"
                        },
                        Stats = new AdminWorkerStats
                        {
                            PagesScraped = ScraperManagerJsonHelpers.GetSafeInt(session, "pages_scraped"),
                            ItemsExtracted = ScraperManagerJsonHelpers.GetSafeInt(session, "items_extracted"),
                            Errors = ScraperManagerJsonHelpers.GetSafeInt(session, "error_count"),
                            SuccessRate = ScraperManagerJsonHelpers.GetSafeDouble(session, "success_rate", 100.0)
                        }
                    };

                    workerStatuses.Add(workerStatus);
                }
            }

            return workerStatuses;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting admin workers status");
            return new List<AdminWorkerStatus>();
        }
    }

    public async Task<List<ScraperHeartbeatStatus>> GetScraperHeartbeatsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var activeScrapers = await _scraperRepo.GetActiveScrapersAsync();
            var heartbeats = new List<ScraperHeartbeatStatus>();

            foreach (var scraper in activeScrapers)
            {
                var lastRun = await _runRepo.GetLatestRunForScraperAsync(scraper.Id);
                heartbeats.Add(new ScraperHeartbeatStatus
                {
                    ScraperId = scraper.Id,
                    ScraperName = scraper.Name,
                    Status = scraper.Status.ToString(),
                    LastHeartbeat = lastRun?.LastHeartbeat,
                    RunId = lastRun?.Id,
                    ItemsScraped = lastRun?.ItemsFound ?? 0,
                    IsStuck = lastRun?.LastHeartbeat.HasValue == true &&
                             DateTime.UtcNow.Subtract(lastRun.LastHeartbeat.Value).TotalMinutes > 5
                });
            }

            return heartbeats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper heartbeats");
            return new List<ScraperHeartbeatStatus>();
        }
    }

    public async Task LogAuditActionAsync(string action, string entityType, string entityId, string details, string? userId = null, string? userEmail = null, string? ipAddress = null, string? userAgent = null, CancellationToken cancellationToken = default)
    {
        await _auditLogService.LogAdminActionAsync(action, entityType, entityId, details, userId, userEmail, ipAddress, userAgent);
    }
}
