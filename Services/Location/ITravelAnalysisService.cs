using SailNexus.DTOs.Location;

namespace SailNexus.Services.Location;

/// <summary>
/// Builds a single-boat travel analysis (driving / flying / shipping cost
/// estimates + recommendation) from a user origin to a boat's resolved
/// location. Split out of the old ILocationIntelligenceService god-interface
/// (Services/Location/Sub/LocationIntelligenceService.TravelAnalysis.cs) by
/// T-0688.
/// </summary>
public interface ITravelAnalysisService
{
    Task<TravelAnalysisDto> GetTravelAnalysisAsync(int boatId, double? userLatitude, double? userLongitude, string? userId = null);
}
