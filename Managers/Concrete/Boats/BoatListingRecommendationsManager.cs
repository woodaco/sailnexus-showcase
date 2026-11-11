using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Common;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Personalized listing-recommendation feed sourced from
/// RecommendationEngine + UserPreferences. Behavior-preserving lift from
/// <c>BoatListingsManager.Lifecycle.cs</c> as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingRecommendationsManager : IBoatListingRecommendationsManager
{
    private readonly IListingRepository _listingRepository;
    private readonly IUserRepository _userRepository;
    private readonly IRecommendationEngine _recommendationEngine;
    private readonly IDealAnalysisEngine _dealAnalysisEngine;
    private readonly IGeoSpatialEngine _geoSpatialEngine;
    private readonly ILogger<BoatListingRecommendationsManager> _logger;

    public BoatListingRecommendationsManager(
        IListingRepository listingRepository,
        IUserRepository userRepository,
        IRecommendationEngine recommendationEngine,
        IDealAnalysisEngine dealAnalysisEngine,
        IGeoSpatialEngine geoSpatialEngine,
        ILogger<BoatListingRecommendationsManager> logger)
    {
        _listingRepository = listingRepository;
        _userRepository = userRepository;
        _recommendationEngine = recommendationEngine;
        _dealAnalysisEngine = dealAnalysisEngine;
        _geoSpatialEngine = geoSpatialEngine;
        _logger = logger;
    }

    public async Task<List<BoatListingDto>> GetRecommendationsAsync(RecommendationRequest request, string userId, CancellationToken ct = default)
    {
        // Fetch data from repositories (I/O operations in manager)
        var userPreferences = await _userRepository.GetUserPreferencesAsync(userId);

        // Fetch candidate boats from repository based on request criteria
        var candidateBoats = await _listingRepository.GetByCriteriaAsync(
            minPrice: request.MinPrice,
            maxPrice: request.MaxPrice,
            minYear: request.MinYear,
            maxYear: request.MaxYear,
            minLength: request.MinLength.HasValue ? (decimal?)request.MinLength.Value : null,
            maxLength: request.MaxLength.HasValue ? (decimal?)request.MaxLength.Value : null,
            make: request.PreferredMakes?.FirstOrDefault(),
            location: request.PreferredLocation ?? request.PreferredLocations?.FirstOrDefault(),
            skip: 0,
            take: (request.MaxResults ?? 10) * 3 // Get extra candidates for scoring
        );

        // Pass data to pure engine for business logic (no I/O in engine)
        var recommendations = _recommendationEngine.FilterAndScoreBoats(
            candidateBoats,
            request,
            userPreferences ?? new UserPreferences());

        var searchRequest = new BoatListingSearchRequest();
        var boatDtos = new List<BoatListingDto>();
        foreach (var boat in recommendations)
        {
            try
            {
                boatDtos.Add(await BoatListingMappingHelpers.MapToDtoAsync(
                    boat, searchRequest, _dealAnalysisEngine, _geoSpatialEngine, _logger));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to map listing {ListingId} to DTO in GetRecommendationsAsync - skipping", boat.Id);
            }
        }

        return boatDtos;
    }
}
