using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Aggregate market dashboard (overview + sentiment + top segments + opportunities).
/// Composes <see cref="IMarketSegmentsManager"/> + <see cref="IMarketOpportunitiesManager"/>.
/// Split out of the old god <c>IMarketAnalysisManager</c> (T-0688 Wave F slice).
/// Powers <c>GET /api/market/dashboard</c>.
/// </summary>
public interface IMarketDashboardManager
{
    Task<MarketDashboardDto> GetMarketDashboardAsync(CancellationToken cancellationToken = default);
}
