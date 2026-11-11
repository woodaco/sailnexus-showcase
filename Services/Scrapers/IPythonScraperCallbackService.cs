using Microsoft.AspNetCore.SignalR;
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
public interface IPythonScraperCallbackService
{
    Task SendStatusUpdateNotificationAsync(int runId, string status, string scraperName, object? additionalData = null);

    Task SendProgressNotificationAsync(int runId, int scraperId, string scraperName, ScrapingProgressEvent progressEvent);

    Task SendCompletionNotificationAsync(int scraperId, string scraperName, int runId, string targetUrl, int newListings, int updatedListings, int errors);

    Task SendErrorNotificationAsync(int scraperId, string scraperName, int runId, string targetUrl, string errorMessage);

    Task SendListingsProgressNotificationAsync(int runId, int scraperId, string scraperName, int itemsScraped, string currentUrl, double progress, int itemsFound, int newListings, int updatedListings);
}
