using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Prometheus;
using SailNexus.Data;
using SailNexus.DTOs.Market;
using SailNexus.Models.Analytics;
using SailNexus.Models.Catalog;
using SailNexus.Monitoring;
using SailNexus.Services.Analytics;
using SailNexus.Services.DomainEvents;
using SailNexus.Services.Market;

namespace SailNexus.Jobs;

/// <summary>
/// Rolling market-trend aggregation. Partitions active listings by
/// make/model/region and upserts pre-computed 30-day and 90-day rolling
/// windows into the <see cref="MarketTrend"/> table, keyed on the same
/// <see cref="MarketSegmentKey"/> the request-time
/// <see cref="MarketStatisticsCalculator"/> uses. Runs every 3 hours on
/// the <c>analytics</c> queue.
/// </summary>
public class MarketTrendAggregationJob
{
    private const int MinActiveListings = 5;

    private static readonly (string Label, int Days)[] Windows =
    {
        ("Rolling30d", 30),
        ("Rolling90d", 90),
    };

    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketTrendAggregationJob> _logger;
    private readonly IAnalyticsCacheInvalidator _cacheInvalidator;
    private readonly ICatalogDomainEventPublisher _domainEvents;
    private readonly IOutboxNotifier _outboxNotifier;

    public MarketTrendAggregationJob(
        SailboatNexusContext context,
        ILogger<MarketTrendAggregationJob> logger,
        IAnalyticsCacheInvalidator cacheInvalidator,
        ICatalogDomainEventPublisher domainEvents,
        IOutboxNotifier outboxNotifier)
    {
        _context = context;
        _logger = logger;
        _cacheInvalidator = cacheInvalidator;
        _domainEvents = domainEvents;
        _outboxNotifier = outboxNotifier;
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("analytics")]
    [DisableConcurrentExecution(timeoutInSeconds: 1800)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        using var timer = AnalyticsMetrics.JobDurationSeconds.WithLabels("MarketTrendAggregation").NewTimer();
        try
        {
            await ExecuteCoreAsync(cancellationToken);
            await _cacheInvalidator.InvalidateMarketWideAsync(cancellationToken);
        }
        catch
        {
            AnalyticsMetrics.JobErrorsTotal.WithLabels("MarketTrendAggregation").Inc();
            throw;
        }
    }

    private async Task ExecuteCoreAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        var listings = await _context.BoatListings
            .AsNoTracking()
            .Where(bl => bl.IsActive)
            .Select(bl => new ListingSnapshot(
                bl.Id,
                bl.Price,
                bl.LengthOverall,
                bl.FirstSeenDate,
                bl.SoldDate,
                bl.City,
                bl.State,
                bl.Make,
                bl.Model))
            .ToListAsync(cancellationToken);

        var segments = listings
            .Where(l => !string.IsNullOrWhiteSpace(l.Make) && !string.IsNullOrWhiteSpace(l.Model))
            .GroupBy(l => new SegmentKeyFields(
                l.Make!,
                l.Model!,
                LengthBucketFt(l.LengthOverall),
                RegionOf(l.City, l.State)))
            .Where(g => g.Count() >= MinActiveListings)
            .ToList();

        if (segments.Count == 0)
        {
            _logger.LogInformation("MarketTrendAggregationJob: no segments met the minimum threshold");
            return;
        }

        var listingIds = segments.SelectMany(s => s.Select(x => x.Id)).Distinct().ToArray();
        var earliestWindow = now.AddDays(-Windows.Max(w => w.Days));
        var history = await _context.PriceHistories
            .AsNoTracking()
            .Where(ph => listingIds.Contains(ph.BoatListingId) && ph.RecordedDate >= earliestWindow)
            .Select(ph => new PriceHistoryPoint(ph.BoatListingId, ph.Price, ph.RecordedDate))
            .ToListAsync(cancellationToken);

