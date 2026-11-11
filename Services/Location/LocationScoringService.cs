using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Location;
using SailNexus.Engines.Abstract;
using SailNexus.Models.Listings;
using System.Text.Json;

namespace SailNexus.Services.Location;

/// <summary>
/// Computes per-boat location scores (demand / accessibility / market /
/// travel cost / user preference / competition / economic) and the weighted
/// overall score. Replaces the Scoring partial of the old
/// LocationIntelligenceService god-class (T-0688). All the scoring
/// sub-component helpers and the geographic-market-intelligence lookup
/// (previously cross-partial helpers in
/// LocationIntelligenceService.Helpers.cs and the GetGeographicMarketIntelligenceAsync
/// in LocationIntelligenceService.Travel.cs) are private to this class —
/// nothing outside scoring consumes them.
/// </summary>
public class LocationScoringService : ILocationScoringService
{
    private readonly SailboatNexusContext _context;
    private readonly IGeoSpatialEngine _geoEngine;
    private readonly ILogger<LocationScoringService> _logger;

    public LocationScoringService(
        SailboatNexusContext context,
        IGeoSpatialEngine geoEngine,
        ILogger<LocationScoringService> logger)
    {
        _context = context;
        _geoEngine = geoEngine;
        _logger = logger;
    }

    public async Task<Dictionary<int, LocationScoreDto>> CalculateLocationScoresAsync(
        IEnumerable<int> boatListingIds,
        string? userId = null,
        CancellationToken ct = default)
    {
        var ids = boatListingIds?.Distinct().ToList() ?? new List<int>();
        var results = new Dictionary<int, LocationScoreDto>(ids.Count);
        if (ids.Count == 0)
        {
            return results;
        }

        // ONE query for all boats (replaces N FirstOrDefault calls).
        var boats = await _context.BoatListings
            .Include(b => b.Marina)
            .Include(b => b.GeographicRegion)
            .Where(b => ids.Contains(b.Id))
            .ToListAsync(ct);

        // ONE query for user preferences (instead of one per boat).
        var userPreferences = await LoadUserPreferencesAsync(userId, ct);

        // Memoize geo intel keyed on (regionId, city, state) for the duration of this batch
        // so two boats from the same market only hit the geo-intel pipeline once.
        var geoIntelCache = new Dictionary<string, GeographicMarketIntelligenceDto?>();

        foreach (var boat in boats)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                results[boat.Id] = await ComputeLocationScoreAsync(boat, userPreferences, geoIntelCache, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error computing batch location score for boat {BoatId}", boat.Id);
            }
        }

