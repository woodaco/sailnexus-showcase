using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Shared helpers for collectors implementing the W8-1 SQL-side filter contract.
/// The manager constructs a single <see cref="JourneyCollectorFilter"/> per
/// request and every collector consults these helpers so the filter semantics
/// stay consistent across all 18 sources.
/// </summary>
internal static class JourneyCollectorFilterHelpers
{
    private const string BoatThreadPrefix = "boat:";
    private const string SearchThreadPrefix = "search:";
    private const string AtlasThreadPrefix = "atlas:";
    private const string AtlasGlossaryThreadPrefix = "atlas-glossary:";
    private const string AtlasHistoryThreadPrefix = "atlas-history:";
    private const string AtlasLabThreadPrefix = "atlas-lab:";

    /// <summary>
    /// True if a collector that only emits boat-keyed threads
    /// (<c>"boat:{id}"</c>) can possibly satisfy the requested filter.
    /// </summary>
    public static bool IsCompatibleWithBoatThread(JourneyCollectorFilter filter)
    {
        if (filter.BoatListingId.HasValue) return true;
        if (string.IsNullOrEmpty(filter.ThreadKey)) return true;
        return filter.ThreadKey.StartsWith(BoatThreadPrefix, StringComparison.Ordinal);
    }

    /// <summary>
    /// Resolve the explicit boat-listing-id this query is constrained to, if any.
    /// Prefers the typed <see cref="JourneyCollectorFilter.BoatListingId"/>,
    /// falls back to parsing a <c>"boat:{id}"</c> thread key.
    /// </summary>
    public static int? ResolveBoatListingId(JourneyCollectorFilter filter)
    {
        if (filter.BoatListingId.HasValue) return filter.BoatListingId.Value;
        if (string.IsNullOrEmpty(filter.ThreadKey)) return null;
        if (!filter.ThreadKey.StartsWith(BoatThreadPrefix, StringComparison.Ordinal)) return null;
        var tail = filter.ThreadKey.AsSpan(BoatThreadPrefix.Length);
        return int.TryParse(tail, out var id) ? id : null;
    }

    /// <summary>
    /// True if a collector that only emits search-keyed threads can satisfy the filter.
    /// </summary>
    public static bool IsCompatibleWithSearchThread(JourneyCollectorFilter filter)
    {
        // search:* threads carry no boat listing — a boat filter excludes them entirely.
        if (filter.BoatListingId.HasValue) return false;
        if (string.IsNullOrEmpty(filter.ThreadKey)) return true;
        return filter.ThreadKey.StartsWith(SearchThreadPrefix, StringComparison.Ordinal);
    }

    /// <summary>
    /// Resolve the explicit saved-search id this query is constrained to, if any.
    /// </summary>
    public static int? ResolveSavedSearchId(JourneyCollectorFilter filter)
    {
        if (string.IsNullOrEmpty(filter.ThreadKey)) return null;
        if (!filter.ThreadKey.StartsWith(SearchThreadPrefix, StringComparison.Ordinal)) return null;
        var tail = filter.ThreadKey.AsSpan(SearchThreadPrefix.Length);
        return int.TryParse(tail, out var id) ? id : null;
    }

    /// <summary>
    /// True if a collector that only emits atlas-keyed threads
    /// (<c>"atlas:..."</c>, <c>"atlas-history:..."</c>, <c>"atlas-lab:..."</c>,
    /// <c>"atlas-glossary:..."</c>) can satisfy the filter.
    /// </summary>
    public static bool IsCompatibleWithAtlasThread(JourneyCollectorFilter filter, string atlasPrefix)
    {
        if (filter.BoatListingId.HasValue) return false;
        if (string.IsNullOrEmpty(filter.ThreadKey)) return true;
        return filter.ThreadKey.StartsWith(atlasPrefix, StringComparison.Ordinal);
    }

    /// <summary>Convenience prefixes — collectors pass the one they emit.</summary>
    public static string AtlasPrefix => AtlasThreadPrefix;
    public static string AtlasGlossaryPrefix => AtlasGlossaryThreadPrefix;
    public static string AtlasHistoryPrefix => AtlasHistoryThreadPrefix;
    public static string AtlasLabPrefix => AtlasLabThreadPrefix;
}
