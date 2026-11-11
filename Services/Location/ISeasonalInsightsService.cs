using SailNexus.DTOs.Location;

namespace SailNexus.Services.Location;

/// <summary>
/// Computes seasonal market-timing insights for a city / state / lat-lon.
/// Split out of the old ILocationIntelligenceService god-interface
/// (Services/Location/Sub/LocationIntelligenceService.Seasonal.cs) by T-0688.
/// </summary>
public interface ISeasonalInsightsService
{
    Task<SeasonalLocationInsightsDto> GetSeasonalInsightsAsync(decimal? latitude, decimal? longitude, string? city, string? state);
}
