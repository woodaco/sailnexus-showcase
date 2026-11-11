using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Optional per-request filter applied SQL-side by each collector. When a field
/// is null the collector ignores it. When set, the collector must constrain its
/// query so the filter is enforced at the database — never in-memory.
///
/// <para>
/// W8-1: pushing the filter into the SQL layer removes the round-trip-plus-discard
/// pattern the manager used to apply (collect everything, then <c>.Where(...)</c>
/// in memory). For boats with many activity rows this trimmed several MB per
/// "view this boat's thread" query.
/// </para>
/// </summary>
public readonly record struct JourneyCollectorFilter(
    int? BoatListingId,
    string? ThreadKey)
{
    /// <summary>Pass-through filter that matches every event.</summary>
    public static JourneyCollectorFilter None => new(null, null);

    /// <summary>True if any filter dimension is set and collectors must constrain SQL.</summary>
    public bool HasAny => BoatListingId.HasValue || !string.IsNullOrEmpty(ThreadKey);
}

/// <summary>
/// A pluggable source of <see cref="JourneyEvent"/> rows. Implementations read one or
/// more activity entities from the database and project them into the canonical
/// journey-event shape.
///
/// IDesign note: collectors are an internal detail of <c>JourneyManager</c> and are
/// registered as scoped services so they share the request-scoped DbContext.
/// </summary>
public interface IJourneyEventCollector
{
    /// <summary>
    /// The event types this collector produces. Used by <c>JourneyManager</c> to skip
    /// collectors when the caller has requested a narrower filter.
    /// </summary>
    IReadOnlyCollection<JourneyEventType> HandledTypes { get; }

    /// <summary>
    /// Read events for a single user within an optional time window.
    /// </summary>
    /// <param name="userId">Internal <c>User.Id</c> (int), not the AspNetUserId string.</param>
    /// <param name="aspNetUserId">AspNetUserId string — provided because some activity
    /// tables (<c>SearchActivity</c>) key by the identity string rather than the
    /// internal int.</param>
    /// <param name="since">Inclusive lower bound (UTC). Null means no lower bound.</param>
    /// <param name="until">Exclusive upper bound (UTC). Null means no upper bound.</param>
    /// <param name="limit">Per-collector cap — applied at the SQL level so one noisy
    /// source cannot starve the overall response.</param>
    /// <param name="filter">Optional boat/thread filter applied SQL-side. When the
    /// collector cannot produce events that match the filter (e.g. a search-saved
    /// collector with a <c>boat:</c> filter), it should return an empty list.</param>
    Task<IReadOnlyList<JourneyEvent>> CollectAsync(
        int userId,
        string aspNetUserId,
        DateTime? since,
        DateTime? until,
        int limit,
        JourneyCollectorFilter filter,
        CancellationToken ct);
}
