using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Location;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Travel;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Location;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Manager for location intelligence business logic following IDesign methodology.
/// Orchestrates data access through repositories and services.
/// </summary>
public class LocationIntelligenceManager : ILocationIntelligenceManager
{
    // Approximate kilometers per degree of latitude/longitude. Adequate for
    // the small-radius nearby-boats query; not a true great-circle distance.
    private const double KilometersPerDegree = 111.0;
    private const decimal KilometersPerDegreeDecimal = 111.0m;

    // Minimum number of characters before a search query is executed.
    private const int MinSearchQueryLength = 2;

    // Default cache TTL for marina/location search results.
    private static readonly TimeSpan SearchCacheTtl = TimeSpan.FromHours(4);

    // Fallback starting coordinates when a user has no location preference
    // and the request did not supply one (New York City).
    private const double DefaultStartLatitude = 40.7128;
    private const double DefaultStartLongitude = -74.0060;
    private const string DefaultStartLocationLabel = "Your Location";

    private readonly SailboatNexusContext _context;
    private readonly IMarinaRepository _marinaRepository;
    private readonly ILocationScoringService _scoringService;
    private readonly ITravelAnalysisService _travelAnalysisService;
    private readonly ITripOptimizationService _tripOptimizationService;
    private readonly IMarketHotspotsService _marketHotspotsService;
    private readonly ISeasonalInsightsService _seasonalInsightsService;
    private readonly IUserLocationPreferencesService _userLocationPreferencesService;
    private readonly ILogger<LocationIntelligenceManager> _logger;
    private readonly ICacheService _cacheService;

    public LocationIntelligenceManager(
        SailboatNexusContext context,
        IMarinaRepository marinaRepository,
        ILocationScoringService scoringService,
        ITravelAnalysisService travelAnalysisService,
        ITripOptimizationService tripOptimizationService,
        IMarketHotspotsService marketHotspotsService,
        ISeasonalInsightsService seasonalInsightsService,
        IUserLocationPreferencesService userLocationPreferencesService,
        ILogger<LocationIntelligenceManager> logger,
        ICacheService cacheService)
    {
        _context = context;
        _marinaRepository = marinaRepository;
        _scoringService = scoringService;
        _travelAnalysisService = travelAnalysisService;
        _tripOptimizationService = tripOptimizationService;
        _marketHotspotsService = marketHotspotsService;
        _seasonalInsightsService = seasonalInsightsService;
        _userLocationPreferencesService = userLocationPreferencesService;
        _logger = logger;
        _cacheService = cacheService;
    }

    #region Marina and Location Search

    public async Task<List<MarinaSearchResultDto>> SearchMarinasAsync(string query, int limit = 20, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length < MinSearchQueryLength)
        {
            return new List<MarinaSearchResultDto>();
        }

