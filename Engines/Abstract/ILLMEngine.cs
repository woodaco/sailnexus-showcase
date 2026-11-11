using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;

namespace SailNexus.Engines.Abstract;

/// <summary>
/// Pure LLM engine - NO repositories, NO DbContext.
/// All data is passed in as parameters; this engine only contains AI processing logic.
/// </summary>
public interface ILLMEngine
{
    /// <summary>
    /// Scores and ranks pre-loaded candidate boats using LLM-enhanced criteria.
    /// </summary>
    /// <param name="candidateBoats">Pre-loaded list of candidate boats to score</param>
    /// <param name="request">Recommendation request parameters</param>
    /// <param name="preferences">User preferences for personalization</param>
    /// <returns>Scored and ranked list of boat listings</returns>
    Task<List<BoatListing>> ScoreAndRankCandidatesAsync(
        List<BoatListing> candidateBoats,
        RecommendationRequest request,
        UserPreferences preferences);

    Task<BoatConditionAnalysis> AnalyzeBoatConditionFromImagesAsync(List<string> imageUrls, string description, CancellationToken cancellationToken = default);

    Task<MarketPredictionAnalysis> GenerateMarketPredictionAsync(string make, string model, int year, decimal price, CancellationToken cancellationToken = default);

    Task<NegotiationStrategy> GenerateNegotiationStrategyAsync(BoatListing boat, decimal marketValue, CancellationToken cancellationToken = default);

    Task<ListingAuthenticityScore> VerifyListingAuthenticityAsync(BoatListing boat, CancellationToken cancellationToken = default);

    /// <summary>
    /// Processes a natural language search query and extracts structured filters.
    /// </summary>
    Task<NaturalLanguageSearchResult> ProcessNaturalLanguageSearchAsync(string query, int userId);

    /// <summary>
    /// Estimates market value for a boat using comparable boats.
    /// Returns a result with IsEstimated flag to indicate fallback values.
    /// </summary>
    Task<MarketValueEstimateResult> EstimateMarketValueAsync(BoatListing boat, List<BoatListing> comparableBoats, CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates text using the LLM.
    /// </summary>
    Task<string> GenerateTextAsync(string prompt, int maxTokens = 300, float temperature = 0.3f, CancellationToken cancellationToken = default);
}
