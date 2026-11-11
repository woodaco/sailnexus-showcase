// Narrow interface extracted from the old IRecommendationManager god-interface
// as part of T-0688. Owns the investment ladder: depreciation, projected
// appreciation, ROI, liquidity, investment grade, exit strategies.

using SailNexus.DTOs.Boats;
using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Recommendations;

public interface IInvestmentAnalyzer
{
    Task<InvestmentAnalysis> AnalyzeInvestmentPotentialAsync(
        int boatId,
        InvestmentCriteria criteria,
        CancellationToken cancellationToken = default);
}