        var cacheKey = $"marina:search:{query.ToLower()}:{limit}";
        return await _cacheService.GetOrSetAsync(
            cacheKey,
            async () =>
            {
                var marinas = await _marinaRepository.SearchMarinasAsync(query, limit);

                return marinas.Select(m => new MarinaSearchResultDto
                {
                    Id = m.Id,
                    Name = m.Name,
                    City = m.City,
                    State = m.State,
                    Country = m.Country,
                    Latitude = m.Latitude,
                    Longitude = m.Longitude,
                    FormattedLocation = m.FormattedLocation,
                    ListingCount = m.Listings.Count
                }).ToList();
            },
            SearchCacheTtl);
    }

    public async Task<List<LocationSearchResultDto>> SearchLocationsAsync(string query, int limit = 20, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length < MinSearchQueryLength)
        {
            return new List<LocationSearchResultDto>();
        }

        var cacheKey = $"location:search:{query.ToLower()}:{limit}";
        return await _cacheService.GetOrSetAsync(
            cacheKey,
            async () =>
            {
                var term = query.ToLower();

                // Get distinct locations from boat listings
                // Filter on the listing's own mapped columns only. BoatListing.Location
                // is a [NotMapped] computed getter (Marina/City/State fallback) and is
                // not translatable to SQL; the City/State/Country terms below are exactly
                // what this query groups and projects by.
                var locations = await _context.BoatListings
                    .Where(b => b.IsActive &&
                        (b.City != null && b.City.ToLower().Contains(term) ||
                         b.State != null && b.State.ToLower().Contains(term) ||
                         b.Country != null && b.Country.ToLower().Contains(term)))
                    .GroupBy(b => new { b.City, b.State, b.Country })
                    .Select(g => new
                    {
                        City = g.Key.City ?? "",
                        State = g.Key.State ?? "",
                        Country = g.Key.Country ?? "",
                        ListingCount = g.Count(),
                        // SQL AVG ignores NULL coordinates natively; coalesce the
                        // all-null group to 0. Averaging the nullable column directly
                        // is SQL-translatable — a GroupBy projection over
                        // Where(...).Select(...).DefaultIfEmpty(...).Average() is not.
                        AvgLatitude = g.Average(b => b.Latitude) ?? 0m,
                        AvgLongitude = g.Average(b => b.Longitude) ?? 0m
                    })
                    .Where(l => !string.IsNullOrEmpty(l.City) && !string.IsNullOrEmpty(l.State) && !string.IsNullOrEmpty(l.Country))
                    .OrderByDescending(l => l.ListingCount)
                    .Take(limit)
                    .ToListAsync(cancellationToken);

                return locations.Select(l => new LocationSearchResultDto
                {
                    City = l.City,
                    State = l.State,
                    Country = l.Country,
                    FormattedLocation = $"{l.City}, {l.State}, {l.Country}",
                    ListingCount = l.ListingCount,
                    Latitude = l.AvgLatitude,
                    Longitude = l.AvgLongitude
                }).ToList();
            },
            SearchCacheTtl);
    }

    public async Task<BoatLocationDto?> GetBoatLocationAsync(int boatId, CancellationToken cancellationToken = default)
    {
        var boat = await _context.BoatListings
            .Where(b => b.Id == boatId)
            .Select(b => new BoatLocationDto
            {
                Id = b.Id,
                Location = b.Location,
                Latitude = b.Latitude,
                Longitude = b.Longitude,
                City = b.City,
                State = b.State,
                Country = b.Country
            })
            .FirstOrDefaultAsync(cancellationToken);

        return boat;
    }

    public async Task<List<NearbyBoatDto>> GetNearbyBoatsAsync(decimal latitude, decimal longitude, decimal radiusKm = 50, int limit = 20, CancellationToken cancellationToken = default)
    {
        // Simple distance calculation (not perfect for large distances, but adequate for this use case)
        var boats = await _context.BoatListings
            .Where(b => b.Latitude.HasValue && b.Longitude.HasValue)
            .Where(b => Math.Abs(b.Latitude!.Value - latitude) < radiusKm / KilometersPerDegreeDecimal &&
                       Math.Abs(b.Longitude!.Value - longitude) < radiusKm / KilometersPerDegreeDecimal)
            .Take(limit)
            .Select(b => new
            {
                b.Id,
                b.Title,
                b.Location,
                b.Latitude,
                b.Longitude,
                b.Price,
                b.Year,
                b.Make,
                b.Model,
                b.City,
                b.State,
                b.MainImageUrl,
                DistanceKm = Math.Sqrt(
                    Math.Pow((double)(b.Latitude!.Value - latitude) * KilometersPerDegree, 2) +
                    Math.Pow((double)(b.Longitude!.Value - longitude) * KilometersPerDegree, 2)
                )
            })
            .OrderBy(b => b.DistanceKm)
            .ToListAsync(cancellationToken);

        return boats.Select(b => new NearbyBoatDto
        {
            Id = b.Id,
            Title = b.Title,
            Location = b.Location,
            Latitude = b.Latitude,
            Longitude = b.Longitude,
            Price = b.Price,
            Year = b.Year,
            Make = b.Make,
            Model = b.Model,
            DistanceKm = b.DistanceKm,
            BoatListingId = b.Id,
            DistanceMiles = b.DistanceKm / 1.609,
            City = b.City,
            State = b.State,
            PrimaryImageUrl = b.MainImageUrl
        }).ToList();
    }

    #endregion

    #region Location Intelligence

    public async Task<LocationScoreDto> GetLocationScoreAsync(int boatId, string? userId = null, CancellationToken ct = default)
    {
        return await _scoringService.CalculateLocationScoreAsync(boatId, userId, ct);
    }

    public async Task<Dictionary<int, LocationScoreDto>> GetLocationScoresAsync(IEnumerable<int> boatIds, string? userId = null, CancellationToken ct = default)
    {
        return await _scoringService.CalculateLocationScoresAsync(boatIds, userId, ct);
    }

    public async Task<TravelAnalysisDto> GetTravelAnalysisAsync(int boatId, double? userLatitude, double? userLongitude, string? userId = null)
    {
        return await _travelAnalysisService.GetTravelAnalysisAsync(boatId, userLatitude, userLongitude, userId);
    }

    public async Task<(double? Latitude, double? Longitude, string? Error)> ResolveSavedLocationAsync(string? aspNetUserId, int locationId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            return (null, null, "unauthenticated");
        }

        // Resolve the application User.Id from the AspNetUserId.
        var userIdInt = await _context.Users
            .Where(u => u.AspNetUserId == aspNetUserId)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (userIdInt == null)
        {
            return (null, null, "not_found");
        }

        // Currently the only "saved location" surface is the per-user
        // UserLocationPreferences row (single home location). The locationId
        // must match the row's primary key AND its UserId must match the
        // requesting user — that's the ownership check the spec mandates.
        var prefs = await _context.UserLocationPreferences
            .Where(p => p.Id == locationId && p.UserId == userIdInt.Value)
            .Select(p => new { p.HomeLatitude, p.HomeLongitude })
            .FirstOrDefaultAsync(cancellationToken);

        if (prefs == null)
        {
            return (null, null, "not_found");
        }

        if (!prefs.HomeLatitude.HasValue || !prefs.HomeLongitude.HasValue)
        {
            return (null, null, "Saved location has no coordinates set.");
        }

        return ((double)prefs.HomeLatitude.Value, (double)prefs.HomeLongitude.Value, null);
    }

    public async Task<List<MarketHotspotDto>> GetMarketHotspotsAsync(decimal? latitude, decimal? longitude, decimal radiusMiles = 500, int maxResults = 20)
    {
        return await _marketHotspotsService.GetMarketHotspotsAsync(latitude, longitude, radiusMiles, maxResults);
    }

    public async Task<SeasonalLocationInsightsDto> GetSeasonalInsightsAsync(decimal? latitude, decimal? longitude, string? city, string? state)
    {
        return await _seasonalInsightsService.GetSeasonalInsightsAsync(latitude, longitude, city, state);
    }

    #endregion

    #region User Preferences

    public async Task<UserLocationPreferencesDto> GetUserLocationPreferencesAsync(int userId)
    {
        return await _userLocationPreferencesService.GetUserLocationPreferencesAsync(userId);
    }

    public async Task<UserLocationPreferencesDto> UpdateUserLocationPreferencesAsync(int userId, UserLocationPreferencesDto preferences)
    {
        return await _userLocationPreferencesService.UpdateUserLocationPreferencesAsync(userId, preferences);
    }

    #endregion

    #region Travel Plans

    public async Task<TravelPlanDto> SaveTravelPlanAsync(int userId, SaveTravelPlanRequest request, CancellationToken cancellationToken = default)
    {
        // Verify boat exists
        var boat = await _context.BoatListings
            .Where(b => b.Id == request.BoatListingId)
            .Select(b => new { b.Id, b.Title, b.Location, b.MainImageUrl, b.Price })
            .FirstOrDefaultAsync(cancellationToken);

        if (boat == null)
        {
            throw new ArgumentException($"Boat listing {request.BoatListingId} not found");
        }

        var travelPlan = new TravelPlan
        {
            UserId = userId,
            BoatListingId = request.BoatListingId,
            BoatTitle = request.BoatTitle ?? boat.Title,
            TravelMethod = request.TravelMethod,
            EstimatedCost = request.EstimatedCost,
            Travelers = request.Travelers,
            TravelDate = request.TravelDate,
            Notes = request.Notes,
            DrivingDetailsJson = request.DrivingDetailsJson,
            FlightDetailsJson = request.FlightDetailsJson,
            CreatedDate = DateTime.UtcNow
        };

        _context.TravelPlans.Add(travelPlan);
        await _context.SaveChangesAsync(cancellationToken);

        return new TravelPlanDto
        {
            Id = travelPlan.Id,
            BoatListingId = travelPlan.BoatListingId,
            BoatTitle = travelPlan.BoatTitle,
            TravelMethod = travelPlan.TravelMethod,
            EstimatedCost = travelPlan.EstimatedCost,
            Travelers = travelPlan.Travelers,
            TravelDate = travelPlan.TravelDate,
            Notes = travelPlan.Notes,
            DrivingDetailsJson = travelPlan.DrivingDetailsJson,
            FlightDetailsJson = travelPlan.FlightDetailsJson,
            CreatedDate = travelPlan.CreatedDate,
            BoatLocation = boat.Location,
            BoatMainImageUrl = boat.MainImageUrl,
            BoatPrice = boat.Price
        };
    }

    public async Task<List<TravelPlanDto>> GetUserTravelPlansAsync(int userId, CancellationToken cancellationToken = default)
    {
        var travelPlans = await _context.TravelPlans
            .Where(tp => tp.UserId == userId)
            .OrderByDescending(tp => tp.TravelDate)
            .Select(tp => new TravelPlanDto
            {
                Id = tp.Id,
                BoatListingId = tp.BoatListingId,
                BoatTitle = tp.BoatTitle,
                TravelMethod = tp.TravelMethod,
                EstimatedCost = tp.EstimatedCost,
                Travelers = tp.Travelers,
                TravelDate = tp.TravelDate,
                Notes = tp.Notes,
                DrivingDetailsJson = tp.DrivingDetailsJson,
                FlightDetailsJson = tp.FlightDetailsJson,
                CreatedDate = tp.CreatedDate,
                BoatLocation = tp.BoatListing != null ? tp.BoatListing.Location : null,
                BoatMainImageUrl = tp.BoatListing != null ? tp.BoatListing.MainImageUrl : null,
                BoatPrice = tp.BoatListing != null ? tp.BoatListing.Price : null
            })
            .ToListAsync(cancellationToken);

        return travelPlans;
    }

    public async Task<bool> DeleteTravelPlanAsync(int userId, int travelPlanId, CancellationToken cancellationToken = default)
    {
        var travelPlan = await _context.TravelPlans
            .FirstOrDefaultAsync(tp => tp.Id == travelPlanId && tp.UserId == userId, cancellationToken);

        if (travelPlan == null)
        {
            return false;
        }

        _context.TravelPlans.Remove(travelPlan);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }

    #endregion

    #region Multi-Boat Trip Optimization

    public async Task<TripOptimizationDto> OptimizeTripAsync(int userId, OptimizeTripRequest request, CancellationToken cancellationToken = default)
    {
        // Validate boat IDs
        if (request.BoatIds == null || request.BoatIds.Count == 0)
        {
            return new TripOptimizationDto
            {
                IsSuccess = false,
                ErrorMessage = "No boats selected for the trip"
            };
        }

        // Fetch boat listings
        var boats = await _context.BoatListings
            .Where(b => request.BoatIds.Contains(b.Id) && b.IsActive)
            .ToListAsync(cancellationToken);

        if (boats.Count == 0)
        {
            return new TripOptimizationDto
            {
                IsSuccess = false,
                ErrorMessage = "No valid boat listings found for the provided IDs"
            };
        }

        // Get user's starting location
        double startLat = request.StartLatitude ?? DefaultStartLatitude;
        double startLon = request.StartLongitude ?? DefaultStartLongitude;
        string startLocation = DefaultStartLocationLabel;

        if (!request.StartLatitude.HasValue || !request.StartLongitude.HasValue)
        {
            // Try to get from user preferences
            var userPrefs = await _context.UserLocationPreferences
                .Where(u => u.UserId == userId)
                .Select(u => new { u.HomeLatitude, u.HomeLongitude, u.HomeCity, u.HomeState })
                .FirstOrDefaultAsync(cancellationToken);

            if (userPrefs?.HomeLatitude.HasValue == true && userPrefs?.HomeLongitude.HasValue == true)
            {
                startLat = (double)userPrefs.HomeLatitude.Value;
                startLon = (double)userPrefs.HomeLongitude.Value;

                if (!string.IsNullOrEmpty(userPrefs.HomeCity) && !string.IsNullOrEmpty(userPrefs.HomeState))
                {
                    startLocation = $"{userPrefs.HomeCity}, {userPrefs.HomeState}";
                }
                else if (!string.IsNullOrEmpty(userPrefs.HomeCity))
                {
                    startLocation = userPrefs.HomeCity;
                }
                else if (!string.IsNullOrEmpty(userPrefs.HomeState))
                {
                    startLocation = userPrefs.HomeState;
                }
            }
        }
        else
        {
            // Use provided start location info
            if (!string.IsNullOrEmpty(request.StartCity) && !string.IsNullOrEmpty(request.StartState))
            {
                startLocation = $"{request.StartCity}, {request.StartState}";
            }
            else if (!string.IsNullOrEmpty(request.StartCity))
            {
                startLocation = request.StartCity;
            }
            else if (!string.IsNullOrEmpty(request.StartState))
            {
                startLocation = request.StartState;
            }
        }

        // Call the service to optimize the trip
        var result = _tripOptimizationService.OptimizeTrip(
            boats,
            startLat,
            startLon,
            startLocation,
            request.ReturnToStart,
            request.TripDate,
            request.Travelers,
            request.PreferredMethod,
            request.Budget
        );

        return result;
    }

    public async Task<OptimizedTripDto> SaveOptimizedTripAsync(int userId, SaveOptimizedTripRequest request, CancellationToken cancellationToken = default)
    {
        var optimization = request.Optimization;

        var trip = new Models.Travel.OptimizedTrip
        {
            UserId = userId,
            Name = request.Name,
            BoatCount = optimization.BoatCount,
            TotalCost = optimization.Summary.TotalTravelCost,
            TotalDistance = optimization.Summary.TotalDistance,
            TotalTimeHours = optimization.Summary.TotalDrivingTime,
            RecommendedMethod = optimization.RecommendedMethod,
            TripDate = request.TripDate,
            Notes = request.Notes,
            OptimizationDetailsJson = System.Text.Json.JsonSerializer.Serialize(optimization),
            CreatedAt = DateTime.UtcNow
        };

        _context.OptimizedTrips.Add(trip);
        await _context.SaveChangesAsync(cancellationToken);

        return new OptimizedTripDto
        {
            Id = trip.Id,
            Name = trip.Name,
            BoatCount = trip.BoatCount,
            TotalCost = trip.TotalCost,
            TotalDistance = trip.TotalDistance,
            TotalTimeHours = trip.TotalTimeHours,
            RecommendedMethod = trip.RecommendedMethod,
            TripDate = trip.TripDate,
            Notes = trip.Notes,
            CreatedAt = trip.CreatedAt,
            OptimizationDetailsJson = trip.OptimizationDetailsJson
        };
    }

    public async Task<List<OptimizedTripDto>> GetUserOptimizedTripsAsync(int userId, CancellationToken cancellationToken = default)
    {
        var trips = await _context.OptimizedTrips
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new OptimizedTripDto
            {
                Id = t.Id,
                Name = t.Name,
                BoatCount = t.BoatCount,
                TotalCost = t.TotalCost,
                TotalDistance = t.TotalDistance,
                TotalTimeHours = t.TotalTimeHours,
                RecommendedMethod = t.RecommendedMethod,
                TripDate = t.TripDate,
                Notes = t.Notes,
                CreatedAt = t.CreatedAt,
                UpdatedAt = t.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        return trips;
    }

    public async Task<OptimizedTripDto?> GetOptimizedTripAsync(int userId, int tripId, CancellationToken cancellationToken = default)
    {
        var trip = await _context.OptimizedTrips
            .Where(t => t.Id == tripId && t.UserId == userId)
            .Select(t => new OptimizedTripDto
            {
                Id = t.Id,
                Name = t.Name,
                BoatCount = t.BoatCount,
                TotalCost = t.TotalCost,
                TotalDistance = t.TotalDistance,
                TotalTimeHours = t.TotalTimeHours,
                RecommendedMethod = t.RecommendedMethod,
                TripDate = t.TripDate,
                Notes = t.Notes,
                CreatedAt = t.CreatedAt,
                UpdatedAt = t.UpdatedAt,
                OptimizationDetailsJson = t.OptimizationDetailsJson
            })
            .FirstOrDefaultAsync(cancellationToken);

        return trip;
    }

    public async Task<bool> DeleteOptimizedTripAsync(int userId, int tripId, CancellationToken cancellationToken = default)
    {
        var trip = await _context.OptimizedTrips
            .FirstOrDefaultAsync(t => t.Id == tripId && t.UserId == userId, cancellationToken);

        if (trip == null)
        {
            return false;
        }

        _context.OptimizedTrips.Remove(trip);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }

    #endregion
}
