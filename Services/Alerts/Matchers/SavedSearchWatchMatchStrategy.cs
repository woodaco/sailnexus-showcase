using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.Notifications;
using SailNexus.Services.Search;

namespace SailNexus.Services.Alerts.Matchers;

/// <summary>
/// SavedSearchWatch strategy — re-evaluates the criteria set of each
/// subscription against the event's boat to decide whether it now matches.
/// Delegates filter evaluation to the existing <see cref="ISearchFilterService"/>
/// so saved-search logic stays in one place.
///
/// Two modes per subscription:
/// <list type="bullet">
/// <item><description>Linked: <c>CriteriaJson.savedSearchId</c> is set — the
///   matcher loads the <c>SavedSearch</c> row at match time and reuses its
///   criteria. Edits to the saved search flow through automatically.</description></item>
/// <item><description>Inline: criteria fields (makes, models, year range, etc.)
///   are baked into CriteriaJson directly.</description></item>
/// </list>
/// </summary>
public sealed class SavedSearchWatchMatchStrategy : IAlertMatchStrategy
{
    private readonly SailboatNexusContext _context;
    private readonly ISearchFilterService _filterService;
    private readonly ILogger<SavedSearchWatchMatchStrategy> _logger;

    public SavedSearchWatchMatchStrategy(
        SailboatNexusContext context,
        ISearchFilterService filterService,
        ILogger<SavedSearchWatchMatchStrategy> logger)
    {
        _context = context;
        _filterService = filterService;
        _logger = logger;
    }

    public AlertSubscriptionKind Kind => AlertSubscriptionKind.SavedSearchWatch;

