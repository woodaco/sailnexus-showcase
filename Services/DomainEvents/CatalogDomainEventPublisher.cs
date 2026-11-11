using System;
using Microsoft.Extensions.Logging;
using SailNexus.Data;
using SailNexus.Models.Catalog;

namespace SailNexus.Services.DomainEvents;

/// <summary>
/// Scoped implementation of <see cref="ICatalogDomainEventPublisher"/>. Writes
/// staged rows to the current scoped <see cref="SailboatNexusContext"/>'s
/// change tracker — the caller's <c>SaveChangesAsync</c> commits them.
/// </summary>
public sealed class CatalogDomainEventPublisher : ICatalogDomainEventPublisher
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<CatalogDomainEventPublisher> _logger;

    public CatalogDomainEventPublisher(
        SailboatNexusContext context,
        ILogger<CatalogDomainEventPublisher> logger)
    {
        _context = context;
        _logger = logger;
    }

    public void Stage(CatalogDomainEvent evt)
    {
        if (evt is null)
            throw new ArgumentNullException(nameof(evt));

        // Belt-and-suspenders: ensure OccurredAt is set and Status starts Pending.
        if (evt.OccurredAt == default)
            evt.OccurredAt = DateTime.UtcNow;
        evt.Status = CatalogDomainEventStatus.Pending;

        _context.CatalogDomainEvents.Add(evt);

        _logger.LogDebug(
            "Staged CatalogDomainEvent Type={EventType} BoatListingId={BoatListingId}",
            evt.EventType, evt.BoatListingId);
    }

    public void Stage(
        CatalogEventType eventType,
        int? boatListingId,
        string payloadJson,
        int? semanticClusterId = null,
        string? segmentKey = null)
    {
        Stage(new CatalogDomainEvent
        {
            EventType = eventType,
            BoatListingId = boatListingId,
            SemanticClusterId = semanticClusterId,
            SegmentKey = segmentKey,
            OccurredAt = DateTime.UtcNow,
            PayloadJson = payloadJson ?? "{}",
            Status = CatalogDomainEventStatus.Pending
        });
    }
}
