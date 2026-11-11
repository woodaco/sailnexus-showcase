using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;

namespace SailNexus.Services.Alerts;

/// <summary>
/// Static routing table mapping each <see cref="CatalogEventType"/> to the
/// <see cref="AlertSubscriptionKind"/>s that care about it. Used by the
/// matcher to avoid invoking strategies that have nothing to do.
///
/// See plan harmonic-singing-reef Section 2.4.
/// </summary>
public static class EventKindRouter
{
    private static readonly IReadOnlyDictionary<CatalogEventType, AlertSubscriptionKind[]> Routes =
        new Dictionary<CatalogEventType, AlertSubscriptionKind[]>
        {
            [CatalogEventType.ListingCreated] =
            [
                AlertSubscriptionKind.SavedSearchWatch,
                AlertSubscriptionKind.SimilarBoatWatch,
                AlertSubscriptionKind.DealWatch,
            ],
            // BoatWatch deliberately excluded — its contract is price/removal/
            // return only. Detail-edit churn is noise to a "watch this boat"
            // subscriber. If we add a "notify on listing changes" option later,
            // re-add BoatWatch here.
            [CatalogEventType.ListingUpdated] =
            [
                AlertSubscriptionKind.SavedSearchWatch,
                AlertSubscriptionKind.DealWatch,
            ],
            [CatalogEventType.ListingReturned] = [AlertSubscriptionKind.BoatWatch],
            [CatalogEventType.ListingRemoved] = [AlertSubscriptionKind.BoatWatch],
            [CatalogEventType.PriceChanged] =
            [
                AlertSubscriptionKind.BoatWatch,
                AlertSubscriptionKind.SavedSearchWatch,
                AlertSubscriptionKind.DealWatch,
            ],
            [CatalogEventType.DealScoreChanged] = [AlertSubscriptionKind.DealWatch],
            [CatalogEventType.SellerActivityDetected] = [AlertSubscriptionKind.BoatWatch],
            [CatalogEventType.MarketSegmentAggregated] = [AlertSubscriptionKind.MarketWatch],
        };

    /// <summary>
    /// Returns the set of subscription kinds that should be evaluated for a
    /// given catalog event type. Empty array if the event type has no routes.
    /// </summary>
    public static IReadOnlyList<AlertSubscriptionKind> RoutesFor(CatalogEventType eventType)
    {
        return Routes.TryGetValue(eventType, out var kinds) ? kinds : [];
    }
}
