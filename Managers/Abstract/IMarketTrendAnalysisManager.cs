using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Market price trends + price-prediction (fair-price calculator).
/// Split out of the old god <c>IMarketAnalysisManager</c> (T-0688 Wave F slice).
/// Powers <c>GET /api/market/trends</c>, <c>POST /api/market/price-predictions</c>,
/// and the <c>GET /api/boats/{id}/market-trends</c> path on BoatsController.
/// </summary>
public interface IMarketTrendAnalysisManager
{
    Task<MarketTrendsDto> GetMarketTrendsAsync(int days, string? segment = null, string? location = null, CancellationToken cancellationToken = default);
    Task<PricePredictionDto> GetPricePredictionsAsync(PricePredictionRequest request, CancellationToken cancellationToken = default);
}