    public async Task<IReadOnlyList<NotificationEvent>> MatchAsync(
        CatalogDomainEvent evt,
        CancellationToken cancellationToken)
    {
        if (!evt.BoatListingId.HasValue)
            return Array.Empty<NotificationEvent>();

        var boatId = evt.BoatListingId.Value;
        var boat = await _context.BoatListings
            .Include(b => b.Images)
            .FirstOrDefaultAsync(b => b.Id == boatId && b.IsActive && !b.IsDeleted, cancellationToken);
        if (boat is null)
        {
            _logger.LogDebug("SavedSearchWatch skip — boat {BoatId} not active", boatId);
            return Array.Empty<NotificationEvent>();
        }

        var now = DateTime.UtcNow;
        var candidateSubs = await _context.AlertSubscriptions
            .Where(s => s.Kind == AlertSubscriptionKind.SavedSearchWatch
                        && s.IsActive
                        && (s.PausedUntil == null || s.PausedUntil <= now))
            .ToListAsync(cancellationToken);

        if (candidateSubs.Count == 0) return Array.Empty<NotificationEvent>();

        // Pre-load linked saved searches in a single round-trip. Keyed by id
        // so per-subscription lookup is O(1).
        var linkedIds = candidateSubs
            .Select(s => CriteriaSerializer.DeserializeSavedSearchWatch(s.CriteriaJson)?.SavedSearchId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var linkedSearches = linkedIds.Count > 0
            ? await _context.SavedSearches
                .Where(s => linkedIds.Contains(s.Id) && s.IsActive)
                .ToDictionaryAsync(s => s.Id, cancellationToken)
            : new Dictionary<int, SavedSearch>();

        var result = new List<NotificationEvent>();
        foreach (var sub in candidateSubs)
        {
            var criteria = CriteriaSerializer.DeserializeSavedSearchWatch(sub.CriteriaJson);
            if (criteria is null)
            {
                _logger.LogWarning("SavedSearchWatch {SubId} has malformed CriteriaJson", sub.Id);
                continue;
            }

            // Trigger flag gate.
            var shouldCheck = evt.EventType switch
            {
                CatalogEventType.ListingCreated => criteria.TriggerOnNewListing,
                CatalogEventType.ListingUpdated => criteria.TriggerOnUpdatedListing,
                CatalogEventType.PriceChanged => criteria.TriggerOnPriceChange,
                _ => false
            };
            if (!shouldCheck) continue;

            var searchRequest = BuildSearchRequest(criteria, linkedSearches);
            if (searchRequest is null) continue;

            // Single-row predicate evaluation.
            var matches = await _filterService
                .ApplyAllFilters(_context.BoatListings.Where(b => b.Id == boatId), searchRequest)
                .AnyAsync(cancellationToken);
            if (!matches) continue;

            var severity = SeverityRules.Resolve(Kind, evt.EventType, evt.PayloadJson);
            var (title, body) = BuildMessage(evt.EventType, boat, criteria, linkedSearches);
            var payload = MatcherHelpers.BuildBoatPayload(boat, new Dictionary<string, object?>
            {
                ["matchReasons"] = BuildMatchReasons(criteria, linkedSearches),
                ["triggerEventType"] = evt.EventType.ToString()
            });

            result.Add(MatcherHelpers.BuildNotificationEvent(
                subscription: sub,
                catalogEvent: evt,
                severity: severity,
                title: title,
                body: body,
                payloadJson: payload,
                primaryBoatId: boat.Id));
        }

        return result;
    }

    private BoatListingSearchRequest? BuildSearchRequest(
        Models.Alerts.Criteria.SavedSearchWatchCriteria criteria,
        IReadOnlyDictionary<int, SavedSearch> linkedSearches)
    {
        // Linked mode: reuse the existing SavedSearch row.
        if (criteria.SavedSearchId.HasValue
            && linkedSearches.TryGetValue(criteria.SavedSearchId.Value, out var search))
        {
            return new BoatListingSearchRequest
            {
                Makes = !string.IsNullOrWhiteSpace(search.Make) ? new List<string> { search.Make } : null,
                Model = search.Model,
                MinYear = search.MinYear,
                MaxYear = search.MaxYear,
                MinPrice = search.MinPrice,
                MaxPrice = search.MaxPrice,
                MinLength = search.MinLength,
                MaxLength = search.MaxLength,
                // SavedSearch.Location is freeform text — surface as a State-level filter so
                // the listing pipeline can match it against the structured State column.
                State = search.Location,
                HullMaterials = !string.IsNullOrWhiteSpace(search.HullMaterial) ? new List<string> { search.HullMaterial } : null,
                Query = search.Keywords,
                MinBlueWaterRating = search.MinBluewaterRating
            };
        }

        // Inline mode.
        return new BoatListingSearchRequest
        {
            Makes = criteria.Makes,
            // BoatListingSearchRequest only supports a single Model — if the
            // subscription has multiple, take the first. (Rare in practice;
            // can lift to full array matching in a later pass if needed.)
            Model = criteria.Models?.FirstOrDefault(),
            MinYear = criteria.MinYear,
            MaxYear = criteria.MaxYear,
            MinPrice = criteria.MinPrice,
            MaxPrice = criteria.MaxPrice,
            MinLength = criteria.MinLength,
            MaxLength = criteria.MaxLength,
            HullMaterials = criteria.HullMaterials,
            State = criteria.Locations?.FirstOrDefault(),
            Features = criteria.RequiredFeatures,
            MinBlueWaterRating = criteria.MinBluewaterRating,
            Query = criteria.Keywords
        };
    }

    private (string title, string body) BuildMessage(
        CatalogEventType eventType,
        BoatListing boat,
        Models.Alerts.Criteria.SavedSearchWatchCriteria criteria,
        IReadOnlyDictionary<int, SavedSearch> linkedSearches)
    {
        var searchName = criteria.SavedSearchId.HasValue
            && linkedSearches.TryGetValue(criteria.SavedSearchId.Value, out var s)
            ? s.Name
            : "your saved search";

        return eventType switch
        {
            CatalogEventType.ListingCreated =>
                ($"New match for {searchName}: {boat.Title}",
                 $"A new listing matches your saved search \"{searchName}\"."),
            CatalogEventType.ListingUpdated =>
                ($"{boat.Title} now matches {searchName}",
                 $"An updated listing now satisfies your saved search \"{searchName}\"."),
            CatalogEventType.PriceChanged =>
                ($"Price change on match for {searchName}",
                 $"{boat.Title} (matches \"{searchName}\") had a price change."),
            _ => (boat.Title, $"Match against \"{searchName}\"")
        };
    }

    private List<string> BuildMatchReasons(
        Models.Alerts.Criteria.SavedSearchWatchCriteria criteria,
        IReadOnlyDictionary<int, SavedSearch> linkedSearches)
    {
        var reasons = new List<string>();
        if (criteria.SavedSearchId.HasValue
            && linkedSearches.TryGetValue(criteria.SavedSearchId.Value, out var s))
        {
            reasons.Add($"Matches saved search '{s.Name}'");
            return reasons;
        }
        if (criteria.Makes is { Count: > 0 }) reasons.Add($"Make: {string.Join(", ", criteria.Makes)}");
        if (criteria.Models is { Count: > 0 }) reasons.Add($"Model: {string.Join(", ", criteria.Models)}");
        if (criteria.MinPrice.HasValue || criteria.MaxPrice.HasValue)
            reasons.Add($"Price: {criteria.MinPrice?.ToString("C0") ?? "any"} – {criteria.MaxPrice?.ToString("C0") ?? "any"}");
        if (criteria.MinYear.HasValue || criteria.MaxYear.HasValue)
            reasons.Add($"Year: {criteria.MinYear?.ToString() ?? "any"} – {criteria.MaxYear?.ToString() ?? "any"}");
        return reasons;
    }
}
