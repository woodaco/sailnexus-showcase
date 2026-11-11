using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Scrapers;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Triggers boat-specs scraping for one or many model rows — extracted
/// from the IBoatsManager god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatModelScrapingManager
{
    Task<ScrapingTriggerResponse> TriggerBoatSpecsScrapingAsync(int id, BoatSpecsScrapingRequest request, CancellationToken ct = default);

    Task<BulkScrapingResponse> BulkTriggerBoatSpecsScrapingAsync(BulkBoatSpecsScrapingRequest request, CancellationToken ct = default);
}
