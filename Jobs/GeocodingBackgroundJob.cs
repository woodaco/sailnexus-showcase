using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Services.Location;

namespace SailNexus.Jobs;

/// <summary>
/// Background job that geocodes boat listings with missing coordinates.
/// Uses Nominatim API with rate limiting (1 request/second).
/// Runs on a schedule to incrementally populate coordinates.
/// </summary>
public class GeocodingBackgroundJob
{
    private readonly SailboatNexusContext _context;
    private readonly IGeocodingService _geocodingService;
    private readonly ILogger<GeocodingBackgroundJob> _logger;

    public GeocodingBackgroundJob(
        SailboatNexusContext context,
        IGeocodingService geocodingService,
        ILogger<GeocodingBackgroundJob> logger)
    {
        _context = context;
        _geocodingService = geocodingService;
        _logger = logger;
    }

    /// <summary>
    /// Geocode boats with missing coordinates in batches.
    /// Rate limited to respect Nominatim API policy.
    /// </summary>
    /// <param name="batchSize">Number of boats to process in this run (default 50)</param>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("geocoding")]
    public async Task GeocodeBoatsWithMissingCoordinatesAsync(int batchSize = 50)
    {
        _logger.LogInformation("Starting geocoding job for up to {BatchSize} boats", batchSize);

        try
        {
            // Load full entities directly to avoid N+1 FindAsync calls in the loop
            var boatsToGeocode = await _context.BoatListings
                .Where(b => b.IsActive &&
                           (!b.Latitude.HasValue || !b.Longitude.HasValue ||
                            b.Latitude == 0 || b.Longitude == 0) &&
                           (!string.IsNullOrEmpty(b.City) || !string.IsNullOrEmpty(b.State)))
                .OrderByDescending(b => b.LastUpdatedDate) // Prioritize recently updated
                .Take(batchSize)
                .ToListAsync();

            if (!boatsToGeocode.Any())
            {
                _logger.LogInformation("No boats found needing geocoding");
                return;
            }

            _logger.LogInformation("Found {Count} boats to geocode", boatsToGeocode.Count);

            int successCount = 0;
            int failedCount = 0;

            foreach (var boat in boatsToGeocode)
            {
                try
                {
                    var result = await _geocodingService.GeocodeAddressAsync(
                        boat.City,
                        boat.State,
                        boat.Country ?? "USA");

                    if (result != null)
                    {
                        boat.Latitude = result.Latitude;
                        boat.Longitude = result.Longitude;

                        successCount++;
                        _logger.LogDebug("Geocoded boat {Id}: {City}, {State} -> ({Lat}, {Lon})",
                            boat.Id, boat.City, boat.State, result.Latitude, result.Longitude);
                    }
                    else
                    {
                        failedCount++;
                        _logger.LogDebug("Failed to geocode boat {Id}: {City}, {State}",
                            boat.Id, boat.City, boat.State);
                    }
                }
                catch (Exception ex)
                {
                    failedCount++;
                    _logger.LogWarning(ex, "Error geocoding boat {Id}", boat.Id);
                }
            }

            // Save all coordinate updates in a single batch
            await _context.SaveChangesAsync();

            _logger.LogInformation("Geocoding job complete: {Success} successful, {Failed} failed",
                successCount, failedCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in geocoding background job");
            throw;
        }
    }

    /// <summary>
    /// Geocode a specific boat listing.
    /// </summary>
    /// <param name="boatId">The ID of the boat to geocode</param>
    /// <param name="forceRefresh">If true, re-geocode even if coordinates exist</param>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 60, 120, 300 })]
    [Queue("geocoding")]
    public async Task GeocodeBoatAsync(int boatId, bool forceRefresh = false)
    {
        _logger.LogInformation("Geocoding boat {BoatId} (forceRefresh: {ForceRefresh})", boatId, forceRefresh);

        var boat = await _context.BoatListings.FindAsync(boatId);
        if (boat == null)
        {
            _logger.LogWarning("Boat {BoatId} not found", boatId);
            return;
        }

        // Skip if already has coordinates and not forcing refresh
        if (!forceRefresh && boat.Latitude.HasValue && boat.Longitude.HasValue &&
            boat.Latitude != 0 && boat.Longitude != 0)
        {
            _logger.LogDebug("Boat {BoatId} already has coordinates, skipping", boatId);
            return;
        }

        // Need city or state to geocode
        if (string.IsNullOrEmpty(boat.City) && string.IsNullOrEmpty(boat.State))
        {
            _logger.LogDebug("Boat {BoatId} has no city/state to geocode", boatId);
            return;
        }

        var result = await _geocodingService.GeocodeAddressAsync(
            boat.City,
            boat.State,
            boat.Country ?? "USA");

        if (result != null)
        {
            boat.Latitude = result.Latitude;
            boat.Longitude = result.Longitude;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Successfully geocoded boat {BoatId}: {City}, {State} -> ({Lat}, {Lon})",
                boatId, boat.City, boat.State, result.Latitude, result.Longitude);
        }
        else
        {
            _logger.LogWarning("Failed to geocode boat {BoatId}: {City}, {State}",
                boatId, boat.City, boat.State);
        }
    }

    /// <summary>
    /// Get statistics about geocoding status.
    /// </summary>
    public async Task<(int MissingCount, int TotalActive)> GetGeocodingStatsAsync()
    {
        var totalActive = await _context.BoatListings.CountAsync(b => b.IsActive);

        var missingCount = await _context.BoatListings.CountAsync(b =>
            b.IsActive &&
            (!b.Latitude.HasValue || !b.Longitude.HasValue ||
             b.Latitude == 0 || b.Longitude == 0) &&
            (!string.IsNullOrEmpty(b.City) || !string.IsNullOrEmpty(b.State)));

        return (missingCount, totalActive);
    }
}
