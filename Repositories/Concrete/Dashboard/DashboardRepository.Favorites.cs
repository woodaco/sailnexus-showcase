using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Models.Alerts;
using SailNexus.Models.Analytics;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Location;
using SailNexus.Services.Search;

namespace SailNexus.Repositories.Concrete;

public partial class DashboardRepository
{

    public async Task<PagedResult<FavoriteBoatDto>> GetFavoritesAsync(string userId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return new PagedResult<FavoriteBoatDto>
            {
                Items = new List<FavoriteBoatDto>(),
                TotalCount = 0,
                Page = page,
                PageSize = pageSize,
                TotalPages = 0
            };
        }

        try
        {
            // Convert AspNetUserId to internal User.Id
            var internalUserId = await _userService.GetUserIdAsync(userId);

            var query = _context.UserFavorites
                .Include(f => f.BoatListing)
                .ThenInclude(b => b!.Images)
                .Include(f => f.BoatListing)
                .ThenInclude(b => b!.BlueWaterRating)
                .Include(f => f.BoatListing)
                .ThenInclude(b => b!.PriceHistories)
                .Include(f => f.BoatListing)
                .ThenInclude(b => b!.Marina)
                .Where(f => f.UserId == internalUserId)
                .OrderByDescending(f => f.CreatedDate)
                .AsSplitQuery();

            var totalCount = await query.CountAsync(cancellationToken);

            var favorites = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            // Map the user's active BoatWatch alerts to their listing id so the
            // favorites toggles hydrate on/off correctly (HasAlert/AlertId). The
            // paged /api/favorites path never populated these, so existing
            // price-drop alerts always rendered as 'off'.
            var watchSubs = await _context.AlertSubscriptions
                .Where(s => s.UserId == internalUserId
                    && s.Kind == SailNexus.Models.Alerts.AlertSubscriptionKind.BoatWatch
                    && s.IsActive
                    && s.DeletedAt == null)
                .Select(s => new { s.Id, s.CriteriaJson })
                .ToListAsync(cancellationToken);

            var subIdByBoatListingId = new Dictionary<int, int>();
            foreach (var sub in watchSubs)
            {
                try
                {
                    var criteria = System.Text.Json.JsonSerializer
                        .Deserialize<SailNexus.Models.Alerts.Criteria.BoatWatchCriteria>(sub.CriteriaJson);
                    if (criteria?.BoatListingId is int bid && !subIdByBoatListingId.ContainsKey(bid))
                        subIdByBoatListingId[bid] = sub.Id;
                }
                catch (System.Text.Json.JsonException)
                {
                    // Skip malformed criteria rather than failing the list build.
                }
            }

            var favoriteDtos = favorites.Select(f => MapToFavoriteDto(f, subIdByBoatListingId)).ToList();

            return new PagedResult<FavoriteBoatDto>
            {
                Items = favoriteDtos,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load paginated favorites for user {UserId} (page {Page})", userId, page);
            return new PagedResult<FavoriteBoatDto>
            {
                Items = new List<FavoriteBoatDto>(),
                TotalCount = 0,
                Page = page,
                PageSize = pageSize,
                TotalPages = 0
            };
        }
    }

}
