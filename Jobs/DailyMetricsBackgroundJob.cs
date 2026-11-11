using Hangfire;
using Microsoft.EntityFrameworkCore;
using Prometheus;
using SailNexus.Data;
using SailNexus.Models.Analytics;
using SailNexus.Monitoring;
using SailNexus.Services.Analytics;

namespace SailNexus.Jobs;

/// <summary>
/// Background job for computing and storing daily market metrics.
/// Aggregates BoatListing data into the DailyMetrics table for historical analytics.
/// Runs daily at 2 AM UTC and supports backfill of missing dates.
/// </summary>
public class DailyMetricsBackgroundJob
{
    private readonly SailboatNexusContext _dbContext;
    private readonly ILogger<DailyMetricsBackgroundJob> _logger;
    private readonly IAnalyticsCacheInvalidator _cacheInvalidator;

    private const int BACKFILL_DAYS = 90;

    public DailyMetricsBackgroundJob(
        SailboatNexusContext dbContext,
        ILogger<DailyMetricsBackgroundJob> logger,
        IAnalyticsCacheInvalidator cacheInvalidator)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheInvalidator = cacheInvalidator ?? throw new ArgumentNullException(nameof(cacheInvalidator));
    }

    /// <summary>
    /// Compute and store daily metrics for today. On first run, backfills past 90 days.
    /// </summary>
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 120 })]
    [Queue("maintenance")]
    public async Task ComputeDailyMetricsAsync()
    {
        _logger.LogInformation("Starting daily metrics computation");

        using var timer = AnalyticsMetrics.JobDurationSeconds.WithLabels("DailyMetrics").NewTimer();
        try
        {
            var today = DateTime.UtcNow.Date;

            // Check if we need to backfill (no rows at all means first run)
            var hasAnyRows = await _dbContext.DailyMetrics.AnyAsync();

            if (!hasAnyRows)
            {
                _logger.LogInformation("No daily metrics found — backfilling past {Days} days", BACKFILL_DAYS);
                await BackfillMetricsAsync(today.AddDays(-BACKFILL_DAYS), today);
            }
            else
            {
                // Find the most recent date and fill any gaps
                var lastDate = await _dbContext.DailyMetrics
                    .OrderByDescending(m => m.Date)
                    .Select(m => m.Date)
                    .FirstOrDefaultAsync();

                var nextDate = lastDate.AddDays(1);
                if (nextDate <= today)
                {
                    await BackfillMetricsAsync(nextDate, today);
                }
                else
                {
                    _logger.LogInformation("Daily metrics are up to date through {Date}", lastDate.ToString("yyyy-MM-dd"));
                }
            }

            await _cacheInvalidator.InvalidateMarketWideAsync();
            _logger.LogInformation("Daily metrics computation completed");
        }
        catch (Exception ex)
        {
            AnalyticsMetrics.JobErrorsTotal.WithLabels("DailyMetrics").Inc();
            _logger.LogError(ex, "Error computing daily metrics");
            throw;
        }
    }

    private async Task BackfillMetricsAsync(DateTime fromDate, DateTime toDate)
    {
        _logger.LogInformation("Backfilling daily metrics from {From} to {To}",
            fromDate.ToString("yyyy-MM-dd"), toDate.ToString("yyyy-MM-dd"));

        var existingDates = await _dbContext.DailyMetrics
            .Where(m => m.Date >= fromDate && m.Date <= toDate)
            .Select(m => m.Date)
            .ToHashSetAsync();

        var datesToCompute = new List<DateTime>();
        for (var date = fromDate; date <= toDate; date = date.AddDays(1))
        {
            if (!existingDates.Contains(date))
                datesToCompute.Add(date);
        }

        if (datesToCompute.Count == 0)
            return;

        // Batch-load all needed data in a few queries instead of 6 × N queries
        var minDate = datesToCompute.Min();
        var maxDatePlusOne = datesToCompute.Max().AddDays(1);

        // 1. New listings per day (grouped by FirstSeenDate.Date)
        var newListingsByDate = await _dbContext.BoatListings
            .Where(b => !b.IsDeleted && b.FirstSeenDate >= minDate && b.FirstSeenDate < maxDatePlusOne)
            .GroupBy(b => b.FirstSeenDate.Date)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Date, x => x.Count);

        // 2. Price changes per day
        var priceChangesByDate = await _dbContext.PriceHistories
            .Where(p => p.RecordedDate >= minDate && p.RecordedDate < maxDatePlusOne)
            .GroupBy(p => p.RecordedDate.Date)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Date, x => x.Count);

        // 3. For total active listings, avg price, avg length per date - load boat summary data once
        // We need: FirstSeenDate, SoldDate, Price, LengthOverall for boats in the range
        var relevantBoats = await _dbContext.BoatListings
            .Where(b => !b.IsDeleted && b.FirstSeenDate <= maxDatePlusOne)
            .Where(b => b.SoldDate == null || b.SoldDate >= minDate)
            .Select(b => new
            {
                b.FirstSeenDate,
                b.SoldDate,
                b.Price,
                b.LengthOverall
            })
            .ToListAsync();

        var metricsToAdd = new List<DailyMetrics>();
        var now = DateTime.UtcNow;

        foreach (var date in datesToCompute)
        {
            var nextDay = date.AddDays(1);

            // Active listings as of this date
            var activeBoats = relevantBoats
                .Where(b => b.FirstSeenDate <= nextDay && (b.SoldDate == null || b.SoldDate >= date))
                .ToList();

            var totalListings = activeBoats.Count;
            var pricedBoats = activeBoats.Where(b => b.Price > 0).ToList();
            var avgPrice = pricedBoats.Any() ? pricedBoats.Average(b => b.Price) : 0m;
            var lengthBoats = activeBoats.Where(b => b.LengthOverall.HasValue && b.LengthOverall > 0).ToList();
            var avgLength = lengthBoats.Any() ? lengthBoats.Average(b => b.LengthOverall!.Value) : 0m;

            metricsToAdd.Add(new DailyMetrics
            {
                Date = date,
                TotalListings = totalListings,
                NewListings = newListingsByDate.GetValueOrDefault(date, 0),
                PriceChanges = priceChangesByDate.GetValueOrDefault(date, 0),
                AveragePrice = avgPrice,
                AverageLength = avgLength,
                CreatedDate = now,
                UpdatedDate = now
            });
        }

        if (metricsToAdd.Count > 0)
        {
            _dbContext.DailyMetrics.AddRange(metricsToAdd);
            await _dbContext.SaveChangesAsync();
            _logger.LogInformation("Inserted {Count} daily metrics rows", metricsToAdd.Count);
        }
    }
}
