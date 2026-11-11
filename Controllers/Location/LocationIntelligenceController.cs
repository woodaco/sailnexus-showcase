using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Location;
using SailNexus.Managers.Abstract;
using SailNexus.Services;
using SailNexus.Services.Location;
using System.Security.Claims;

namespace SailNexus.Controllers.Location;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LocationIntelligenceController : ApiControllerBase
{
    private readonly ILocationIntelligenceManager _locationManager;
    private readonly IUserService _userService;
    private readonly IGeocodingService _geocodingService;
    private readonly ILogger<LocationIntelligenceController> _logger;

    public LocationIntelligenceController(
        ILocationIntelligenceManager locationManager,
        IUserService userService,
        IGeocodingService geocodingService,
        ILogger<LocationIntelligenceController> logger)
    {
        _locationManager = locationManager;
        _userService = userService;
        _geocodingService = geocodingService;
        _logger = logger;
    }

    private async Task<(int userId, ActionResult? error)> GetCurrentUserIdAsync()
    {
        var aspNetUserId = GetCurrentUserId();
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            return (0, Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated")));
        }

        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        return (userId, null);
    }

    [HttpGet("geocode")]
    public async Task<ActionResult<ApiResponse<GeocodingResult>>> Geocode([FromQuery] string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return BadRequest(ApiResponse<GeocodingResult>.ValidationError("address is required."));
        }

        try
        {
            var result = await _geocodingService.GeocodeAddressAsync(address);
            if (result == null)
            {
                return NotFound(ApiResponse<GeocodingResult>.NotFound($"No location found for \"{address}\"."));
            }

            return Ok(ApiResponse<GeocodingResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error geocoding address: {Address}", address);
            return StatusCode(500, ApiResponse<GeocodingResult>.InternalError("Unable to geocode address"));
        }
    }

