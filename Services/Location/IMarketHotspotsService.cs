using SailNexus.DTOs.Location;

namespace SailNexus.Services.Location;

/// <summary>
/// Aggregates active listings into geographic "hotspot" market summaries.
/// Split out of the old ILocationIntelligenceService god-interface
/// (Services/Location/Sub/LocationIntelligenceService.Hotspots.cs) by T-0688.
/// </summary>
public interface IMarketHotspotsService
{
    Task<List<MarketHotspotDto>> GetMarketHotspotsAsync(decimal? userLatitude, decimal? userLongitude, decimal radiusMiles, int maxResults);
}
