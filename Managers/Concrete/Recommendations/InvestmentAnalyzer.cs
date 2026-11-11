// IInvestmentAnalyzer implementation extracted from the old
// RecommendationManager god-class as part of T-0688. Owns the investment
// ladder: depreciation, projected appreciation, ROI projection, liquidity,
// pros/cons, investment grade, exit strategies.

using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Models.Common;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class InvestmentAnalyzer : IInvestmentAnalyzer
{
    private readonly SailboatNexusContext _context;
    private readonly RecommendationDealHelpers _deal;
    private readonly ILogger<InvestmentAnalyzer> _logger;

    public InvestmentAnalyzer(
        SailboatNexusContext context,
        RecommendationDealHelpers deal,
        ILogger<InvestmentAnalyzer> logger)
    {
        _context = context;
        _deal = deal;
        _logger = logger;
    }

    public async Task<InvestmentAnalysis> AnalyzeInvestmentPotentialAsync(int boatId, InvestmentCriteria criteria, CancellationToken cancellationToken = default)
    {
        try
        {
            var boat = await _context.BoatListings.FindAsync(boatId, cancellationToken);
            if (boat == null) throw new ArgumentException("BoatListing not found");

            var depreciationRate = RecommendationDealHelpers.CalculateDepreciationRate(boat);
            var projectedAppreciation = RecommendationDealHelpers.CalculateProjectedAppreciation(boat, criteria);
            var roiProjection = RecommendationDealHelpers.CalculateROIProjection(boat, criteria);
            var liquidityScore = _deal.CalculateLiquidityScore(boat);

            var investmentPros = RecommendationDealHelpers.GenerateInvestmentPros(boat, criteria);
            var investmentCons = RecommendationDealHelpers.GenerateInvestmentCons(boat, criteria);
            var investmentGrade = RecommendationDealHelpers.CalculateInvestmentGrade(roiProjection, liquidityScore, depreciationRate);

            return new InvestmentAnalysis
            {
                ProjectedAppreciation = projectedAppreciation,
                DepreciationRate = depreciationRate,
                ROIProjection = roiProjection,
                LiquidityScore = liquidityScore,
                InvestmentPros = investmentPros,
                InvestmentCons = investmentCons,
                InvestmentGrade = investmentGrade,
                HoldingPeriodRecommendation = RecommendationDealHelpers.CalculateOptimalHoldingPeriod(boat, criteria),
                ExitStrategies = RecommendationDealHelpers.GenerateExitStrategies(boat, criteria)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing investment potential for boat {BoatId}", boatId);
            throw;
        }
    }
}
