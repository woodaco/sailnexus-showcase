// AI-driven analysis helpers extracted from RecommendationManager.Ai.cs as
// part of T-0688. Internal scoped service that owns LLM prompt construction,
// stored-analysis lookup, fallback narrative, and the deal-score helpers
// used by the persistence pipeline. Used by IPersonalizedRecommendationManager.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Services.Boats;
using SailNexus.Services.Integration;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class RecommendationAiHelpers
{
    private readonly SailboatNexusContext _context;
    private readonly ILlmGenerationClient _llmClient;
    private readonly ILlmCacheService _llmCache;
    private readonly IBoatAnalysisPersistenceService _analysisPersistence;
    private readonly RecommendationPricingHelpers _pricing;
    private readonly ILogger<RecommendationAiHelpers> _logger;

    public RecommendationAiHelpers(
        SailboatNexusContext context,
        ILlmGenerationClient llmClient,
        ILlmCacheService llmCache,
        IBoatAnalysisPersistenceService analysisPersistence,
        RecommendationPricingHelpers pricing,
        ILogger<RecommendationAiHelpers> logger)
    {
        _context = context;
        _llmClient = llmClient;
        _llmCache = llmCache;
        _analysisPersistence = analysisPersistence;
        _pricing = pricing;
        _logger = logger;
    }

    public async Task<string> GenerateAIAnalysisAsync(BoatListing boat, UserPreferences preferences, CancellationToken cancellationToken = default)
    {
        try
        {
            var storedAnalysis = await _analysisPersistence.GetStoredAnalysisAsync(boat.Id, cancellationToken);
            if (storedAnalysis != null)
            {
                _logger.LogDebug("Using stored AI analysis for boat {BoatId} (saved {Date})",
                    boat.Id, storedAnalysis.GeneratedAt);
                return storedAnalysis.TextSummary;
            }

            var analysisData = await CollectBoatRecommendationDataAsync(boat);
            var userContext = BuildUserContextForAI(preferences);
            var marketInsights = await GenerateMarketInsightsForAIAsync(boat);

            var prompt = BuildAnalysisPrompt(boat, analysisData, userContext, marketInsights);

            var aiAnalysisCacheData = new
            {
                boat.Id,
                boat.Make,
                boat.Model,
                boat.Year,
                Price = (int)boat.Price,
                UserExp = preferences?.ExperienceLevel ?? 0,
                boat.Condition,
                boat.EngineHours,
                HasBlueWater = boat.BlueWaterRating != null
            };

            var analysis = await _llmCache.GetOrGenerateAsync(
                "ai_analysis",
                aiAnalysisCacheData,
                async () =>
                {
                    var llmGenResult = await _llmClient.GenerateTextAsync(prompt, 800, 0.7f, cancellationToken);
                    return llmGenResult.Text;
                },
                TimeSpan.FromHours(1));

            return analysis ?? "Analysis temporarily unavailable. Please check detailed specifications and market data for this boat.";
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("AI analysis cancelled for boat {BoatId}", boat.Id);
            return GenerateFallbackAnalysis(boat, preferences);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("LLM") || ex.Message.Contains("timed out"))
        {
            _logger.LogDebug("LLM service issue for AI analysis of boat {BoatId}: {Message}", boat.Id, ex.Message);
            return GenerateFallbackAnalysis(boat, preferences);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating AI analysis for boat {BoatId}", boat.Id);
            return GenerateFallbackAnalysis(boat, preferences);
        }
    }

    /// <summary>
    /// Calculate deal score for persistence when not already available on the listing.
    /// </summary>
    public Task<decimal> CalculateDealScoreForPersistenceAsync(BoatListing boat)
    {
        try
        {
            var score = 50m;

            score += boat.Condition?.ToLower() switch
            {
                "excellent" => 15,
                "good" => 10,
                "fair" => 0,
                "poor" => -15,
                _ => 0
            };

            if (boat.EngineHours.HasValue)
            {
                score += boat.EngineHours.Value switch
                {
                    < 500 => 10,
                    < 1000 => 5,
                    < 2000 => 0,
                    _ => -10
                };
            }

            if (boat.LengthOverall > 0)
            {
                var pricePerFoot = boat.Price / boat.LengthOverall.Value;
                if (pricePerFoot < 2000) score += 15;
                else if (pricePerFoot < 2500) score += 10;
                else if (pricePerFoot < 3000) score += 5;
                else if (pricePerFoot > 4000) score -= 10;
            }

            return Task.FromResult(Math.Max(0, Math.Min(100, score)));
        }
        catch
        {
            return Task.FromResult(50m);
        }
    }

    /// <summary>
    /// Synchronous deal score calculation for use in background tasks.
    /// </summary>
    public decimal CalculateDealScoreSync(BoatListing boat)
    {
        try
        {
            var score = 50m;

            score += boat.Condition?.ToLower() switch
            {
                "excellent" => 15,
                "good" => 10,
                "fair" => 0,
                "poor" => -15,
                _ => 0
            };

            if (boat.EngineHours.HasValue)
            {
                score += boat.EngineHours.Value switch
                {
                    < 500 => 10,
                    < 1000 => 5,
                    < 2000 => 0,
                    _ => -10
                };
            }

            if (boat.LengthOverall > 0)
            {
                var pricePerFoot = boat.Price / boat.LengthOverall.Value;
                if (pricePerFoot < 2000) score += 15;
                else if (pricePerFoot < 2500) score += 10;
                else if (pricePerFoot < 3000) score += 5;
                else if (pricePerFoot > 4000) score -= 10;
            }

            return Math.Max(0, Math.Min(100, score));
        }
        catch
        {
            return 50m;
        }
    }

    public async Task<BoatRecommendationData> CollectBoatRecommendationDataAsync(BoatListing boat)
    {
        var data = new BoatRecommendationData();

        try
        {
            data.ConditionScore = _pricing.CalculateConditionScore(boat);
            data.HasRecentSurvey = boat.LastSurveyDate.HasValue &&
                (DateTime.UtcNow - boat.LastSurveyDate.Value).Days <= 730;
            data.SurveyAge = boat.LastSurveyDate.HasValue ?
                (DateTime.UtcNow - boat.LastSurveyDate.Value).Days : null;

            if (boat.EngineHours.HasValue && boat.EngineYear.HasValue)
            {
                var engineAge = DateTime.UtcNow.Year - boat.EngineYear.Value;
                data.EngineHoursPerYear = engineAge > 0 ? boat.EngineHours.Value / engineAge : boat.EngineHours.Value;
                data.EngineAge = engineAge;
                data.IsLowHours = data.EngineHoursPerYear < 100;
            }
            data.EngineType = boat.EngineType ?? "";

            data.EquipmentCategories = RecommendationSimilarityHelpers.CategorizeEquipment(boat.Equipment ?? new List<string>());
            data.ElectronicsCategories = RecommendationSimilarityHelpers.CategorizeEquipment(boat.Electronics ?? new List<string>());
            data.SafetyEquipment = boat.Safety ?? new List<string>();
            data.SailInventory = RecommendationPricingHelpers.ParseJsonStringArray(boat.Sails ?? "");

            if (boat.BlueWaterRating != null)
            {
                data.BlueWaterScore = (boat.BlueWaterRating.ReliabilityScore +
                                     boat.BlueWaterRating.SafetyScore +
                                     boat.BlueWaterRating.SeaworthinessScore) / 3.0m;
                data.IsBlueWaterCapable = data.BlueWaterScore >= 7.0m;
                data.HasReliableDiesel = boat.BlueWaterRating.HasReliableDieselEngine;
                data.HasSparePartsKit = boat.BlueWaterRating.HasSparePartsKit;
            }

            if (boat.Boat != null)
            {
                data.HullType = boat.Boat.HullType ?? "";
                data.KeelType = boat.Boat.KeelType ?? "";
                data.Displacement = boat.Boat.Displacement;
                data.SailArea = boat.Boat.SailArea;
                data.Beam = boat.Boat.Beam;
                data.Draft = boat.Boat.Draft;
                data.DesignerBuilder = $"{boat.Boat.Designer} / {boat.Boat.Builder}";
            }

            data.PriceScore = await _pricing.CalculatePriceScoreAsync(boat);
            data.DaysOnMarket = (DateTime.UtcNow - boat.FirstSeenDate).Days;
            data.HasRecentPriceChange = await _pricing.HasRecentPriceChangeAsync(boat.Id);

            data.Location = $"{boat.City}, {boat.State}, {boat.Country}";
            data.IsInternational = !string.IsNullOrEmpty(boat.Country) &&
                !boat.Country.Equals("United States", StringComparison.OrdinalIgnoreCase) &&
                !boat.Country.Equals("USA", StringComparison.OrdinalIgnoreCase);

            return data;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error collecting comprehensive boat data for {BoatId}", boat.Id);
            return new BoatRecommendationData();
        }
    }

    public UserAIContext BuildUserContextForAI(UserPreferences preferences)
    {
        return new UserAIContext
        {
            ExperienceLevel = preferences?.ExperienceLevel ?? 0,
            IntendedUse = preferences?.IntendedUse ?? "Unknown",
            RiskTolerance = (int)(preferences?.RiskTolerance ?? 5),
            BudgetRange = preferences != null && preferences.PreferredMaxPrice.HasValue
                ? $"Up to ${preferences.PreferredMaxPrice:N0}"
                : "Not specified",
            PreferredMakes = preferences?.PreferredMakes?.Any() == true
                ? string.Join(", ", preferences.PreferredMakes)
                : "No brand preference",
            SizePreference = preferences != null && preferences.PreferredMaxLength.HasValue
                ? $"Up to {preferences.PreferredMaxLength}ft"
                : "No size preference",
            LocationPreference = preferences?.PreferredLocations?.Any() == true
                ? string.Join(", ", preferences.PreferredLocations)
                : "Open to all locations"
        };
    }

    public async Task<MarketAIInsights> GenerateMarketInsightsForAIAsync(
        BoatListing boat,
        RecommendationSeasonalHelpers? seasonal = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var comparables = await _context.BoatListings
                .Where(bl => bl.Id != boat.Id && bl.IsActive &&
                            bl.LengthOverall.HasValue && boat.LengthOverall.HasValue &&
                            Math.Abs(bl.LengthOverall.Value - boat.LengthOverall.Value) <= 6 &&
                            bl.Year.HasValue && boat.Year.HasValue &&
                            Math.Abs(bl.Year.Value - boat.Year.Value) <= 5)
                .Select(bl => new { bl.Price, bl.LengthOverall, bl.Year, bl.Make })
                .ToListAsync(cancellationToken);

            var insights = new MarketAIInsights();

            if (comparables.Any())
            {
                insights.ComparableCount = comparables.Count;
                insights.AveragePrice = comparables.Average(c => c.Price);
                insights.PricePosition = boat.Price <= insights.AveragePrice ? "Below market average" : "Above market average";

                // Inline percentile calc (was on Seasonal partial). Avoids
                // forcing every caller of this helper to inject Seasonal.
                var prices = comparables.Select(c => c.Price).OrderBy(p => p).ToList();
                var position = prices.Count(p => p <= boat.Price);
                insights.PricePercentile = prices.Count > 0 ? (decimal)position / prices.Count * 100 : 50m;
            }

            var currentMonth = DateTime.UtcNow.Month;
            insights.SeasonalContext = GetSeasonalBuyingContext(currentMonth);

            if (seasonal != null)
            {
                insights.MarketVelocity = await seasonal.CalculateMarketVelocityAsync(boat, cancellationToken);
            }
            else
            {
                insights.MarketVelocity = "Market velocity unknown";
            }

            return insights;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating market insights for AI analysis");
            return new MarketAIInsights();
        }
    }

    private static string GetSeasonalBuyingContext(int month) => month switch
    {
        12 or 1 or 2 => "Peak buying season - best selection but higher prices",
        3 or 4 => "Spring market - increasing activity and prices",
        5 or 6 or 7 => "Summer peak - highest prices, motivated buyers",
        8 or 9 => "Late summer - still active market with good selection",
        10 or 11 => "Fall opportunity - motivated sellers, better pricing",
        _ => "Market timing varies by region"
    };

    public string BuildAnalysisPrompt(BoatListing boat, BoatRecommendationData data,
        UserAIContext userContext, MarketAIInsights marketInsights)
    {
        return $@"
COMPREHENSIVE SAILBOAT ANALYSIS REQUEST

BOAT SPECIFICATIONS:
- Vessel: {boat.Year} {boat.Make} {boat.Model} ({boat.LengthOverall}ft)
- Price: ${boat.Price:N0}
- Location: {data.Location}
- Days on Market: {data.DaysOnMarket}
- Condition Score: {data.ConditionScore:F1}/100

TECHNICAL CONDITION:
- Engine: {data.EngineType} ({data.EngineAge} years, {data.EngineHoursPerYear:F0} hrs/year avg)
- Survey: {(data.HasRecentSurvey ? $"Recent ({data.SurveyAge} days old)" : "No recent survey")}
- Blue Water Rating: {data.BlueWaterScore:F1}/10 {(data.IsBlueWaterCapable ? "(Ocean capable)" : "")}

DESIGN & PERFORMANCE:
- Hull: {data.HullType} / Keel: {data.KeelType}
- Displacement: {data.Displacement:N0} lbs / Sail Area: {data.SailArea:N0} sq ft
- Designer/Builder: {data.DesignerBuilder}

EQUIPMENT HIGHLIGHTS:
- Electronics: {string.Join(", ", data.ElectronicsCategories.SelectMany(kvp => kvp.Value).Take(10))}
- Safety: {string.Join(", ", data.SafetyEquipment.Take(3))}
- Sails: {string.Join(", ", data.SailInventory.Take(3))}

MARKET POSITION:
- Price vs Market: {marketInsights.PricePosition} ({marketInsights.PricePercentile}th percentile)
- Comparable Boats: {marketInsights.ComparableCount} similar vessels
- Market Timing: {marketInsights.SeasonalContext}
- Price Score: {data.PriceScore:F0}/100

USER PROFILE:
- Experience: {userContext.ExperienceLevel}/10
- Intended Use: {userContext.IntendedUse}
- Risk Tolerance: {userContext.RiskTolerance}/10
- Budget: {userContext.BudgetRange}
- Preferences: {userContext.PreferredMakes}, {userContext.SizePreference}

ANALYSIS REQUEST:
Provide a comprehensive 4-paragraph analysis covering:
1. SUITABILITY: How well this boat matches the user's experience, intended use, and preferences
2. CONDITION & VALUE: Assessment of condition, pricing, and market position with specific concerns/highlights
3. TECHNICAL EVALUATION: Design characteristics, performance expectations, and any red flags or standout features
4. RECOMMENDATION: Clear buy/pass recommendation with specific next steps and timeline considerations

Be specific about numbers, highlight both positives and concerns, and provide actionable insights based on the data provided.";
    }

    public string GenerateFallbackAnalysis(BoatListing boat, UserPreferences preferences)
    {
        var analysis = new List<string>();

        if (preferences?.ExperienceLevel <= 3)
        {
            analysis.Add("As a newer sailor, this boat's age and complexity should be carefully considered.");
        }
        else if (preferences?.ExperienceLevel >= 7)
        {
            analysis.Add("Your sailing experience positions you well to evaluate this boat's condition and potential.");
        }

        var pricePerFoot = boat.LengthOverall.HasValue && boat.LengthOverall.Value > 0
            ? boat.Price / boat.LengthOverall.Value
            : 0;
        if (pricePerFoot > 8000)
        {
            analysis.Add("The price per foot suggests this is a premium vessel or potentially overpriced for its specifications.");
        }
        else if (pricePerFoot < 3000)
        {
            analysis.Add("The attractive price per foot warrants careful inspection for hidden issues or deferred maintenance.");
        }

        var age = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : 0;
        if (age > 30)
        {
            analysis.Add("The vessel's age requires thorough evaluation of systems, rigging, and structural integrity.");
        }
        else if (age < 10)
        {
            analysis.Add("The relatively modern vintage suggests current systems and potentially lower maintenance requirements.");
        }

        return analysis.Any()
            ? string.Join(" ", analysis)
            : "This boat requires individual evaluation based on your specific needs, budget, and intended use. Consider a professional survey.";
    }
}

