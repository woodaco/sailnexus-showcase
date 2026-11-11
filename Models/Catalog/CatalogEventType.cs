namespace SailNexus.Models.Catalog;

/// <summary>
/// Types of catalog mutation events emitted to the append-only
/// <see cref="CatalogDomainEvent"/> outbox. Consumed by the alert matcher.
/// Values 1–7 are per-listing events; 100+ are aggregate events.
/// </summary>
public enum CatalogEventType : byte
{
    ListingCreated = 1,
    ListingUpdated = 2,
    PriceChanged = 3,
    ListingRemoved = 4,
    ListingReturned = 5,
    DealScoreChanged = 6,
    SellerActivityDetected = 7,
    MarketSegmentAggregated = 100
}
