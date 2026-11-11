using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Market;

namespace SailNexus.Services.Market;

public sealed class MarketStatisticsCalculator : IMarketStatisticsCalculator
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketStatisticsCalculator> _logger;

    private const int MinBucketSize = 5;
    private const int Window30Days = -30;
    private const int Window60Days = -60;
    private const int Window90Days = -90;
    private const string UnknownLocation = "Unknown";

    // Demand score weights — favor harder conversion signals over raw views.
    private const decimal ViewWeight = 1m;
    private const decimal FavoriteWeight = 4m;
    private const decimal InquiryWeight = 15m;
    private const decimal ShowingWeight = 20m;
    private const decimal FinancingWeight = 10m;
    private const decimal DemandSoftCapPerListing = 25m;
    private const decimal MaxDemandScore = 100m;

    public MarketStatisticsCalculator(
        SailboatNexusContext context,
        ILogger<MarketStatisticsCalculator> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<MarketStatistics> ComputeAsync(MarketQuery query, CancellationToken cancellationToken)
    {
        var segmentKey = MarketSegmentKey.Compute(query);
        var now = DateTime.UtcNow;
        var window30d = now.AddDays(Window30Days);
        var window60d = now.AddDays(Window60Days);
        var window90d = now.AddDays(Window90Days);

        var baseQuery = _context.BoatListings
            .AsNoTracking()
            .Where(bl => bl.IsActive);

        if (query.MinPrice.HasValue) baseQuery = baseQuery.Where(bl => bl.Price >= query.MinPrice.Value);
        if (query.MaxPrice.HasValue) baseQuery = baseQuery.Where(bl => bl.Price <= query.MaxPrice.Value);
        if (query.MinLengthFt.HasValue) baseQuery = baseQuery.Where(bl => bl.LengthOverall >= query.MinLengthFt.Value);
        if (query.MaxLengthFt.HasValue) baseQuery = baseQuery.Where(bl => bl.LengthOverall <= query.MaxLengthFt.Value);
        if (!string.IsNullOrWhiteSpace(query.Make)) baseQuery = baseQuery.Where(bl => bl.Make == query.Make);
        if (!string.IsNullOrWhiteSpace(query.Model)) baseQuery = baseQuery.Where(bl => bl.Model == query.Model);
        if (query.Locations is { Count: > 0 })
        {
            var locs = query.Locations.ToArray();
            baseQuery = baseQuery.Where(bl =>
                (bl.City != null && locs.Contains(bl.City)) ||
                (bl.State != null && locs.Contains(bl.State)));
        }

        var rows = await baseQuery
            .Select(bl => new ListingRow(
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

        if (rows.Count == 0)
        {
            return Empty(segmentKey, now);
        }

        var prices = rows.Select(r => r.Price).OrderBy(p => p).ToList();
        var domDays = rows.Select(r => Math.Max(0, (int)(now - r.FirstSeenDate).TotalDays)).OrderBy(d => d).ToList();

        var avg = prices.Average();
        var median = Percentile(prices, 0.5m);
        var p25 = Percentile(prices, 0.25m);
        var p75 = Percentile(prices, 0.75m);
        var min = prices.First();
        var max = prices.Last();
        var avgDom = (int)Math.Round(domDays.Average());
        var medDom = Percentile(domDays.Select(d => (decimal)d).ToList(), 0.5m);

        var listingIds = rows.Select(r => r.Id).ToArray();

        // Price history trend — listing-weighted average of each listing's
        // rolling window price change. Skip listings without priced history.
        var (pct30d, pct90d, priceDrops30d) = await ComputePriceTrends(listingIds, window30d, window90d, cancellationToken);

        // Inventory trend — new listings vs. prior equivalent period.
        var newListings30d = rows.Count(r => r.FirstSeenDate >= window30d);
        var newListingsPrior = rows.Count(r => r.FirstSeenDate < window30d && r.FirstSeenDate >= window60d);
        decimal? inventoryChange30d = newListingsPrior > 0
            ? Math.Round(((decimal)(newListings30d - newListingsPrior) / newListingsPrior) * 100m, 1)
            : null;

        var sold30d = rows.Count(r => r.SoldDate.HasValue && r.SoldDate.Value >= window30d);
        decimal? salesVelocity = rows.Count > 0
            ? Math.Round((decimal)sold30d, 1)
            : null;

        var top = Math.Max(1, query.TopCount);
        var topLocations = BuildTopLocations(rows, top, now);
        var topMakeModels = BuildTopMakeModels(rows, top);

        var demand = await ComputeDemand(listingIds, window30d, cancellationToken);

        return new MarketStatistics(
            TotalActiveListings: rows.Count,
            AveragePrice: Math.Round(avg, 2),
            MedianPrice: Math.Round(median, 2),
            P25Price: Math.Round(p25, 2),
            P75Price: Math.Round(p75, 2),
            MinPrice: min,
            MaxPrice: max,
            AverageDaysOnMarket: avgDom,
            MedianDaysOnMarket: (int)medDom,
            PriceChangePct30d: pct30d,
            PriceChangePct90d: pct90d,
            NewListingsLast30d: newListings30d,
            NewListingsPriorPeriod: newListingsPrior,
            InventoryChangePct30d: inventoryChange30d,
            PriceDropsLast30d: priceDrops30d,
            ListingsSoldLast30d: sold30d,
            SalesVelocityPerMonth: salesVelocity,
            TopLocations: topLocations,
            TopMakeModels: topMakeModels,
            Demand: demand,
            SegmentKey: segmentKey,
            DataPointCount: rows.Count,
            ComputedAtUtc: now);
    }

    private async Task<(decimal? Pct30d, decimal? Pct90d, int PriceDrops30d)> ComputePriceTrends(
        int[] listingIds,
        DateTime window30d,
        DateTime window90d,
        CancellationToken ct)
    {
        if (listingIds.Length == 0) return (null, null, 0);

        var history = await _context.PriceHistories
            .AsNoTracking()
            .Where(ph => listingIds.Contains(ph.BoatListingId) && ph.RecordedDate >= window90d)
            .Select(ph => new { ph.BoatListingId, ph.Price, ph.RecordedDate })
            .ToListAsync(ct);

        if (history.Count == 0) return (null, null, 0);

        decimal? Pct(DateTime since)
        {
            var perListing = history
                .Where(h => h.RecordedDate >= since)
                .GroupBy(h => h.BoatListingId)
                .Select(g =>
                {
                    var ordered = g.OrderBy(x => x.RecordedDate).ToList();
                    var first = ordered.First().Price;
                    var last = ordered.Last().Price;
                    if (first <= 0) return (decimal?)null;
                    return ((last - first) / first) * 100m;
                })
                .Where(v => v.HasValue)
                .Select(v => v!.Value)
                .ToList();

            if (perListing.Count < MinBucketSize) return null;
            return Math.Round(perListing.Average(), 1);
        }

        var drops30d = history
            .Where(h => h.RecordedDate >= window30d)
            .GroupBy(h => h.BoatListingId)
            .Count(g =>
            {
                var ordered = g.OrderBy(x => x.RecordedDate).ToList();
                return ordered.Last().Price < ordered.First().Price;
            });

        return (Pct(window30d), Pct(window90d), drops30d);
    }

    private async Task<MarketDemandBreakdown> ComputeDemand(
        int[] listingIds,
        DateTime window30d,
        CancellationToken ct)
    {
        if (listingIds.Length == 0) return new MarketDemandBreakdown();

        var views = await _context.UserBoatViews
            .AsNoTracking()
            .Where(v => listingIds.Contains(v.BoatListingId) && v.ViewedAt >= window30d)
            .CountAsync(ct);

        var favorites = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => listingIds.Contains(f.BoatListingId) && f.CreatedDate >= window30d)
            .CountAsync(ct);

        var inquiries = await _context.BrokerInquiries
            .AsNoTracking()
            .Where(i => listingIds.Contains(i.BoatListingId) && i.SentDate >= window30d)
            .CountAsync(ct);

        var showings = await _context.ShowingRequests
            .AsNoTracking()
            .Where(s => listingIds.Contains(s.BoatListingId) && s.RequestDate >= window30d)
            .CountAsync(ct);

        var financing = await _context.FinancingInquiries
            .AsNoTracking()
            .Where(f => listingIds.Contains(f.BoatListingId) && f.RequestDate >= window30d)
            .CountAsync(ct);

        // Normalize a demand score 0-100 using a soft cap based on active
        // listing count — each active listing "expects" a few views per
        // month plus scattered inquiry signals. The weights favor harder
        // conversion signals (inquiries/showings/financing) over raw views.
        var listingCount = listingIds.Length;
        decimal weighted =
            (decimal)views * ViewWeight +
            (decimal)favorites * FavoriteWeight +
            (decimal)inquiries * InquiryWeight +
            (decimal)showings * ShowingWeight +
            (decimal)financing * FinancingWeight;
        var softCap = Math.Max(1m, listingCount * DemandSoftCapPerListing);
        var score = Math.Min(MaxDemandScore, Math.Round((weighted / softCap) * MaxDemandScore, 1));

        return new MarketDemandBreakdown
        {
            Score = score,
            TotalViewsLast30d = views,
            TotalFavoritesLast30d = favorites,
            BrokerInquiriesLast30d = inquiries,
            ShowingRequestsLast30d = showings,
            FinancingInquiriesLast30d = financing,
        };
    }

    private static List<TopLocationStat> BuildTopLocations(List<ListingRow> rows, int top, DateTime now)
    {
        return rows
            .Where(r => !string.IsNullOrWhiteSpace(r.City) || !string.IsNullOrWhiteSpace(r.State))
            .GroupBy(r => FormatLocation(r.City, r.State))
            .Select(g =>
            {
                var dom = g.Select(x => (decimal)Math.Max(0, (int)(now - x.FirstSeenDate).TotalDays))
                    .OrderBy(d => d)
                    .ToList();
                return new TopLocationStat(
                    Location: g.Key,
                    Count: g.Count(),
                    AveragePrice: Math.Round(g.Average(x => x.Price), 2),
                    MedianDaysOnMarket: (int)Percentile(dom, 0.5m));
            })
            .OrderByDescending(l => l.Count)
            .Take(top)
            .ToList();
    }

    private static List<TopMakeModelStat> BuildTopMakeModels(List<ListingRow> rows, int top)
    {
        return rows
            .Where(r => !string.IsNullOrWhiteSpace(r.Make) && !string.IsNullOrWhiteSpace(r.Model))
            .GroupBy(r => (r.Make!, r.Model!))
            .Select(g =>
            {
                var prices = g.Select(x => x.Price).OrderBy(p => p).ToList();
                return new TopMakeModelStat(
                    Make: g.Key.Item1,
                    Model: g.Key.Item2,
                    Count: g.Count(),
                    MedianPrice: Math.Round(Percentile(prices, 0.5m), 2),
                    PriceChangePct90d: null);
            })
            .OrderByDescending(s => s.Count)
            .Take(top)
            .ToList();
    }

    private static string FormatLocation(string? city, string? state)
    {
        if (!string.IsNullOrWhiteSpace(city) && !string.IsNullOrWhiteSpace(state))
            return $"{city}, {state}";
        return city ?? state ?? UnknownLocation;
    }

    private static decimal Percentile(List<decimal> sortedAscending, decimal p)
    {
        if (sortedAscending.Count == 0) return 0m;
        if (sortedAscending.Count == 1) return sortedAscending[0];
        var idx = (decimal)(sortedAscending.Count - 1) * p;
        var lower = (int)Math.Floor(idx);
        var upper = (int)Math.Ceiling(idx);
        if (lower == upper) return sortedAscending[lower];
        var fraction = idx - lower;
        return sortedAscending[lower] + (sortedAscending[upper] - sortedAscending[lower]) * fraction;
    }

    private static MarketStatistics Empty(string segmentKey, DateTime now) => new(
        TotalActiveListings: 0,
        AveragePrice: 0,
        MedianPrice: 0,
        P25Price: 0,
        P75Price: 0,
        MinPrice: 0,
        MaxPrice: 0,
        AverageDaysOnMarket: 0,
        MedianDaysOnMarket: 0,
        PriceChangePct30d: null,
        PriceChangePct90d: null,
        NewListingsLast30d: 0,
        NewListingsPriorPeriod: 0,
        InventoryChangePct30d: null,
        PriceDropsLast30d: 0,
        ListingsSoldLast30d: 0,
        SalesVelocityPerMonth: null,
        TopLocations: Array.Empty<TopLocationStat>(),
        TopMakeModels: Array.Empty<TopMakeModelStat>(),
        Demand: new MarketDemandBreakdown(),
        SegmentKey: segmentKey,
        DataPointCount: 0,
        ComputedAtUtc: now);

    private sealed record ListingRow(
        int Id,
        decimal Price,
        decimal? LengthOverall,
        DateTime FirstSeenDate,
        DateTime? SoldDate,
        string? City,
        string? State,
        string? Make,
        string? Model);
}
