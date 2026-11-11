using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Boats;

/// <summary>
/// Narrow service for triggering boat-specifications scraping jobs against the
/// Python scraper service. Extracted from the former IBoatScrapingService god
/// interface in T-0688.
/// </summary>
public interface IBoatSpecsScrapingTrigger
{
    /// <summary>
    /// Trigger boat-specifications scraping for a single boat model.
    /// </summary>
    Task<ScrapingTriggerResponse> TriggerBoatSpecsScrapingAsync(Boat boat, BoatSpecsScrapingRequest request);

    /// <summary>
    /// Trigger boat-specifications scraping for multiple boat models in a single
    /// call. Processed sequentially because the boat repository shares a scoped
    /// DbContext that is not thread-safe for concurrent access.
    /// </summary>
    Task<BulkScrapingResponse> BulkTriggerBoatSpecsScrapingAsync(BulkBoatSpecsScrapingRequest request);
}
