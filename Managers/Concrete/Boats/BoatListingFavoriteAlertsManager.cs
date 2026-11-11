using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Managers.Abstract.Boats;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Favorite-bound alert subscription surface — query existing alerts on a
/// user's favorites, create/delete per-favorite BoatWatch subscriptions,
/// create the "similar to favorites" Pro+ subscription. Behavior-preserving
/// lift from <c>BoatListingsManager.Favorites.cs</c> (#region Favorite
/// Alert Integration Methods) as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingFavoriteAlertsManager : IBoatListingFavoriteAlertsManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatListingFavoriteAlertsManager> _logger;

    public BoatListingFavoriteAlertsManager(
        SailboatNexusContext context,
        ILogger<BoatListingFavoriteAlertsManager> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Gets user's favorites with their associated alert status AND the
    /// price change since each favorite was created.
    /// </summary>
    public async Task<List<FavoriteWithAlertDto>> GetFavoritesWithAlertsAsync(int userId, CancellationToken ct = default)
    {
        var favorites = await _context.UserFavorites
            .Where(f => f.UserId == userId)
            .Include(f => f.BoatListing)
            .OrderByDescending(f => f.CreatedDate)
            .ToListAsync(ct);

        if (favorites.Count == 0)
            return new List<FavoriteWithAlertDto>();

        var userBoatWatchSubs = await _context.AlertSubscriptions
            .Where(s => s.UserId == userId
                && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch
                && s.IsActive
                && s.DeletedAt == null)
            .Select(s => new { s.Id, s.CriteriaJson })
            .ToListAsync(ct);

        var subIdByBoatListingId = new Dictionary<int, int>();
        foreach (var sub in userBoatWatchSubs)
        {
            try
            {
                // CriteriaJson is written camelCase by CriteriaSerializer.Serialize;
                // a bare Deserialize is case-sensitive, so BoatListingId came back
                // null for every row and HasAlert was always false on the feed.
                var criteria = Services.Alerts.CriteriaSerializer.DeserializeBoatWatch(sub.CriteriaJson);
                if (criteria?.BoatListingId is int bid && !subIdByBoatListingId.ContainsKey(bid))
                {
                    subIdByBoatListingId[bid] = sub.Id;
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Malformed criteria JSON — skip the subscription rather than
                // crashing the favorites list build. The bad row stays in the
                // table and can be repaired via admin tools.
            }
        }

        var favoritedBoatIds = favorites
            .Select(f => f.BoatListingId)
            .Distinct()
            .ToList();

        var priceHistoryByBoat = await _context.PriceHistories
            .Where(ph => favoritedBoatIds.Contains(ph.BoatListingId))
            .OrderBy(ph => ph.BoatListingId)
            .ThenBy(ph => ph.RecordedDate)
            .Select(ph => new { ph.BoatListingId, ph.Price, ph.RecordedDate })
            .ToListAsync(ct);

        var historyLookup = priceHistoryByBoat
            .GroupBy(ph => ph.BoatListingId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(ph => (ph.Price, ph.RecordedDate)).ToList());

        return favorites.Select(f =>
        {
            var currentPrice = f.BoatListing?.Price;
            decimal? priceWhenFavorited = null;

            if (historyLookup.TryGetValue(f.BoatListingId, out var rows) && rows.Count > 0)
            {
                var baseline = rows
                    .Where(r => r.RecordedDate <= f.CreatedDate)
                    .OrderByDescending(r => r.RecordedDate)
                    .FirstOrDefault();
                if (baseline.Price > 0)
                    priceWhenFavorited = baseline.Price;

                if (priceWhenFavorited == null)
                {
                    var firstAfter = rows
                        .Where(r => r.RecordedDate > f.CreatedDate)
                        .OrderBy(r => r.RecordedDate)
                        .FirstOrDefault();
                    if (firstAfter.Price > 0)
                        priceWhenFavorited = firstAfter.Price;
                }
            }

            if (priceWhenFavorited == null && currentPrice.HasValue && currentPrice.Value > 0)
                priceWhenFavorited = currentPrice.Value;

            decimal? priceDelta = null;
            decimal? percentDelta = null;
            if (currentPrice.HasValue && currentPrice.Value > 0
                && priceWhenFavorited.HasValue && priceWhenFavorited.Value > 0
                && currentPrice.Value != priceWhenFavorited.Value)
            {
                priceDelta = currentPrice.Value - priceWhenFavorited.Value;
                percentDelta = Math.Round(
                    (priceDelta.Value / priceWhenFavorited.Value) * 100m, 2);
            }

            var hasAlert = subIdByBoatListingId.TryGetValue(f.BoatListingId, out var subId);

            return new FavoriteWithAlertDto
            {
                Id = f.Id,
                BoatListingId = f.BoatListingId,
                BoatTitle = f.BoatListing?.Title,
                BoatMake = f.BoatListing?.Make,
                BoatModel = f.BoatListing?.Model,
                Year = f.BoatListing?.Year,
                Price = currentPrice,
                PrimaryImageUrl = f.BoatListing?.MainImageUrl,
                CreatedDate = f.CreatedDate,
                Notes = f.Notes,
                HasAlert = hasAlert,
                AlertId = hasAlert ? subId : null,
                PriceWhenFavorited = priceWhenFavorited,
                PriceChangeSinceFavorited = priceDelta,
                PriceChangePercent = percentDelta,
                Status = f.Status,
                StatusChangedAt = f.StatusChangedAt
            };
        }).ToList();
    }

    /// <summary>
    /// Creates a BoatWatch subscription (favorite mode) for a specific favorite.
    /// </summary>
    public async Task<FavoriteAlertResponse> CreateFavoriteAlertAsync(int userId, int favoriteId, CancellationToken ct = default)
    {
        var favorite = await _context.UserFavorites
            .Include(f => f.BoatListing)
            .FirstOrDefaultAsync(f => f.Id == favoriteId && f.UserId == userId, ct);

        if (favorite == null)
        {
            return new FavoriteAlertResponse { Success = false, Message = "Favorite not found" };
        }
        if (favorite.BoatListing == null)
        {
            return new FavoriteAlertResponse { Success = false, Message = "Associated boat listing not found" };
        }

        var criteria = new SailNexus.Models.Alerts.Criteria.BoatWatchCriteria
        {
            BoatListingId = favorite.BoatListingId,
            BasisPrice = favorite.BoatListing.Price,
            Mode = "favorite",
            FavoriteId = favoriteId,
            WatchAnyPriceChange = false,
            WatchListingRemoved = true,
            WatchListingReturned = true,
            WatchSellerActivity = true
        };
        var criteriaJson = Services.Alerts.CriteriaSerializer.Serialize(criteria);

        // Idempotent: return existing if already linked.
        var existing = await _context.AlertSubscriptions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.UserId == userId
                && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch
                && s.CriteriaJson == criteriaJson, ct);

        if (existing != null && existing.IsActive && existing.DeletedAt == null)
        {
            return new FavoriteAlertResponse
            {
                Success = true,
                AlertId = existing.Id,
                Message = "Alert already exists"
            };
        }
        if (existing != null)
        {
            existing.IsActive = true;
            existing.DeletedAt = null;
            existing.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);
            return new FavoriteAlertResponse
            {
                Success = true,
                AlertId = existing.Id,
                Message = "Alert reactivated"
            };
        }

        var sub = new SailNexus.Models.Alerts.AlertSubscription
        {
            UserId = userId,
            Kind = SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch,
            Name = $"Price drop: {favorite.BoatListing.Title ?? $"{favorite.BoatListing.Make} {favorite.BoatListing.Model}"}",
            CriteriaJson = criteriaJson,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _context.AlertSubscriptions.Add(sub);

        // Seed a baseline PriceHistory row so the matcher has a reference
        // point when the next scraper run produces a PriceChanged event.
        var boatPrice = favorite.BoatListing.Price;
        if (boatPrice > 0)
        {
            var oneMinuteAgo = DateTime.UtcNow.AddMinutes(-1);
            var hasRecentRow = await _context.PriceHistories
                .AnyAsync(ph => ph.BoatListingId == favorite.BoatListingId && ph.RecordedDate >= oneMinuteAgo, ct);
            if (!hasRecentRow)
            {
                _context.PriceHistories.Add(new SailNexus.Models.Listings.PriceHistory
                {
                    BoatListingId = favorite.BoatListingId,
                    Price = boatPrice,
                    RecordedDate = DateTime.UtcNow,
                    Notes = "Watch baseline"
                });
            }
        }

        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Created BoatWatch subscription {SubId} for user {UserId}, favorite {FavoriteId}",
            sub.Id, userId, favoriteId);

        return new FavoriteAlertResponse
        {
            Success = true,
            AlertId = sub.Id,
            Message = "Alert created successfully"
        };
    }

    /// <summary>
    /// Deletes (soft-deactivates) the BoatWatch subscription linked to a favorite.
    /// </summary>
    public async Task<bool> DeleteFavoriteAlertAsync(int userId, int favoriteId, CancellationToken ct = default)
    {
        var favorite = await _context.UserFavorites
            .Include(f => f.BoatListing)
            .FirstOrDefaultAsync(f => f.Id == favoriteId && f.UserId == userId, ct);
        if (favorite == null || favorite.BoatListing == null) return false;

        var criteria = new SailNexus.Models.Alerts.Criteria.BoatWatchCriteria
        {
            BoatListingId = favorite.BoatListingId,
            BasisPrice = favorite.BoatListing.Price,
            Mode = "favorite",
            FavoriteId = favoriteId,
            WatchAnyPriceChange = false,
            WatchListingRemoved = true,
            WatchListingReturned = true,
            WatchSellerActivity = true
        };
        var criteriaJson = Services.Alerts.CriteriaSerializer.Serialize(criteria);

        var sub = await _context.AlertSubscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId
                && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch
                && s.CriteriaJson == criteriaJson
                && s.IsActive, ct);
        if (sub == null) return false;

        sub.IsActive = false;
        sub.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Deactivated BoatWatch subscription {SubId} for user {UserId}, favorite {FavoriteId}",
            sub.Id, userId, favoriteId);
        return true;
    }

    /// <summary>
    /// Creates a SimilarBoatWatch subscription (favorites seed, Pro+) that
    /// watches for new boats similar to the user's favorites.
    /// </summary>
    public async Task<FavoriteAlertResponse> CreateSimilarToFavoritesAlertAsync(int userId, decimal similarityThreshold, CancellationToken ct = default)
    {
        var criteria = new SailNexus.Models.Alerts.Criteria.SimilarBoatWatchCriteria
        {
            Seed = new SailNexus.Models.Alerts.Criteria.FavoritesSeed(),
            SimilarityThreshold = similarityThreshold,
            MaxMatchesPerEvent = 10
        };
        var criteriaJson = Services.Alerts.CriteriaSerializer.Serialize(criteria);

        var existing = await _context.AlertSubscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId
                && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.SimilarBoatWatch
                && s.CriteriaJson == criteriaJson
                && s.IsActive, ct);

        if (existing != null)
        {
            return new FavoriteAlertResponse
            {
                Success = true,
                AlertId = existing.Id,
                Message = "Similar to favorites subscription already exists"
            };
        }

        var sub = new SailNexus.Models.Alerts.AlertSubscription
        {
            UserId = userId,
            Kind = SailNexus.Models.Alerts.AlertSubscriptionKind.SimilarBoatWatch,
            Name = "Similar to my favorites",
            CriteriaJson = criteriaJson,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _context.AlertSubscriptions.Add(sub);
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Created SimilarBoatWatch (FavoritesSeed) subscription {SubId} for user {UserId} with threshold {Threshold}",
            sub.Id, userId, similarityThreshold);

        return new FavoriteAlertResponse
        {
            Success = true,
            AlertId = sub.Id,
            Message = "Similar to favorites subscription created successfully"
        };
    }
}
