using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;

namespace SailNexus.Engines.Concrete;

/// <summary>
/// Pure recommendation engine - NO repositories, NO DbContext, NO external services.
/// All data is passed in as parameters; this engine only contains business logic.
/// </summary>
public class RecommendationEngine : IRecommendationEngine
{
    // Result limits
    private const int DefaultMaxRecommendations = 10;
    private const int DefaultMaxSimilarResults = 5;

    // Recommendation filtering thresholds
    private const decimal BluewaterMinOverallScore = 7m;

    // Favorite boost weights (additive to score)
    private const decimal FavoriteMakeBoost = 20m;
    private const decimal FavoriteModelBoost = 10m;

    // Recommendation score normalization
    private const decimal MaxComponentScore = 100m;
    private const decimal CenteredPositionTarget = 0.5m;
    private const decimal CenteredPenaltyMultiplier = 200m;
    private const decimal MakeMatchScore = 100m;
    private const decimal BluewaterFeatureScoreMultiplier = 10m;

    // Similar-boat candidate pre-filter tolerances
    private const decimal SimilarPriceTolerance = 0.3m;   // 30%
    private const decimal SimilarLengthTolerance = 0.2m;  // 20%

    // Similarity score weights (sum to 100)
    private const decimal MakeExactMatchWeight = 40m;
    private const decimal MakePartialMatchWeight = 20m;
    private const decimal ModelExactMatchWeight = 20m;
    private const decimal ModelPartialMatchWeight = 10m;
    private const decimal LengthSimilarityWeight = 20m;
    private const decimal PriceSimilarityWeight = 15m;
    private const decimal YearSimilarityWeight = 5m;
    private const decimal YearSimilarityRangeYears = 20m;
    private const decimal SimilarityScoreCeiling = 100m;

    private readonly IDealAnalysisEngine _dealAnalysisEngine;
    private readonly ILogger<RecommendationEngine> _logger;

    public RecommendationEngine(
        IDealAnalysisEngine dealAnalysisEngine,
        ILogger<RecommendationEngine> logger)
    {
        _dealAnalysisEngine = dealAnalysisEngine;
        _logger = logger;
    }

    public List<BoatListing> FilterAndScoreBoats(
        List<BoatListing> boats,
        RecommendationRequest request,
        UserPreferences userPreferences)
    {
        _logger.LogInformation("Filtering and scoring {Count} boats based on user preferences", boats.Count);

        var filteredBoats = boats.AsEnumerable();

        // Apply user preferences filters
        if (userPreferences.PreferredMinPrice.HasValue && userPreferences.PreferredMaxPrice.HasValue)
        {
            filteredBoats = filteredBoats.Where(bl =>
                bl.Price >= userPreferences.PreferredMinPrice.Value &&
                bl.Price <= userPreferences.PreferredMaxPrice.Value);
        }

        if (userPreferences.PreferredMinLength.HasValue && userPreferences.PreferredMaxLength.HasValue)
        {
            filteredBoats = filteredBoats.Where(bl =>
                bl.LengthOverall >= userPreferences.PreferredMinLength.Value &&
                bl.LengthOverall <= userPreferences.PreferredMaxLength.Value);
        }

        if (userPreferences.PreferredMakes is { Count: > 0 })
        {
            filteredBoats = filteredBoats.Where(bl =>
                userPreferences.PreferredMakes.Contains(bl.EffectiveMake));
        }

        if (userPreferences.BluewaterCruising)
        {
            filteredBoats = filteredBoats.Where(bl =>
                bl.BlueWaterRating != null && bl.BlueWaterRating.OverallScore > BluewaterMinOverallScore);
        }

        // Score and sort the filtered boats
        var scoredBoats = filteredBoats
            .Select(bl => new
            {
                BoatListing = bl,
                Score = CalculateRecommendationScore(bl, userPreferences)
            })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.BoatListing.BlueWaterRating?.OverallScore ?? 0)
            .Take(request.MaxResults ?? DefaultMaxRecommendations)
            .Select(x => x.BoatListing)
            .ToList();

