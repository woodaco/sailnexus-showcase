using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Managers.Abstract.Semantic;
// T-0688 sub-slice 3: IScraperManager god-interface deleted. The two
// narrow interfaces below replace it for this service's purposes —
// IScraperExtractionManager owns the 3 processing methods, and
// IScraperLifecycleManager owns CleanupActiveRun on the terminal-status
// path.
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scrapers;

namespace SailNexus.Managers.Concrete.Scrapers.Callbacks;

/// <summary>
/// Status / progress / listings / heartbeat scraper callback impl.
///
/// Carved out of the old <c>ScraperCallbackManager.Status</c> partial
/// (T-0688 Wave E). Crawl-result processing, heartbeat tracking via the
/// HeartbeatMonitor, the Hangfire semantic-analysis trigger after a
/// successful crawl, the 30-second grace-period broadcast window on
/// progress events, the duplicate-terminal-status guard, and every
/// SignalR payload shape are preserved byte-for-byte from the pre-split
/// impl.
///
/// Cross-narrow deps:
///   * <see cref="IScraperRunQueryService.DetectDataTypeAsync"/> —
///     resolves URL-to-DataType inside UpdateStatusAsync.
///   * <see cref="IPythonSemanticHealthManager.TriggerEmbeddingGenerationAsync"/>
///     — re-embed updated listings after ProcessListings completes.
/// </summary>
public sealed class ScraperStatusCallbackService : IScraperStatusCallbackService
{
    // Track when runs started so we can limit Clients.All broadcasts to a grace period.
    // Static so it survives the scoped lifetime — every per-message scope
    // shares the same run-start ledger (UpdateProgressAsync seeds the entry;
    // UpdateStatusAsync removes it on terminal status).
    private static readonly ConcurrentDictionary<int, DateTime> _runStartTimes = new();

    private readonly IScraperRunRepository _runRepo;
    private readonly IScraperActivityLogRepository _activityLogRepo;
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly IBoatRepository _boatRepo;
    private readonly IScraperExtractionManager _extractionManager;
    private readonly IScraperLifecycleManager _lifecycleManager;
    private readonly IPythonSemanticHealthManager _semanticHealth;
    private readonly IScraperRunQueryService _queryService;
    private readonly HeartbeatMonitorService _heartbeatMonitor;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<ScraperStatusCallbackService> _logger;

    public ScraperStatusCallbackService(
        IScraperRunRepository runRepo,
        IScraperActivityLogRepository activityLogRepo,
        IScraperConfigurationRepository scraperRepo,
        IBoatRepository boatRepo,
        IScraperExtractionManager extractionManager,
        IScraperLifecycleManager lifecycleManager,
        IPythonSemanticHealthManager semanticHealth,
        IScraperRunQueryService queryService,
        HeartbeatMonitorService heartbeatMonitor,
        IHubContext<ScraperHub> hubContext,
        ILogger<ScraperStatusCallbackService> logger)
    {
        _runRepo = runRepo;
        _activityLogRepo = activityLogRepo;
        _scraperRepo = scraperRepo;
        _boatRepo = boatRepo;
        _extractionManager = extractionManager;
        _lifecycleManager = lifecycleManager;
        _semanticHealth = semanticHealth;
        _queryService = queryService;
        _heartbeatMonitor = heartbeatMonitor;
        _hubContext = hubContext;
        _logger = logger;
    }

    // W4-22: hard cap on the active-scrapers list this endpoint returns.
    // Python iterates the whole list at startup; an operator who marks
    // 50k scrapers active would force every Python boot to load (and
    // every monitoring poll to re-load) 50k rows over HTTP. The cap
    // bounds the response size; warn-log if hit so operators know to
    // either deactivate stale rows or reach for paginated lookup.
    private const int ActiveScrapersHardCap = 1000;

