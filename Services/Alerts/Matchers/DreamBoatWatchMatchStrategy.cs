using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts.Matchers;

/// <summary>
/// DreamBoatWatch strategy — matches <see cref="CatalogEventType.ListingCreated"/>
/// events against all active <see cref="AlertSubscriptionKind.DreamBoatWatch"/>
/// subscriptions whose <c>Make</c> + optional <c>Model</c> match the new
/// listing's specs. This is the iteration-2 counterpart to
/// <see cref="SailNexus.Models.Listings.UserFavoriteBoat"/>: a user who has
/// favorited a boat MODEL (e.g. "Catalina 36 MkII") gets notified when a
/// matching listing lands in the aggregation pipeline.
///
/// Also honors optional price/year/length guards so an alert doesn't fire on
/// a listing that's outside the dreamer's budget or cruising criteria.
/// </summary>
public sealed class DreamBoatWatchMatchStrategy : IAlertMatchStrategy
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<DreamBoatWatchMatchStrategy> _logger;

    public DreamBoatWatchMatchStrategy(
        SailboatNexusContext context,
        ILogger<DreamBoatWatchMatchStrategy> logger)
    {
        _context = context;
        _logger = logger;
    }

    public AlertSubscriptionKind Kind => AlertSubscriptionKind.DreamBoatWatch;

    public async Task<IReadOnlyList<NotificationEvent>> MatchAsync(
        CatalogDomainEvent evt,
        CancellationToken cancellationToken)
    {
        // Dream boat watchers only care about newly-listed boats. Price moves
        // on existing listings are handled by BoatWatch/DealWatch.
        if (evt.EventType != CatalogEventType.ListingCreated)
            return Array.Empty<NotificationEvent>();
        if (!evt.BoatListingId.HasValue)
            return Array.Empty<NotificationEvent>();

        var boatId = evt.BoatListingId.Value;
        var boat = await _context.BoatListings
            .Include(b => b.Images)
            .FirstOrDefaultAsync(b => b.Id == boatId, cancellationToken);
        if (boat is null)
        {
            _logger.LogDebug("DreamBoatWatch skip — boat {BoatId} not found", boatId);
            return Array.Empty<NotificationEvent>();
        }

        if (string.IsNullOrWhiteSpace(boat.Make))
        {
            // No make on the listing → impossible to match a dream boat criteria.
            return Array.Empty<NotificationEvent>();
        }

        var now = DateTime.UtcNow;
        var candidateSubs = await _context.AlertSubscriptions
            .Where(s => s.Kind == AlertSubscriptionKind.DreamBoatWatch
                        && s.IsActive
                        && (s.PausedUntil == null || s.PausedUntil <= now))
            .ToListAsync(cancellationToken);

        if (candidateSubs.Count == 0)
            return Array.Empty<NotificationEvent>();

        var results = new List<NotificationEvent>();
        var boatMake = (boat.Make ?? string.Empty).Trim();
        var boatModel = (boat.Model ?? string.Empty).Trim();

        foreach (var sub in candidateSubs)
        {
            var criteria = CriteriaSerializer.DeserializeDreamBoatWatch(sub.CriteriaJson);
            if (criteria is null)
            {
                _logger.LogWarning("DreamBoatWatch subscription {SubId} has malformed CriteriaJson — skipping", sub.Id);
                continue;
            }

            if (!MatchesMakeModel(criteria, boatMake, boatModel)) continue;
            if (!MatchesGuards(criteria, boat)) continue;

            var title = $"Dream boat just listed: {boat.Title}";
            var priceStr = boat.Price > 0 ? FormatCurrency(boat.Price, boat.Currency) : "price on request";
            var location = string.Join(", ", new[] { boat.City, boat.State, boat.Country }
                .Where(x => !string.IsNullOrWhiteSpace(x)));
            var body = string.IsNullOrEmpty(location)
                ? $"A new {criteria.Make} {criteria.Model ?? "model"} matching your dream list just appeared at {priceStr}."
                : $"A new {criteria.Make} {criteria.Model ?? "model"} matching your dream list just appeared at {priceStr} in {location}.";

            var extraPayload = new Dictionary<string, object?>
            {
                ["dreamMake"] = criteria.Make,
                ["dreamModel"] = criteria.Model,
                ["userFavoriteBoatId"] = criteria.UserFavoriteBoatId
            };
            var payloadJson = MatcherHelpers.BuildBoatPayload(boat, extraPayload);

            results.Add(MatcherHelpers.BuildNotificationEvent(
                subscription: sub,
                catalogEvent: evt,
                severity: NotificationSeverity.Notable,
                title: title,
                body: body,
                payloadJson: payloadJson,
                primaryBoatId: boat.Id));
        }

        return results;
    }

    private static bool MatchesMakeModel(Models.Alerts.Criteria.DreamBoatWatchCriteria criteria, string boatMake, string boatModel)
    {
        if (string.IsNullOrWhiteSpace(criteria.Make)) return false;
        if (!string.Equals(criteria.Make.Trim(), boatMake, StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrWhiteSpace(criteria.Model)) return true;
        // Model is a substring match — "36" should hit "Catalina 36 MkII".
        return boatModel.Contains(criteria.Model.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesGuards(Models.Alerts.Criteria.DreamBoatWatchCriteria criteria, Models.Listings.BoatListing boat)
    {
        if (criteria.MaxPrice.HasValue && boat.Price > 0 && boat.Price > criteria.MaxPrice.Value) return false;
        if (criteria.MinYear.HasValue && boat.Year is > 0 && boat.Year < criteria.MinYear.Value) return false;
        if (criteria.MaxYear.HasValue && boat.Year is > 0 && boat.Year > criteria.MaxYear.Value) return false;
        if (criteria.MinLengthFeet.HasValue && boat.LengthOverall is > 0 && boat.LengthOverall < criteria.MinLengthFeet.Value) return false;
        if (criteria.MaxLengthFeet.HasValue && boat.LengthOverall is > 0 && boat.LengthOverall > criteria.MaxLengthFeet.Value) return false;
        return true;
    }

    private static string FormatCurrency(decimal amount, string? currency)
    {
        var symbol = currency switch
        {
            "USD" => "$",
            "EUR" => "€",
            "GBP" => "£",
            _ => "$"
        };
        return $"{symbol}{amount:N0}";
    }
}
