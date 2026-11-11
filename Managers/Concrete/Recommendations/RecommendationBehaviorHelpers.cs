// Behavior & confidence helpers extracted from
// RecommendationManager.Behavior.cs as part of T-0688. Internal scoped
// service that owns engagement-depth analysis, timing patterns, revealed
// preferences, batched collaborative filtering, and recommendation
// confidence scoring. Used by IPersonalizedRecommendationManager.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Analytics;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Services;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class RecommendationBehaviorHelpers
{
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly ILogger<RecommendationBehaviorHelpers> _logger;

    public RecommendationBehaviorHelpers(
        SailboatNexusContext context,
        IUserService userService,
        ILogger<RecommendationBehaviorHelpers> logger)
    {
        _context = context;
        _userService = userService;
        _logger = logger;
    }

    private static Dictionary<string, object> GetPropsDict(UserInteraction i)
    {
        if (string.IsNullOrEmpty(i.Properties)) return new Dictionary<string, object>();
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, object>>(i.Properties)
                ?? new Dictionary<string, object>();
        }
        catch
        {
            return new Dictionary<string, object>();
        }
    }

    public decimal AnalyzeEngagementDepth(BoatListing boat, List<UserInteraction> interactions)
    {
        var score = 0m;

        try
        {
            var similarBoatInteractions = interactions.Where(i =>
                {
                    if (string.IsNullOrEmpty(i.Properties))
                        return false;

                    var isSimilar = false;

                    if (GetPropsDict(i).TryGetValue("boat_price", out var priceObj) &&
                        decimal.TryParse(priceObj?.ToString(), out var interactionPrice))
                    {
                        var priceDiff = Math.Abs(interactionPrice - boat.Price) / Math.Max(boat.Price, 1m);
                        if (priceDiff <= 0.3m) isSimilar = true;
                    }

                    if (GetPropsDict(i).TryGetValue("boat_length", out var lengthObj) &&
                        decimal.TryParse(lengthObj?.ToString(), out var interactionLength) &&
                        boat.LengthOverall.HasValue)
                    {
                        var lengthDiff = Math.Abs(interactionLength - boat.LengthOverall.Value);
                        if (lengthDiff <= 5m) isSimilar = true;
                    }

                    if (GetPropsDict(i).TryGetValue("boat_make", out var makeObj))
                    {
                        var interactionMake = makeObj?.ToString() ?? "";
                        if (!string.IsNullOrEmpty(interactionMake) &&
                            interactionMake.Equals(boat.Make, StringComparison.OrdinalIgnoreCase))
                        {
                            isSimilar = true;
                        }
                    }

                    if (GetPropsDict(i).TryGetValue("boat_type", out var typeObj))
                    {
                        var interactionType = typeObj?.ToString() ?? "";
                        if (!string.IsNullOrEmpty(interactionType) &&
                            interactionType.Equals(boat.BoatType, StringComparison.OrdinalIgnoreCase))
                        {
                            isSimilar = true;
                        }
                    }

                    return isSimilar;
                }).ToList();

            if (similarBoatInteractions.Any())
            {
                score += Math.Min(5m, similarBoatInteractions.Count * 0.5m);
            }

            var detailViews = interactions.Count(i => i.InteractionType == "detailed_view");
            score += Math.Min(8m, detailViews * 0.8m);

            var comparisons = interactions.Count(i => i.InteractionType == "compare");
            if (comparisons > 0)
            {
                score += Math.Min(7m, comparisons * 1.5m);
            }

            var favorites = interactions.Count(i => i.InteractionType == "favorite");
            score += Math.Min(5m, favorites * 1.2m);

            var contacts = interactions.Count(i => i.InteractionType == "contact_seller");
            score += Math.Min(5m, contacts * 2.5m);

            return Math.Min(25m, score);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing engagement depth");
            return 10m;
        }
    }

    public decimal AnalyzeUserTimingPatterns(BoatListing boat, List<UserInteraction> interactions)
    {
        var score = 0m;

        try
        {
            var recentActivity = interactions.Count(i => (DateTime.UtcNow - i.InteractionDate).Days <= 7);
            score += Math.Min(8m, recentActivity * 1.5m);

            var sessionGroups = GroupInteractionsBySessions(interactions);
            var avgSessionLength = sessionGroups.Any() ? sessionGroups.Average(g => g.Count()) : 0;

            if (avgSessionLength >= 5) score += 4m;
            else if (avgSessionLength >= 3) score += 3m;
            else if (avgSessionLength >= 2) score += 2m;
            else score += 1m;

            var daySpread = interactions.Any() ?
                (interactions.Max(i => i.InteractionDate) - interactions.Min(i => i.InteractionDate)).Days : 0;

            if (daySpread >= 30) score += 3m;
            else if (daySpread >= 14) score += 2m;
            else if (daySpread >= 7) score += 1m;

            return Math.Min(15m, score);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing user timing patterns");
            return 5m;
        }
    }

    public List<List<UserInteraction>> GroupInteractionsBySessions(List<UserInteraction> interactions)
    {
        var sessions = new List<List<UserInteraction>>();
        var sortedInteractions = interactions.OrderBy(i => i.InteractionDate).ToList();

        var currentSession = new List<UserInteraction>();
        DateTime? lastInteractionTime = null;

        foreach (var interaction in sortedInteractions)
        {
            if (lastInteractionTime.HasValue &&
                (interaction.InteractionDate - lastInteractionTime.Value).TotalHours > 2)
            {
                if (currentSession.Any())
                {
                    sessions.Add(currentSession);
                    currentSession = new List<UserInteraction>();
                }
            }

            currentSession.Add(interaction);
            lastInteractionTime = interaction.InteractionDate;
        }

        if (currentSession.Any())
        {
            sessions.Add(currentSession);
        }

        return sessions;
    }

    public decimal CalculateRevealedPreferenceScore(BoatListing boat, List<UserInteraction> interactions)
    {
        if (interactions is null || !interactions.Any()) return 50m;

        try
        {
            var score = 0m;

            score += AnalyzeRevealedPricePreferences(boat, interactions);
            score += AnalyzeRevealedFeaturePreferences(boat, interactions);
            score += AnalyzeRevealedLocationPreferences(boat, interactions);
            score += AnalyzeRevealedConditionPreferences(boat, interactions);
            score += AnalyzePurchaseIntentSignals(boat, interactions);

            return Math.Min(100m, Math.Max(0m, score));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating revealed preference score for boat {BoatId}", boat.Id);
            return 50m;
        }
    }

    public decimal AnalyzeRevealedPricePreferences(BoatListing boat, List<UserInteraction> interactions)
    {
        try
        {
            var interactedBoatIds = interactions.Select(i => i.BoatId).Distinct().ToList();
            var interactedBoats = _context.BoatListings
                .Where(bl => interactedBoatIds.Contains(bl.Id))
                .Select(bl => new { bl.Id, bl.Price })
                .ToList();

            if (!interactedBoats.Any()) return 15m;

            var weightedPrices = new List<(decimal price, decimal weight)>();

            foreach (var pastBoat in interactedBoats)
            {
                var boatInteractions = interactions.Where(i => i.BoatId == pastBoat.Id).ToList();
                var weight = CalculateInteractionWeight(boatInteractions);
                weightedPrices.Add((pastBoat.Price, weight));
            }

            if (!weightedPrices.Any()) return 15m;

            var totalWeight = weightedPrices.Sum(wp => wp.weight);
            var weightedAvgPrice = weightedPrices.Sum(wp => wp.price * wp.weight) / totalWeight;

            var priceRatio = boat.Price / weightedAvgPrice;

            return priceRatio switch
            {
                >= 0.85m and <= 1.15m => 30m,
                >= 0.70m and <= 1.30m => 25m,
                >= 0.55m and <= 1.45m => 20m,
                >= 0.40m and <= 1.60m => 15m,
                >= 0.25m and <= 1.75m => 10m,
                _ => 5m
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing revealed price preferences");
            return 15m;
        }
    }

    public decimal CalculateInteractionWeight(List<UserInteraction> boatInteractions)
    {
        var weight = 0m;

        foreach (var interaction in boatInteractions)
        {
            weight += interaction.InteractionType switch
            {
                "contact_seller" => 5.0m,
                "favorite" => 3.0m,
                "compare" => 2.5m,
                "detailed_view" => 2.0m,
                "view" => 1.0m,
                "search_filter" => 0.5m,
                _ => 0.5m
            };
        }

        var avgRecency = boatInteractions.Average(i => (DateTime.UtcNow - i.InteractionDate).Days);
        var recencyMultiplier = avgRecency switch
        {
            <= 7 => 1.2m,
            <= 30 => 1.0m,
            <= 90 => 0.8m,
            <= 180 => 0.6m,
            _ => 0.4m
        };

        return weight * recencyMultiplier;
    }

    public decimal AnalyzeRevealedFeaturePreferences(BoatListing boat, List<UserInteraction> interactions) => 15m;

    public decimal AnalyzeRevealedLocationPreferences(BoatListing boat, List<UserInteraction> interactions) => 12m;

    public decimal AnalyzeRevealedConditionPreferences(BoatListing boat, List<UserInteraction> interactions) => 10m;

    public decimal AnalyzePurchaseIntentSignals(BoatListing boat, List<UserInteraction> interactions)
    {
        var score = 0m;

        var recentContacts = interactions.Count(i =>
            i.InteractionType == "contact_seller" &&
            (DateTime.UtcNow - i.InteractionDate).Days <= 30);
        score += Math.Min(5m, recentContacts * 2.5m);

        var recentFavorites = interactions.Count(i =>
            i.InteractionType == "favorite" &&
            (DateTime.UtcNow - i.InteractionDate).Days <= 14);
        score += Math.Min(3m, recentFavorites * 1.5m);

        var recentComparisons = interactions.Count(i =>
            i.InteractionType == "compare" &&
            (DateTime.UtcNow - i.InteractionDate).Days <= 7);
        score += Math.Min(2m, recentComparisons * 1m);

        return Math.Min(10m, score);
    }

    /// <summary>
    /// Batched collaborative-filtering scorer. Computes a similarity score per
    /// candidate boat using exactly two DB round-trips instead of two per boat,
    /// which is the dominant cost when /api/recommendations/personalized scores
    /// a full grid. Returns a map keyed by boat id; missing keys default to the
    /// "no similar users" neutral score (50) at the call site.
    /// </summary>
    public async Task<Dictionary<int, decimal>> CalculateUserSimilarityScoresAsync(
        IReadOnlyCollection<BoatListing> boats,
        List<UserInteraction> currentUserInteractions,
        string aspNetUserId,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<int, decimal>(boats.Count);
        if (boats.Count == 0) return result;

        try
        {
            var currentUserId = await _userService.GetUserIdAsync(aspNetUserId);
            var positiveInteractionTypes = new[] { "favorite", "contact_seller", "contact_broker", "save", "compare" };
            var boatIds = boats.Select(b => b.Id).ToHashSet();

            var likesOnCandidates = await _context.UserInteractions
                .Where(ui => ui.BoatListingId.HasValue && boatIds.Contains(ui.BoatListingId.Value))
                .Where(ui => positiveInteractionTypes.Contains(ui.InteractionType))
                .Where(ui => ui.UserId != currentUserId)
                .Select(ui => new { OtherUserId = ui.UserId, BoatId = ui.BoatListingId!.Value })
                .Distinct()
                .ToListAsync(cancellationToken);

            var likersByBoat = likesOnCandidates
                .GroupBy(x => x.BoatId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.OtherUserId).Distinct().ToHashSet());

            var allLikerUserIds = likesOnCandidates
                .Select(x => x.OtherUserId)
                .Distinct()
                .ToList();

            var currentUserBoatIds = currentUserInteractions
                .Where(ui => positiveInteractionTypes.Contains(ui.InteractionType))
                .Where(ui => ui.BoatId.HasValue)
                .Select(ui => ui.BoatId!.Value)
                .Distinct()
                .ToHashSet();

            Dictionary<int, int> sharedCountByLiker = new();
            if (allLikerUserIds.Count > 0 && currentUserBoatIds.Count > 0)
            {
                var rows = await _context.UserInteractions
                    .Where(ui => allLikerUserIds.Contains(ui.UserId))
                    .Where(ui => ui.BoatListingId.HasValue && currentUserBoatIds.Contains(ui.BoatListingId.Value))
                    .Where(ui => positiveInteractionTypes.Contains(ui.InteractionType))
                    .Select(ui => new { ui.UserId, BoatId = ui.BoatListingId!.Value })
                    .Distinct()
                    .ToListAsync(cancellationToken);

                sharedCountByLiker = rows
                    .GroupBy(r => r.UserId)
                    .ToDictionary(g => g.Key, g => g.Select(r => r.BoatId).Distinct().Count());
            }

            foreach (var boat in boats)
            {
                if (!likersByBoat.TryGetValue(boat.Id, out var likers) || likers.Count == 0)
                {
                    result[boat.Id] = 50m;
                    continue;
                }

                if (currentUserBoatIds.Count == 0)
                {
                    result[boat.Id] = 50m;
                    continue;
                }

                var counts = likers
                    .Select(uid => sharedCountByLiker.TryGetValue(uid, out var c) ? c : 0)
                    .Where(c => c > 0)
                    .ToList();

                if (counts.Count == 0)
                {
                    result[boat.Id] = 55m;
                    continue;
                }

                var maxShared = counts.Max();
                var avgShared = (decimal)counts.Average();
                var similarUserCount = counts.Count;

                var score = 50m;
                score += Math.Min(20m, avgShared * 8m);
                score += Math.Min(15m, similarUserCount * 3m);
                score += Math.Min(15m, maxShared * 5m);
                result[boat.Id] = Math.Min(100m, score);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating batch user similarity scores; falling back to neutral 50 for {Count} boats", boats.Count);
            foreach (var boat in boats)
            {
                if (!result.ContainsKey(boat.Id)) result[boat.Id] = 50m;
            }
        }

        return result;
    }

    /// <summary>
    /// Calculates a dynamic confidence score for a recommendation based on multiple factors.
    /// </summary>
    public decimal CalculateRecommendationConfidence(
        BoatListing boat,
        UserPreferences userPreferences,
        List<UserInteraction> interactions,
        decimal matchScore,
        decimal behaviorScore,
        decimal similarityScore)
    {
        try
        {
            var confidence = 0.0m;
            var totalWeight = 0.0m;

            var dataQualityFactor = CalculateDataQualityFactor(interactions);
            confidence += dataQualityFactor * 0.30m;
            totalWeight += 0.30m;

            var relevanceFactor = CalculatePreferenceRelevanceFactor(boat, userPreferences, matchScore);
            confidence += relevanceFactor * 0.25m;
            totalWeight += 0.25m;

            var behaviorConfidence = Math.Min(1.0m, behaviorScore / 100m);
            confidence += behaviorConfidence * 0.20m;
            totalWeight += 0.20m;

            var marketDataFactor = CalculateMarketDataCompleteness(boat);
            confidence += marketDataFactor * 0.15m;
            totalWeight += 0.15m;

            var similarityConfidence = Math.Min(1.0m, similarityScore / 100m);
            confidence += similarityConfidence * 0.10m;
            totalWeight += 0.10m;

            var finalConfidence = totalWeight > 0 ? confidence / totalWeight : 0.3m;
            return Math.Max(0.0m, Math.Min(1.0m, finalConfidence));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating recommendation confidence for boat {BoatId}", boat.Id);
            return 0.4m;
        }
    }

    public decimal CalculateDataQualityFactor(List<UserInteraction> interactions)
    {
        if (interactions == null || !interactions.Any())
            return 0.2m;

        var interactionCount = interactions.Count;
        var uniqueInteractionTypes = interactions.Select(i => i.InteractionType).Distinct().Count();
        var recentInteractions = interactions.Count(i => (DateTime.UtcNow - i.InteractionDate).Days <= 30);

        var quantityFactor = Math.Min(1.0m, interactionCount / 50.0m);
        var diversityFactor = Math.Min(1.0m, uniqueInteractionTypes / 5.0m);
        var recencyFactor = Math.Min(1.0m, recentInteractions / 20.0m);

        return quantityFactor * 0.4m + diversityFactor * 0.3m + recencyFactor * 0.3m;
    }

    public decimal CalculatePreferenceRelevanceFactor(BoatListing boat, UserPreferences prefs, decimal matchScore)
    {
        var relevanceScore = 0.0m;
        var factorCount = 0;

        if (prefs.PreferredMinPrice.HasValue || prefs.PreferredMaxPrice.HasValue)
        {
            factorCount++;
            var priceMatch = (prefs.PreferredMinPrice ?? 0) <= boat.Price &&
                             boat.Price <= (prefs.PreferredMaxPrice ?? decimal.MaxValue);
            relevanceScore += priceMatch ? 1.0m : 0.3m;
        }

        if (prefs.PreferredMinLength.HasValue || prefs.PreferredMaxLength.HasValue)
        {
            factorCount++;
            var lengthMatch = boat.LengthOverall.HasValue &&
                (prefs.PreferredMinLength ?? 0) <= boat.LengthOverall.Value &&
                boat.LengthOverall.Value <= (prefs.PreferredMaxLength ?? decimal.MaxValue);
            relevanceScore += lengthMatch ? 1.0m : 0.3m;
        }

        if (prefs.PreferredMakes.Any())
        {
            factorCount++;
            var makeMatch = prefs.PreferredMakes.Any(m =>
                (boat.Make ?? "").Equals(m, StringComparison.OrdinalIgnoreCase));
            relevanceScore += makeMatch ? 1.0m : 0.4m;
        }

        if (prefs.PreferredBoatTypes.Any())
        {
            factorCount++;
            var typeMatch = prefs.PreferredBoatTypes.Any(t =>
                (boat.BoatType ?? "").Equals(t, StringComparison.OrdinalIgnoreCase));
            relevanceScore += typeMatch ? 1.0m : 0.4m;
        }

        if (factorCount == 0)
            return Math.Min(1.0m, matchScore / 100m) * 0.7m;

        return relevanceScore / factorCount;
    }

    public decimal CalculateMarketDataCompleteness(BoatListing boat)
    {
        var completenessScore = 0.0m;
        var factorCount = 7;

        if (boat.Price > 0) completenessScore += 1.0m;
        if (boat.LengthOverall.HasValue && boat.LengthOverall > 0) completenessScore += 1.0m;
        if (boat.Year.HasValue && boat.Year > 1900) completenessScore += 1.0m;
        if (!string.IsNullOrEmpty(boat.Make)) completenessScore += 1.0m;
        if (!string.IsNullOrEmpty(boat.Model)) completenessScore += 1.0m;
        if (!string.IsNullOrEmpty(boat.Condition)) completenessScore += 1.0m;
        if (boat.DealScore.HasValue) completenessScore += 1.0m;

        return completenessScore / factorCount;
    }
}