    public async Task<List<ActiveScraperConfigDto>> GetActiveScrapersAsync(CancellationToken cancellationToken = default)
    {
        // Use the lighter repo method that filters server-side AND skips the
        // ScraperRuns include (this endpoint never reads them).
        var scrapers = await _scraperRepo.GetActiveScrapersAsync(cancellationToken);

        if (scrapers.Count > ActiveScrapersHardCap)
        {
            _logger.LogWarning(
                "GetActiveScrapersAsync hit hard cap: returning {Cap} of {Total} active scrapers. " +
                "Deactivate stale configurations or move callers to a paginated lookup.",
                ActiveScrapersHardCap, scrapers.Count);
            scrapers = scrapers.OrderBy(s => s.Id).Take(ActiveScrapersHardCap).ToList();
        }

        return scrapers.Select(s => new ActiveScraperConfigDto
        {
            Id = s.Id,
            Name = s.Name,
            TargetUrl = s.TargetUrl,
            IsActive = s.IsActive,
            IntervalMinutes = s.IntervalMinutes,
            ScheduleCron = s.ScheduleCron,
            Status = s.Status.ToString(),
            BrowserConfig = s.BrowserConfig,
            Config = s.Config,
            ExtractionConfig = s.ExtractionConfig,
            DiscoveryConfig = s.DiscoveryConfig,
            DomainConfig = s.DomainConfig,
            BoatSpecsSchema = s.BoatSpecsSchema
        }).ToList();
    }

