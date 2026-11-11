using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts.Matchers;

/// <summary>
/// Per-Kind matcher strategy. Given a single <see cref="CatalogDomainEvent"/>,
/// produces zero or more <see cref="NotificationEvent"/> rows for the
/// subscriptions of this strategy's Kind that matched.
///
/// Strategies are registered as <c>IEnumerable&lt;IAlertMatchStrategy&gt;</c>
/// and keyed by <see cref="Kind"/> at dispatch time by the matcher host.
///
/// Returned NotificationEvents are NOT saved by the strategy — the host
/// aggregates across kinds and saves in a single transaction per
/// catalog event.
/// </summary>
public interface IAlertMatchStrategy
{
    AlertSubscriptionKind Kind { get; }

    Task<IReadOnlyList<NotificationEvent>> MatchAsync(
        CatalogDomainEvent evt,
        CancellationToken cancellationToken);
}
