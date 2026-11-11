using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.DTOs.Search;
using SailNexus.Infrastructure;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Analytics;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Alerts;
using SailNexus.Services.Location;
using SailNexus.Services.Search;

namespace SailNexus.Repositories.Concrete;

public partial class DashboardRepository
{

    public async Task<List<SavedSearchSummaryDto>> GetSavedSearchesDtoAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return new List<SavedSearchSummaryDto>();
        }

        try
        {
            // Convert AspNetUserId to internal User.Id
            var internalUserId = await _userService.GetUserIdAsync(userId);
            var savedSearches = await _context.SavedSearches
                .AsNoTracking()
                .Where(s => s.UserId == internalUserId && s.IsActive)
                .OrderByDescending(s => s.CreatedDate)
                .ToListAsync(cancellationToken);

            // Resolve the linked SavedSearchWatch subscriptions so AlertEnabled /
            // AlertId match the canonical GET /api/saved-searches projection,
            // which reads the live subscription — not the legacy
            // NotificationEnabled column this mapper used to read (the two
            // diverge after toggling alerts, since the toggle flips the
            // subscription, not the column).
            var linkedJsons = savedSearches.Select(s => BuildLinkedCriteriaJson(s.Id)).ToList();
            var subByJson = linkedJsons.Count == 0
                ? new Dictionary<string, AlertSubscription>()
                : (await _context.AlertSubscriptions
                        .AsNoTracking()
                        .Where(a => a.UserId == internalUserId
                            && a.Kind == AlertSubscriptionKind.SavedSearchWatch
                            && linkedJsons.Contains(a.CriteriaJson))
                        .ToListAsync(cancellationToken))
                    .GroupBy(a => a.CriteriaJson)
                    .ToDictionary(g => g.Key, g => g.First());

            return savedSearches.Select(s =>
            {
                subByJson.TryGetValue(BuildLinkedCriteriaJson(s.Id), out var sub);
                return MapToSavedSearchSummaryDto(s, sub);
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load saved search DTOs for user {UserId}", userId);
            return new List<SavedSearchSummaryDto>();
        }
    }

    /// <summary>
    /// Builds the CriteriaJson of the SavedSearchWatch subscription linked to a
    /// saved search. Must stay byte-identical to
    /// <c>SavedSearchController.BuildLinkedCriteriaJson</c> so the dashboard
    /// list and the canonical list resolve the same subscription.
    /// </summary>
    private static string BuildLinkedCriteriaJson(int savedSearchId) =>
        CriteriaSerializer.Serialize(new SavedSearchWatchCriteria
        {
            SavedSearchId = savedSearchId,
            TriggerOnNewListing = true,
            TriggerOnUpdatedListing = true,
            TriggerOnPriceChange = false
        });

}