    public async Task<ScraperStatusUpdateResult> UpdateStatusAsync(PythonScraperStatusUpdate request, CancellationToken cancellationToken = default)
    {
        var requestId = Guid.NewGuid().ToString()[..8];
        _logger.LogInformation("[{RequestId}] Processing status update for run {RunId}", requestId, request.RunId);

        var run = await _runRepo.GetByIdWithConfigurationAsync(request.RunId);
        if (run == null)
        {
            return new ScraperStatusUpdateResult
            {
                Success = false,
                Message = $"Scraper run {request.RunId} not found",
                RequestId = requestId
            };
        }

        bool processingFailed = false;
        List<string> processingErrors = new();

        // Parse the incoming status string to the strongly-typed enum once
        if (!Enum.TryParse<ScraperRunStatus>(request.Status, true, out var requestStatus))
        {
            _logger.LogWarning("Unknown status value '{Status}' for run {RunId}, treating as Running", request.Status, request.RunId);
            requestStatus = ScraperRunStatus.Running;
        }

        // Guard against duplicate terminal status updates (e.g., same completion
        // arriving via both Redis stream and HTTP callback). If the run is already
        // in a terminal state and the incoming status is the same or also terminal,
        // treat it as a no-op to prevent inflating statistics.
        var terminalStatuses = new[] { ScraperRunStatus.Completed, ScraperRunStatus.Success, ScraperRunStatus.Failed, ScraperRunStatus.Cancelled };
        if (terminalStatuses.Contains(run.Status) && terminalStatuses.Contains(requestStatus))
        {
            _logger.LogDebug("[{RequestId}] Ignoring duplicate terminal status {Status} for run {RunId} (already {CurrentStatus})",
                requestId, requestStatus, request.RunId, run.Status);
            return new ScraperStatusUpdateResult
            {
                Success = true,
                Duplicate = true,
                Message = $"Run {request.RunId} already in terminal state {run.Status}",
                RequestId = requestId
            };
        }

        // Only update heartbeat for active runs — terminal statuses should NOT refresh heartbeat
        // as that masks stuck runs from the HeartbeatMonitorService
        if (requestStatus == ScraperRunStatus.Running)
        {
            run.LastHeartbeat = DateTime.UtcNow;
            // Ensure the run is registered for heartbeat monitoring.
            // TrackRun is idempotent — safe to call on every Running update.
            _heartbeatMonitor.TrackRun(request.RunId);
        }

        ScraperRunStatus? finalStatus = null;
        DateTime? finalEndTime = null;

        switch (requestStatus)
        {
            case ScraperRunStatus.Running:
                run.Status = ScraperRunStatus.Running;
                break;
            case ScraperRunStatus.Completed:
            case ScraperRunStatus.Success:
                finalStatus = ScraperRunStatus.Completed;
                finalEndTime = DateTime.UtcNow;
                run.Status = finalStatus.Value;
                run.EndTime = finalEndTime;
                if (request.Results != null)
                {
                    _logger.LogInformation("Processing comprehensive Crawl4AI result with structured media/links data");

                    var dataType = await _queryService.DetectDataTypeAsync(run.ScraperConfigurationId, request.Results.Url);
                    _logger.LogInformation("Detected data type: {DataType}", dataType);

                    LogExtractedContent(request.Results.ExtractedContent, request.RunId);

                    ScraperDataProcessingResult processingResult =
                        await _extractionManager.ProcessCrawlResultAsync(request.Results, run.Id);

                    run = await _runRepo.GetByIdWithConfigurationAsync(run.Id) ?? run;

                    if (!processingResult.Success)
                    {
                        processingFailed = true;
                        processingErrors.AddRange(processingResult.Errors);
                        _logger.LogWarning("Comprehensive processing failed for run {RunId}: {Errors}",
                            run.Id, string.Join(", ", processingResult.Errors));
                    }
                    else
                    {
                        var imageCount = request.Results.Media?.TryGetValue("images", out var images) == true ? images.Count : 0;
                        _logger.LogInformation("Comprehensive processing succeeded: {NewListings} new, {UpdatedListings} updated, {Images} images processed",
                            processingResult.NewListings, processingResult.UpdatedListings, imageCount);
                    }

                    UpdateRunWithCrawlMetrics(run, request);
                }
                break;
            case ScraperRunStatus.Failed:
                finalStatus = ScraperRunStatus.Failed;
                finalEndTime = DateTime.UtcNow;
                run.Status = finalStatus.Value;
                run.EndTime = finalEndTime;
                run.ErrorMessage = request.ErrorMessage;
                run.StackTrace = request.StackTrace;
                break;
        }

        // Re-apply final status after any re-fetch operations
        if (finalStatus.HasValue)
        {
            run.Status = finalStatus.Value;
            run.EndTime = finalEndTime;
        }

        // Add details to log output
        if (request.Details != null)
        {
            UpdateRunLogOutput(run, request);
        }

        await _runRepo.UpdateAsync(run);

        // Update ScraperConfiguration.Status and statistics when scraping ends
        if (run.ScraperConfiguration != null && (requestStatus == ScraperRunStatus.Completed || requestStatus == ScraperRunStatus.Success || requestStatus == ScraperRunStatus.Failed))
        {
            await UpdateScraperConfigurationStats(run, requestStatus);
        }

        // Notify via SignalR
        var scraperName = run.ScraperConfiguration?.Name ?? $"Scraper {request.ScraperConfigurationId}";
        var targetUrl = run.ScraperConfiguration?.TargetUrl ?? request.Results?.Url ?? "";

        if (requestStatus == ScraperRunStatus.Completed || requestStatus == ScraperRunStatus.Success)
        {
            var completedPayload = new
            {
                scraperId = request.ScraperConfigurationId,
                scraperName,
                runId = request.RunId,
                targetUrl,
                success = true,
                newListings = run.ItemsProcessed,
                updatedListings = run.ItemsUpdated,
                errors = run.ItemsErrored,
                pythonService = true
            };

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingCompleted, completedPayload);

            // Also send to run-specific group for targeted updates
            if (request.RunId > 0)
            {
                await _hubContext.Clients.Group($"ScraperRun_{request.RunId}").SendAsync(SignalRMethods.Scraper.ScrapingCompleted, completedPayload);
            }

            // Trigger semantic analysis pipeline after successful scraper completion
            if (run.ItemsProcessed > 0)
            {
                Hangfire.BackgroundJob.Enqueue<Jobs.SemanticAnalysisTriggerJob>(
                    job => job.TriggerPostScraperAnalysisAsync(request.RunId, request.ScraperConfigurationId));
                _logger.LogInformation("Enqueued semantic analysis for run {RunId} with {ItemCount} items",
                    request.RunId, run.ItemsProcessed);
            }
        }
        else if (requestStatus == ScraperRunStatus.Failed)
        {
            var errorPayload = new
            {
                scraperId = request.ScraperConfigurationId,
                scraperName,
                runId = request.RunId,
                targetUrl,
                error = request.ErrorMessage ?? "Unknown error",
                pythonService = true
            };

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingError, errorPayload);

