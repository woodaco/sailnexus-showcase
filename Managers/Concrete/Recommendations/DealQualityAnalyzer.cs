// IDealQualityAnalyzer implementation extracted from the old
// RecommendationManager god-class as part of T-0688. Owns the multi-factor
// deal-quality score: price / condition / market / location / timing —
// combined with the SWOT narrative and prescriptive action items.

using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Models.Common;
using SailNexus.Services.Recommendations;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class DealQualityAnalyzer : IDealQualityAnalyzer
{
    private readonly SailboatNexusContext _context;
    private readonly RecommendationPricingHelpers _pricing;
    private readonly RecommendationMarketTimingHelpers _marketTiming;
    private readonly RecommendationDealHelpers _deal;
    private readonly ISwotBuilder _swotBuilder;
    private readonly ILogger<DealQualityAnalyzer> _logger;

    public DealQualityAnalyzer(
        SailboatNexusContext context,
        RecommendationPricingHelpers pricing,
        RecommendationMarketTimingHelpers marketTiming,
        RecommendationDealHelpers deal,
        ISwotBuilder swotBuilder,
        ILogger<DealQualityAnalyzer> logger)
    {
        _context = context;
        _pricing = pricing;
        _marketTiming = marketTiming;
        _deal = deal;
        _swotBuilder = swotBuilder;
        _logger = logger;
    }

    public async Task<DealQualityScore> AnalyzeDealQualityAsync(int boatId, UserPreferences preferences, CancellationToken cancellationToken = default)
    {
        try
        {
            var boat = await _context.BoatListings.FindAsync(boatId, cancellationToken);
            if (boat == null) throw new ArgumentException("BoatListing not found");

            var priceScore = await _pricing.CalculatePriceScoreAsync(boat);
            var conditionScore = _pricing.CalculateConditionScore(boat);
            var marketScore = await _marketTiming.CalculateMarketScoreAsync(boat, cancellationToken);
            var locationScore = _marketTiming.CalculateLocationScore(boat, preferences);
            var timingScore = await _marketTiming.CalculateTimingScoreAsync(boat);

            var overallScore = priceScore * 0.30m + conditionScore * 0.25m + marketScore * 0.20m +
                                locationScore * 0.15m + timingScore * 0.10m;

            var swotAnalysis = await _swotBuilder.BuildAsync(boat, CancellationToken.None);

            var actionItems = _deal.GenerateActionItems(boat, overallScore, swotAnalysis);

            return new DealQualityScore
            {
                OverallScore = Math.Round(overallScore, 1),
                PriceScore = Math.Round(priceScore, 1),
                ConditionScore = Math.Round(conditionScore, 1),
                MarketScore = Math.Round(marketScore, 1),
                LocationScore = Math.Round(locationScore, 1),
                TimingScore = Math.Round(timingScore, 1),
                Strengths = swotAnalysis.Strengths,
                Weaknesses = swotAnalysis.Weaknesses,
                Opportunities = swotAnalysis.Opportunities,
                Threats = swotAnalysis.Threats,
                Summary = _deal.GenerateDealSummary(overallScore, boat),
                Recommendation = _deal.GenerateDealRecommendation(overallScore, swotAnalysis),
                ActionItems = actionItems
            };
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("Deal quality analysis cancelled for boat {BoatId}", boatId);
            throw;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("LLM") || ex.Message.Contains("timed out"))
        {
            _logger.LogWarning("LLM service issue analyzing deal quality for boat {BoatId}: {Message}", boatId, ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing deal quality for boat {BoatId}", boatId);
            throw;
        }
    }
}
