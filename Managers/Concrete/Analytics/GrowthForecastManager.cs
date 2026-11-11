using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Services.Analytics;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Linear-regression price forecast (12-24 month horizon) over the full or
/// segmented price-history. Split out of the old god
/// <c>AnalyticsManager.GrowthForecast</c> partial (T-0688 Wave C).
/// </summary>
public sealed class GrowthForecastManager : IGrowthForecastManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<GrowthForecastManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public GrowthForecastManager(
        SailboatNexusContext context,
        ILogger<GrowthForecastManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public Task<GrowthForecastDto> GetGrowthForecastAsync(string timeframe, SegmentFilter? segment, CancellationToken cancellationToken = default)
        => GetGrowthForecastCoreAsync(timeframe, segment, _context, CancellationToken.None);

    public Task<GrowthForecastDto> GetGrowthForecastAsync(
        string timeframe,
        SegmentFilter? segment,
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken)
        => GetGrowthForecastCoreAsync(timeframe, segment, dbContext, cancellationToken);

    private async Task<GrowthForecastDto> GetGrowthForecastCoreAsync(
        string timeframe,
        SegmentFilter? segment,
        SailboatNexusContext ctx,
        CancellationToken ct)
    {
        try
        {
            _logger.LogDebug("Calculating growth forecast for timeframe {Timeframe}", timeframe);

            return await _cacheService.GetOrSetAsync(
                $"analytics:forecast:{timeframe}:{segment?.SavedSearchId ?? 0}",
                async () =>
                {
                    // Parse timeframe
                    var months = AnalyticsDistributionHelpers.ParseTimeframeToMonths(timeframe);

                    // Get historical price data for linear regression. When scoped to
                    // a segment we join PriceHistories to BoatListings filtered by the
                    // segment predicate; unscoped we query PriceHistories directly.
                    var priceQuery = segment == null
                        ? ctx.PriceHistories
                            .Where(ph => ph.RecordedDate >= DateTime.UtcNow.AddMonths(-12))
                        : from ph in ctx.PriceHistories
                          join bl in AnalyticsSegmentFilter.Apply(ctx.BoatListings.AsQueryable(), segment)
                            on ph.BoatListingId equals bl.Id
                          where ph.RecordedDate >= DateTime.UtcNow.AddMonths(-12)
                          select ph;

                    var historicalData = await priceQuery
                        .GroupBy(ph => new { ph.RecordedDate.Year, ph.RecordedDate.Month })
                        .Select(g => new
                        {
                            Year = g.Key.Year,
                            Month = g.Key.Month,
                            AvgPrice = g.Average(x => x.Price),
                            Count = g.Count()
                        })
                        .OrderBy(x => x.Year)
                        .ThenBy(x => x.Month)
                        .ToListAsync(ct);

                    if (historicalData.Count < 2)
                    {
                        // Not enough data for forecast - return defaults
                        return new GrowthForecastDto
                        {
                            Status = GrowthForecastStatus.LowSignal,
                            ProjectedGrowthPercent = 0,
                            ConfidenceInterval = 15,
                            Trend = "stable",
                            Timeframe = $"{months} months",
                            KeyDrivers = new List<string> { "Insufficient historical data for accurate forecast" },
                            GeneratedAt = DateTime.UtcNow,
                            Methodology = "Linear regression (insufficient data)"
                        };
                    }

                    // Perform simple linear regression
                    var n = historicalData.Count;
                    var xValues = Enumerable.Range(0, n).Select(i => (double)i).ToArray();
                    var yValues = historicalData.Select(d => (double)d.AvgPrice).ToArray();

                    var sumX = xValues.Sum();
                    var sumY = yValues.Sum();
                    var sumXY = xValues.Zip(yValues, (x, y) => x * y).Sum();
                    var sumX2 = xValues.Sum(x => x * x);

                    var slope = (n * sumXY - sumX * sumY) / (n * sumX2 - sumX * sumX);
                    var intercept = (sumY - slope * sumX) / n;

                    // Calculate projected growth
                    var currentValue = intercept + slope * (n - 1);
                    var futureValue = intercept + slope * (n - 1 + months);
                    var projectedGrowth = currentValue > 0 ? (decimal)((futureValue - currentValue) / currentValue * 100) : 0;

                    // Calculate R-squared for confidence
                    var yMean = yValues.Average();
                    var ssTotal = yValues.Sum(y => Math.Pow(y - yMean, 2));
                    var ssResidual = xValues.Zip(yValues, (x, y) => Math.Pow(y - (intercept + slope * x), 2)).Sum();
                    var rSquared = ssTotal > 0 ? 1 - (ssResidual / ssTotal) : 0;

                    // Determine trend
                    var trend = projectedGrowth > 3 ? "bullish" : projectedGrowth < -3 ? "bearish" : "stable";

                    // Generate monthly projections
                    var projections = new List<MonthlyForecastPoint>();
                    var now = DateTime.UtcNow;

                    // Add historical points
                    for (var i = 0; i < Math.Min(historicalData.Count, 6); i++)
                    {
                        var data = historicalData[i];
                        var monthDate = new DateTime(data.Year, data.Month, 1);
                        projections.Add(new MonthlyForecastPoint
                        {
                            Month = monthDate.ToString("MMM yyyy"),
                            ProjectedValue = data.AvgPrice,
                            LowerBound = data.AvgPrice * 0.95m,
                            UpperBound = data.AvgPrice * 1.05m,
                            IsHistorical = true
                        });
                    }

                    // Add forecast points
                    for (var i = 1; i <= months; i++)
                    {
                        var futureMonth = now.AddMonths(i);
                        var forecastIndex = n - 1 + i;
                        var forecastValue = (decimal)(intercept + slope * forecastIndex);
                        var confidence = (decimal)Math.Max(0.5, rSquared) * (1 - i * 0.02m); // Decrease confidence over time

                        projections.Add(new MonthlyForecastPoint
                        {
                            Month = futureMonth.ToString("MMM yyyy"),
                            ProjectedValue = forecastValue,
                            LowerBound = forecastValue * (1 - 0.1m / confidence),
                            UpperBound = forecastValue * (1 + 0.1m / confidence),
                            IsHistorical = false
                        });
                    }

                    // Determine key drivers
                    var keyDrivers = new List<string>();
                    if (projectedGrowth > 0)
                    {
                        keyDrivers.Add("Consistent demand in the sailboat market");
                        keyDrivers.Add("Limited supply of quality used boats");
                    }
                    else if (projectedGrowth < 0)
                    {
                        keyDrivers.Add("Increased inventory levels");
                        keyDrivers.Add("Seasonal market adjustments");
                    }
                    else
                    {
                        keyDrivers.Add("Stable market conditions");
                        keyDrivers.Add("Balanced supply and demand");
                    }

                    // Add seasonal factor
                    var seasonalFactor = AnalyticsDistributionHelpers.CalculateSeasonalFactor(now.Month);

                    // W7-4: R² < 0.1 means the linear-regression line explains
                    // almost none of the price variance. Flag the forecast as
                    // LowSignal so the SPA renders an "insufficient data" badge
                    // instead of presenting a noise-driven percent.
                    var status = rSquared < 0.1
                        ? GrowthForecastStatus.LowSignal
                        : GrowthForecastStatus.Ok;

                    var forecast = new GrowthForecastDto
                    {
                        Status = status,
                        ProjectedGrowthPercent = Math.Round(projectedGrowth, 2),
                        ConfidenceInterval = Math.Round((decimal)(1 - rSquared) * 20, 1),
                        Trend = trend,
                        Timeframe = $"{months} months",
                        MonthlyProjections = projections,
                        KeyDrivers = keyDrivers,
                        SeasonalAdjustmentFactor = seasonalFactor,
                        GeneratedAt = DateTime.UtcNow,
                        Methodology = "Linear regression with R-squared confidence weighting"
                    };

                    _logger.LogInformation("Generated growth forecast: {GrowthPercent}% ({Trend})", forecast.ProjectedGrowthPercent, forecast.Trend);
                    return forecast;
                },
                AnalyticsCachePolicy.GrowthForecast);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating growth forecast");
            return new GrowthForecastDto
            {
                Status = GrowthForecastStatus.LowSignal,
                ProjectedGrowthPercent = 0,
                ConfidenceInterval = 25,
                Trend = "stable",
                Timeframe = timeframe,
                KeyDrivers = new List<string> { "Error calculating forecast" },
                GeneratedAt = DateTime.UtcNow
            };
        }
    }
}