            // Also send to run-specific group for targeted updates
            if (request.RunId > 0)
            {
                await _hubContext.Clients.Group($"ScraperRun_{request.RunId}").SendAsync(SignalRMethods.Scraper.ScrapingError, errorPayload);
            }
        }

        // Clean up active run tracking when scraping completes
        if (requestStatus == ScraperRunStatus.Completed || requestStatus == ScraperRunStatus.Success || requestStatus == ScraperRunStatus.Failed)
        {
            _lifecycleManager.CleanupActiveRun(request.RunId);
            _heartbeatMonitor.UntrackRun(request.RunId);
            _runStartTimes.TryRemove(request.RunId, out _);
        }

        _logger.LogInformation("Updated status for run {RunId} to {Status}", request.RunId, request.Status);

        return new ScraperStatusUpdateResult
        {
            Success = !processingFailed,
            ProcessingFailed = processingFailed,
            ProcessingErrors = processingErrors,
            Message = processingFailed ? "Status updated but data processing failed" : "Status updated successfully",
            RequestId = requestId
        };
    }

    public async Task<ScraperProgressUpdateResult> UpdateProgressAsync(PythonScraperProgressUpdate request)
    {
        _logger.LogInformation("[PROGRESS] Received progress update for run {RunId}: phase={Phase}, items={Items}",
            request.RunId,
            request.Progress?.GetValueOrDefault("phase")?.ToString() ?? "unknown",
            request.Progress?.GetValueOrDefault("items_processed")?.ToString() ?? "0");

        var run = await _runRepo.GetByIdWithConfigurationAsync(request.RunId);
        if (run == null)
        {
            _logger.LogWarning("[PROGRESS] Run {RunId} NOT FOUND in database", request.RunId);
            return new ScraperProgressUpdateResult { Success = false, Message = $"Scraper run {request.RunId} not found" };
        }

        _logger.LogInformation("[PROGRESS] Found run {RunId} for scraper {ScraperName}", request.RunId, run.ScraperConfiguration?.Name ?? "Unknown");

        var progressEvent = ScrapingProgressEvent.FromDictionary(request.RunId, request.Progress);
        progressEvent.ScraperId = run.ScraperConfigurationId;

        // Update heartbeat on every progress report
        run.LastHeartbeat = DateTime.UtcNow;

        // Update progress metrics
        UpdateRunProgressMetrics(run, request.Progress);

        await _runRepo.UpdateAsync(run);

        // Persist activity log
        await PersistActivityLogAsync(request.RunId, run.ScraperConfigurationId, progressEvent);

        var scraperName = run.ScraperConfiguration?.Name ?? $"Scraper {run.ScraperConfigurationId}";

        // Broadcast detailed progress event via SignalR
        var detailedPayload = new
        {
            runId = request.RunId,
            scraperId = run.ScraperConfigurationId,
            scraperName,
            timestamp = progressEvent.Timestamp,
            phase = progressEvent.Phase,
            subPhase = progressEvent.SubPhase,
            phaseDisplayName = progressEvent.PhaseDisplayName ?? ScraperCallbackHelpers.GetDefaultPhaseDisplayName(progressEvent.Phase),
            subPhaseDisplayName = progressEvent.SubPhaseDisplayName,
            progressPercentage = progressEvent.ProgressPercentage,
            phaseProgress = progressEvent.PhaseProgress,
            itemsFound = progressEvent.ItemsFound,
            itemsProcessed = progressEvent.ItemsProcessed,
            itemsSuccessful = progressEvent.ItemsSuccessful,
            itemsFailed = progressEvent.ItemsFailed,
            currentUrl = progressEvent.CurrentUrl,
            currentAction = progressEvent.CurrentAction,
            currentElement = progressEvent.CurrentElement,
            phaseElapsedMs = progressEvent.PhaseElapsedMs,
            estimatedRemainingMs = progressEvent.EstimatedRemainingMs,
            totalElapsedMs = progressEvent.TotalElapsedMs,
            averageQualityScore = progressEvent.AverageQualityScore,
            extractionConfidence = progressEvent.ExtractionConfidence,
            pagesLoaded = progressEvent.PagesLoaded,
            bytesDownloaded = progressEvent.BytesDownloaded,
            requestsMade = progressEvent.RequestsMade,
            errorsEncountered = progressEvent.ErrorsEncountered,
            status = "Running",
            pythonService = true
        };

        // Send to Clients.All only during first 30s grace period (before group join completes)
        var runAge = DateTime.UtcNow - _runStartTimes.GetOrAdd(request.RunId, DateTime.UtcNow);
        if (runAge.TotalSeconds < 30)
        {
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingDetailedProgress, detailedPayload);
        }

        // Always send to run-specific group for targeted updates
        if (request.RunId > 0)
        {
            await _hubContext.Clients.Group($"ScraperRun_{request.RunId}").SendAsync(SignalRMethods.Scraper.ScrapingDetailedProgress, detailedPayload);
        }

        _logger.LogInformation("[PROGRESS] Broadcasted detailed progress: runId={RunId}, phase={Phase}/{SubPhase}, progress={Progress}%, items={Items}",
            request.RunId,
            progressEvent.Phase,
            progressEvent.SubPhase ?? "n/a",
            progressEvent.ProgressPercentage,
            progressEvent.ItemsProcessed);

        return new ScraperProgressUpdateResult { Success = true, Message = "Progress updated successfully" };
    }

    public async Task<ScraperListingsUpdateResult> ProcessListingsAsync(PythonScraperListingsUpdate request)
    {
        _logger.LogInformation("[LISTINGS] Processing listings for run {RunId}: {Count} listings", request.RunId, request.Listings?.Count ?? 0);

        var run = await _runRepo.GetByIdWithConfigurationAsync(request.RunId);
        if (run == null)
        {
            return new ScraperListingsUpdateResult
            {
                Success = false,
                Message = $"Scraper run {request.RunId} not found"
            };
        }

        // Check if any listing has DOM capture data
        var hasDomCapture = request.Listings.Any(l => l.DomCapture != null && !string.IsNullOrEmpty(l.DomCapture.FullHtmlBase64));

        ScraperDataProcessingResult processingResult;

        if (hasDomCapture)
        {
            // Use the new method that preserves DOM capture data for visual replay
            _logger.LogInformation("[LISTINGS] Processing with DOM captures enabled for run {RunId}", request.RunId);
            processingResult = await _extractionManager.ProcessListingsWithDomCaptureAsync(request.Listings, request.RunId);
        }
        else
        {
            // Fallback to original method (no DOM capture)
            var rawContent = JsonSerializer.Serialize(request.Listings.Select(l => l.ExtractedContent).ToList());
            var sourceUrl = request.Listings.FirstOrDefault()?.Url ?? run.ScraperConfiguration?.TargetUrl ?? "";
            processingResult = await _extractionManager.ProcessScrapedContentAsync(rawContent, sourceUrl, request.RunId);
        }

        _logger.LogInformation("[LISTINGS] Processing complete: Success={Success}, Processed={Count}",
            processingResult.Success, processingResult.ProcessedCount);

        // Refresh run data
        run = await _runRepo.GetByIdWithConfigurationAsync(request.RunId) ?? run;

        _logger.LogInformation("Processed {ProcessedCount} listings for run {RunId}: {New} new, {Updated} updated, {Errors} errors",
            processingResult.ProcessedCount, request.RunId, processingResult.NewListings, processingResult.UpdatedListings, processingResult.ErroredListings);

        // Trigger re-embedding for updated listings with significant field changes
        if (processingResult.Success && processingResult.UpdatedListings > 0)
        {
            try
            {
                await TriggerReEmbeddingForUpdatedListingsAsync(request, processingResult);
            }
            catch (Exception reEmbedEx)
            {
                _logger.LogDebug("Re-embedding trigger failed for run {RunId}, non-critical: {Error}",
                    request.RunId, reEmbedEx.Message);
            }
        }

        var scraperName = run.ScraperConfiguration?.Name ?? $"Scraper {run.ScraperConfigurationId}";
        var currentUrl = request.Listings.FirstOrDefault()?.Url ?? run.ScraperConfiguration?.TargetUrl ?? "";

        // Notify via SignalR
        var listingsPayload = new
        {
            runId = request.RunId,
            scraperId = run.ScraperConfigurationId,
            scraperName,
            status = "Running",
            stage = "data_processing",
            itemsScraped = processingResult.ProcessedCount,
            currentUrl,
            progress = run.ItemsProcessed > 0 ? Math.Min((double)processingResult.ProcessedCount / Math.Max(run.ItemsProcessed, processingResult.ProcessedCount) * 100, 100) : 50,
            itemsFound = request.Listings.Count,
            newListings = processingResult.NewListings,
            updatedListings = processingResult.UpdatedListings,
            pythonService = true
        };

        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingListingsProgress, listingsPayload);

        // Also send to run-specific group for targeted updates
        if (request.RunId > 0)
        {
            await _hubContext.Clients.Group($"ScraperRun_{request.RunId}").SendAsync(SignalRMethods.Scraper.ScrapingListingsProgress, listingsPayload);
        }

        return new ScraperListingsUpdateResult
        {
            Success = processingResult.Success,
            Message = processingResult.Success ? "Listings processed successfully" : "Processing failed - Python should retry",
            ProcessedCount = processingResult.ProcessedCount,
            TotalCount = request.Listings.Count,
            NewListings = processingResult.NewListings,
            UpdatedListings = processingResult.UpdatedListings,
            Errors = processingResult.Errors
        };
    }

    public async Task<bool> ReportHeartbeatAsync(int scraperId, ScraperHeartbeatRequest request)
    {
        _logger.LogDebug("Heartbeat received for scraper {ScraperId}: {Details}", scraperId, request?.Details);

        var scraper = await _scraperRepo.GetByIdAsync(scraperId);
        if (scraper == null)
        {
            return false;
        }

        var updatedRun = await _runRepo.UpdateHeartbeatAsync(scraperId, DateTime.UtcNow);

        if (updatedRun != null)
        {
            _logger.LogDebug("Updated heartbeat for scraper {ScraperId}, run {RunId}", scraperId, updatedRun.Id);
        }
        else
        {
            _logger.LogDebug("No active run found for scraper {ScraperId} heartbeat", scraperId);
        }

        return true;
    }

    // ------------------------------------------------------------------
    // Stateful private helpers — moved from the old Helpers partial.
    // ------------------------------------------------------------------

    /// <summary>
    /// After scraper processing completes, detect listings with significant field changes
    /// and trigger re-embedding so the vector DB stays current.
    /// Key comparison fields: Description, Make, Model, Year, BoatType, Price, Condition, HullMaterial.
    /// </summary>
    private async Task TriggerReEmbeddingForUpdatedListingsAsync(
        PythonScraperListingsUpdate request,
        ScraperDataProcessingResult processingResult, CancellationToken cancellationToken = default)
    {
        // Gather the URLs from this batch to find the updated listings
        var listingUrls = request.Listings
            .Select(l => l.Url)
            .Where(u => !string.IsNullOrEmpty(u))
            .ToList();

        if (!listingUrls.Any())
            return;

        // Query for listings matching these URLs that were recently updated
        // (within the last few minutes, to avoid stale data)
        var recentCutoff = DateTime.UtcNow.AddMinutes(-5);
        var recentlyUpdated = await _boatRepo.GetQueryableBoatListings()
            .Where(l => l.SourceUrl != null && listingUrls.Contains(l.SourceUrl))
            .Where(l => l.LastUpdatedDate >= recentCutoff && l.FirstSeenDate < recentCutoff)
            .ToListAsync(cancellationToken);

        if (!recentlyUpdated.Any())
        {
            _logger.LogDebug("No recently updated listings found for re-embedding in run batch");
            return;
        }

        // Build embedding data for re-embedding
        var embeddingData = recentlyUpdated.Select(l => new EmbeddingBoatData
        {
            Id = l.Id,
            Make = l.Make,
            Model = l.Model,
            Year = l.Year,
            Price = l.Price,
            BoatType = l.BoatType,
            Location = l.Location,
            Description = l.Description,
            LengthOverall = l.LengthOverall,
            Beam = l.Beam,
            Draft = l.Draft,
            Displacement = l.Displacement,
            HullMaterial = l.HullMaterial,
            RigType = l.RigType,
            EngineType = l.EngineType,
            Condition = l.Condition,
            SourceUrl = l.SourceUrl
        }).ToList();

        _logger.LogDebug(
            "Triggering re-embedding for {Count} updated listings from scraper batch",
            embeddingData.Count);

        var embeddingResult = await _semanticHealth.TriggerEmbeddingGenerationAsync(embeddingData);
        if (embeddingResult.Success)
        {
            _logger.LogDebug(
                "Re-embedding completed: {Success}/{Total} listings re-embedded",
                embeddingResult.SuccessCount, embeddingResult.Total);
        }
        else
        {
            _logger.LogDebug(
                "Re-embedding partially failed: {Error}",
                embeddingResult.ErrorMessage);
        }
    }

    private void LogExtractedContent(string? extractedContent, int runId)
    {
        if (!string.IsNullOrEmpty(extractedContent))
        {
            _logger.LogInformation("Extracted content length: {Length}", extractedContent.Length);

            try
            {
                var jsonElement = JsonSerializer.Deserialize<JsonElement>(extractedContent);
                if (jsonElement.ValueKind == JsonValueKind.Array)
                {
                    var arrayLength = jsonElement.GetArrayLength();
                    _logger.LogInformation("Discovered {BoatCount} boat models from Python scraping", arrayLength);

                    var count = 0;
                    foreach (var item in jsonElement.EnumerateArray())
                    {
                        if (count >= 3) break;
                        if (item.TryGetProperty("make", out var make) && item.TryGetProperty("model", out var model))
                        {
                            _logger.LogInformation("Sample boat: {Make} {Model}", make.GetString(), model.GetString());
                        }
                        count++;
                    }
                }
            }
            catch (JsonException ex)
            {
                _logger.LogDebug("Content is not valid JSON, will be processed as raw text: {Error}", ex.Message);
            }
        }
    }

    private void UpdateRunWithCrawlMetrics(ScraperRun run, PythonScraperStatusUpdate request)
    {
        if (request.Results == null) return;

        if (request.Results.NetworkRequests != null)
        {
            run.HttpRequests = request.Results.NetworkRequests.Count;
            _logger.LogInformation("Crawl4AI run {RunId} captured {NetworkRequests} network requests.",
                request.RunId, request.Results.NetworkRequests.Count);
        }

        if (request.Results.ConsoleMessages != null)
        {
            _logger.LogInformation("Crawl4AI run {RunId} captured {ConsoleMessages} console messages.",
                request.RunId, request.Results.ConsoleMessages.Count);
        }

        if (request.Results.Metadata != null && request.Results.Metadata.TryGetValue("content_length", out var contentLength))
        {
            if (contentLength is JsonElement contentLengthElement && contentLengthElement.ValueKind == JsonValueKind.Number)
            {
                run.BytesDownloaded = contentLengthElement.GetInt64();
                _logger.LogInformation("Crawl4AI run {RunId} downloaded {BytesDownloaded} bytes.",
                    request.RunId, run.BytesDownloaded);
            }
        }

        if (request.Results.Duration.HasValue)
        {
            _logger.LogInformation("Crawl4AI run {RunId} completed in {Duration}ms.",
                request.RunId, request.Results.Duration.Value);
        }

        if (!string.IsNullOrEmpty(request.Results.ErrorMessage))
        {
            run.ErrorMessage = request.Results.ErrorMessage;
            _logger.LogError("Crawl4AI run {RunId} reported an error: {Error}",
                request.RunId, request.Results.ErrorMessage);
        }
    }

    private static void UpdateRunLogOutput(ScraperRun run, PythonScraperStatusUpdate request)
    {
        var logEntry = JsonSerializer.Serialize(new
        {
            timestamp = DateTime.UtcNow,
            status = request.Status,
            details = request.Details,
            scraperType = "crawl4ai"
        });

        var currentLogs = string.IsNullOrEmpty(run.LogOutput) ? "[]" : run.LogOutput;
        var logs = JsonSerializer.Deserialize<List<object>>(currentLogs) ?? new List<object>();
        var logObject = JsonSerializer.Deserialize<object>(logEntry);
        if (logObject != null)
        {
            logs.Add(logObject);
        }
        run.LogOutput = JsonSerializer.Serialize(logs);
    }

    private async Task UpdateScraperConfigurationStats(ScraperRun run, ScraperRunStatus status)
    {
        if (run.ScraperConfiguration == null) return;

        var newStatus = status == ScraperRunStatus.Failed ? ScraperStatus.Error : ScraperStatus.Idle;

        run.ScraperConfiguration.Status = newStatus;
        run.ScraperConfiguration.UpdatedAt = DateTime.UtcNow;
        run.ScraperConfiguration.LastRun = DateTime.UtcNow;

        if (status == ScraperRunStatus.Completed || status == ScraperRunStatus.Success)
        {
            run.ScraperConfiguration.SuccessfulRuns++;
            var itemsFromRun = run.ItemsAdded + run.ItemsUpdated;
            run.ScraperConfiguration.TotalItemsScraped += itemsFromRun;
            _logger.LogInformation("Updated scraper {ScraperId} statistics: SuccessfulRuns={SuccessfulRuns}, TotalItemsScraped={TotalItems} (+{ItemsFromRun} from this run)",
                run.ScraperConfigurationId, run.ScraperConfiguration.SuccessfulRuns, run.ScraperConfiguration.TotalItemsScraped, itemsFromRun);
        }
        else if (status == ScraperRunStatus.Failed)
        {
            run.ScraperConfiguration.FailedRuns++;
            _logger.LogInformation("Updated scraper {ScraperId} statistics: FailedRuns={FailedRuns}",
                run.ScraperConfigurationId, run.ScraperConfiguration.FailedRuns);
        }

        await _scraperRepo.UpdateAsync(run.ScraperConfiguration);
        _logger.LogInformation("Updated scraper {ScraperId} status to {Status}",
            run.ScraperConfigurationId, newStatus);
    }

    private static void UpdateRunProgressMetrics(ScraperRun run, Dictionary<string, object> progress)
    {
        if (progress.TryGetValue("itemsFound", out var itemsFound))
            run.ItemsFound = ScraperCallbackHelpers.GetIntFromObject(itemsFound);
        if (progress.TryGetValue("itemsProcessed", out var itemsProcessed))
            run.ItemsProcessed = ScraperCallbackHelpers.GetIntFromObject(itemsProcessed);
        if (progress.TryGetValue("httpRequests", out var httpRequests))
            run.HttpRequests = ScraperCallbackHelpers.GetIntFromObject(httpRequests);
        if (progress.TryGetValue("httpErrors", out var httpErrors))
            run.HttpErrors = ScraperCallbackHelpers.GetIntFromObject(httpErrors);
        if (progress.TryGetValue("bytesDownloaded", out var bytesDownloaded))
            run.BytesDownloaded = ScraperCallbackHelpers.GetLongFromObject(bytesDownloaded);
    }

    private async Task PersistActivityLogAsync(int runId, int scraperId, ScrapingProgressEvent progressEvent)
    {
        try
        {
            var activityLog = new ScraperActivityLog
            {
                ScraperRunId = runId,
                ScraperConfigurationId = scraperId,
                Timestamp = progressEvent.Timestamp,
                Phase = progressEvent.Phase,
                SubPhase = progressEvent.SubPhase,
                PhaseDisplayName = progressEvent.PhaseDisplayName,
                SubPhaseDisplayName = progressEvent.SubPhaseDisplayName,
                ProgressPercentage = progressEvent.ProgressPercentage,
                PhaseProgress = progressEvent.PhaseProgress,
                ItemsFound = progressEvent.ItemsFound,
                ItemsProcessed = progressEvent.ItemsProcessed,
                ItemsSuccessful = progressEvent.ItemsSuccessful,
                ItemsFailed = progressEvent.ItemsFailed,
                CurrentUrl = progressEvent.CurrentUrl,
                CurrentAction = progressEvent.CurrentAction,
                CurrentElement = progressEvent.CurrentElement,
                PhaseElapsedMs = progressEvent.PhaseElapsedMs,
                EstimatedRemainingMs = progressEvent.EstimatedRemainingMs,
                TotalElapsedMs = progressEvent.TotalElapsedMs,
                AverageQualityScore = (decimal)progressEvent.AverageQualityScore,
                ExtractionConfidence = (decimal)progressEvent.ExtractionConfidence,
                PagesLoaded = progressEvent.PagesLoaded,
                BytesDownloaded = progressEvent.BytesDownloaded,
                RequestsMade = progressEvent.RequestsMade,
                ErrorsEncountered = progressEvent.ErrorsEncountered
            };
            await _activityLogRepo.AddAsync(activityLog);
        }
        catch (Exception logEx)
        {
            _logger.LogWarning(logEx, "Failed to persist activity log for run {RunId}", runId);
        }
    }
}
