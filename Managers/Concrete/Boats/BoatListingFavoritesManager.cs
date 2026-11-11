using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure.Exceptions;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Users;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Listing-level UserFavorites + the BoatWatch auto-subscriptions
/// cascaded from them. Behavior-preserving lift from
/// <c>BoatListingsManager.Favorites.cs</c> as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingFavoritesManager : IBoatListingFavoritesManager
{
    private readonly IUserRepository _userRepository;
    private readonly IUserService _userService;
    private readonly ISubscriptionEnforcementService _subscriptionEnforcement;
    private readonly Services.Journey.IJourneyLiveBroadcaster _journeyLiveBroadcaster;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatListingFavoritesManager> _logger;

    public BoatListingFavoritesManager(
        IUserRepository userRepository,
        IUserService userService,
        ISubscriptionEnforcementService subscriptionEnforcement,
        Services.Journey.IJourneyLiveBroadcaster journeyLiveBroadcaster,
        SailboatNexusContext context,
        ILogger<BoatListingFavoritesManager> logger)
    {
        _userRepository = userRepository;
        _userService = userService;
        _subscriptionEnforcement = subscriptionEnforcement;
        _journeyLiveBroadcaster = journeyLiveBroadcaster;
        _context = context;
        _logger = logger;
    }

    public async Task AddToFavoritesAsync(int boatListingId, string userId, string? notes, CancellationToken ct = default)
    {
        var existingFavorite = await _userRepository.GetFavoriteAsync(userId, boatListingId);
        if (existingFavorite != null)
        {
            throw new ArgumentException("BoatListing is already in favorites.");
        }

        var internalUserId = await _userService.GetUserIdAsync(userId);

        // Check subscription limits before adding favorite
        var enforcementResult = await _subscriptionEnforcement.CanAddFavoriteAsync(internalUserId);
        if (!enforcementResult.Allowed)
        {
            _logger.LogInformation(
                "User {UserId} blocked from adding favorite - limit reached: {CurrentUsage}/{Limit}",
                userId, enforcementResult.CurrentUsage, enforcementResult.Limit);

            throw new SubscriptionLimitException(
                enforcementResult.Feature,
                enforcementResult.CurrentUsage,
                enforcementResult.Limit,
                enforcementResult.SuggestedPlan!,
                enforcementResult.SuggestedPlanName!);
        }

        var favorite = new UserFavorite
        {
            UserId = internalUserId,
            BoatListingId = boatListingId,
            CreatedDate = DateTime.UtcNow,
            Notes = notes
        };

        await _userRepository.AddFavoriteAsync(favorite);

        // Auto-watch: if the user has opted in to auto-watch favorites, create
        // a FavoritePriceDrop alert in the same logical operation so the user
        // starts receiving price-drop notifications immediately.
        if (await ShouldAutoWatchFavoritesAsync(internalUserId, ct))
        {
            await TryCreateAutoWatchAlertAsync(userId, internalUserId, boatListingId, favorite.Id, ct);
        }
    }

    /// <summary>
    /// Whether favoriting a listing should auto-create a BoatWatch alert, read
    /// from the user's <c>NotificationPreferences.AutoWatchFavorites</c>. Users
    /// with no preferences row yet default to ON (historical behavior), so the
    /// one-click value still works before they ever open settings.
    /// </summary>
    private async Task<bool> ShouldAutoWatchFavoritesAsync(int internalUserId, CancellationToken ct)
    {
        var pref = await _context.NotificationPreferences
            .AsNoTracking()
            .Where(p => p.UserId == internalUserId)
            .Select(p => (bool?)p.AutoWatchFavorites)
            .FirstOrDefaultAsync(ct);
        return pref ?? true;
    }

    /// <summary>
    /// Creates an auto-BoatWatch subscription keyed to a newly-favorited
    /// listing so the user starts receiving price-drop notifications
    /// immediately. Best-effort — failures are logged but do not roll back
    /// the outer favorite add.
    /// </summary>
    private async Task TryCreateAutoWatchAlertAsync(
        string aspNetUserId,
        int internalUserId,
        int boatListingId,
        int userFavoriteId,
        CancellationToken ct = default)
    {
        try
        {
            var boatInfo = await _context.BoatListings
                .Where(b => b.Id == boatListingId)
                .Select(b => new { b.Title, b.Price })
                .FirstOrDefaultAsync(ct);

            var criteria = new SailNexus.Models.Alerts.Criteria.BoatWatchCriteria
            {
                BoatListingId = boatListingId,
                BasisPrice = boatInfo?.Price,
                Mode = "favorite",
                FavoriteId = userFavoriteId,
                WatchAnyPriceChange = false,
                WatchListingRemoved = true,
                WatchListingReturned = true,
                WatchSellerActivity = true
            };
            var criteriaJson = Services.Alerts.CriteriaSerializer.Serialize(criteria);

            var alreadyWatching = await _context.AlertSubscriptions.AnyAsync(s =>
                s.UserId == internalUserId
                && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch
                && s.CriteriaJson == criteriaJson
                && s.DeletedAt == null, ct);
            if (alreadyWatching) return;

            var sub = new SailNexus.Models.Alerts.AlertSubscription
            {
                UserId = internalUserId,
                Kind = SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch,
                Name = !string.IsNullOrWhiteSpace(boatInfo?.Title) ? boatInfo.Title : "Watched favorite",
                CriteriaJson = criteriaJson,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _context.AlertSubscriptions.Add(sub);

            // Seed a baseline PriceHistory row so the scraper's next
            // PriceChanged emission has a reference point.
            if (boatInfo != null && boatInfo.Price > 0)
            {
                var oneMinuteAgo = DateTime.UtcNow.AddMinutes(-1);
                var hasRecentRow = await _context.PriceHistories
                    .AnyAsync(ph => ph.BoatListingId == boatListingId && ph.RecordedDate >= oneMinuteAgo, ct);
                if (!hasRecentRow)
                {
                    _context.PriceHistories.Add(new SailNexus.Models.Listings.PriceHistory
                    {
                        BoatListingId = boatListingId,
                        Price = boatInfo.Price,
                        RecordedDate = DateTime.UtcNow,
                        Notes = "Watch baseline"
                    });
                }
            }

            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException dup) when (dup.InnerException is Microsoft.Data.SqlClient.SqlException sqlEx
                && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
            {
                // CriteriaHash collision — already watching. Silent skip.
                _context.Entry(sub).State = EntityState.Detached;
                return;
            }

            _logger.LogInformation(
                "Auto-created BoatWatch subscription {SubId} for user {UserId} on listing {ListingId}",
                sub.Id, aspNetUserId, boatListingId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to auto-create watch subscription for user {UserId} on listing {ListingId} — favorite was still saved",
                aspNetUserId, boatListingId);
        }
    }

    public async Task<int> BackfillAutoWatchAlertsAsync(string aspNetUserId, CancellationToken ct = default)
    {
        var internalUserId = await _userService.GetUserIdAsync(aspNetUserId);

        var favorites = await _context.UserFavorites
            .Where(f => f.UserId == internalUserId)
            .ToListAsync(ct);
        if (!favorites.Any()) return 0;

        var existingWatchedBoatIds = new HashSet<int>();
        var existingBoatWatchSubs = await _context.AlertSubscriptions
            .Where(s => s.UserId == internalUserId
                && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch
                && s.DeletedAt == null)
            .Select(s => s.CriteriaJson)
            .ToListAsync(ct);
        foreach (var json in existingBoatWatchSubs)
        {
            try
            {
                var parsed = System.Text.Json.JsonSerializer.Deserialize<SailNexus.Models.Alerts.Criteria.BoatWatchCriteria>(json);
                if (parsed?.BoatListingId is int id) existingWatchedBoatIds.Add(id);
            }
            catch (System.Text.Json.JsonException ex)
            {
                _logger.LogWarning(ex,
                    "Failed to parse BoatWatchCriteria JSON while computing existing-watch set for user {AspNetUserId}; skipping this subscription",
                    aspNetUserId);
            }
        }

        var toWatch = favorites
            .Where(f => !existingWatchedBoatIds.Contains(f.BoatListingId))
            .ToList();
        if (!toWatch.Any()) return 0;

        var boatIds = toWatch.Select(f => f.BoatListingId).ToList();
        var boatInfo = await _context.BoatListings
            .Where(b => boatIds.Contains(b.Id))
            .Select(b => new { b.Id, b.Title, b.Price })
            .ToDictionaryAsync(b => b.Id, b => new { b.Title, b.Price }, ct);

        var oneMinuteAgo = DateTime.UtcNow.AddMinutes(-1);
        var boatsWithRecentHistory = await _context.PriceHistories
            .Where(ph => boatIds.Contains(ph.BoatListingId) && ph.RecordedDate >= oneMinuteAgo)
            .Select(ph => ph.BoatListingId)
            .Distinct()
            .ToListAsync(ct);
        var boatsWithRecentHistorySet = new HashSet<int>(boatsWithRecentHistory);

        foreach (var fav in toWatch)
        {
            var info = boatInfo.TryGetValue(fav.BoatListingId, out var bi) ? bi : null;

            var criteria = new SailNexus.Models.Alerts.Criteria.BoatWatchCriteria
            {
                BoatListingId = fav.BoatListingId,
                BasisPrice = info?.Price,
                Mode = "favorite",
                FavoriteId = fav.Id,
                WatchAnyPriceChange = false,
                WatchListingRemoved = true,
                WatchListingReturned = true,
                WatchSellerActivity = true
            };
            var criteriaJson = Services.Alerts.CriteriaSerializer.Serialize(criteria);

            _context.AlertSubscriptions.Add(new SailNexus.Models.Alerts.AlertSubscription
            {
                UserId = internalUserId,
                Kind = SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch,
                Name = !string.IsNullOrWhiteSpace(info?.Title) ? info.Title : "Watched favorite",
                CriteriaJson = criteriaJson,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });

            if (info != null && info.Price > 0 && !boatsWithRecentHistorySet.Contains(fav.BoatListingId))
            {
                _context.PriceHistories.Add(new SailNexus.Models.Listings.PriceHistory
                {
                    BoatListingId = fav.BoatListingId,
                    Price = info.Price,
                    RecordedDate = DateTime.UtcNow,
                    Notes = "Watch baseline"
                });
                boatsWithRecentHistorySet.Add(fav.BoatListingId);
            }
        }

        await _context.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Backfilled {Count} BoatWatch subscriptions for user {UserId}",
            toWatch.Count, aspNetUserId);

        return toWatch.Count;
    }

    public async Task RemoveFromFavoritesAsync(int boatListingId, string userId, CancellationToken ct = default)
    {
        var favorite = await _userRepository.GetFavoriteAsync(userId, boatListingId);
        if (favorite == null)
        {
            throw new ArgumentException("BoatListing is not in favorites.");
        }

        // Cascade-delete any auto-watch subscriptions keyed to this favorite.
        var candidateSubs = await _context.AlertSubscriptions
            .Where(s => s.UserId == favorite.UserId
                && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch
                && s.DeletedAt == null
                && EF.Functions.Like(s.CriteriaJson, $"%\"boatListingId\":{boatListingId}%"))
            .ToListAsync(ct);

        var subsToRemove = new List<SailNexus.Models.Alerts.AlertSubscription>();
        foreach (var sub in candidateSubs)
        {
            try
            {
                var criteria = System.Text.Json.JsonSerializer
                    .Deserialize<SailNexus.Models.Alerts.Criteria.BoatWatchCriteria>(sub.CriteriaJson);
                if (criteria?.BoatListingId == boatListingId)
                {
                    subsToRemove.Add(sub);
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Malformed criteria JSON — can't match it to a listing, so
                // skip. Leaving the bad row alone is safer than removing it
                // on a guess; admin tools can heal it explicitly.
            }
        }

        if (subsToRemove.Count > 0)
        {
            _context.AlertSubscriptions.RemoveRange(subsToRemove);
            await _context.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Cascade-deleted {Count} BoatWatch subscriptions for user {UserId} on listing {ListingId} (favorite removed)",
                subsToRemove.Count, userId, boatListingId);
        }

        await _userRepository.RemoveFavoriteAsync(favorite);
    }

    public async Task<UserFavorite?> UpdateFavoriteStatusAsync(
        int boatListingId,
        string userId,
        InterestStatus status,
        CancellationToken ct = default)
    {
        var favorite = await _userRepository.GetFavoriteAsync(userId, boatListingId);

        // Auto-create the favorite if it doesn't exist. The user picked an
        // interest status (Watching/Pursuing/Passed/Dream) which implies they
        // want the boat tracked.
        if (favorite == null)
        {
            var internalUserId = await _userService.GetUserIdAsync(userId);
            favorite = new UserFavorite
            {
                UserId = internalUserId,
                BoatListingId = boatListingId,
                CreatedDate = DateTime.UtcNow,
                Status = status,
                StatusChangedAt = DateTime.UtcNow
            };
            await _userRepository.AddFavoriteAsync(favorite);
            if (await ShouldAutoWatchFavoritesAsync(internalUserId, ct))
            {
                await TryCreateAutoWatchAlertAsync(userId, internalUserId, boatListingId, favorite.Id, ct);
            }
            return favorite;
        }

        if (favorite.Status == status)
        {
            // No-op: already in this state. Don't touch StatusChangedAt so
            // the FavoriteCollector doesn't emit a duplicate journey event.
            return favorite;
        }

        favorite.Status = status;
        favorite.StatusChangedAt = DateTime.UtcNow;
        _context.UserFavorites.Update(favorite);
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation(
            "User {UserId} updated favorite {FavoriteId} (listing {ListingId}) to status {Status}",
            userId, favorite.Id, boatListingId, status);

        // Broadcast a live InterestStatusChanged journey event so the voyage
        // tab can splash it onto the globe without a page refresh. Best-effort.
        try
        {
            var boat = await _context.BoatListings
                .Include(b => b.Marina)
                .FirstOrDefaultAsync(b => b.Id == boatListingId, ct);
            var evt = new DTOs.Journey.JourneyEvent
            {
                Id = $"favorite-status:{favorite.Id}:{(int)status}",
                Type = DTOs.Journey.JourneyEventType.InterestStatusChanged,
                Timestamp = favorite.StatusChangedAt,
                Title = boat?.Title is { Length: > 0 } t
                    ? $"Marked {t} as {status}"
                    : $"Interest updated to {status}",
                Subtitle = status switch
                {
                    InterestStatus.Pursuing => "Actively tracking this one",
                    InterestStatus.Passed => "Ruled out — archived",
                    InterestStatus.Dream => "Added to the dream list",
                    _ => "Back to watching",
                },
                Boat = boat is null ? null : new DTOs.Journey.JourneyBoatContext
                {
                    BoatListingId = boat.Id,
                    Title = boat.Title,
                    Make = boat.Make,
                    Model = boat.Model,
                    Year = boat.Year,
                    LengthFeet = boat.LengthOverall,
                    Price = boat.Price,
                    Currency = boat.Currency,
                    ThumbnailUrl = boat.Images?.FirstOrDefault(i => i.IsPrimary)?.Url ?? boat.Images?.FirstOrDefault()?.Url
                },
                Location = boat is null ? null : new DTOs.Journey.JourneyEventLocation
                {
                    Latitude = boat.Latitude.HasValue ? (double?)(double)boat.Latitude.Value : null,
                    Longitude = boat.Longitude.HasValue ? (double?)(double)boat.Longitude.Value : null,
                    MarinaName = boat.Marina?.Name,
                    City = boat.City,
                    State = boat.State,
                    Country = boat.Country,
                    DisplayName = boat.Marina?.Name ?? boat.City
                },
                ThreadKey = $"boat:{boatListingId}",
                ActionUrl = $"/app/boat-listings/{boatListingId}",
                Metadata = new Dictionary<string, object?>
                {
                    ["newStatus"] = status.ToString(),
                    ["status"] = (int)status,
                }
            };
            DTOs.Journey.JourneyEventMetadata.Apply(evt);
            await _journeyLiveBroadcaster.BroadcastEventAsync(userId, evt);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast InterestStatusChanged for favorite {FavoriteId}",
                favorite.Id);
        }

        return favorite;
    }
}
