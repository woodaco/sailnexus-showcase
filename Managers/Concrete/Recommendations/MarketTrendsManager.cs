// IMarketTrendsManager implementation extracted from the old
// RecommendationManager god-class as part of T-0688. Owns market-trend
// prediction (LLM-narrated) and the seasonal-insight feed.

using SailNexus.DTOs.Boats;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Models.Common;
using SailNexus.Services.Integration;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class MarketTrendsManager : IMarketTrendsManager
{
    private readonly ILlmGenerationClient _llmClient;
    private readonly RecommendationSeasonalHelpers _seasonal;
    private readonly ILogger<MarketTrendsManager> _logger;

    public MarketTrendsManager(
        ILlmGenerationClient llmClient,
        RecommendationSeasonalHelpers seasonal,
        ILogger<MarketTrendsManager> logger)
    {
        _llmClient = llmClient;
        _seasonal = seasonal;
        _logger = logger;
    }

    public async Task<MarketTrendPrediction> PredictMarketTrendsAsync(RecommendationRequest request)
    {
        try
        {
            var historicalData = await _seasonal.GetHistoricalMarketDataAsync(request);

            var llmPrompt = $@"
                Analyze the sailboat market data and provide predictions:

                Request Parameters:
                - Price Range: ${request.MinPrice:N0} - ${request.MaxPrice:N0}
                - Length Range: {request.MinLength}ft - {request.MaxLength}ft
                - Preferred Locations: {string.Join(", ", request.PreferredLocations)}
                - BoatListing Types: {string.Join(", ", request.BoatTypes)}

                Historical Market Data:
                {JsonSerializer.Serialize(historicalData, new JsonSerializerOptions { WriteIndented = true })}

                Provide a comprehensive market prediction including:
                1. Price trend predictions for next 3, 6, and 12 months
                2. Seasonal patterns and recommendations
                3. Key market influencing factors
                4. Confidence levels for predictions
                5. Specific buying/selling recommendations

                Format as JSON with proper structure.";

            var llmResult = await _llmClient.GenerateTextAsync(llmPrompt, 1200, 0.7f);
            return _seasonal.ParseMarketPrediction(llmResult.Text, historicalData);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("Market trend prediction cancelled");
            throw;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("LLM") || ex.Message.Contains("timed out"))
        {
            _logger.LogWarning("LLM service issue predicting market trends: {Message}", ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error predicting market trends");
            throw;
        }
    }

    public async Task<SeasonalInsight> GetSeasonalInsightsAsync(RecommendationRequest request)
    {
        try
        {
            var currentMonth = DateTime.UtcNow.Month;
            var currentSeason = _seasonal.GetCurrentSeason(currentMonth);

            var seasonalData = await _seasonal.AnalyzeSeasonalPatternsAsync(request);

            return new SeasonalInsight
            {
                CurrentSeason = currentSeason,
                SeasonalTrends = _seasonal.GenerateSeasonalTrends(currentSeason, seasonalData),
                BuyingOpportunities = _seasonal.GenerateBuyingOpportunities(currentSeason, request),
                AvoidanceAdvice = _seasonal.GenerateAvoidanceAdvice(currentSeason),
                TypicalSeasonalDiscount = _seasonal.CalculateSeasonalDiscount(currentSeason, seasonalData),
                BestBuyingTime = _seasonal.GetBestBuyingTime(seasonalData),
                WorstBuyingTime = _seasonal.GetWorstBuyingTime(seasonalData),
                RegionalVariations = await _seasonal.GetRegionalSeasonalityAsync(request.PreferredLocations)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting seasonal insights");
            throw;
        }
    }
}
