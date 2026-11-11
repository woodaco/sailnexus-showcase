using SailNexus.DTOs.Analytics;
using SailNexus.Models.Listings;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing marina entities and their specialized operations
/// </summary>
public interface IMarinaRepository : IGenericRepository<Marina>
{
    // MARINA-SPECIFIC OPERATIONS

    /// <summary>
    /// Gets a marina by name and location
    /// </summary>
    /// <param name="name">Marina name</param>
    /// <param name="city">City name</param>
    /// <param name="state">State name</param>
    /// <returns>Marina if found, otherwise null</returns>
    Task<Marina?> GetByNameAndLocationAsync(string name, string city, string state, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets marinas within a geographic region
    /// </summary>
    /// <param name="regionId">Geographic region ID</param>
    /// <returns>List of marinas in the region</returns>
    Task<List<Marina>> GetByRegionAsync(int regionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets marinas within a radius of coordinates (in kilometers)
    /// </summary>
    /// <param name="latitude">Center latitude</param>
    /// <param name="longitude">Center longitude</param>
    /// <param name="radiusKm">Radius in kilometers</param>
    /// <returns>List of marinas within radius</returns>
    Task<List<Marina>> GetMarinasWithinRadiusAsync(decimal latitude, decimal longitude, double radiusKm, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets marinas by city
    /// </summary>
    /// <param name="city">City name</param>
    /// <returns>List of marinas in the city</returns>
    Task<List<Marina>> GetByCityAsync(string city, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets marinas by state
    /// </summary>
    /// <param name="state">State name</param>
    /// <returns>List of marinas in the state</returns>
    Task<List<Marina>> GetByStateAsync(string state, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets marinas by country
    /// </summary>
    /// <param name="country">Country name</param>
    /// <returns>List of marinas in the country</returns>
    Task<List<Marina>> GetByCountryAsync(string country, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets marinas with active boat listings
    /// </summary>
    /// <param name="minListings">Minimum number of active listings</param>
    /// <returns>List of marinas with active listings</returns>
    Task<List<Marina>> GetMarinasWithActiveListingsAsync(int minListings = 1, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets marina statistics including listing counts and price ranges
    /// </summary>
    /// <param name="marinaId">Marina ID</param>
    /// <returns>Marina statistics</returns>
    Task<MarinaStats> GetMarinaStatsAsync(int marinaId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches marinas by name or location
    /// </summary>
    /// <param name="searchTerm">Search term</param>
    /// <param name="limit">Maximum number of results</param>
    /// <returns>List of matching marinas</returns>
    Task<List<Marina>> SearchMarinasAsync(string searchTerm, int limit = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets marinas sorted by distance from a point
    /// </summary>
    /// <param name="latitude">Reference latitude</param>
    /// <param name="longitude">Reference longitude</param>
    /// <param name="limit">Maximum number of results</param>
    /// <returns>List of marinas sorted by distance</returns>
    Task<List<MarinaWithDistance>> GetNearestMarinasAsync(decimal latitude, decimal longitude, int limit = 20, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets popular marinas based on listing activity
    /// </summary>
    /// <param name="limit">Maximum number of results</param>
    /// <returns>List of popular marinas</returns>
    Task<List<Marina>> GetPopularMarinasAsync(int limit = 20, CancellationToken cancellationToken = default);
}
