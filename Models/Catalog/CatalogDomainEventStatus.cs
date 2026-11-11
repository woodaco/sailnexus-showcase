namespace SailNexus.Models.Catalog;

/// <summary>
/// Processing state of a <see cref="CatalogDomainEvent"/> outbox row.
/// The matcher drains rows with <see cref="Pending"/> state; after max attempts
/// they move to <see cref="Failed"/> and are inspected by operators.
/// </summary>
public enum CatalogDomainEventStatus : byte
{
    Pending = 0,
    Processed = 1,
    Failed = 2
}
