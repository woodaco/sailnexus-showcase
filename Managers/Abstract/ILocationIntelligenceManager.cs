using SailNexus.DTOs.Location;

namespace SailNexus.Managers.Abstract;

public interface ILocationIntelligenceManager
{
    #region Marina and Location Search

    Task<List<MarinaSearchResultDto>> SearchMarinasAsync(string query, int limit = 20, CancellationToken cancellationToken = default);

    Task<List<LocationSearchResultDto>> SearchLocationsAsync(string query, int limit = 20, CancellationToken cancellationToken = default);

    Task<BoatLocationDto?> GetBoatLocationAsync(int boatId, CancellationToken cancellationToken = default);

    Task<List<NearbyBoatDto>> GetNearbyBoatsAsync(decimal latitude, decimal longitude, decimal radiusKm = 50, int limit = 20, CancellationToken cancellationToken = default);

    #endregion

    #region Location Intelligence

    Task<LocationScoreDto> GetLocationScoreAsync(int boatId, string? userId = null, CancellationToken ct = default);

    /// <summary>
    /// Batch variant — computes scores for multiple boats in a single round-trip.
    /// Prefer this when scoring a list of listings to avoid N+1.
    /// </summary>
    Task<Dictionary<int, LocationScoreDto>> GetLocationScoresAsync(IEnumerable<int> boatIds, string? userId = null, CancellationToken ct = default);

    Task<TravelAnalysisDto> GetTravelAnalysisAsync(int boatId, double? userLatitude, double? userLongitude, string? userId = null);

    /// <summary>
    /// Resolves a saved-location id (currently the user's UserLocationPreferences row id)
    /// for the given AspNetUserId, returning its lat/lng. The error string is null on
    /// success; "not_found" if the location does not belong to the user; any other
    /// non-null value indicates an input/validation problem.
    /// </summary>
    Task<(double? Latitude, double? Longitude, string? Error)> ResolveSavedLocationAsync(string? aspNetUserId, int locationId, CancellationToken cancellationToken = default);

    /// <summary>Locations with high demand and activity.</summary>
    Task<List<MarketHotspotDto>> GetMarketHotspotsAsync(decimal? latitude, decimal? longitude, decimal radiusMiles = 500, int maxResults = 20);

    Task<SeasonalLocationInsightsDto> GetSeasonalInsightsAsync(decimal? latitude, decimal? longitude, string? city, string? state);

    #endregion

    #region User Preferences

    Task<UserLocationPreferencesDto> GetUserLocationPreferencesAsync(int userId);

    Task<UserLocationPreferencesDto> UpdateUserLocationPreferencesAsync(int userId, UserLocationPreferencesDto preferences);

    #endregion

    #region Travel Plans

    Task<TravelPlanDto> SaveTravelPlanAsync(int userId, SaveTravelPlanRequest request, CancellationToken cancellationToken = default);

    Task<List<TravelPlanDto>> GetUserTravelPlansAsync(int userId, CancellationToken cancellationToken = default);

    Task<bool> DeleteTravelPlanAsync(int userId, int travelPlanId, CancellationToken cancellationToken = default);

    #endregion

    #region Multi-Boat Trip Optimization

    Task<TripOptimizationDto> OptimizeTripAsync(int userId, OptimizeTripRequest request, CancellationToken cancellationToken = default);

    Task<OptimizedTripDto> SaveOptimizedTripAsync(int userId, SaveOptimizedTripRequest request, CancellationToken cancellationToken = default);

    Task<List<OptimizedTripDto>> GetUserOptimizedTripsAsync(int userId, CancellationToken cancellationToken = default);

    Task<OptimizedTripDto?> GetOptimizedTripAsync(int userId, int tripId, CancellationToken cancellationToken = default);

    Task<bool> DeleteOptimizedTripAsync(int userId, int tripId, CancellationToken cancellationToken = default);

    #endregion
}

public class MarinaSearchResultDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string FormattedLocation { get; set; } = "";
    public int ListingCount { get; set; }
}

public class LocationSearchResultDto
{
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string Country { get; set; } = "";
    public string FormattedLocation { get; set; } = "";
    public int ListingCount { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
}

public class BoatLocationDto
{
    public int Id { get; set; }
    public string? Location { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
}

public class NearbyBoatDto
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? Location { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? Price { get; set; }
    public int? Year { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public double DistanceKm { get; set; }
    public int BoatListingId { get; set; }
    public double DistanceMiles { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PrimaryImageUrl { get; set; }
}
