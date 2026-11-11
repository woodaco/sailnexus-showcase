using SailNexus.DTOs.Analytics;
using SailNexus.Models.Analytics;

namespace SailNexus.Repositories.Abstract;

public interface IMarketAnalysisRepository
{
    // Market comparable operations

    Task<List<MarketComparable>> GetComparablesForListingAsync(int boatListingId, decimal minSimilarityScore = 0.7m, CancellationToken cancellationToken = default);

    Task AddOrUpdateComparableAsync(MarketComparable comparable, CancellationToken cancellationToken = default);

    Task RemoveOldComparablesAsync(int daysOld = 90, CancellationToken cancellationToken = default);

    Task<List<SimilarListingResult>> GetMostSimilarListingsAsync(int boatListingId, int limit = 10, CancellationToken cancellationToken = default);

    // Market trend operations

    Task<List<MarketTrend>> GetMarketTrendsAsync(string make, string model, int periodMonths = 12, CancellationToken cancellationToken = default);

    Task<List<MarketTrend>> GetOverallMarketTrendsAsync(int periodMonths = 12, CancellationToken cancellationToken = default);

    Task CreateOrUpdateMarketTrendAsync(MarketTrend trend, CancellationToken cancellationToken = default);

    Task<List<TrendingBoatResult>> GetTrendingBoatsAsync(int periodDays = 30, int limit = 20, CancellationToken cancellationToken = default);

    // Price analysis

    Task<PriceAnalysisResult> GetPriceAnalysisAsync(string make, string model, (int? minYear, int? maxYear)? yearRange = null, CancellationToken cancellationToken = default);

    Task<PriceDistributionResult> GetPriceDistributionAsync(
        string? make = null,
        (decimal? min, decimal? max)? lengthRange = null,
        (int? min, int? max)? yearRange = null, CancellationToken cancellationToken = default);

    Task<MarketValueEstimation> GetMarketValueEstimationAsync(
        string make,
        string model,
        int year,
        decimal length,
        string? condition = null);

    // Geographic analysis

    Task<List<RegionalPriceAnalysis>> GetRegionalPriceAnalysisAsync(string make, string model, CancellationToken cancellationToken = default);

    Task<List<RegionalMarketActivity>> GetRegionalMarketActivityAsync(int periodDays = 30, CancellationToken cancellationToken = default);

    // Time-based analysis

    Task<List<SeasonalPattern>> GetSeasonalPatternsAsync(string? make = null, int yearsToAnalyze = 3, CancellationToken cancellationToken = default);

    Task<DaysOnMarketAnalysis> GetDaysOnMarketAnalysisAsync(
        string make,
        string model,
        (decimal? min, decimal? max)? priceRange = null, CancellationToken cancellationToken = default);
}
