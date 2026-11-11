using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Demand analysis — sales velocity, time-to-sell, demand score.
/// Split out of the old god <c>IMarketAnalysisManager</c> (T-0688 Wave F slice).
/// Powers <c>POST /api/market/demand-analysis</c>.
/// </summary>
public interface IMarketDemandManager
{
    Task<DemandAnalysisDto> GetDemandAnalysisAsync(DemandAnalysisRequest request, CancellationToken cancellationToken = default);
}
