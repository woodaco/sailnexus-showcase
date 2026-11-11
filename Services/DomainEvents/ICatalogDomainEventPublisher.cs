using SailNexus.Models.Catalog;

namespace SailNexus.Services.DomainEvents;

/// <summary>
/// Stages <see cref="CatalogDomainEvent"/> rows for the alert matcher to
/// consume. Implements the outbox pattern: the event is added to the current
/// <c>DbContext</c>'s change tracker so it commits atomically with the
/// underlying mutation (listing update, price change, deal score update).
///
/// Callers do NOT invoke <c>SaveChangesAsync</c> — their own save commits
/// both the mutation and the event together. After save, callers should
/// invoke <see cref="IOutboxNotifier.KickDrain"/> to wake the matcher for
/// low-latency dispatch (otherwise the matcher picks up the event on its
/// next polling interval).
/// </summary>
public interface ICatalogDomainEventPublisher
{
    /// <summary>
    /// Stage a pre-constructed <see cref="CatalogDomainEvent"/> row. The row
    /// is added to the context but not saved — the caller's existing
    /// <c>SaveChangesAsync</c> commits it alongside the underlying mutation.
    /// </summary>
    void Stage(CatalogDomainEvent evt);

    /// <summary>
    /// Convenience: stage an event from a strongly-typed payload. The
    /// implementation builds the envelope with <see cref="CatalogDomainEvent.OccurredAt"/>
    /// set to UTC now and <see cref="CatalogDomainEvent.Status"/> set to Pending.
    /// </summary>
    void Stage(
        CatalogEventType eventType,
        int? boatListingId,
        string payloadJson,
        int? semanticClusterId = null,
        string? segmentKey = null);
}
