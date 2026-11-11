namespace SailNexus.Services.Journey;

/// <summary>
/// Thin adapter over <see cref="Microsoft.Extensions.Caching.Memory.IMemoryCache"/>
/// that gives the rest of the journey subsystem a typed handle for
/// invalidation. <see cref="JourneyManager"/>'s 60s collector-result cache is
/// invalidated whenever the live broadcaster fan-outs a new event for the
/// user, so subsequent summary/insights reads pick up the change instead of
/// serving stale cached events.
///
/// W8-5: dedicated interface so collaborators (broadcaster, write managers,
/// future invalidators) don't all need to know the cache key layout.
/// </summary>
public interface IJourneyEventCache
{
    /// <summary>Invalidate every cached entry for the given user.</summary>
    void InvalidateUser(string aspNetUserId);
}
