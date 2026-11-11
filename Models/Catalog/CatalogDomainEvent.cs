using System;

namespace SailNexus.Models.Catalog;

/// <summary>
/// Append-only outbox row emitted by the scraper + enrichment pipelines.
/// Consumed by <c>AlertMatcherBackgroundService</c>, which finds matching
/// subscriptions and produces <see cref="NotificationEvent"/> rows.
///
/// The outbox pattern: these rows are staged via <c>IDomainEventPublisher.Stage()</c>
/// inside the same EF transaction that commits the underlying mutation
/// (new BoatListing, price history insert, DealScore update, etc). Atomicity
/// with the write is free; matching is async.
///
/// 30-day retention — derived <see cref="NotificationEvent"/> rows hold the
/// user-visible history.
/// </summary>
public class CatalogDomainEvent
{
    public long Id { get; set; }

    public CatalogEventType EventType { get; set; }

    /// <summary>
    /// The listing this event is about. Null for market/cluster aggregate
    /// events that don't target a single listing.
    /// </summary>
    public int? BoatListingId { get; set; }

    /// <summary>
    /// Semantic cluster ID for cluster/market events. Nullable.
    /// </summary>
    public int? SemanticClusterId { get; set; }

    /// <summary>
    /// Stable market segment key for <see cref="CatalogEventType.MarketSegmentAggregated"/>
    /// events. Format TBD by product — see plan Open Questions.
    /// </summary>
    public string? SegmentKey { get; set; }

    public DateTime OccurredAt { get; set; }

    /// <summary>
    /// Event-specific payload. Shape varies by <see cref="EventType"/>.
    /// Examples:
    ///  PriceChanged: <c>{ "from": 95000, "to": 89000, "deltaAbs": 6000, "deltaPct": 6.3 }</c>
    ///  DealScoreChanged: <c>{ "from": 72, "to": 88, "crossedUp": true, "confidence": 0.91 }</c>
    ///  SellerActivityDetected: <c>{ "activityKind": "relist_after_removal", "details": {...} }</c>
    /// </summary>
    public string PayloadJson { get; set; } = "{}";

    public CatalogDomainEventStatus Status { get; set; } = CatalogDomainEventStatus.Pending;

    public DateTime? ProcessedAt { get; set; }

    public int AttemptCount { get; set; }

    public string? LastError { get; set; }
}
