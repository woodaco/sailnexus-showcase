using SailNexus.DTOs.Location;

namespace SailNexus.Services.Location;

/// <summary>
/// Computes per-boat location scores (demand / accessibility / market / travel
/// cost / user preference / competition / economic) and the weighted overall.
/// Split out of the old ILocationIntelligenceService god-interface
/// (Services/Location/Sub/LocationIntelligenceService.Scoring.cs) by T-0688.
/// </summary>
public interface ILocationScoringService
{
    Task<LocationScoreDto> CalculateLocationScoreAsync(int boatListingId, string? userId = null, CancellationToken ct = default);

    /// <summary>
    /// Batch variant — loads all boats and the user preference row up front and
    /// memoizes geographic market intelligence per region/city/state across the
    /// run, so total query count is independent of input size. Prefer this over
    /// looping the single-item method (N+1). Missing boat IDs are simply absent
    /// from the returned dictionary.
    /// </summary>
    Task<Dictionary<int, LocationScoreDto>> CalculateLocationScoresAsync(IEnumerable<int> boatListingIds, string? userId = null, CancellationToken ct = default);
}
