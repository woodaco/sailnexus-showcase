using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Hubs;
using SailNexus.Models.Scrapers;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Service for sending real-time scraper callback notifications via SignalR.
/// Following IDesign methodology - this service ONLY handles external SignalR communication.
/// All database operations are handled by the narrow scraper-callback
/// services (IScraperStatusCallbackService / IScraperSemanticCallbackService
/// / IScraperRunCancellationService / IScraperFixtureCallbackService).
/// </summary>
public class PythonScraperCallbackService : IPythonScraperCallbackService
{
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<PythonScraperCallbackService> _logger;

    public PythonScraperCallbackService(
        IHubContext<ScraperHub> hubContext,
        ILogger<PythonScraperCallbackService> logger)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task SendStatusUpdateNotificationAsync(int runId, string status, string scraperName, object? additionalData = null)
    {
        try
        {
            var payload = new
            {
                runId,
                status,
                scraperName,
                timestamp = DateTime.UtcNow,
                additionalData,
                pythonService = true
            };

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, payload);

            // Also send to run-specific group for targeted updates
            if (runId > 0)
            {
                await _hubContext.Clients.Group($"ScraperRun_{runId}").SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, payload);
            }

            _logger.LogDebug("Sent status update notification for run {RunId}: {Status}", runId, status);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send status update notification for run {RunId}", runId);
        }
    }

    public async Task SendProgressNotificationAsync(int runId, int scraperId, string scraperName, ScrapingProgressEvent progressEvent)
    {
        try
        {
            var payload = new
            {
                runId,
                scraperId,
                scraperName,
                timestamp = progressEvent.Timestamp,
                phase = progressEvent.Phase,
                subPhase = progressEvent.SubPhase,
                phaseDisplayName = progressEvent.PhaseDisplayName ?? GetDefaultPhaseDisplayName(progressEvent.Phase),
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

            // Broadcast detailed progress event via SignalR
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingDetailedProgress, payload);

            // Also send to run-specific group for targeted updates
            if (runId > 0)
            {
                await _hubContext.Clients.Group($"ScraperRun_{runId}").SendAsync(SignalRMethods.Scraper.ScrapingDetailedProgress, payload);
            }

            _logger.LogDebug("Sent progress notification for run {RunId}: phase={Phase}, progress={Progress}%",
                runId, progressEvent.Phase, progressEvent.ProgressPercentage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send progress notification for run {RunId}", runId);
        }
    }

    public async Task SendCompletionNotificationAsync(int scraperId, string scraperName, int runId, string targetUrl, int newListings, int updatedListings, int errors)
    {
        try
        {
            var payload = new
            {
                scraperId,
                scraperName,
                runId,
                targetUrl,
                success = true,
                newListings,
                updatedListings,
                errors,
                pythonService = true
            };

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingCompleted, payload);

            // Also send to run-specific group for targeted updates
            if (runId > 0)
            {
                await _hubContext.Clients.Group($"ScraperRun_{runId}").SendAsync(SignalRMethods.Scraper.ScrapingCompleted, payload);
            }

            _logger.LogDebug("Sent completion notification for run {RunId}: {NewListings} new, {UpdatedListings} updated",
                runId, newListings, updatedListings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send completion notification for run {RunId}", runId);
        }
    }

    public async Task SendErrorNotificationAsync(int scraperId, string scraperName, int runId, string targetUrl, string errorMessage)
    {
        try
        {
            var payload = new
            {
                scraperId,
                scraperName,
                runId,
                targetUrl,
                error = errorMessage,
                pythonService = true
            };

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingError, payload);

            // Also send to run-specific group for targeted updates
            if (runId > 0)
            {
                await _hubContext.Clients.Group($"ScraperRun_{runId}").SendAsync(SignalRMethods.Scraper.ScrapingError, payload);
            }

            _logger.LogDebug("Sent error notification for run {RunId}: {Error}", runId, errorMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send error notification for run {RunId}", runId);
        }
    }

    public async Task SendListingsProgressNotificationAsync(int runId, int scraperId, string scraperName, int itemsScraped, string currentUrl, double progress, int itemsFound, int newListings, int updatedListings)
    {
        try
        {
            var payload = new
            {
                runId,
                scraperId,
                scraperName,
                status = "Running",
                stage = "data_processing",
                itemsScraped,
                currentUrl,
                progress,
                itemsFound,
                newListings,
                updatedListings,
                pythonService = true
            };

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingListingsProgress, payload);

            // Also send to run-specific group for targeted updates
            if (runId > 0)
            {
                await _hubContext.Clients.Group($"ScraperRun_{runId}").SendAsync(SignalRMethods.Scraper.ScrapingListingsProgress, payload);
            }

            _logger.LogDebug("Sent listings progress notification for run {RunId}: {ItemsScraped} items", runId, itemsScraped);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send listings progress notification for run {RunId}", runId);
        }
    }

    private static string GetDefaultPhaseDisplayName(string phase)
    {
        return phase?.ToLowerInvariant() switch
        {
            "initialization" => "Initializing",
            "discovery" => "Discovering URLs",
            "navigation" => "Navigating",
            "extraction" => "Extracting Data",
            "processing" => "Processing",
            "persistence" => "Saving Results",
            "completion" => "Complete",
            "error" => "Error",
            _ => phase ?? "Processing"
        };
    }
}