        _logger.LogInformation("Filtered to {Count} recommendations", scoredBoats.Count);
        return scoredBoats;
    }

    public List<BoatListing> GeneratePersonalizedRecommendations(
        List<BoatListing> candidateBoats,
        UserPreferences? userPreferences,
        List<UserFavorite> userFavorites,
        int maxResults = DefaultMaxRecommendations)
    {
        _logger.LogInformation("Generating personalized recommendations from {Count} candidates", candidateBoats.Count);

        var filteredBoats = candidateBoats.AsEnumerable();

        // Use favorites to boost scoring, not hard-filter (avoids echo chamber)
        var favoriteMakes = new HashSet<string>();
        var favoriteModels = new HashSet<string>();
        if (userFavorites.Count > 0)
        {
            favoriteMakes = userFavorites
                .Where(f => f.BoatListing != null && !string.IsNullOrEmpty(f.BoatListing!.Make))
                .Select(f => f.BoatListing!.Make!)
                .Distinct()
                .ToHashSet();

            favoriteModels = userFavorites
                .Where(f => f.BoatListing != null && !string.IsNullOrEmpty(f.BoatListing!.Model))
                .Select(f => f.BoatListing!.Model!)
                .Distinct()
                .ToHashSet();
        }

        // Apply user preferences if available
        if (userPreferences != null)
        {
            if (userPreferences.PreferredMinPrice.HasValue && userPreferences.PreferredMaxPrice.HasValue)
            {
                filteredBoats = filteredBoats.Where(bl =>
                    bl.Price >= userPreferences.PreferredMinPrice.Value &&
                    bl.Price <= userPreferences.PreferredMaxPrice.Value);
            }

            if (userPreferences.PreferredMinLength.HasValue && userPreferences.PreferredMaxLength.HasValue)
            {
                filteredBoats = filteredBoats.Where(bl =>
                    bl.LengthOverall >= userPreferences.PreferredMinLength.Value &&
                    bl.LengthOverall <= userPreferences.PreferredMaxLength.Value);
            }
        }

        // Score and sort the filtered boats with favorite boost
        var sortedBoats = filteredBoats
            .Select(bl => new
            {
                BoatListing = bl,
                OverallScore = bl.BlueWaterRating?.OverallScore ?? 0,
                DealScore = _dealAnalysisEngine.CalculateDealScore(bl),
                PricePerFoot = bl.Price / Math.Max(bl.LengthOverall ?? 1, 1),
                FavoriteBoost = (favoriteMakes.Contains(bl.Make ?? "") ? FavoriteMakeBoost : 0m) +
                                (favoriteModels.Contains(bl.Model ?? "") ? FavoriteModelBoost : 0m)
            })
            .OrderByDescending(x => x.FavoriteBoost + x.DealScore + (decimal)(x.OverallScore))
            .ThenBy(x => x.PricePerFoot)
            .Take(maxResults)
            .Select(x => x.BoatListing)
            .ToList();

        _logger.LogInformation("Generated {Count} personalized recommendations", sortedBoats.Count);
        return sortedBoats;
    }

    public decimal CalculateRecommendationScore(BoatListing boat, UserPreferences userPreferences)
    {
        _logger.LogDebug("Calculating recommendation score for boat {BoatId}", boat.Id);

        decimal priceScore = 0;
        decimal lengthScore = 0;
        decimal makeScore = 0;
        decimal featureScore = 0;
        decimal dealScore = _dealAnalysisEngine.CalculateDealScore(boat);

        // Price scoring
        if (userPreferences.PreferredMinPrice.HasValue && userPreferences.PreferredMaxPrice.HasValue)
        {
            var priceRange = userPreferences.PreferredMaxPrice.Value - userPreferences.PreferredMinPrice.Value;
            if (priceRange > 0)
            {
                var pricePosition = (boat.Price - userPreferences.PreferredMinPrice.Value) / priceRange;
                priceScore = Math.Max(0, MaxComponentScore - (Math.Abs(pricePosition - CenteredPositionTarget) * CenteredPenaltyMultiplier));
            }
        }

        // Length scoring
        if (userPreferences.PreferredMinLength.HasValue && userPreferences.PreferredMaxLength.HasValue)
        {
            var lengthRange = userPreferences.PreferredMaxLength.Value - userPreferences.PreferredMinLength.Value;
            if (lengthRange > 0)
            {
                var lengthPosition = ((boat.LengthOverall ?? 0) - userPreferences.PreferredMinLength.Value) / lengthRange;
                lengthScore = Math.Max(0, MaxComponentScore - (Math.Abs(lengthPosition - CenteredPositionTarget) * CenteredPenaltyMultiplier));
            }
        }

        // Make scoring
        if (userPreferences.PreferredMakes?.Contains(boat.EffectiveMake) == true)
        {
            makeScore = MakeMatchScore;
        }

        // Feature scoring for bluewater cruising
        if (userPreferences.BluewaterCruising && boat.BlueWaterRating != null)
        {
            featureScore = (decimal)boat.BlueWaterRating.OverallScore * BluewaterFeatureScoreMultiplier;
        }

        // Calculate overall score - divide by count of active components, not fixed 5
        var scores = new List<decimal> { dealScore }; // dealScore always active
        if (priceScore > 0) scores.Add(priceScore);
        if (lengthScore > 0) scores.Add(lengthScore);
        if (makeScore > 0) scores.Add(makeScore);
        if (featureScore > 0) scores.Add(featureScore);

        decimal overallScore = scores.Count > 0 ? scores.Sum() / scores.Count : dealScore;

        return overallScore;
    }

    public List<BoatListing> FindSimilarBoats(
        BoatListing sourceBoat,
        List<BoatListing> candidateBoats,
        int maxResults = DefaultMaxSimilarResults)
    {
        _logger.LogInformation("Finding similar boats to listing {BoatListingId} from {Count} candidates",
            sourceBoat.Id, candidateBoats.Count);

        // Pre-filter candidates to boats with similar characteristics
        var priceRange = sourceBoat.Price * SimilarPriceTolerance;
        var sourceLength = sourceBoat.LengthOverall ?? sourceBoat.Boat?.LengthOverall ?? 0;
        var lengthRange = sourceLength * SimilarLengthTolerance;

        var preFilteredCandidates = candidateBoats
            .Where(bl => bl.Id != sourceBoat.Id && bl.IsActive)
            .Where(bl =>
                (bl.Boat != null && sourceBoat.Boat != null && bl.Boat.Make == sourceBoat.Boat.Make) ||
                (bl.Boat != null && sourceBoat.Boat != null && bl.Boat.Model == sourceBoat.Boat.Model) ||
                (bl.Price >= sourceBoat.Price - priceRange && bl.Price <= sourceBoat.Price + priceRange) ||
                (Math.Abs((bl.LengthOverall ?? bl.Boat?.LengthOverall ?? 0) - sourceLength) <= lengthRange))
            .ToList();

        // Calculate similarity scores and sort
        var scoredBoats = preFilteredCandidates
            .Select(bl => new
            {
                BoatListing = bl,
                SimilarityScore = CalculateSimilarityScore(bl, sourceBoat)
            })
            .OrderByDescending(x => x.SimilarityScore)
            .Take(maxResults)
            .Select(x => x.BoatListing)
            .ToList();

        _logger.LogInformation("Found {Count} similar boats", scoredBoats.Count);
        return scoredBoats;
    }

    public decimal CalculateSimilarityScore(BoatListing boat1, BoatListing boat2)
    {
        decimal score = 0m;

        // Make similarity (40% weight)
        if (!string.IsNullOrEmpty(boat1.Make) && !string.IsNullOrEmpty(boat2.Make))
        {
            if (boat1.Make.Equals(boat2.Make, StringComparison.OrdinalIgnoreCase))
                score += MakeExactMatchWeight;
            else if (boat1.Make.Contains(boat2.Make, StringComparison.OrdinalIgnoreCase) ||
                     boat2.Make.Contains(boat1.Make, StringComparison.OrdinalIgnoreCase))
                score += MakePartialMatchWeight;
        }

        // Model similarity (20% weight)
        if (!string.IsNullOrEmpty(boat1.Model) && !string.IsNullOrEmpty(boat2.Model))
        {
            if (boat1.Model.Equals(boat2.Model, StringComparison.OrdinalIgnoreCase))
                score += ModelExactMatchWeight;
            else if (boat1.Model.Contains(boat2.Model, StringComparison.OrdinalIgnoreCase) ||
                     boat2.Model.Contains(boat1.Model, StringComparison.OrdinalIgnoreCase))
                score += ModelPartialMatchWeight;
        }

        // Length similarity (20% weight)
        var length1 = boat1.LengthOverall ?? boat1.Boat?.LengthOverall ?? 0;
        var length2 = boat2.LengthOverall ?? boat2.Boat?.LengthOverall ?? 0;
        if (length1 > 0 && length2 > 0)
        {
            var lengthDiff = Math.Abs(length1 - length2);
            var maxLength = Math.Max(length1, length2);
            var lengthSimilarity = Math.Max(0, 1 - (lengthDiff / maxLength));
            score += (decimal)lengthSimilarity * LengthSimilarityWeight;
        }

        // Price similarity (15% weight)
        if (boat1.Price > 0 && boat2.Price > 0)
        {
            var priceDiff = Math.Abs(boat1.Price - boat2.Price);
            var maxPrice = Math.Max(boat1.Price, boat2.Price);
            var priceSimilarity = Math.Max(0, 1 - (priceDiff / maxPrice));
            score += priceSimilarity * PriceSimilarityWeight;
        }

        // Year similarity (5% weight)
        if (boat1.Year.HasValue && boat2.Year.HasValue)
        {
            var yearDiff = Math.Abs(boat1.Year.Value - boat2.Year.Value);
            var yearSimilarity = Math.Max(0, 1 - (yearDiff / YearSimilarityRangeYears));
            score += yearSimilarity * YearSimilarityWeight;
        }

        return Math.Min(SimilarityScoreCeiling, score);
    }
}