    [HttpGet("reverse-geocode")]
    public async Task<ActionResult<ApiResponse<ReverseGeocodingResult>>> ReverseGeocode(
        [FromQuery] decimal lat,
        [FromQuery] decimal lon)
    {
        if (lat < -90 || lat > 90)
        {
            return BadRequest(ApiResponse<ReverseGeocodingResult>.ValidationError("lat must be between -90 and 90."));
        }
        if (lon < -180 || lon > 180)
        {
            return BadRequest(ApiResponse<ReverseGeocodingResult>.ValidationError("lon must be between -180 and 180."));
        }

        try
        {
            var result = await _geocodingService.ReverseGeocodeAsync(lat, lon);
            if (result == null)
            {
                return NotFound(ApiResponse<ReverseGeocodingResult>.NotFound("No address found for the given coordinates."));
            }

            return Ok(ApiResponse<ReverseGeocodingResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reverse-geocoding {Lat},{Lon}", lat, lon);
            return StatusCode(500, ApiResponse<ReverseGeocodingResult>.InternalError("Unable to reverse-geocode coordinates"));
        }
    }

    [HttpGet("search-marinas")]
    public async Task<ActionResult<ApiResponse<object>>> SearchMarinas([FromQuery] string query, [FromQuery] int limit = 20)
    {
        try
        {
            var results = await _locationManager.SearchMarinasAsync(query, limit);
            return Ok(ApiResponse<object>.Ok(results));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching marinas with query: {Query}", query);
            return StatusCode(500, ApiResponse<object>.InternalError("Unable to search marinas"));
        }
    }

    [HttpGet("search-locations")]
    public async Task<ActionResult<ApiResponse<object>>> SearchLocations([FromQuery] string query, [FromQuery] int limit = 20)
    {
        try
        {
            var results = await _locationManager.SearchLocationsAsync(query, limit);
            return Ok(ApiResponse<object>.Ok(results));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching locations with query: {Query}", query);
            return StatusCode(500, ApiResponse<object>.InternalError("Unable to search locations"));
        }
    }

    [HttpGet("boat-location/{boatId}")]
    public async Task<ActionResult<ApiResponse<object>>> GetBoatLocation(int boatId)
    {
        try
        {
            var boat = await _locationManager.GetBoatLocationAsync(boatId);

            if (boat == null)
            {
                return NotFound(ApiResponse<object>.NotFound($"Boat listing {boatId} not found"));
            }

            return Ok(ApiResponse<object>.Ok(boat));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting location for boat {BoatId}", boatId);
            return StatusCode(500, ApiResponse<object>.InternalError("Unable to retrieve boat location"));
        }
    }

    [HttpGet("nearby-boats")]
    public async Task<ActionResult<ApiResponse<object>>> GetNearbyBoats(
        [FromQuery] decimal latitude,
        [FromQuery] decimal longitude,
        [FromQuery] decimal radiusKm = 50,
        [FromQuery] int limit = 20)
    {
        try
        {
            var boats = await _locationManager.GetNearbyBoatsAsync(latitude, longitude, radiusKm, limit);
            return Ok(ApiResponse<object>.Ok(boats));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding boats near {Latitude}, {Longitude}", latitude, longitude);
            return StatusCode(500, ApiResponse<object>.InternalError("Unable to search nearby boats"));
        }
    }

    public class LocationScoresBatchRequest
    {
        public List<int> BoatIds { get; set; } = new();
        public int? LocationId { get; set; }
        public double? Lat { get; set; }
        public double? Lng { get; set; }
    }

    [HttpPost("location-scores")]
    public async Task<ActionResult<ApiResponse<Dictionary<int, LocationScoreDto>>>> GetLocationScoresBatch(
        [FromBody] LocationScoresBatchRequest request)
    {
        try
        {
            if (request == null || request.BoatIds == null || request.BoatIds.Count == 0)
            {
                return BadRequest(ApiResponse<Dictionary<int, LocationScoreDto>>.ValidationError("boatIds must be a non-empty array."));
            }
            if (request.BoatIds.Count > 100)
            {
                return BadRequest(ApiResponse<Dictionary<int, LocationScoreDto>>.ValidationError("boatIds must contain at most 100 ids."));
            }

            // Mirror T-0188 location-param validation from travel-analysis.
            if (request.LocationId.HasValue && (request.Lat.HasValue || request.Lng.HasValue))
            {
                return BadRequest(ApiResponse<Dictionary<int, LocationScoreDto>>.ValidationError("Specify either locationId or lat/lng, not both."));
            }
            if (request.Lat.HasValue && (request.Lat.Value < -90 || request.Lat.Value > 90))
            {
                return BadRequest(ApiResponse<Dictionary<int, LocationScoreDto>>.ValidationError("lat must be between -90 and 90."));
            }
            if (request.Lng.HasValue && (request.Lng.Value < -180 || request.Lng.Value > 180))
            {
                return BadRequest(ApiResponse<Dictionary<int, LocationScoreDto>>.ValidationError("lng must be between -180 and 180."));
            }
            if (request.Lat.HasValue ^ request.Lng.HasValue)
            {
                return BadRequest(ApiResponse<Dictionary<int, LocationScoreDto>>.ValidationError("Both lat and lng must be supplied together."));
            }

            var aspNetUserId = GetCurrentUserId();

            if (request.LocationId.HasValue)
            {
                var (_, _, error) = await _locationManager
                    .ResolveSavedLocationAsync(aspNetUserId, request.LocationId.Value);
                if (error != null)
                {
                    return error == "not_found"
                        ? NotFound(ApiResponse<Dictionary<int, LocationScoreDto>>.NotFound("Saved location not found for user."))
                        : BadRequest(ApiResponse<Dictionary<int, LocationScoreDto>>.ValidationError(error));
                }
            }

            var scores = await _locationManager.GetLocationScoresAsync(request.BoatIds, aspNetUserId);
            return Ok(ApiResponse<Dictionary<int, LocationScoreDto>>.Ok(scores));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<Dictionary<int, LocationScoreDto>>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating batch location scores for {Count} boats", request?.BoatIds?.Count ?? 0);
            return StatusCode(500, ApiResponse<Dictionary<int, LocationScoreDto>>.InternalError("Unable to calculate location scores"));
        }
    }

    [HttpGet("travel-analysis/{boatId}")]
    public async Task<ActionResult<ApiResponse<TravelAnalysisDto>>> GetTravelAnalysis(
        int boatId,
        [FromQuery] int? locationId,
        [FromQuery] double? lat,
        [FromQuery] double? lng,
        [FromQuery] double? userLatitude,
        [FromQuery] double? userLongitude)
    {
        try
        {
            // Accept both `lat`/`lng` and legacy `userLatitude`/`userLongitude`.
            var explicitLat = lat ?? userLatitude;
            var explicitLng = lng ?? userLongitude;

            // Disallow mixing locationId with explicit coordinates.
            if (locationId.HasValue && (explicitLat.HasValue || explicitLng.HasValue))
            {
                return BadRequest(ApiResponse<TravelAnalysisDto>.ValidationError("Specify either locationId or lat/lng, not both."));
            }

            // Validate explicit coordinate ranges.
            if (explicitLat.HasValue && (explicitLat.Value < -90 || explicitLat.Value > 90))
            {
                return BadRequest(ApiResponse<TravelAnalysisDto>.ValidationError("lat must be between -90 and 90."));
            }
            if (explicitLng.HasValue && (explicitLng.Value < -180 || explicitLng.Value > 180))
            {
                return BadRequest(ApiResponse<TravelAnalysisDto>.ValidationError("lng must be between -180 and 180."));
            }
            if (explicitLat.HasValue ^ explicitLng.HasValue)
            {
                return BadRequest(ApiResponse<TravelAnalysisDto>.ValidationError("Both lat and lng must be supplied together."));
            }

            var aspNetUserId = GetCurrentUserId();

            // If locationId is given, validate ownership and resolve to coordinates.
            if (locationId.HasValue)
            {
                var (resolvedLat, resolvedLng, error) = await _locationManager
                    .ResolveSavedLocationAsync(aspNetUserId, locationId.Value);
                if (error != null) return error == "not_found"
                    ? NotFound(ApiResponse<TravelAnalysisDto>.NotFound("Saved location not found for user."))
                    : BadRequest(ApiResponse<TravelAnalysisDto>.ValidationError(error));
                explicitLat = resolvedLat;
                explicitLng = resolvedLng;
            }

            var analysis = await _locationManager.GetTravelAnalysisAsync(
                boatId, explicitLat, explicitLng, aspNetUserId);
            return Ok(ApiResponse<TravelAnalysisDto>.Ok(analysis));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<TravelAnalysisDto>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting travel analysis for boat {BoatId}", boatId);
            return StatusCode(500, ApiResponse<TravelAnalysisDto>.InternalError("Unable to calculate travel analysis"));
        }
    }

    [HttpPost("travel-plans")]
    public async Task<ActionResult<ApiResponse<TravelPlanDto>>> SaveTravelPlan([FromBody] SaveTravelPlanRequest request)
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var result = await _locationManager.SaveTravelPlanAsync(userId, request);
            return CreatedAtAction(nameof(GetUserTravelPlans), ApiResponse<TravelPlanDto>.Ok(result));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<TravelPlanDto>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving travel plan for boat {BoatId}", request.BoatListingId);
            return StatusCode(500, ApiResponse<TravelPlanDto>.InternalError("Unable to save travel plan"));
        }
    }

    [HttpGet("travel-plans")]
    public async Task<ActionResult<ApiResponse<PagedResult<TravelPlanDto>>>> GetUserTravelPlans(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var travelPlans = await _locationManager.GetUserTravelPlansAsync(userId);
            return Ok(ApiResponse<PagedResult<TravelPlanDto>>.Ok(travelPlans.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting travel plans for user");
            return StatusCode(500, ApiResponse<PagedResult<TravelPlanDto>>.InternalError("Unable to retrieve travel plans"));
        }
    }

    [HttpDelete("travel-plans/{id}")]
    public async Task<ActionResult> DeleteTravelPlan(int id)
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var deleted = await _locationManager.DeleteTravelPlanAsync(userId, id);

            if (!deleted)
            {
                return NotFound("Travel plan not found or does not belong to user");
            }

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting travel plan {TravelPlanId}", id);
            return StatusCode(500, new { error = "Unable to delete travel plan" });
        }
    }

    [HttpGet("market-hotspots")]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketHotspotDto>>>> GetMarketHotspots(
        [FromQuery] decimal? latitude,
        [FromQuery] decimal? longitude,
        [FromQuery] decimal radiusMiles = 500,
        [FromQuery] int maxResults = 200,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            maxResults = Math.Min(maxResults, 200);
            var hotspots = await _locationManager.GetMarketHotspotsAsync(
                latitude,
                longitude,
                radiusMiles,
                maxResults);
            return Ok(ApiResponse<PagedResult<MarketHotspotDto>>.Ok(hotspots.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market hotspots");
            return StatusCode(500, ApiResponse<PagedResult<MarketHotspotDto>>.InternalError("Unable to retrieve market hotspots"));
        }
    }

    [HttpGet("seasonal-insights")]
    public async Task<ActionResult<ApiResponse<SeasonalLocationInsightsDto>>> GetSeasonalInsights(
        [FromQuery] decimal? latitude,
        [FromQuery] decimal? longitude,
        [FromQuery] string? city,
        [FromQuery] string? state)
    {
        try
        {
            var insights = await _locationManager.GetSeasonalInsightsAsync(
                latitude,
                longitude,
                city,
                state);
            return Ok(ApiResponse<SeasonalLocationInsightsDto>.Ok(insights));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting seasonal insights");
            return StatusCode(500, ApiResponse<SeasonalLocationInsightsDto>.InternalError("Unable to retrieve seasonal insights"));
        }
    }

    [HttpGet("user-preferences")]
    public async Task<ActionResult<ApiResponse<UserLocationPreferencesDto>>> GetUserLocationPreferences()
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var preferences = await _locationManager.GetUserLocationPreferencesAsync(userId);
            return Ok(ApiResponse<UserLocationPreferencesDto>.Ok(preferences));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user location preferences");
            return StatusCode(500, ApiResponse<UserLocationPreferencesDto>.InternalError("Unable to retrieve user location preferences"));
        }
    }

    [HttpPost("user-preferences")]
    public async Task<ActionResult<ApiResponse<UserLocationPreferencesDto>>> UpdateUserLocationPreferences(
        [FromBody] UserLocationPreferencesDto preferences)
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var updated = await _locationManager.UpdateUserLocationPreferencesAsync(userId, preferences);
            return Ok(ApiResponse<UserLocationPreferencesDto>.Ok(updated));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user location preferences");
            return StatusCode(500, ApiResponse<UserLocationPreferencesDto>.InternalError("Unable to update user location preferences"));
        }
    }


    [HttpPost("optimize-trip")]
    public async Task<ActionResult<ApiResponse<TripOptimizationDto>>> OptimizeTrip([FromBody] OptimizeTripRequest request)
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var result = await _locationManager.OptimizeTripAsync(userId, request);

            if (!result.IsSuccess)
            {
                return BadRequest(ApiResponse<TripOptimizationDto>.ValidationError(result.ErrorMessage ?? "Trip optimization failed."));
            }

            return Ok(ApiResponse<TripOptimizationDto>.Ok(result));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<TripOptimizationDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error optimizing trip for boats: {BoatIds}", string.Join(", ", request.BoatIds ?? new List<int>()));
            return StatusCode(500, ApiResponse<TripOptimizationDto>.InternalError("Unable to optimize trip"));
        }
    }

    [HttpPost("optimized-trips")]
    public async Task<ActionResult<ApiResponse<OptimizedTripDto>>> SaveOptimizedTrip([FromBody] SaveOptimizedTripRequest request)
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var result = await _locationManager.SaveOptimizedTripAsync(userId, request);
            return CreatedAtAction(nameof(GetOptimizedTrip), new { id = result.Id }, ApiResponse<OptimizedTripDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving optimized trip");
            return StatusCode(500, ApiResponse<OptimizedTripDto>.InternalError("Unable to save optimized trip"));
        }
    }

    [HttpGet("optimized-trips")]
    public async Task<ActionResult<ApiResponse<PagedResult<OptimizedTripDto>>>> GetUserOptimizedTrips(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var trips = await _locationManager.GetUserOptimizedTripsAsync(userId);
            return Ok(ApiResponse<PagedResult<OptimizedTripDto>>.Ok(trips.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting optimized trips");
            return StatusCode(500, ApiResponse<PagedResult<OptimizedTripDto>>.InternalError("Unable to retrieve optimized trips"));
        }
    }

    [HttpGet("optimized-trips/{id}")]
    public async Task<ActionResult<ApiResponse<OptimizedTripDto>>> GetOptimizedTrip(int id)
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var trip = await _locationManager.GetOptimizedTripAsync(userId, id);

            if (trip == null)
            {
                return NotFound(ApiResponse<OptimizedTripDto>.NotFound("Optimized trip not found or does not belong to user"));
            }

            return Ok(ApiResponse<OptimizedTripDto>.Ok(trip));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting optimized trip {TripId}", id);
            return StatusCode(500, ApiResponse<OptimizedTripDto>.InternalError("Unable to retrieve optimized trip"));
        }
    }

    [HttpDelete("optimized-trips/{id}")]
    public async Task<ActionResult> DeleteOptimizedTrip(int id)
    {
        try
        {
            var (userId, authError) = await GetCurrentUserIdAsync();
            if (authError != null) return authError;

            var deleted = await _locationManager.DeleteOptimizedTripAsync(userId, id);

            if (!deleted)
            {
                return NotFound("Optimized trip not found or does not belong to user");
            }

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting optimized trip {TripId}", id);
            return StatusCode(500, new { error = "Unable to delete optimized trip" });
        }
    }

}