        var historyByListing = history
            .GroupBy(h => h.BoatListingId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.RecordedDate).ToList());

        var upserted = 0;
        var eventsStaged = 0;
        foreach (var segment in segments)
        {
            var key = segment.Key;
            var query = new MarketQuery(
                MinPrice: null,
                MaxPrice: null,
                MinLengthFt: null,
                MaxLengthFt: null,
                Make: key.Make,
                Model: key.Model,
                Locations: new[] { key.Region },
                TopCount: 5);
            var segmentKey = MarketSegmentKey.Compute(query);

            foreach (var window in Windows)
            {
                var windowStart = now.AddDays(-window.Days);
                var row = BuildTrend(segment.Key, segment.ToList(), segmentKey, window, windowStart, now, historyByListing);
                var previousActiveListingCount = await UpsertTrend(row, cancellationToken);
                upserted++;

                StageMarketSegmentAggregated(row, segmentKey, window, previousActiveListingCount, now);
                eventsStaged++;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        if (eventsStaged > 0)
        {
            _outboxNotifier.KickDrain();
        }
        _logger.LogInformation(
            "MarketTrendAggregationJob: upserted {Rows} rolling-trend rows across {Segments} segments ({Events} domain events staged)",
            upserted, segments.Count, eventsStaged);
    }

    /// <summary>
    /// Returns the previous <c>ActiveListingCount</c> for the segment×window pair
    /// (null when this is the first time we've seen the segment), so the caller
    /// can compute the inventory delta for the staged outbox event.
    /// </summary>
    private async Task<int?> UpsertTrend(MarketTrend row, CancellationToken ct)
    {
        var existing = await _context.MarketTrends
            .Where(t => t.SegmentKey == row.SegmentKey && t.PeriodType == row.PeriodType)
            .OrderByDescending(t => t.TrendDate)
            .FirstOrDefaultAsync(ct);

        if (existing is null)
        {
            await _context.MarketTrends.AddAsync(row, ct);
            return null;
        }

        var previousActiveListingCount = existing.ActiveListingCount;

        existing.Make = row.Make;
        existing.Model = row.Model;
        existing.LengthRange = row.LengthRange;
        existing.Region = row.Region;
        existing.AveragePrice = row.AveragePrice;
        existing.MedianPrice = row.MedianPrice;
        existing.AveragePricePerFoot = row.AveragePricePerFoot;
        existing.MinPrice = row.MinPrice;
        existing.MaxPrice = row.MaxPrice;
        existing.PriceChangePercent = row.PriceChangePercent;
        existing.PriceChangeAmount = row.PriceChangeAmount;
        existing.ActiveListingCount = row.ActiveListingCount;
        existing.SoldListingCount = row.SoldListingCount;
        existing.AverageDaysOnMarket = row.AverageDaysOnMarket;
        existing.InventoryVelocity = row.InventoryVelocity;
        existing.PriceVolatility = row.PriceVolatility;
        existing.DemandScore = row.DemandScore;
        existing.TrendDate = row.TrendDate;
        existing.PeriodStart = row.PeriodStart;
        existing.PeriodEnd = row.PeriodEnd;

        return previousActiveListingCount;
    }

    /// <summary>
    /// Stage a <see cref="CatalogEventType.MarketSegmentAggregated"/> outbox row
    /// for the MarketWatch matcher. Payload carries the trend deltas that the
    /// matcher's threshold logic compares against subscriber criteria.
    /// </summary>
    private void StageMarketSegmentAggregated(
        MarketTrend row,
        string segmentKey,
        (string Label, int Days) window,
        int? previousActiveListingCount,
        DateTime now)
    {
        var inventoryChangePct = (previousActiveListingCount is > 0)
            ? Math.Round(
                ((decimal)(row.ActiveListingCount - previousActiveListingCount.Value) / previousActiveListingCount.Value) * 100m,
                2)
            : 0m;

        var payload = JsonSerializer.Serialize(new
        {
            segmentKey,
            windowDays = window.Days,
            periodLabel = window.Label,
            medianPriceChangePct = row.PriceChangePercent,
            inventoryChangePct,
            listingCount = row.ActiveListingCount,
            medianPrice = row.MedianPrice,
        });

        _domainEvents.Stage(new CatalogDomainEvent
        {
            EventType = CatalogEventType.MarketSegmentAggregated,
            SegmentKey = segmentKey,
            OccurredAt = now,
            PayloadJson = payload,
        });
    }

    private static MarketTrend BuildTrend(
        SegmentKeyFields key,
        List<ListingSnapshot> rows,
        string segmentKey,
        (string Label, int Days) window,
        DateTime windowStart,
        DateTime now,
        Dictionary<int, List<PriceHistoryPoint>> historyByListing)
    {
        var prices = rows.Select(r => r.Price).OrderBy(p => p).ToList();
        var lengths = rows.Where(r => r.LengthOverall.HasValue)
            .Select(r => r.LengthOverall!.Value)
            .ToList();

        var avg = prices.Average();
        var median = Percentile(prices, 0.5m);
        var min = prices.First();
        var max = prices.Last();
        var avgLength = lengths.Count > 0 ? lengths.Average() : 0m;
        var pricePerFoot = avgLength > 0 ? avg / avgLength : 0m;

        var variance = prices.Sum(p => (p - avg) * (p - avg)) / prices.Count;
        var stddev = (decimal)Math.Sqrt((double)variance);

        var changes = new List<decimal>();
        var changeAmounts = new List<decimal>();
        foreach (var listing in rows)
        {
            if (!historyByListing.TryGetValue(listing.Id, out var listingHistory)) continue;
            var inWindow = listingHistory.Where(h => h.RecordedDate >= windowStart).ToList();
            if (inWindow.Count < 2) continue;
            var first = inWindow.First().Price;
            var last = inWindow.Last().Price;
            if (first <= 0) continue;
            changes.Add(((last - first) / first) * 100m);
            changeAmounts.Add(last - first);
        }

        var pricePct = changes.Count > 0 ? Math.Round(changes.Average(), 2) : 0m;
        var priceAmt = changeAmounts.Count > 0 ? Math.Round(changeAmounts.Average(), 2) : 0m;

        var sold = rows.Count(r => r.SoldDate.HasValue && r.SoldDate.Value >= windowStart);
        var velocity = rows.Count > 0
            ? Math.Round((decimal)sold / rows.Count, 4)
            : 0m;

        var avgDom = (int)Math.Round(
            rows.Select(r => (decimal)Math.Max(0, (now - r.FirstSeenDate).TotalDays)).Average());

        var demandScore = Math.Min(100m, (velocity * 200m) + Math.Max(0m, 100m - avgDom));

        return new MarketTrend
        {
            Make = key.Make,
            Model = key.Model,
            LengthRange = key.LengthBucket,
            Region = key.Region,
            SegmentKey = segmentKey,
            AveragePrice = Math.Round(avg, 2),
            MedianPrice = Math.Round(median, 2),
            AveragePricePerFoot = Math.Round(pricePerFoot, 2),
            MinPrice = min,
            MaxPrice = max,
            PriceChangePercent = pricePct,
            PriceChangeAmount = priceAmt,
            ActiveListingCount = rows.Count,
            SoldListingCount = sold,
            AverageDaysOnMarket = avgDom,
            InventoryVelocity = velocity,
            PriceVolatility = Math.Round(stddev, 2),
            DemandScore = Math.Round(demandScore, 2),
            PeriodType = window.Label,
            PeriodStart = windowStart,
            PeriodEnd = now,
            TrendDate = now,
        };
    }

    private static string LengthBucketFt(decimal? lengthFt)
    {
        if (!lengthFt.HasValue || lengthFt.Value <= 0) return "unknown";
        var bucket = (int)(lengthFt.Value / 5) * 5;
        return $"{bucket}-{bucket + 5}ft";
    }

    private static string RegionOf(string? city, string? state)
    {
        if (!string.IsNullOrWhiteSpace(state)) return state.Trim();
        if (!string.IsNullOrWhiteSpace(city)) return city.Trim();
        return "unknown";
    }

    private static decimal Percentile(List<decimal> sorted, decimal p)
    {
        if (sorted.Count == 0) return 0m;
        if (sorted.Count == 1) return sorted[0];
        var idx = (decimal)(sorted.Count - 1) * p;
        var lower = (int)Math.Floor(idx);
        var upper = (int)Math.Ceiling(idx);
        if (lower == upper) return sorted[lower];
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (idx - lower);
    }

    private sealed record ListingSnapshot(
        int Id,
        decimal Price,
        decimal? LengthOverall,
        DateTime FirstSeenDate,
        DateTime? SoldDate,
        string? City,
        string? State,
        string? Make,
        string? Model);

    private sealed record PriceHistoryPoint(int BoatListingId, decimal Price, DateTime RecordedDate);

    private sealed record SegmentKeyFields(string Make, string Model, string LengthBucket, string Region);
}
