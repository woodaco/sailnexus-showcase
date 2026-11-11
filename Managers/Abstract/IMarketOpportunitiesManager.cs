using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Undervalued-listing finder + risk-scored opportunities feed.
/// Split out of the old god <c>IMarketAnalysisManager</c> (T-0688 Wave F slice).
/// Powers <c>POST /api/market/opportunities</c>. The dashboard composes this manager too.
/// </summary>
public interface IMarketOpportunitiesManager
{
    Task<MarketOpportunityDto> GetMarketOpportunitiesAsync(MarketOpportunityRequest request, CancellationToken cancellationToken = default);
}
