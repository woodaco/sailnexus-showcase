using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Models.Listings;

namespace SailNexus.Repositories.Abstract;

public interface IListingRepository : IGenericRepository<BoatListing>
{
    Task<BoatListing?> GetByExternalIdAsync(string externalId, string source, CancellationToken cancellationToken = default);
    Task<BoatListing?> GetByUrlAsync(string sourceUrl, CancellationToken cancellationToken = default);

    // Deduplication methods
    Task<BoatListing?> GetByNormalizedUrlAsync(string normalizedUrl, CancellationToken cancellationToken = default);
    Task<BoatListing?> GetByHINAsync(string normalizedHin, CancellationToken cancellationToken = default);

    /// <summary>
    /// Find potential duplicates using fuzzy matching with price tolerance (10%), year tolerance (+/-1), length tolerance (5%).
    /// </summary>
    /// <param name="make">Boat make to match</param>
    /// <param name="model">Boat model to match</param>
    /// <param name="year">Year to match (with +/-1 tolerance)</param>
    /// <param name="price">Price to match (with 10% tolerance)</param>
    /// <param name="lengthOverall">Length to match (with 5% tolerance)</param>
    /// <param name="excludeSource">Optionally exclude listings from a specific source (for cross-source detection)</param>
    /// <param name="maxResults">Maximum number of results to return</param>
    /// <returns>List of potential duplicates with their similarity scores</returns>
    Task<List<(BoatListing Listing, decimal SimilarityScore)>> FindPotentialDuplicatesAsync(
        string? make, string? model, int? year, decimal? price, decimal? lengthOverall,
        string? excludeSource = null, int maxResults = 10, CancellationToken cancellationToken = default);
    Task<List<BoatListing>> GetAllActiveAsync(CancellationToken cancellationToken = default);
    Task<List<BoatListing>> GetByCriteriaAsync(decimal? minPrice = null, decimal? maxPrice = null, int? minYear = null, int? maxYear = null, decimal? minLength = null, decimal? maxLength = null, string? make = null, string? location = null, int skip = 0, int take = 50, CancellationToken cancellationToken = default);
    Task AddPriceHistoryAsync(int listingId, decimal newPrice, string? notes = null);
    Task<List<BoatListing>> GetByScraperRunAsync(int scraperRunId, CancellationToken cancellationToken = default);
    Task MarkStaleListingsInactiveAsync(DateTime cutoffDate, CancellationToken cancellationToken = default);
    Task<List<BoatListing>> GetRecentListingsAsync(int days = 7, int take = 50, CancellationToken cancellationToken = default);
    Task<List<BoatListing>> GetBySourceAsync(string source, int skip = 0, int take = 100, CancellationToken cancellationToken = default);
    Task<List<BoatListing>> SearchAsync(ListingSearchCriteria criteria, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(string externalId, string source, CancellationToken cancellationToken = default);
    Task<int> CountBySourceAsync(string source, CancellationToken cancellationToken = default);
    Task<List<BoatListing>> GetRecentlyUpdatedAsync(int hours = 24, CancellationToken cancellationToken = default);
    Task MarkInactiveAsync(List<string> activeExternalIds, string source, CancellationToken cancellationToken = default);

    // Discovery methods - filter listings by boat model
    Task<List<BoatListing>> GetByBoatIdAsync(int boatId, CancellationToken cancellationToken = default);
    Task<PagedResult<BoatListing>> GetByBoatIdAsync(int boatId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<PagedResult<BoatListing>> SearchByMakeModelAsync(string make, string model, int page, int pageSize, bool includeFuzzy = true, CancellationToken cancellationToken = default);

    // Geospatial methods
    Task<List<BoatListing>> GetListingsInBoundsAsync(decimal southLat, decimal northLat, decimal westLon, decimal eastLon, CancellationToken cancellationToken = default);

    // Admin/Analytics methods
    Task<int> CountActiveAsync(CancellationToken cancellationToken = default);
    Task<int> CountCreatedSinceAsync(DateTime since, CancellationToken cancellationToken = default);
    Task<decimal?> GetAveragePriceAsync(CancellationToken cancellationToken = default);
    Task<decimal?> GetMedianPriceAsync(CancellationToken cancellationToken = default);
    Task<BoatListing?> GetNewestAsync(CancellationToken cancellationToken = default);

    // Market Statistics methods
    Task<List<(string Make, int Count, decimal AvgPrice)>> GetTopMakesAsync(int take = 5, CancellationToken cancellationToken = default);
    Task<List<(string Range, int Count, decimal Percentage)>> GetPriceDistributionAsync(CancellationToken cancellationToken = default);
    Task<List<(string Region, int Count, decimal AvgPrice)>> GetRegionDistributionAsync(CancellationToken cancellationToken = default);
    Task<List<(string Month, decimal AvgPrice, int Count)>> GetPriceHistoryAsync(int months = 6, CancellationToken cancellationToken = default);
    Task<int> GetAverageDaysOnMarketAsync(CancellationToken cancellationToken = default);
    Task<decimal> GetPriceChangePercentageAsync(int days = 30, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns price statistics for the cohort of active listings matching
    /// (make, model) within +/- <paramref name="yearTolerance"/> years of
    /// <paramref name="year"/>. Used by the enrichment validation stage to
    /// flag price outliers for human moderation.
    /// </summary>
    /// <param name="make">Cohort make (case-insensitive, exact match).</param>
    /// <param name="model">Cohort model (case-insensitive, exact match).</param>
    /// <param name="year">Reference year for the cohort.</param>
    /// <param name="yearTolerance">Half-width of the year window (cohort spans year-tol .. year+tol).</param>
    /// <param name="excludeListingId">Optional listing to exclude from the cohort (the one being validated).</param>
    /// <returns>Count, mean and population stddev of the cohort price. Count = 0 if cohort empty.</returns>
    Task<(int Count, decimal Mean, decimal StdDev)> GetCohortPriceStatsAsync(
        string make, string model, int year, int yearTolerance = 2, int? excludeListingId = null, CancellationToken cancellationToken = default);
}
