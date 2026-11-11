using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts.Matchers;

/// <summary>
/// BoatWatch strategy — matches <see cref="CatalogDomainEvent"/>s for a
/// specific <c>BoatListingId</c> against all active BoatWatch subscriptions
/// whose <c>CriteriaJson.boatListingId</c> equals the event's target.
///
/// Handles: PriceChanged, ListingUpdated, ListingRemoved, ListingReturned,
/// SellerActivityDetected. Each event type has its own matching logic to
/// decide whether the subscription's configured triggers fire.
/// </summary>
public sealed class BoatWatchMatchStrategy : IAlertMatchStrategy
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatWatchMatchStrategy> _logger;

    public BoatWatchMatchStrategy(
        SailboatNexusContext context,
        ILogger<BoatWatchMatchStrategy> logger)
    {
        _context = context;
        _logger = logger;
    }

    public AlertSubscriptionKind Kind => AlertSubscriptionKind.BoatWatch;

    public async Task<IReadOnlyList<NotificationEvent>> MatchAsync(
        CatalogDomainEvent evt,
        CancellationToken cancellationToken)
    {
        // BoatWatch is targeted — without a BoatListingId there's nothing to match.
        if (!evt.BoatListingId.HasValue)
            return Array.Empty<NotificationEvent>();

        var boatId = evt.BoatListingId.Value;

        var boat = await _context.BoatListings
            .Include(b => b.Images)
            .FirstOrDefaultAsync(b => b.Id == boatId, cancellationToken);
        if (boat is null)
        {
            _logger.LogDebug("BoatWatch skip — boat {BoatId} not found", boatId);
            return Array.Empty<NotificationEvent>();
        }

        // Find every live BoatWatch subscription pointing at this boat.
        // Querying JSON in SQL Server is costly — we fetch the candidate set
        // filtered only on Kind + IsActive + PausedUntil, then filter in-memory
        // on CriteriaJson.boatListingId. Candidate set is small for BoatWatch
        // (power users rarely watch more than a few dozen boats each, so
        // the total row count scales with active boats × few-dozen average
        // watchers per hot boat — still manageable). Phase C optimization:
        // add a computed persisted column for boatListingId + index if volume
        // demands it; deferred per plan.
        var now = DateTime.UtcNow;
        var candidateSubs = await _context.AlertSubscriptions
            .Where(s => s.Kind == AlertSubscriptionKind.BoatWatch
                        && s.IsActive
                        && (s.PausedUntil == null || s.PausedUntil <= now))
            .ToListAsync(cancellationToken);

        var result = new List<NotificationEvent>();

        foreach (var sub in candidateSubs)
        {
            var criteria = CriteriaSerializer.DeserializeBoatWatch(sub.CriteriaJson);
            if (criteria is null)
            {
                _logger.LogWarning("BoatWatch subscription {SubId} has malformed CriteriaJson — skipping", sub.Id);
                continue;
            }
            if (criteria.BoatListingId != boatId) continue;

            var fired = TryMatch(evt, criteria, boat, sub, out var title, out var body, out var severity, out var extraPayload);
            if (!fired) continue;

            var payload = MatcherHelpers.BuildBoatPayload(boat, extraPayload);
            result.Add(MatcherHelpers.BuildNotificationEvent(
                subscription: sub,
                catalogEvent: evt,
                severity: severity,
                title: title!,
                body: body!,
                payloadJson: payload,
                primaryBoatId: boat.Id));
        }

        return result;
    }

    private bool TryMatch(
        CatalogDomainEvent evt,
        Models.Alerts.Criteria.BoatWatchCriteria criteria,
        Models.Listings.BoatListing boat,
        AlertSubscription sub,
        out string? title,
        out string? body,
        out NotificationSeverity severity,
        out Dictionary<string, object?> extraPayload)
    {
        title = null;
        body = null;
        severity = NotificationSeverity.Info;
        extraPayload = new Dictionary<string, object?>();

        switch (evt.EventType)
        {
            case CatalogEventType.PriceChanged:
                {
                    using var doc = SafeParse(evt.PayloadJson);
                    var deltaAbs = GetDecimal(doc, "deltaAbs") ?? 0m;
                    var deltaPct = GetDecimal(doc, "deltaPct") ?? 0m;
                    var fromPrice = GetDecimal(doc, "from") ?? 0m;
                    var toPrice = GetDecimal(doc, "to") ?? boat.Price;

                    // Respect the user's configured triggers.
                    var isDrop = deltaAbs < 0;
                    var shouldFire = criteria.WatchAnyPriceChange
                        || (isDrop && criteria.PriceDropAbs.HasValue && -deltaAbs >= criteria.PriceDropAbs.Value)
                        || (isDrop && criteria.PriceDropPct.HasValue && -deltaPct >= criteria.PriceDropPct.Value)
                        || (isDrop && !criteria.PriceDropAbs.HasValue && !criteria.PriceDropPct.HasValue); // default to any drop
                    if (!shouldFire) return false;

                    severity = SeverityRules.ForBoatWatchPriceChange(deltaAbs, deltaPct);
                    var direction = isDrop ? "dropped" : "increased";
                    title = $"{boat.Title} {direction} {FormatCurrency(Math.Abs(deltaAbs), boat.Currency)}";
                    body = $"Price {direction} from {FormatCurrency(fromPrice, boat.Currency)} to {FormatCurrency(toPrice, boat.Currency)} ({deltaPct:+0.##;-0.##;0}%).";
                    extraPayload["priceChange"] = new { fromPrice, toPrice, deltaAbs, deltaPct };
                    return true;
                }

            case CatalogEventType.ListingRemoved:
                if (!criteria.WatchListingRemoved) return false;
                severity = NotificationSeverity.Urgent;
                title = $"{boat.Title} is no longer listed";
                body = "This boat is no longer visible at its source. It may have been sold or withdrawn.";
                {
                    using var removedDoc = SafeParse(evt.PayloadJson);
                    extraPayload["reason"] = GetString(removedDoc, "reason");
                }
                return true;

            case CatalogEventType.ListingReturned:
                if (!criteria.WatchListingReturned) return false;
                severity = NotificationSeverity.Notable;
                title = $"{boat.Title} is listed again";
                body = "This boat is back on the market. Pricing may have changed since you last saw it.";
                return true;

            case CatalogEventType.SellerActivityDetected:
                if (!criteria.WatchSellerActivity) return false;
                severity = NotificationSeverity.Notable;
                {
                    using var doc = SafeParse(evt.PayloadJson);
                    var activityKind = GetString(doc, "activityKind") ?? "seller_activity";
                    var adjustmentCount = GetInt(doc, "adjustmentCount");
                    title = $"Seller activity on {boat.Title}";
                    body = activityKind switch
                    {
                        "frequent_reprices" when adjustmentCount.HasValue =>
                            $"The seller has adjusted the price {adjustmentCount.Value} times in the last 30 days.",
                        "relist_after_removal" =>
                            "This listing was removed and then relisted within 14 days.",
                        "description_materially_changed" =>
                            "The listing description was significantly rewritten.",
                        _ => "This seller shows activity worth a closer look."
                    };
                    extraPayload["activityKind"] = activityKind;
                    return true;
                }

            default:
                // ListingUpdated and other event types are explicitly out of scope
                // for BoatWatch (see EventKindRouter — BoatWatch is not on
                // ListingUpdated's route). Defense-in-depth: any unrouted event
                // that reaches this matcher does nothing.
                return false;
        }
    }

    private static JsonDocument? SafeParse(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
    }

    private static decimal? GetDecimal(JsonDocument? doc, string property)
    {
        if (doc is null) return null;
        if (!doc.RootElement.TryGetProperty(property, out var prop)) return null;
        if (prop.ValueKind != JsonValueKind.Number) return null;
        return prop.TryGetDecimal(out var v) ? v : null;
    }

    private static int? GetInt(JsonDocument? doc, string property)
    {
        if (doc is null) return null;
        if (!doc.RootElement.TryGetProperty(property, out var prop)) return null;
        if (prop.ValueKind != JsonValueKind.Number) return null;
        return prop.TryGetInt32(out var v) ? v : null;
    }

    private static string? GetString(JsonDocument? doc, string property)
    {
        if (doc is null) return null;
        if (!doc.RootElement.TryGetProperty(property, out var prop)) return null;
        return prop.ValueKind == JsonValueKind.String ? prop.GetString() : null;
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