        return results;
    }

    public async Task<LocationScoreDto> CalculateLocationScoreAsync(int boatListingId, string? userId = null, CancellationToken ct = default)
    {
        // 1. Get boat listing with coordinates
        var boat = await _context.BoatListings
            .Include(b => b.Marina)
            .Include(b => b.GeographicRegion)
            .FirstOrDefaultAsync(b => b.Id == boatListingId, ct);

        if (boat == null)
        {
            throw new ArgumentException($"Boat listing {boatListingId} not found");
        }

        var userPreferences = await LoadUserPreferencesAsync(userId, ct);
        var geoIntelCache = new Dictionary<string, GeographicMarketIntelligenceDto?>();
        return await ComputeLocationScoreAsync(boat, userPreferences, geoIntelCache, ct);
    }

    private async Task<Models.LocationIntelligence.UserLocationPreferences?> LoadUserPreferencesAsync(string? userId, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(userId) || !int.TryParse(userId, out var parsedUserId))
        {
            return null;
        }
        return await _context.UserLocationPreferences.FirstOrDefaultAsync(u => u.UserId == parsedUserId, ct);
    }

    private async Task<GeographicMarketIntelligenceDto?> GetCachedGeographicMarketIntelligenceAsync(
        BoatListing boat,
        Dictionary<string, GeographicMarketIntelligenceDto?> cache,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var key = $"{boat.GeographicRegionId?.ToString() ?? "-"}|{boat.City ?? "-"}|{boat.State ?? "-"}";
        if (cache.TryGetValue(key, out var cached))
        {
            return cached;
        }
        var fetched = await GetGeographicMarketIntelligenceAsync(boat.GeographicRegionId, boat.City, boat.State);
        cache[key] = fetched;
        return fetched;
    }

    private async Task<LocationScoreDto> ComputeLocationScoreAsync(
        BoatListing boat,
        Models.LocationIntelligence.UserLocationPreferences? userPreferences,
        Dictionary<string, GeographicMarketIntelligenceDto?> geoIntelCache,
        CancellationToken ct)
    {
        var result = new LocationScoreDto
        {
            BoatListingId = boat.Id,
            Location = boat.Location ?? "Unknown"
        };

        var geoIntel = await GetCachedGeographicMarketIntelligenceAsync(boat, geoIntelCache, ct);

        if (geoIntel != null)
        {
            result.MarketIntelligence = geoIntel;
        }

        // 4. Calculate component scores

        // A. DemandScore (25% weight)
        var demandScore = CalculateDemandScore(geoIntel);
        result.DemandScore = demandScore;
        result.ScoreBreakdown["Demand"] = demandScore;

        // B. AccessibilityScore (20% weight) — reuses cached geoIntel, no extra query.
        var accessibilityScore = CalculateAccessibilityScoreFromGeoIntel(boat, userPreferences, geoIntel);
        result.AccessibilityScore = accessibilityScore;
        result.ScoreBreakdown["Accessibility"] = accessibilityScore;

        // C. MarketConditionsScore (20% weight)
        var marketConditionsScore = CalculateMarketConditionsScore(geoIntel);
        result.MarketConditionsScore = marketConditionsScore;
        result.ScoreBreakdown["Market Conditions"] = marketConditionsScore;

        // D. TravelCostScore (15% weight)
        var travelCostScore = 50m; // Default neutral score
        if (userPreferences != null && boat.Latitude.HasValue && boat.Longitude.HasValue &&
            userPreferences.HomeLatitude.HasValue && userPreferences.HomeLongitude.HasValue)
        {
            try
            {
                var travelAnalysis = LocationTravelCostCalculator.BuildTravelAnalysis(
                    _geoEngine,
                    userPreferences.HomeLatitude.Value,
                    userPreferences.HomeLongitude.Value,
                    boat.Latitude.Value,
                    boat.Longitude.Value,
                    userPreferences.TravelBudget
                );
                result.TravelAnalysis = travelAnalysis;
                travelCostScore = CalculateTravelCostScore(travelAnalysis, userPreferences.TravelBudget);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error calculating travel analysis for boat {BoatId}", boat.Id);
            }
        }
        result.TravelCostScore = travelCostScore;
        result.ScoreBreakdown["Travel Cost"] = travelCostScore;

        // E. UserPreferenceScore (10% weight)
        var userPreferenceScore = CalculateUserPreferenceScore(boat, userPreferences);
        result.UserPreferenceScore = userPreferenceScore;
        result.ScoreBreakdown["User Preference"] = userPreferenceScore;

        // F. CompetitionScore (5% weight)
        var competitionScore = CalculateCompetitionScore(geoIntel);
        result.CompetitionScore = competitionScore;
        result.ScoreBreakdown["Competition"] = competitionScore;

        // G. EconomicScore (5% weight)
        var economicScore = CalculateEconomicScore(geoIntel);
        result.EconomicScore = economicScore;
        result.ScoreBreakdown["Economic"] = economicScore;

        // 5. Calculate weighted overall score
        result.OverallScore = Math.Clamp(
            demandScore * 0.25m +
            accessibilityScore * 0.20m +
            marketConditionsScore * 0.20m +
            travelCostScore * 0.15m +
            userPreferenceScore * 0.10m +
            competitionScore * 0.05m +
            economicScore * 0.05m,
            0, 100
        );

        // 6. Generate insights
        GenerateLocationInsights(result, boat, geoIntel, userPreferences);

        return result;
    }

    // -----------------------------------------------------------------------
    // Geographic market intelligence lookup — only the scoring path consumes
    // this, so it lives here as a private helper (was a public partial-class
    // method on the old god-class only because cross-partial calls couldn't
    // see private members across files).
    // -----------------------------------------------------------------------

    private async Task<GeographicMarketIntelligenceDto?> GetGeographicMarketIntelligenceAsync(
        int? regionId,
        string? city,
        string? state)
    {
        var query = _context.GeographicMarketIntelligence.AsQueryable();

        if (regionId.HasValue)
        {
            query = query.Where(g => g.GeographicRegionId == regionId);
        }
        else if (!string.IsNullOrEmpty(city) && !string.IsNullOrEmpty(state))
        {
            query = query.Where(g => g.City == city && g.State == state);
        }
        else if (!string.IsNullOrEmpty(state))
        {
            query = query.Where(g => g.State == state);
        }
        else
        {
            // No valid filters, return estimate
            return EstimateGeographicMarketIntelligence(city, state);
        }

        var geoIntel = await query.OrderByDescending(g => g.AnalysisDate).FirstOrDefaultAsync();

        if (geoIntel == null)
        {
            return EstimateGeographicMarketIntelligence(city, state);
        }

        return new GeographicMarketIntelligenceDto
        {
            Id = geoIntel.Id,
            MarinaId = geoIntel.MarinaId,
            GeographicRegionId = geoIntel.GeographicRegionId,
            City = geoIntel.City,
            State = geoIntel.State,
            Country = geoIntel.Country,
            UserDemandScore = geoIntel.UserDemandScore,
            InventoryTurnover = geoIntel.InventoryTurnover,
            SeasonalDemandVariance = geoIntel.SeasonalDemandVariance,
            AverageDaysOnMarket = geoIntel.AverageDaysOnMarket,
            PriceAppreciationRate = geoIntel.PriceAppreciationRate,
            NegotiationStrength = geoIntel.NegotiationStrength,
            AverageTransportCost = geoIntel.AverageTransportCost,
            FlightAccessibility = geoIntel.FlightAccessibility,
            LogisticsNotes = geoIntel.LogisticsNotes,
            WeatherRiskScore = geoIntel.WeatherRiskScore,
            EconomicStability = geoIntel.EconomicStability,
            InsuranceConsiderations = geoIntel.InsuranceConsiderations,
            MedianPrice = geoIntel.MedianPrice,
            AveragePrice = geoIntel.AveragePrice,
            ActiveListingsCount = geoIntel.ActiveListingsCount,
            SoldListingsLast6Months = geoIntel.SoldListingsLast6Months,
            MarketVelocity = geoIntel.MarketVelocity,
            AnalysisDate = geoIntel.AnalysisDate
        };
    }

    // -----------------------------------------------------------------------
    // Score-component helpers — all previously private partial-class methods
    // on LocationIntelligenceService.Helpers.cs. Scoring is the only consumer
    // so they're now private members of this class.
    // -----------------------------------------------------------------------

    private static decimal CalculateDemandScore(GeographicMarketIntelligenceDto? geoIntel)
    {
        if (geoIntel == null) return 50m; // Neutral score

        var userDemandComponent = geoIntel.UserDemandScore * 0.40m;
        var turnoverComponent = Math.Clamp(geoIntel.InventoryTurnover * 10m, 0, 100) * 0.30m;
        var velocityComponent = Math.Clamp(geoIntel.MarketVelocity * 20m, 0, 100) * 0.20m;
        var daysOnMarketComponent = Math.Clamp(100m - (geoIntel.AverageDaysOnMarket / 3m), 0, 100) * 0.10m;

        return Math.Clamp(
            userDemandComponent + turnoverComponent + velocityComponent + daysOnMarketComponent,
            0, 100
        );
    }

    private decimal CalculateAccessibilityScoreFromGeoIntel(
        BoatListing boat,
        Models.LocationIntelligence.UserLocationPreferences? userPreferences,
        GeographicMarketIntelligenceDto? geoIntel)
    {
        decimal score = 0;

        // Flight accessibility from geo intel (40%) — caller passes in already-resolved
        // geo intel so the batch path doesn't re-query for every boat.
        if (geoIntel != null)
        {
            score += geoIntel.FlightAccessibility * 0.40m;
        }
        else
        {
            score += 50m * 0.40m; // Neutral
        }

        // Distance from user if available (30%)
        if (userPreferences != null && boat.Latitude.HasValue && boat.Longitude.HasValue &&
            userPreferences.HomeLatitude.HasValue && userPreferences.HomeLongitude.HasValue)
        {
            var distance = _geoEngine.CalculateDistance(
                (double)userPreferences.HomeLatitude.Value,
                (double)userPreferences.HomeLongitude.Value,
                (double)boat.Latitude.Value,
                (double)boat.Longitude.Value
            );

            // Score based on distance: <100mi=100, 100-300=75, 300-600=50, >600=25
            var distanceScore = distance switch
            {
                < 100 => 100m,
                < 300 => 75m,
                < 600 => 50m,
                _ => 25m
            };
            score += distanceScore * 0.30m;
        }
        else
        {
            score += 50m * 0.30m; // Neutral
        }

        // Marina quality if present (20%)
        if (boat.Marina != null)
        {
            var marinaScore = CalculateMarinaScore(boat.Marina);
            score += marinaScore * 0.20m;
        }
        else
        {
            score += 50m * 0.20m; // Neutral
        }

        // Road access estimate (10%)
        score += 60m * 0.10m; // Default reasonable access

        return Math.Clamp(score, 0, 100);
    }

    private static decimal CalculateMarketConditionsScore(GeographicMarketIntelligenceDto? geoIntel)
    {
        if (geoIntel == null) return 50m;

        var appreciationComponent = Math.Clamp(50m + (geoIntel.PriceAppreciationRate * 10m), 0, 100) * 0.35m;
        var negotiationComponent = geoIntel.NegotiationStrength * 0.25m;
        var seasonalComponent = Math.Clamp(100m - geoIntel.SeasonalDemandVariance, 0, 100) * 0.20m;

        // Sold vs active ratio
        var soldActiveRatio = geoIntel.ActiveListingsCount > 0
            ? (decimal)geoIntel.SoldListingsLast6Months / geoIntel.ActiveListingsCount
            : 0.5m;
        var ratioComponent = Math.Clamp(soldActiveRatio * 100m, 0, 100) * 0.20m;

        return Math.Clamp(
            appreciationComponent + negotiationComponent + seasonalComponent + ratioComponent,
            0, 100
        );
    }

    private static decimal CalculateTravelCostScore(TravelAnalysisDto travelAnalysis, decimal? userBudget = null)
    {
        if (!userBudget.HasValue) return 75m; // Assume reasonable

        var costRatio = travelAnalysis.RecommendedCost / userBudget.Value;

        return costRatio switch
        {
            <= 1.0m => 100m,  // Under budget
            <= 1.25m => 75m,  // Slightly over
            <= 1.5m => 50m,   // 50% over
            <= 2.0m => 25m,   // Double
            _ => 10m          // More than double
        };
    }

    private static decimal CalculateUserPreferenceScore(
        BoatListing boat,
        Models.LocationIntelligence.UserLocationPreferences? userPreferences)
    {
        if (userPreferences == null) return 50m; // Neutral

        decimal score = 50m; // Start neutral

        // Check preferred states/regions
        var preferredStates = ParseJsonArray(userPreferences.PreferredStates);
        if (preferredStates.Any() && !string.IsNullOrEmpty(boat.State))
        {
            if (preferredStates.Contains(boat.State, StringComparer.OrdinalIgnoreCase))
            {
                score += 25m;
            }
        }

        var avoidedStates = ParseJsonArray(userPreferences.AvoidStates);
        if (avoidedStates.Any() && !string.IsNullOrEmpty(boat.State))
        {
            if (avoidedStates.Contains(boat.State, StringComparer.OrdinalIgnoreCase))
            {
                score -= 40m;
            }
        }

        // Coastal preference
        if (userPreferences.PreferCoastal && IsCoastalState(boat.State))
        {
            score += 10m;
        }

        // Marina preference
        if (userPreferences.PreferMajorMarinas && boat.Marina != null)
        {
            score += 15m;
        }

        return Math.Clamp(score, 0, 100);
    }

    private static decimal CalculateCompetitionScore(GeographicMarketIntelligenceDto? geoIntel)
    {
        if (geoIntel == null) return 50m;

        return geoIntel.ActiveListingsCount switch
        {
            <= 20 => 100m,
            <= 50 => 75m,
            <= 100 => 50m,
            _ => 25m
        };
    }

    private static decimal CalculateEconomicScore(GeographicMarketIntelligenceDto? geoIntel)
    {
        if (geoIntel == null) return 50m;

        var stabilityComponent = geoIntel.EconomicStability * 0.60m;
        var weatherComponent = Math.Clamp(100m - geoIntel.WeatherRiskScore, 0, 100) * 0.40m;

        return Math.Clamp(stabilityComponent + weatherComponent, 0, 100);
    }

    private static decimal CalculateMarinaScore(Marina marina)
    {
        decimal score = 50m; // Base score

        if (marina.HasFuel) score += 10m;
        if (marina.HasElectricity) score += 8m;
        if (marina.HasWater) score += 7m;
        if (marina.HasWifi) score += 5m;
        if (marina.HasShower) score += 5m;
        if (marina.HasLaundry) score += 5m;
        if (marina.HasPumpOut) score += 10m;

        return Math.Clamp(score, 0, 100);
    }

    private static GeographicMarketIntelligenceDto EstimateGeographicMarketIntelligence(string? city, string? state)
    {
        return new GeographicMarketIntelligenceDto
        {
            Id = 0,
            City = city,
            State = state,
            UserDemandScore = 50m,
            InventoryTurnover = 5m,
            SeasonalDemandVariance = 30m,
            AverageDaysOnMarket = 90m,
            PriceAppreciationRate = 2m,
            NegotiationStrength = 50m,
            AverageTransportCost = 500m,
            FlightAccessibility = 50m,
            WeatherRiskScore = 30m,
            EconomicStability = 60m,
            MedianPrice = 100000m,
            AveragePrice = 120000m,
            ActiveListingsCount = 50,
            SoldListingsLast6Months = 25,
            MarketVelocity = 4m,
            AnalysisDate = DateTime.UtcNow
        };
    }

    private static void GenerateLocationInsights(
        LocationScoreDto result,
        BoatListing boat,
        GeographicMarketIntelligenceDto? geoIntel,
        Models.LocationIntelligence.UserLocationPreferences? userPreferences)
    {
        // Overall explanation
        result.Explanation = result.OverallScore switch
        {
            >= 80 => $"Excellent location for this boat listing. The {boat.Location} area offers strong market conditions and accessibility.",
            >= 60 => $"Good location for this boat listing. The {boat.Location} area has favorable characteristics with some considerations.",
            >= 40 => $"Average location for this boat listing. The {boat.Location} area has mixed advantages and challenges.",
            _ => $"Challenging location for this boat listing. The {boat.Location} area presents several considerations."
        };

        // Positives
        if (result.DemandScore >= 70) result.Positives.Add("Strong local demand for boats");
        if (result.AccessibilityScore >= 70) result.Positives.Add("Highly accessible location");
        if (result.MarketConditionsScore >= 70) result.Positives.Add("Favorable market conditions");
        if (result.TravelCostScore >= 70) result.Positives.Add("Reasonable travel costs");
        if (boat.Marina != null) result.Positives.Add($"Located at {boat.Marina.Name} marina");

        // Considerations
        if (result.DemandScore < 50) result.Considerations.Add("Lower local demand");
        if (result.AccessibilityScore < 50) result.Considerations.Add("Limited accessibility");
        if (result.CompetitionScore < 50) result.Considerations.Add("High competition in area");
        if (geoIntel?.SeasonalDemandVariance > 50) result.Considerations.Add("Significant seasonal demand variation");

        // Challenges
        if (result.TravelCostScore < 40) result.Challenges.Add("High travel costs for inspection");
        if (result.EconomicScore < 50) result.Challenges.Add("Economic or weather risk factors");
        if (geoIntel?.AverageDaysOnMarket > 120) result.Challenges.Add("Boats sell slowly in this area");

        // Recommendations
        if (result.OverallScore >= 70)
        {
            result.Recommendations.Add("This location is advantageous - consider proceeding with inspection");
        }
        else if (result.OverallScore >= 50)
        {
            result.Recommendations.Add("Weigh location factors against boat quality and price");
        }
        else
        {
            result.Recommendations.Add("Factor in location challenges when negotiating price");
        }

        if (result.TravelAnalysis?.LogisticsNotes?.Any(n => n.Contains("exceeds budget")) == true)
        {
            result.Recommendations.Add("Consider virtual inspection or increase travel budget");
        }

        if (geoIntel?.NegotiationStrength > 60)
        {
            result.Recommendations.Add("Buyers have negotiation leverage in this market");
        }

        // Qualitative summary labels for the UI, derived from the real component
        // scores so every "Market Activity / Competition / Accessibility" chip
        // shows a consistent label instead of the empty/fabricated value the SPA
        // used to read.
        result.MarketActivity = result.DemandScore switch
        {
            >= 70 => "High",
            >= 40 => "Moderate",
            _ => "Low"
        };
        // CompetitionScore is inverted: a high score means FEW competing listings.
        result.CompetitionLevel = result.CompetitionScore switch
        {
            >= 70 => "Low",
            >= 40 => "Moderate",
            _ => "High"
        };
        result.AccessibilityLevel = result.AccessibilityScore switch
        {
            >= 75 => "Excellent",
            >= 55 => "Good",
            >= 35 => "Moderate",
            _ => "Limited"
        };

        // Primary factors: the strongest score drivers (top scoring components).
        result.PrimaryFactors = result.ScoreBreakdown
            .Where(kvp => kvp.Value >= 60m)
            .OrderByDescending(kvp => kvp.Value)
            .Take(3)
            .Select(kvp => ScoreDriverLabel(kvp.Key))
            .ToList();

        // Demand + economic factors sourced from the real market intelligence.
        if (geoIntel != null)
        {
            if (geoIntel.UserDemandScore >= 60) result.DemandFactors.Add("Strong buyer interest");
            if (geoIntel.InventoryTurnover >= 6) result.DemandFactors.Add("Fast inventory turnover");
            else if (geoIntel.InventoryTurnover is > 0 and < 3) result.DemandFactors.Add("Slow inventory turnover");
            if (geoIntel.AverageDaysOnMarket is > 0 and <= 60) result.DemandFactors.Add("Boats sell quickly here");
            else if (geoIntel.AverageDaysOnMarket > 120) result.DemandFactors.Add("Extended time on market");
            if (geoIntel.SeasonalDemandVariance > 50) result.DemandFactors.Add("Highly seasonal demand");

            if (geoIntel.EconomicStability >= 65) result.EconomicFactors.Add("Stable local economy");
            else if (geoIntel.EconomicStability is > 0 and < 40) result.EconomicFactors.Add("Economic volatility");
            if (geoIntel.WeatherRiskScore is > 0 and <= 30) result.EconomicFactors.Add("Low weather risk");
            else if (geoIntel.WeatherRiskScore > 60) result.EconomicFactors.Add("Elevated weather risk");
            if (geoIntel.PriceAppreciationRate >= 3) result.EconomicFactors.Add($"Appreciating values (+{geoIntel.PriceAppreciationRate:0.#}%/yr)");
        }

        // Driving time from the user's home, when a travel analysis was computed.
        var driveHours = result.TravelAnalysis?.DrivingOption?.EstimatedTimeHours;
        result.TravelTime = driveHours is > 0 ? FormatTravelHours(driveHours.Value) : "";
    }

    private static string FormatTravelHours(double hours)
    {
        if (hours < 1) return $"{(int)Math.Round(hours * 60)}m";
        var h = (int)hours;
        var m = (int)Math.Round((hours - h) * 60);
        return m > 0 ? $"{h}h {m}m" : $"{h}h";
    }

    /// <summary>Friendly label for a ScoreBreakdown component key.</summary>
    private static string ScoreDriverLabel(string key) => key switch
    {
        "Demand" => "Strong local demand",
        "Accessibility" => "Easy to reach",
        "Market Conditions" => "Favorable market conditions",
        "Travel Cost" => "Affordable to inspect",
        "User Preference" => "Matches your preferences",
        "Competition" => "Limited competition",
        "Economic" => "Healthy local economy",
        _ => key
    };

    private static List<string> ParseJsonArray(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static bool IsCoastalState(string? state)
    {
        if (string.IsNullOrEmpty(state)) return false;

        var coastalStates = new[]
        {
            "AL", "AK", "CA", "CT", "DE", "FL", "GA", "HI", "LA", "ME", "MD", "MA",
            "MS", "NH", "NJ", "NY", "NC", "OR", "RI", "SC", "TX", "VA", "WA",
            "Alabama", "Alaska", "California", "Connecticut", "Delaware", "Florida",
            "Georgia", "Hawaii", "Louisiana", "Maine", "Maryland", "Massachusetts",
            "Mississippi", "New Hampshire", "New Jersey", "New York", "North Carolina",
            "Oregon", "Rhode Island", "South Carolina", "Texas", "Virginia", "Washington"
        };

        return coastalStates.Contains(state, StringComparer.OrdinalIgnoreCase);
    }
}
