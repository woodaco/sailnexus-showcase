using SailNexus.DTOs.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;

namespace SailNexus.Engines.Abstract;

/// <summary>
/// Pure recommendation engine - NO I/O dependencies.
/// All data is passed in as parameters.
/// </summary>
public interface IRecommendationEngine
{
    /// <summary>
    /// Filters and scores boats based on user preferences.
    /// </summary>
    /// <param name="boats">Pre-loaded list of candidate boats</param>
    /// <param name="request">Recommendation request parameters</param>
    /// <param name="userPreferences">User preferences for scoring</param>
    /// <returns>Filtered and scored boat listings</returns>
    List<BoatListing> FilterAndScoreBoats(
        List<BoatListing> boats,
        RecommendationRequest request,
        UserPreferences userPreferences);

    /// <summary>
    /// Generates personalized recommendations from pre-loaded boats and user data.
    /// </summary>
    /// <param name="candidateBoats">Pre-loaded list of candidate boats</param>
    /// <param name="userPreferences">User preferences</param>
    /// <param name="userFavorites">User's favorite boats for personalization</param>
    /// <param name="maxResults">Maximum number of results to return</param>
    /// <returns>Personalized boat recommendations</returns>
    List<BoatListing> GeneratePersonalizedRecommendations(
        List<BoatListing> candidateBoats,
        UserPreferences? userPreferences,
        List<UserFavorite> userFavorites,
        int maxResults = 10);

    /// <summary>
    /// Calculates recommendation score for a single boat against user preferences.
    /// </summary>
    /// <param name="boat">The boat to score</param>
    /// <param name="userPreferences">User preferences for scoring</param>
    /// <returns>Recommendation score (0-100)</returns>
    decimal CalculateRecommendationScore(BoatListing boat, UserPreferences userPreferences);

    /// <summary>
    /// Finds similar boats from a pre-loaded list of candidates.
    /// </summary>
    /// <param name="sourceBoat">The source boat to find similar boats for</param>
    /// <param name="candidateBoats">Pre-loaded list of candidate boats</param>
    /// <param name="maxResults">Maximum number of results to return</param>
    /// <returns>List of similar boats ordered by similarity score</returns>
    List<BoatListing> FindSimilarBoats(
        BoatListing sourceBoat,
        List<BoatListing> candidateBoats,
        int maxResults = 5);

    /// <summary>
    /// Calculates similarity score between two boats.
    /// </summary>
    /// <param name="boat1">First boat</param>
    /// <param name="boat2">Second boat</param>
    /// <returns>Similarity score (0-100)</returns>
    decimal CalculateSimilarityScore(BoatListing boat1, BoatListing boat2);
}
