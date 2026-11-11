using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Boats;

namespace SailNexus.Managers.Concrete.Boats.Models;

/// <summary>
/// Triggers boat-specs scraping for one or many model rows —
/// behavior-preserving lift from <c>BoatsManager.Scraping.cs</c> as
/// part of T-0688 (Wave G).
/// </summary>
public sealed class BoatModelScrapingManager : IBoatModelScrapingManager
{
    private readonly IBoatRepository _boatRepository;
    private readonly IBoatSpecsScrapingTrigger _scrapingService;
    private readonly ILogger<BoatModelScrapingManager> _logger;

    public BoatModelScrapingManager(
        IBoatRepository boatRepository,
        IBoatSpecsScrapingTrigger scrapingService,
        ILogger<BoatModelScrapingManager> logger)
    {
        _boatRepository = boatRepository;
        _scrapingService = scrapingService;
        _logger = logger;
    }

    public async Task<ScrapingTriggerResponse> TriggerBoatSpecsScrapingAsync(int id, BoatSpecsScrapingRequest request, CancellationToken ct = default)
    {
        try
        {
            var boat = await _boatRepository.GetByIdAsync(id);
            if (boat == null)
            {
                throw new ArgumentException($"Boat with ID {id} not found.");
            }

            var response = await _scrapingService.TriggerBoatSpecsScrapingAsync(boat, request);

            _logger.LogInformation("Triggered boat specs scraping for {Make} {Model} (ID: {BoatId})",
                boat.Make, boat.Model, boat.Id);

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering boat specs scraping for boat {BoatId}", id);
            throw;
        }
    }

    public async Task<BulkScrapingResponse> BulkTriggerBoatSpecsScrapingAsync(BulkBoatSpecsScrapingRequest request, CancellationToken ct = default)
    {
        try
        {
            var response = await _scrapingService.BulkTriggerBoatSpecsScrapingAsync(request);

            _logger.LogInformation("Triggered bulk boat specs scraping for {Count} boats",
                response.ProcessedBoatIds.Count);

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering bulk boat specs scraping: {@Request}", request);
            throw;
        }
    }
}
