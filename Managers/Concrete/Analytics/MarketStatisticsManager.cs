using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Services.Analytics;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Whole-market aggregate statistics (averages, medians, distributions,
/// top makes). Split out of the old god <c>AnalyticsManager.MarketStats</c>
/// partial (T-0688 Wave C).
/// </summary>
public sealed class MarketStatisticsManager : IMarketStatisticsManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketStatisticsManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public MarketStatisticsManager(
        SailboatNexusContext context,
        ILogger<MarketStatisticsManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public Task<MarketAnalysisResult> GetMarketStatisticsAsync(CancellationToken cancellationToken = default)
        => GetMarketStatisticsCoreAsync(_context, CancellationToken.None);

    public Task<MarketAnalysisResult> GetMarketStatisticsAsync(
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken)
        => GetMarketStatisticsCoreAsync(dbContext, cancellationToken);

    private async Task<MarketAnalysisResult> GetMarketStatisticsCoreAsync(
        SailboatNexusContext ctx,
        CancellationToken ct)
    {
        try
        {
            _logger.LogDebug("Calculating market statistics");

            return await _cacheService.GetOrSetAsync(
                "analytics:statistics",
                async () =>
                {
                    // Project only the fields needed instead of loading full entities
                    var activeQuery = ctx.BoatListings
                        .Where(bl => bl.IsActive && !bl.IsDeleted);

                    var totalListings = await activeQuery.CountAsync(ct);

                    if (totalListings == 0)
                    {
                        return new MarketAnalysisResult
                        {
                            TotalListings = 0,
                            AnalysisDate = DateTime.UtcNow,
                            AnalysisScope = "No active listings found"
                        };
                    }

                    // DB-side aggregations for simple stats
                    var priceQuery = activeQuery.Where(bl => bl.Price > 0);
                    var avgPrice = await priceQuery.AverageAsync(bl => (decimal?)bl.Price, ct) ?? 0;
                    var minPrice = await priceQuery.MinAsync(bl => (decimal?)bl.Price, ct) ?? 0;
                    var maxPrice = await priceQuery.MaxAsync(bl => (decimal?)bl.Price, ct) ?? 0;

                    var lengthQuery = activeQuery.Where(bl => bl.LengthOverall.HasValue && bl.LengthOverall > 0);
                    var avgLength = await lengthQuery.AverageAsync(bl => (decimal?)bl.LengthOverall, ct) ?? 0;

                    var avgBeam = await activeQuery.Where(bl => bl.Beam.HasValue && bl.Beam > 0)
                        .AverageAsync(bl => (decimal?)bl.Beam, ct) ?? 0;
                    var avgDraft = await activeQuery.Where(bl => bl.Draft.HasValue && bl.Draft > 0)
                        .AverageAsync(bl => (decimal?)bl.Draft, ct) ?? 0;
                    var avgYear = await activeQuery.Where(bl => bl.Year.HasValue && bl.Year > 1900)
                        .AverageAsync(bl => (double?)bl.Year, ct) ?? 0;
                    var avgPricePerFoot = avgPrice > 0 && avgLength > 0 ? avgPrice / avgLength : 0;

                    // For median and distributions, load only the needed columns (not full entities)
                    var prices = await priceQuery.Select(bl => bl.Price).ToListAsync(ct);
                    var lengths = await lengthQuery.Select(bl => bl.LengthOverall!.Value).ToListAsync(ct);
                    var years = await activeQuery.Where(bl => bl.Year.HasValue && bl.Year > 1900)
                        .Select(bl => bl.Year!.Value).ToListAsync(ct);

                    var result = new MarketAnalysisResult
                    {
                        TotalListings = totalListings,
                        AveragePrice = avgPrice,
                        MedianPrice = prices.Any() ? AnalyticsDistributionHelpers.CalculateMedian(prices) : 0,
                        MinPrice = minPrice,
                        MaxPrice = maxPrice,
                        AverageAge = avgYear > 0 ? DateTime.UtcNow.Year - (int)avgYear : 0,
                        AveragePricePerFoot = avgPricePerFoot,
                        AverageLength = avgLength,
                        MedianLength = lengths.Any() ? AnalyticsDistributionHelpers.CalculateMedian(lengths) : 0,
                        AverageBeam = avgBeam,
                        AverageDraft = avgDraft,
                        AnalysisDate = DateTime.UtcNow,
                        AnalysisScope = "All active listings"
                    };

                    // Calculate distributions
                    result.PriceDistribution = AnalyticsDistributionHelpers.CalculatePriceDistribution(prices);
                    result.TopMakes = await AnalyticsDistributionHelpers.CalculateTopMakesAsync(ctx, ct, limit: 10);
                    result.LocationDistribution = await AnalyticsDistributionHelpers.CalculateLocationDistributionAsync(ctx, ct);
                    result.LengthDistribution = AnalyticsDistributionHelpers.CalculateLengthDistribution(lengths);
                    result.YearDistribution = AnalyticsDistributionHelpers.CalculateYearDistribution(years);

                    _logger.LogInformation("Generated market statistics for {Count} listings", result.TotalListings);
                    return result;
                },
                AnalyticsCachePolicy.MarketStatistics);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating market statistics");
            return new MarketAnalysisResult
            {
                TotalListings = 0,
                AnalysisDate = DateTime.UtcNow,
                AnalysisScope = "Error calculating statistics"
            };
        }
    }
}
