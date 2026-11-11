using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract.Analytics;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Returns favorited listings whose price changed within the lookback
/// window. Both listing-level favorites and model-level favorites contribute
/// (T-0450). Split out of the old god <c>AnalyticsManager.Watchlist</c>
/// partial (T-0688 Wave C).
/// </summary>
public sealed class WatchlistMoversManager : IWatchlistMoversManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<WatchlistMoversManager> _logger;

    public WatchlistMoversManager(
        SailboatNexusContext context,
        ILogger<WatchlistMoversManager> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<List<WatchlistMoverDto>> GetWatchlistMoversAsync(int userId, int days = 30, CancellationToken cancellationToken = default)
    {
        if (days < 1) days = 1;
        if (days > 365) days = 365;

        var nowUtc = DateTime.UtcNow;
        var windowStart = nowUtc.AddDays(-days);

        // Listing-level favorites (the boat-for-sale a user starred).
        var listingFavorites = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Select(f => new { f.BoatListingId, f.CreatedDate })
            .ToListAsync(cancellationToken);

        // Boat-model favorites (e.g. "Bristol 40" — a design, not a specific
        // listing). Each model-favorite expands into every currently-active
        // listing whose Make + Model matches the favorited Boat row. T-0450:
        // before this, model-favorites were invisible to the watchlist mover
        // panel, which produced the misleading "you haven't favorited any
        // boats" empty state for users who only had model-favorites.
        var modelFavoriteBoatIds = await _context.UserFavoriteBoats
            .AsNoTracking()
            .Where(f => f.UserId == userId)
            .Select(f => f.BoatId)
            .ToListAsync(cancellationToken);

        HashSet<int> modelMatchedListingIds = new();
        if (modelFavoriteBoatIds.Count > 0)
        {
            var modelMakes = await _context.Boats
                .AsNoTracking()
                .Where(b => modelFavoriteBoatIds.Contains(b.Id))
                .Select(b => new { b.Make, b.Model })
                .ToListAsync(cancellationToken);

            if (modelMakes.Count > 0)
            {
                var makes = modelMakes.Select(m => m.Make).Distinct().ToList();
                var candidateListings = await _context.BoatListings
                    .AsNoTracking()
                    .Where(bl => bl.IsActive && !bl.IsDeleted
                              && bl.Make != null && bl.Model != null
                              && makes.Contains(bl.Make))
                    .Select(bl => new { bl.Id, bl.Make, bl.Model })
                    .ToListAsync(cancellationToken);

                var modelKeys = modelMakes
                    .Select(m => $"{m.Make}|{m.Model}")
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var c in candidateListings)
                {
                    if (modelKeys.Contains($"{c.Make}|{c.Model}"))
                    {
                        modelMatchedListingIds.Add(c.Id);
                    }
                }
            }
        }

        var favoriteIds = new HashSet<int>(listingFavorites.Select(f => f.BoatListingId));
        favoriteIds.UnionWith(modelMatchedListingIds);

        if (favoriteIds.Count == 0) return new List<WatchlistMoverDto>();

        var boatIds = favoriteIds.ToList();

        var listings = await _context.BoatListings
            .AsNoTracking()
            .Where(b => boatIds.Contains(b.Id) && b.IsActive && !b.IsDeleted)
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
                b.FirstSeenDate,
                b.LastUpdatedDate,
                b.AuthenticityScore
            })
            .ToListAsync(cancellationToken);

        // Earliest PriceHistory row at or before the window start, per listing.
        var historyInWindow = await _context.PriceHistories
            .AsNoTracking()
            .Where(p => boatIds.Contains(p.BoatListingId) && p.RecordedDate <= windowStart)
            .GroupBy(p => p.BoatListingId)
            .Select(g => new
            {
                BoatListingId = g.Key,
                AnchorPrice = g.OrderByDescending(x => x.RecordedDate).First().Price
            })
            .ToListAsync(cancellationToken);

        var anchorByBoat = historyInWindow.ToDictionary(h => h.BoatListingId, h => h.AnchorPrice);

        var movers = new List<WatchlistMoverDto>(listings.Count);

        foreach (var l in listings)
        {
            // Anchor: best available price at window start. If we have no
            // PriceHistory pre-window, the listing existed for less than the
            // window — use FirstSeenDate price as a proxy by skipping
            // (no movement is computable yet).
            if (!anchorByBoat.TryGetValue(l.Id, out var anchor)) continue;
            if (anchor <= 0m) continue;

            var delta = l.Price - anchor;
            if (delta == 0m) continue;

            var deltaPct = anchor > 0m ? delta / anchor * 100m : 0m;

            movers.Add(new WatchlistMoverDto
            {
                BoatListingId = l.Id,
                Title = l.Title,
                Make = l.Make,
                Model = l.Model,
                Year = l.Year,
                CurrentPrice = l.Price,
                PriceAtWindowStart = anchor,
                PriceDelta = delta,
                PriceDeltaPercent = Math.Round(deltaPct, 2),
                DaysOnMarket = (int)Math.Max(0, (nowUtc - l.FirstSeenDate).TotalDays),
                DealScore = l.DealScore,
                PrimaryImageUrl = l.MainImageUrl,
                LastUpdatedDate = l.LastUpdatedDate,
                FirstSeenDate = l.FirstSeenDate,
                AuthenticityScore = l.AuthenticityScore
            });
        }

        return movers
            .OrderByDescending(m => Math.Abs(m.PriceDeltaPercent))
            .ToList();
    }
}
