using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Alerts;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;

namespace SailNexus.Managers.Concrete.Boats.Models;

/// <summary>
/// Favorite boat models (UserFavoriteBoats) + the auto-created BoatWatch
/// / DreamBoatWatch subscriptions cascaded from them. Behavior-preserving
/// lift from <c>BoatsManager.Favorites.cs</c> as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatModelFavoritesManager : IBoatModelFavoritesManager
{
    private readonly IBoatRepository _boatRepository;
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly ILogger<BoatModelFavoritesManager> _logger;

    public BoatModelFavoritesManager(
        IBoatRepository boatRepository,
        SailboatNexusContext context,
        IUserService userService,
        ILogger<BoatModelFavoritesManager> logger)
    {
        _boatRepository = boatRepository;
        _context = context;
        _userService = userService;
        _logger = logger;
    }

    public async Task AddToFavoritesAsync(int boatId, string userId, string? notes = null, CancellationToken ct = default)
    {
        try
        {
            // Verify boat exists
            var boat = await _boatRepository.GetByIdAsync(boatId);
            if (boat == null)
            {
                throw new ArgumentException($"Boat with ID {boatId} not found.");
            }

            // Get or create the user by AspNetUserId
            var internalUserId = await _userService.GetUserIdAsync(userId);

            // Check if already favorited
            var existingFavorite = await _context.UserFavoriteBoats
                .FirstOrDefaultAsync(uf => uf.BoatId == boatId && uf.UserId == internalUserId, ct);

            if (existingFavorite != null)
            {
                throw new ArgumentException("This boat model is already in your favorites.");
            }

            var favorite = new UserFavoriteBoat
            {
                UserId = internalUserId,
                BoatId = boatId,
                Notes = notes,
                CreatedDate = DateTime.UtcNow
            };

            await _context.UserFavoriteBoats.AddAsync(favorite);
            await _context.SaveChangesAsync(ct);

            _logger.LogInformation("User {UserId} added boat model {BoatId} ({Make} {Model}) to favorites",
                userId, boatId, boat.Make, boat.Model);

            // Auto-create a NewListingForFavoritedModel alert so the user gets
            // notified every time a new listing of this model appears. This is
            // the whole point of favoriting a design — without the alert it's
            // just a dead bookmark. Controlled by NotificationPreferences
            // .AutoAlertFavoriteModels which defaults to true (users with no
            // preferences row yet keep the historical always-on behavior).
            var autoAlert = await _context.NotificationPreferences
                .AsNoTracking()
                .Where(p => p.UserId == internalUserId)
                .Select(p => (bool?)p.AutoAlertFavoriteModels)
                .FirstOrDefaultAsync(ct);
            if (autoAlert ?? true)
            {
                await TryCreateModelWatchAlertAsync(userId, internalUserId, boat, favorite.Id, ct);
            }
        }
        catch (Exception ex) when (ex is not ArgumentException)
        {
            _logger.LogError(ex, "Error adding boat model {BoatId} to favorites for user {UserId}", boatId, userId);
            throw;
        }
    }

    /// <summary>
    /// Creates an auto-BoatWatch subscription keyed to the favorited boat
    /// model so the user gets notified when a new listing of this model
    /// appears. Per-user channel/frequency preferences live on the new
    /// <c>NotificationPreferences</c> row and are applied at delivery time
    /// by <c>NotificationDispatcherBackgroundService</c> — this helper
    /// only creates the subscription. Best-effort — failures are logged
    /// but do not fail the outer favorite add.
    /// </summary>
    private async Task TryCreateModelWatchAlertAsync(
        string aspNetUserId,
        int internalUserId,
        SailNexus.Models.Listings.Boat boat,
        int userFavoriteBoatId,
        CancellationToken ct = default)
    {
        try
        {
            var displayName = !string.IsNullOrWhiteSpace(boat.Make) || !string.IsNullOrWhiteSpace(boat.Model)
                ? $"{boat.Make} {boat.Model}".Trim()
                : "Boat model";

            var criteria = new SailNexus.Models.Alerts.Criteria.BoatWatchCriteria
            {
                Mode = "model-favorite",
                FavoriteModelId = userFavoriteBoatId,
                WatchAnyPriceChange = false,
                WatchListingRemoved = true,
                WatchListingReturned = true,
                WatchSellerActivity = true
            };
            var criteriaJson = Services.Alerts.CriteriaSerializer.Serialize(criteria);

            // Guard against duplicate subscriptions — CriteriaHash is DB-computed
            // so we rely on the unique filtered index to ultimately enforce
            // dedup, but we short-circuit here for the common case.
            var alreadyTracking = await _context.AlertSubscriptions.AnyAsync(s =>
                s.UserId == internalUserId
                && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch
                && s.CriteriaJson == criteriaJson
                && s.DeletedAt == null, ct);

            if (alreadyTracking)
                return;

            var sub = new SailNexus.Models.Alerts.AlertSubscription
            {
                UserId = internalUserId,
                Kind = SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch,
                Name = $"New {displayName} listings",
                CriteriaJson = criteriaJson,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.AlertSubscriptions.Add(sub);
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException dup) when (dup.InnerException is Microsoft.Data.SqlClient.SqlException sqlEx
                && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
            {
                // Unique-hash collision — the user already has an equivalent
                // subscription. Silently skip, matching the pre-insert guard intent.
                _context.Entry(sub).State = EntityState.Detached;
                return;
            }

            _logger.LogInformation(
                "Auto-created BoatWatch (model-favorite) subscription {SubId} for user {UserId} on boat model {BoatId} ({Make} {Model})",
                sub.Id, aspNetUserId, boat.Id, boat.Make, boat.Model);

            // Iteration 2: ALSO create a DreamBoatWatch subscription so the
            // DreamBoatWatchMatchStrategy fires on ListingCreated events for
            // matching makes/models. The legacy BoatWatch(model-favorite)
            // subscription above doesn't currently have a matcher path that
            // fires on new listings — DreamBoatWatch fills that gap.
            if (!string.IsNullOrWhiteSpace(boat.Make))
            {
                var dreamCriteria = new SailNexus.Models.Alerts.Criteria.DreamBoatWatchCriteria
                {
                    UserFavoriteBoatId = userFavoriteBoatId,
                    Make = boat.Make!.Trim(),
                    Model = string.IsNullOrWhiteSpace(boat.Model) ? null : boat.Model!.Trim()
                };
                var dreamJson = Services.Alerts.CriteriaSerializer.Serialize(dreamCriteria);

                var dreamAlreadyExists = await _context.AlertSubscriptions.AnyAsync(s =>
                    s.UserId == internalUserId
                    && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.DreamBoatWatch
                    && s.CriteriaJson == dreamJson
                    && s.DeletedAt == null, ct);

                if (!dreamAlreadyExists)
                {
                    var dreamSub = new SailNexus.Models.Alerts.AlertSubscription
                    {
                        UserId = internalUserId,
                        Kind = SailNexus.Models.Alerts.AlertSubscriptionKind.DreamBoatWatch,
                        Name = $"Dream boat: {displayName}",
                        CriteriaJson = dreamJson,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _context.AlertSubscriptions.Add(dreamSub);
                    try
                    {
                        await _context.SaveChangesAsync(ct);
                        _logger.LogInformation(
                            "Auto-created DreamBoatWatch subscription {SubId} for user {UserId} targeting {Make} {Model}",
                            dreamSub.Id, aspNetUserId, boat.Make, boat.Model);
                    }
                    catch (DbUpdateException dupDream) when (dupDream.InnerException is Microsoft.Data.SqlClient.SqlException dupSql
                        && (dupSql.Number == 2601 || dupSql.Number == 2627))
                    {
                        _context.Entry(dreamSub).State = EntityState.Detached;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to auto-create model tracking subscription for user {UserId} on boat model {BoatId} — favorite was still saved",
                aspNetUserId, boat.Id);
        }
    }

    public async Task RemoveFromFavoritesAsync(int boatId, string userId, CancellationToken ct = default)
    {
        try
        {
            // Get or create the user by AspNetUserId
            var internalUserId = await _userService.GetUserIdAsync(userId);

            var favorite = await _context.UserFavoriteBoats
                .FirstOrDefaultAsync(uf => uf.BoatId == boatId && uf.UserId == internalUserId, ct);

            if (favorite == null)
            {
                throw new ArgumentException("This boat model is not in your favorites.");
            }

            // Cascade-delete model-favorite BoatWatch subscriptions tied to
            // this favorite. Match on CriteriaJson.favoriteModelId via a LIKE
            // pre-filter + in-memory parse for exact confirmation.
            var candidateSubs = await _context.AlertSubscriptions
                .Where(s => s.UserId == internalUserId
                    && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch
                    && s.DeletedAt == null
                    && EF.Functions.Like(s.CriteriaJson, $"%\"favoriteModelId\":{favorite.Id}%"))
                .ToListAsync(ct);

            var subsToRemove = new List<SailNexus.Models.Alerts.AlertSubscription>();
            foreach (var sub in candidateSubs)
            {
                try
                {
                    // Same options the writer used (camelCase); a bare Deserialize
                    // is case-sensitive and never matched, leaving the cascade
                    // subscription behind on unfavorite.
                    var criteria = Services.Alerts.CriteriaSerializer.DeserializeBoatWatch(sub.CriteriaJson);
                    if (criteria?.FavoriteModelId == favorite.Id)
                    {
                        subsToRemove.Add(sub);
                    }
                }
                catch (System.Text.Json.JsonException)
                {
                    // Malformed criteria JSON — skip rather than cascading a
                    // delete on a guess. The bad row can be repaired or
                    // removed by hand via admin tools.
                }
            }

            if (subsToRemove.Count > 0)
            {
                _context.AlertSubscriptions.RemoveRange(subsToRemove);
                _logger.LogInformation(
                    "Cascade-deleted {Count} model-favorite BoatWatch subscriptions for user {UserId} on boat model {BoatId}",
                    subsToRemove.Count, userId, boatId);
            }

            // Iteration 2: also cascade-delete any DreamBoatWatch subscription
            // this favorite auto-created.
            var dreamCandidates = await _context.AlertSubscriptions
                .Where(s => s.UserId == internalUserId
                    && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.DreamBoatWatch
                    && s.DeletedAt == null
                    && EF.Functions.Like(s.CriteriaJson, $"%\"userFavoriteBoatId\":{favorite.Id}%"))
                .ToListAsync(ct);
            if (dreamCandidates.Count > 0)
            {
                var dreamsToRemove = new List<SailNexus.Models.Alerts.AlertSubscription>();
                foreach (var sub in dreamCandidates)
                {
                    try
                    {
                        var c = System.Text.Json.JsonSerializer
                            .Deserialize<SailNexus.Models.Alerts.Criteria.DreamBoatWatchCriteria>(sub.CriteriaJson);
                        if (c?.UserFavoriteBoatId == favorite.Id) dreamsToRemove.Add(sub);
                    }
                    catch (System.Text.Json.JsonException)
                    {
                        // Malformed criteria JSON — see comment above; skip
                        // rather than cascade-delete on a guess.
                    }
                }
                if (dreamsToRemove.Count > 0)
                {
                    _context.AlertSubscriptions.RemoveRange(dreamsToRemove);
                    _logger.LogInformation(
                        "Cascade-deleted {Count} DreamBoatWatch subscriptions for user {UserId} on boat model {BoatId}",
                        dreamsToRemove.Count, userId, boatId);
                }
            }

            _context.UserFavoriteBoats.Remove(favorite);
            await _context.SaveChangesAsync(ct);

            _logger.LogInformation("User {UserId} removed boat model {BoatId} from favorites", userId, boatId);
        }
        catch (Exception ex) when (ex is not ArgumentException)
        {
            _logger.LogError(ex, "Error removing boat model {BoatId} from favorites for user {UserId}", boatId, userId);
            throw;
        }
    }

    public async Task<PagedResult<FavoriteBoatModelDto>> GetFavoriteBoatsAsync(string userId, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        try
        {
            // Get the user by AspNetUserId
            var user = await _context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == userId, ct);
            if (user == null)
            {
                return new PagedResult<FavoriteBoatModelDto>
                {
                    Items = new List<FavoriteBoatModelDto>(),
                    TotalCount = 0,
                    Page = page,
                    PageSize = pageSize,
                    TotalPages = 0
                };
            }

            var query = _context.UserFavoriteBoats
                .Include(uf => uf.Boat)
                    .ThenInclude(b => b!.Images)
                .Where(uf => uf.UserId == user.Id && uf.Boat != null && uf.Boat.IsActive)
                .OrderByDescending(uf => uf.CreatedDate);

            var totalCount = await query.CountAsync(ct);

            var favorites = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            var favoriteBoatDtos = new List<FavoriteBoatModelDto>();

            foreach (var fav in favorites)
            {
                var boat = fav.Boat!;

                // Get listing statistics for this boat model
                var listingStats = await _context.BoatListings
                    .Where(bl => bl.BoatId == boat.Id && bl.IsActive)
                    .GroupBy(_ => 1)
                    .Select(g => new
                    {
                        Count = g.Count(),
                        AvgPrice = g.Average(bl => (decimal?)bl.Price),
                        MinPrice = g.Min(bl => (decimal?)bl.Price),
                        MaxPrice = g.Max(bl => (decimal?)bl.Price)
                    })
                    .FirstOrDefaultAsync(ct);

                favoriteBoatDtos.Add(new FavoriteBoatModelDto
                {
                    Id = fav.Id,
                    BoatId = boat.Id,
                    UserId = userId,
                    Make = boat.Make,
                    Model = boat.Model,
                    YearIntroduced = boat.YearIntroduced,
                    YearDiscontinued = boat.YearDiscontinued,
                    LengthOverall = boat.LengthOverall,
                    Beam = boat.Beam,
                    Draft = boat.Draft,
                    Displacement = boat.Displacement,
                    SailArea = boat.SailArea,
                    ComfortRatio = boat.ComfortRatio,
                    CapsizeScreeningFormula = boat.CapsizeScreeningFormula,
                    HullSpeed = boat.HullSpeed,
                    Designer = boat.Designer,
                    Builder = boat.Builder,
                    HullType = boat.HullTypeDetailed,
                    RigType = boat.RiggingTypeDetailed,
                    Category = boat.Category,
                    PrimaryImageUrl = BoatModelMappingHelpers.ResolveBoatImageUrl(
                        boat.Images?.FirstOrDefault(img => img.IsActive && img.IsPrimary) ??
                        boat.Images?.FirstOrDefault(img => img.IsActive)),
                    ListingCount = listingStats?.Count ?? 0,
                    AverageListingPrice = listingStats?.AvgPrice,
                    MinListingPrice = listingStats?.MinPrice,
                    MaxListingPrice = listingStats?.MaxPrice,
                    DateAdded = fav.CreatedDate,
                    Notes = fav.Notes
                });
            }

            return new PagedResult<FavoriteBoatModelDto>
            {
                Items = favoriteBoatDtos,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting favorite boats for user {UserId}", userId);
            throw;
        }
    }
}
