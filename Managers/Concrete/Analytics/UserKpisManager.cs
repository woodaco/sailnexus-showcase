using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract.Analytics;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Returns the four user-scoped KPI tiles rendered in the persistent header
/// above the analytics tabs (Watchlist value, Best Deal, Alerts this week,
/// Market Direction). Split out of the old god <c>AnalyticsManager.UserKpis</c>
/// partial (T-0688 Wave C).
/// </summary>
public sealed class UserKpisManager : IUserKpisManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<UserKpisManager> _logger;

    public UserKpisManager(
        SailboatNexusContext context,
        ILogger<UserKpisManager> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<UserKpisDto> GetUserKpisAsync(int userId, CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var thirtyDaysAgo = nowUtc.AddDays(-30);
        var sevenDaysAgo = nowUtc.AddDays(-7);

        var kpis = new UserKpisDto { ComputedAt = nowUtc };

        // ---- Watchlist KPI ----
        var favoriteBoatIds = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Select(f => f.BoatListingId)
            .ToListAsync(cancellationToken);

        kpis.Watchlist.Count = favoriteBoatIds.Count;

        if (favoriteBoatIds.Count > 0)
        {
            var currentPrices = await _context.BoatListings
                .AsNoTracking()
                .Where(b => favoriteBoatIds.Contains(b.Id) && b.IsActive && !b.IsDeleted)
                .Select(b => b.Price)
                .ToListAsync(cancellationToken);

            kpis.Watchlist.CurrentTotalValue = currentPrices.Sum();

            // Sum of price as of 30 days ago — last PriceHistory row at or
            // before that date, falling back to the current price.
            var anchors = await _context.PriceHistories
                .AsNoTracking()
                .Where(p => favoriteBoatIds.Contains(p.BoatListingId) && p.RecordedDate <= thirtyDaysAgo)
                .GroupBy(p => p.BoatListingId)
                .Select(g => new
                {
                    BoatListingId = g.Key,
                    AnchorPrice = g.OrderByDescending(x => x.RecordedDate).First().Price
                })
                .ToDictionaryAsync(x => x.BoatListingId, x => x.AnchorPrice, cancellationToken);

            var listingsForAnchor = await _context.BoatListings
                .AsNoTracking()
                .Where(b => favoriteBoatIds.Contains(b.Id) && b.IsActive && !b.IsDeleted)
                .Select(b => new { b.Id, b.Price })
                .ToListAsync(cancellationToken);

            decimal anchorTotal = 0m;
            foreach (var l in listingsForAnchor)
            {
                anchorTotal += anchors.TryGetValue(l.Id, out var a) ? a : l.Price;
            }

            kpis.Watchlist.ValueThirtyDaysAgo = anchorTotal;
            kpis.Watchlist.DeltaAbsolute = kpis.Watchlist.CurrentTotalValue - anchorTotal;
            if (anchorTotal > 0m)
            {
                kpis.Watchlist.DeltaPercent = Math.Round(
                    (kpis.Watchlist.CurrentTotalValue - anchorTotal) / anchorTotal * 100m,
                    2);
            }
        }

        // ---- Best Deal KPI ----
        // Prefer a real DealScore winner. If no listings have been scored
        // yet (fresh DB, scoring job not run), fall back to the lowest-
        // price-per-foot active listing so the hero tile is never stuck
        // on an em-dash while real inventory is available.
        var scoredBestDeal = await _context.BoatListings
            .AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted && b.DealScore != null && b.DealScore > 0m)
            .OrderByDescending(b => b.DealScore)
            .Select(b => new
            {
                b.Id,
                b.Title,
                b.Make,
                b.Model,
                b.Year,
                b.Price,
                b.DealScore,
                b.MainImageUrl,
                IsScored = true
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (scoredBestDeal != null)
        {
            kpis.BestDeal = new BestDealKpi
            {
                BoatListingId = scoredBestDeal.Id,
                Title = scoredBestDeal.Title,
                Make = scoredBestDeal.Make,
                Model = scoredBestDeal.Model,
                Year = scoredBestDeal.Year,
                Price = scoredBestDeal.Price,
                DealScore = scoredBestDeal.DealScore ?? 0m,
                PrimaryImageUrl = scoredBestDeal.MainImageUrl,
                MatchedSavedSearch = false
            };
        }
        else
        {
            // Fallback: lowest $/ft active listing with a known length.
            // Materialize a small candidate set (priced + lengthed) and
            // pick client-side because EF can't translate the division
            // to SQL cleanly across all providers.
            var candidates = await _context.BoatListings
                .AsNoTracking()
                .Where(b => b.IsActive && !b.IsDeleted
                    && b.Price > 0m
                    && b.LengthOverall != null && b.LengthOverall > 0m)
                .OrderByDescending(b => b.LastUpdatedDate)
                .Take(50)
                .Select(b => new
                {
                    b.Id,
                    b.Title,
                    b.Make,
                    b.Model,
                    b.Year,
                    b.Price,
                    b.LengthOverall,
                    b.MainImageUrl
                })
                .ToListAsync(cancellationToken);

            var fallback = candidates
                .Where(c => c.LengthOverall.HasValue && c.LengthOverall.Value > 0m)
                .OrderBy(c => c.Price / c.LengthOverall!.Value)
                .FirstOrDefault();

            if (fallback != null)
            {
                kpis.BestDeal = new BestDealKpi
                {
                    BoatListingId = fallback.Id,
                    Title = fallback.Title,
                    Make = fallback.Make,
                    Model = fallback.Model,
                    Year = fallback.Year,
                    Price = fallback.Price,
                    // Score = 0 signals "unscored fallback" to the UI.
                    DealScore = 0m,
                    PrimaryImageUrl = fallback.MainImageUrl,
                    MatchedSavedSearch = false
                };
            }
        }

        // ---- Alerts KPI ----
        kpis.Alerts.MatchesThisWeek = await _context.NotificationEvents
            .AsNoTracking()
            .Where(n => n.UserId == userId && n.CreatedAt >= sevenDaysAgo && n.RolledUpIntoId == null)
            .CountAsync(cancellationToken);

        kpis.Alerts.ActiveSubscriptions = await _context.AlertSubscriptions
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .CountAsync(cancellationToken);

        // ---- Market Direction KPI ----
        // Pick the largest saved search (broadest filter set) as the
        // representative segment. If it doesn't have enough price history
        // to compute a real 30d move, fall back to the full market so the
        // tile always shows something meaningful.
        var savedSearches = await _context.SavedSearches
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.IsActive)
            .Select(s => new { s.Id, s.Name, s.Make, s.Model, s.MinLength, s.MaxLength })
            .ToListAsync(cancellationToken);

        var primarySaved = savedSearches.FirstOrDefault();
        var direction = await ComputeMarketDirectionAsync(primarySaved, thirtyDaysAgo, nowUtc);

        // Fallback: if the saved-search segment didn't produce a usable delta,
        // try again unfiltered. Label reflects which source we used.
        if (direction.ThirtyDayPercent == null && primarySaved != null)
        {
            var fallback = await ComputeMarketDirectionAsync(null, thirtyDaysAgo, nowUtc);
            if (fallback.ThirtyDayPercent != null)
            {
                direction = fallback;
                direction.SegmentLabel = "All market";
            }
        }

        kpis.MarketDirection = direction;

        return kpis;
    }

    private async Task<MarketDirectionKpi> ComputeMarketDirectionAsync(
        dynamic? savedSearch,
        DateTime windowStart,
        DateTime windowEnd, CancellationToken cancellationToken = default)
    {
        var direction = new MarketDirectionKpi { SegmentLabel = "All market" };

        if (savedSearch != null)
        {
            direction.SegmentLabel = (string)savedSearch.Name;
            direction.SavedSearchId = (int)savedSearch.Id;
        }

        // Build the segment query
        IQueryable<PriceHistorySnapshot> Build()
        {
            var q = _context.PriceHistories
                .AsNoTracking()
                .Where(p => p.RecordedDate >= windowStart && p.RecordedDate <= windowEnd)
                .Join(
                    _context.BoatListings.Where(b => b.IsActive && !b.IsDeleted),
                    p => p.BoatListingId,
                    b => b.Id,
                    (p, b) => new PriceHistorySnapshot
                    {
                        BoatListingId = p.BoatListingId,
                        Price = p.Price,
                        RecordedDate = p.RecordedDate,
                        Make = b.Make,
                        Model = b.Model,
                        LengthOverall = b.LengthOverall
                    });

            if (savedSearch != null)
            {
                string? make = savedSearch.Make;
                string? model = savedSearch.Model;
                decimal? minLen = savedSearch.MinLength;
                decimal? maxLen = savedSearch.MaxLength;

                if (!string.IsNullOrWhiteSpace(make))
                    q = q.Where(s => s.Make == make);
                if (!string.IsNullOrWhiteSpace(model))
                    q = q.Where(s => s.Model == model);
                if (minLen.HasValue)
                    q = q.Where(s => s.LengthOverall != null && s.LengthOverall >= minLen);
                if (maxLen.HasValue)
                    q = q.Where(s => s.LengthOverall != null && s.LengthOverall <= maxLen);
            }

            return q;
        }

        var snapshots = await Build().ToListAsync(cancellationToken);
        direction.SampleSize = snapshots.Select(s => s.BoatListingId).Distinct().Count();

        if (snapshots.Count < 2 || direction.SampleSize == 0)
        {
            return direction;
        }

        var midpoint = windowStart.AddTicks((windowEnd - windowStart).Ticks / 2);
        var earlier = snapshots.Where(s => s.RecordedDate < midpoint).ToList();
        var later = snapshots.Where(s => s.RecordedDate >= midpoint).ToList();

        if (earlier.Count == 0 || later.Count == 0) return direction;

        var earlyMedian = Median(earlier.Select(s => s.Price).ToList());
        var lateMedian = Median(later.Select(s => s.Price).ToList());
        if (earlyMedian <= 0m) return direction;

        direction.ThirtyDayPercent = Math.Round((lateMedian - earlyMedian) / earlyMedian * 100m, 2);
        return direction;
    }

    private static decimal Median(List<decimal> values)
    {
        if (values.Count == 0) return 0m;
        var sorted = values.OrderBy(v => v).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 0 ? (sorted[mid - 1] + sorted[mid]) / 2m : sorted[mid];
    }

    private sealed class PriceHistorySnapshot
    {
        public int BoatListingId { get; set; }
        public decimal Price { get; set; }
        public DateTime RecordedDate { get; set; }
        public string? Make { get; set; }
        public string? Model { get; set; }
        public decimal? LengthOverall { get; set; }
    }
}
