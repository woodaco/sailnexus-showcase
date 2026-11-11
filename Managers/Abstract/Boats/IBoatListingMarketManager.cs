using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Aggregate market-wide statistics + criteria-bound market analysis
/// (forecast included). Per-listing market analysis stays inside the
/// listing-details path. Extracted from the IBoatListingsManager
/// god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatListingMarketManager
{
    Task<MarketStatsResponse> GetMarketStatsAsync(CancellationToken ct = default);

    Task<MarketAnalysisResult> GetMarketAnalysisAsync(MarketAnalysisRequest request, CancellationToken ct = default);
}
