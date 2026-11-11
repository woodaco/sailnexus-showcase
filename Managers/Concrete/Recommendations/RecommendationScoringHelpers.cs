// Personalization & match scoring helpers extracted from
// RecommendationManager.Scoring.cs as part of T-0688. Internal scoped
// service that owns explicit-preference matching, value scoring (against
// pre-fetched market price data), match-reason generation,
// personalization-score aggregation, and past-boat affinity analysis.
// Used by IPersonalizedRecommendationManager.

using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.Analytics;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class RecommendationScoringHelpers
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<RecommendationScoringHelpers> _logger;

    public RecommendationScoringHelpers(
        SailboatNexusContext context,
        ILogger<RecommendationScoringHelpers> logger)
    {
        _context = context;
        _logger = logger;
    }

    public static decimal CalculateMatchScore(BoatListing boat, UserPreferences preferences, RecommendationRequest request)
    {
        var score = 100m;

        if (preferences.PreferredMinPrice.HasValue && boat.Price < preferences.PreferredMinPrice.Value)
            score -= 20;
        if (preferences.PreferredMaxPrice.HasValue && boat.Price > preferences.PreferredMaxPrice.Value)
            score -= 30;

        if (preferences.PreferredMinLength.HasValue && boat.LengthOverall < preferences.PreferredMinLength.Value)
            score -= 15;
        if (preferences.PreferredMaxLength.HasValue && boat.LengthOverall > preferences.PreferredMaxLength.Value)
            score -= 15;

        if (preferences.PreferredMakes.Any() && !preferences.PreferredMakes.Contains(boat.Make ?? ""))
            score -= 10;

        if (preferences.PreferredLocations.Any())
        {
            var locationMatch = preferences.PreferredLocations.Any(loc =>
                boat.Country?.Contains(loc, StringComparison.OrdinalIgnoreCase) == true ||
                boat.State?.Contains(loc, StringComparison.OrdinalIgnoreCase) == true);
            if (!locationMatch)
                score -= 25;
        }

        return Math.Max(0, score);
    }

    /// <summary>
    /// Calculates value score using pre-fetched market data to avoid concurrent DbContext access.
    /// </summary>
    public static decimal CalculateValueScore(BoatListing boat, List<MarketPriceData> marketData)
    {
        if (!boat.LengthOverall.HasValue || !boat.Year.HasValue)
            return 75;

        var similarPrices = marketData
            .Where(m => Math.Abs(m.LengthOverall - boat.LengthOverall.Value) <= 5 &&
                        Math.Abs(m.Year - boat.Year.Value) <= 3)
            .Select(m => m.Price)
            .ToList();

        if (!similarPrices.Any()) return 75;

        var avgPrice = similarPrices.Average();
        if (avgPrice <= 0) return 75;
        var priceRatio = boat.Price / avgPrice;

        if (priceRatio <= 0.85m) return 100;
        if (priceRatio <= 0.95m) return 85;
        if (priceRatio <= 1.05m) return 75;
        if (priceRatio <= 1.15m) return 60;
        return 40;
    }

    public static List<string> GenerateMatchReasons(BoatListing boat, UserPreferences preferences, RecommendationRequest request)
    {
        var reasons = new List<string>();

        if (preferences.PreferredMakes.Contains(boat.Make ?? ""))
            reasons.Add($"Matches your preferred make: {boat.Make}");

        if (boat.Price <= (preferences.PreferredMaxPrice ?? decimal.MaxValue) * 0.9m)
            reasons.Add("Priced below your budget");

        if (boat.LengthOverall >= (preferences.PreferredMinLength ?? 0) &&
            boat.LengthOverall <= (preferences.PreferredMaxLength ?? 999))
            reasons.Add("Perfect size for your needs");

        if ((boat.DealScore ?? 0) > 80)
            reasons.Add("Excellent deal score");

        return reasons;
    }

    public PersonalizationScore CalculatePersonalizationScore(UserPreferences preferences, List<UserInteraction> interactions)
    {
        try
        {
            var score = 0m;
            var dataPoints = 0;

            if (preferences != null)
            {
                if (preferences.PreferredMinPrice.HasValue || preferences.PreferredMaxPrice.HasValue)
                {
                    score += 10m;
                    dataPoints += 2;
                }

                if (preferences.PreferredMinLength.HasValue || preferences.PreferredMaxLength.HasValue)
                {
                    score += 8m;
                    dataPoints += 2;
                }

                if (preferences.PreferredMakes?.Any() == true)
                {
                    score += 6m + preferences.PreferredMakes.Count * 1m;
                    dataPoints += preferences.PreferredMakes.Count;
                }

                if (preferences.PreferredLocations?.Any() == true)
                {
                    score += 5m + preferences.PreferredLocations.Count * 0.5m;
                    dataPoints += preferences.PreferredLocations.Count;
                }

                if (preferences.ExperienceLevel > 0)
                {
                    score += 3m;
                    dataPoints += 1;
                }

                if (!string.IsNullOrEmpty(preferences.IntendedUse))
                {
                    score += 3m;
                    dataPoints += 1;
                }

                if (preferences.RiskTolerance > 0)
                {
                    score += 2m;
                    dataPoints += 1;
                }

                if (preferences.PreferredEquipment?.Any() == true)
                {
                    score += 3m + preferences.PreferredEquipment.Count * 0.5m;
                    dataPoints += preferences.PreferredEquipment.Count;
                }
            }

            if (interactions?.Any() == true)
            {
                var interactionTypes = interactions.GroupBy(i => i.InteractionType).ToList();

                var typeBonus = Math.Min(20m, interactionTypes.Count * 4m);
                score += typeBonus;
                dataPoints += interactionTypes.Count;

                var totalInteractions = interactions.Count;
                var volumeScore = totalInteractions switch
                {
                    >= 100 => 20m,
                    >= 50 => 15m,
                    >= 25 => 12m,
                    >= 10 => 8m,
                    >= 5 => 5m,
                    _ => 2m
                };
                score += volumeScore;
                dataPoints += Math.Min(20, totalInteractions);

                var recentInteractions = interactions.Count(i => (DateTime.UtcNow - i.InteractionDate).Days <= 30);
                var recencyScore = Math.Min(10m, recentInteractions * 1m);
                score += recencyScore;

                var deepEngagement = 0m;

                var detailViews = interactions.Count(i => i.InteractionType == "detailed_view");
                deepEngagement += Math.Min(3m, detailViews * 0.5m);

                var comparisons = interactions.Count(i => i.InteractionType == "compare");
                deepEngagement += Math.Min(3m, comparisons * 0.8m);

                var favorites = interactions.Count(i => i.InteractionType == "favorite");
                deepEngagement += Math.Min(2m, favorites * 1m);

                var contacts = interactions.Count(i => i.InteractionType == "contact_seller");
                deepEngagement += Math.Min(2m, contacts * 1.5m);

                score += deepEngagement;
            }

            var qualityMultiplier = 1.0m;

            if (dataPoints >= 50) qualityMultiplier = 1.2m;
            else if (dataPoints >= 25) qualityMultiplier = 1.1m;
            else if (dataPoints >= 10) qualityMultiplier = 1.0m;
            else if (dataPoints >= 5) qualityMultiplier = 0.9m;
            else qualityMultiplier = 0.8m;

            score *= qualityMultiplier;

            return new PersonalizationScore
            {
                Score = Math.Min(100m, Math.Max(0m, score)),
                DataPoints = dataPoints,
                HasExplicitPreferences = preferences != null,
                HasBehavioralData = interactions?.Any() == true,
                InteractionCount = interactions?.Count ?? 0,
                PreferenceCompleteness = preferences != null ? CalculatePreferenceCompleteness(preferences) : 0m
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating personalization score");
            return new PersonalizationScore { Score = 25m, DataPoints = 1 };
        }
    }

    public static decimal CalculatePreferenceCompleteness(UserPreferences preferences)
    {
        var completeness = 0m;
        var maxFields = 8m;

        if (preferences.PreferredMinPrice.HasValue || preferences.PreferredMaxPrice.HasValue) completeness += 1m;
        if (preferences.PreferredMinLength.HasValue || preferences.PreferredMaxLength.HasValue) completeness += 1m;
        if (preferences.PreferredMakes?.Any() == true) completeness += 1m;
        if (preferences.PreferredLocations?.Any() == true) completeness += 1m;
        if (preferences.ExperienceLevel > 0) completeness += 1m;
        if (!string.IsNullOrEmpty(preferences.IntendedUse)) completeness += 1m;
        if (preferences.RiskTolerance > 0) completeness += 1m;
        if (preferences.PreferredEquipment?.Any() == true) completeness += 1m;

        return completeness / maxFields * 100m;
    }

    public decimal CalculateUserBehaviorScore(
        BoatListing boat,
        List<UserInteraction> interactions,
        RecommendationBehaviorHelpers behavior)
    {
        if (interactions is null || !interactions.Any()) return 50m;

        try
        {
            var score = 0m;

            var recentInteractions = interactions.Where(i => (DateTime.UtcNow - i.InteractionDate).Days <= 30).ToList();
            var recencyScore = Math.Min(25m, recentInteractions.Count * 2.5m);
            score += recencyScore;

            var affinityScore = AnalyzePastBoatAffinity(boat, interactions);
            score += affinityScore;

            var engagementScore = behavior.AnalyzeEngagementDepth(boat, interactions);
            score += engagementScore;

            var timingScore = behavior.AnalyzeUserTimingPatterns(boat, interactions);
            score += timingScore;

            return Math.Min(100m, Math.Max(0m, score));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating user behavior score for boat {BoatId}", boat.Id);
            return 50m;
        }
    }

    public decimal AnalyzePastBoatAffinity(BoatListing boat, List<UserInteraction> interactions)
    {
        var score = 0m;

        try
        {
            var pastBoatIds = interactions.Select(i => i.BoatId).Distinct().ToList();
            var pastBoats = _context.BoatListings
                .Where(bl => pastBoatIds.Contains(bl.Id))
                .ToList();

            if (!pastBoats.Any()) return 15m;

            if (boat.LengthOverall.HasValue)
            {
                var pastLengths = pastBoats.Where(pb => pb.LengthOverall.HasValue).Select(pb => pb.LengthOverall!.Value);
                if (pastLengths.Any())
                {
                    var avgPastLength = pastLengths.Average();
                    var lengthDiff = Math.Abs(boat.LengthOverall.Value - avgPastLength);

                    if (lengthDiff <= 5) score += 10m;
                    else if (lengthDiff <= 10) score += 7m;
                    else if (lengthDiff <= 15) score += 4m;
                    else score += 1m;
                }
            }

            var pastPrices = pastBoats.Select(pb => pb.Price);
            if (pastPrices.Any())
            {
                var avgPastPrice = pastPrices.Average();
                if (avgPastPrice > 0)
                {
                    var priceRatio = boat.Price / avgPastPrice;

                    if (priceRatio >= 0.8m && priceRatio <= 1.2m) score += 8m;
                    else if (priceRatio >= 0.6m && priceRatio <= 1.4m) score += 5m;
                    else if (priceRatio >= 0.4m && priceRatio <= 1.6m) score += 3m;
                    else score += 1m;
                }
            }

            var pastMakes = pastBoats.Where(pb => !string.IsNullOrEmpty(pb.Make))
                                   .GroupBy(pb => pb.Make)
                                   .OrderByDescending(g => g.Count())
                                   .ToList();

            if (pastMakes.Any() && !string.IsNullOrEmpty(boat.Make))
            {
                var topMake = pastMakes.First().Key;
                if (boat.Make.Equals(topMake, StringComparison.OrdinalIgnoreCase))
                {
                    var makeFrequency = pastMakes.First().Count() / (double)pastBoats.Count;
                    score += 7m * (decimal)makeFrequency;
                }
                else if (pastMakes.Any(pm => pm.Key!.Equals(boat.Make, StringComparison.OrdinalIgnoreCase)))
                {
                    score += 3m;
                }
                else
                {
                    score += 1m;
                }
            }

            if (boat.Year.HasValue)
            {
                var pastYears = pastBoats.Where(pb => pb.Year.HasValue).Select(pb => pb.Year!.Value);
                if (pastYears.Any())
                {
                    var avgPastYear = pastYears.Average();
                    var yearDiff = Math.Abs(boat.Year.Value - avgPastYear);

                    if (yearDiff <= 3) score += 5m;
                    else if (yearDiff <= 7) score += 3m;
                    else if (yearDiff <= 15) score += 2m;
                    else score += 1m;
                }
            }

            var pastLocations = pastBoats.Where(pb => !string.IsNullOrEmpty(pb.State))
                                       .GroupBy(pb => pb.State)
                                       .OrderByDescending(g => g.Count())
                                       .ToList();

            if (pastLocations.Any() && !string.IsNullOrEmpty(boat.State))
            {
                if (pastLocations.First().Key!.Equals(boat.State, StringComparison.OrdinalIgnoreCase))
                {
                    score += 5m;
                }
                else if (pastLocations.Any(pl => pl.Key!.Equals(boat.State, StringComparison.OrdinalIgnoreCase)))
                {
                    score += 3m;
                }
                else
                {
                    score += 1m;
                }
            }

            return Math.Min(35m, score);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing past boat affinity");
            return 15m;
        }
    }
}

/// <summary>
/// Helper class for pre-fetched market price data used by the value scorer.
/// </summary>
public sealed class MarketPriceData
{
    public decimal LengthOverall { get; set; }
    public int Year { get; set; }
    public decimal Price { get; set; }
}