// Data classes for AI analysis — promoted from private nested types on the
// old partial class to internal types so RecommendationAiHelpers can pass
// them to the AI prompt builder cleanly.

public sealed class BoatRecommendationData
{
    public decimal ConditionScore { get; set; }
    public bool HasRecentSurvey { get; set; }
    public int? SurveyAge { get; set; }
    public int EngineHoursPerYear { get; set; }
    public int EngineAge { get; set; }
    public bool IsLowHours { get; set; }
    public string EngineType { get; set; } = "";
    public Dictionary<string, HashSet<string>> EquipmentCategories { get; set; } = new();
    public Dictionary<string, HashSet<string>> ElectronicsCategories { get; set; } = new();
    public List<string> SafetyEquipment { get; set; } = new();
    public List<string> SailInventory { get; set; } = new();
    public decimal BlueWaterScore { get; set; }
    public bool IsBlueWaterCapable { get; set; }
    public bool HasReliableDiesel { get; set; }
    public bool HasSparePartsKit { get; set; }
    public string HullType { get; set; } = "";
    public string KeelType { get; set; } = "";
    public decimal? Displacement { get; set; }
    public decimal? SailArea { get; set; }
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; }
    public string DesignerBuilder { get; set; } = "";
    public decimal PriceScore { get; set; }
    public int DaysOnMarket { get; set; }
    public bool HasRecentPriceChange { get; set; }
    public string Location { get; set; } = "";
    public bool IsInternational { get; set; }
}

public sealed class UserAIContext
{
    public int ExperienceLevel { get; set; }
    public string IntendedUse { get; set; } = "";
    public int RiskTolerance { get; set; }
    public string BudgetRange { get; set; } = "";
    public string PreferredMakes { get; set; } = "";
    public string SizePreference { get; set; } = "";
    public string LocationPreference { get; set; } = "";
}

public sealed class MarketAIInsights
{
    public int ComparableCount { get; set; }
    public decimal AveragePrice { get; set; }
    public string PricePosition { get; set; } = "";
    public decimal PricePercentile { get; set; }
    public string SeasonalContext { get; set; } = "";
    public string MarketVelocity { get; set; } = "";
}
