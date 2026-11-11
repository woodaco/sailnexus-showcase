namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Typed filter pulled from a user's SavedSearch row. Analytics methods
/// optionally apply this to their LINQ queries so the resulting metrics,
/// trends and insights are scoped to the chosen segment.
///
/// Lives in <c>SailNexus.Managers.Abstract.Analytics</c> alongside the narrow
/// interfaces that consume it (T-0688 Wave C split of the old god
/// <c>IAnalyticsManager</c>).
/// </summary>
public sealed record SegmentFilter(
    int SavedSearchId,
    string Name,
    string? Make,
    string? Model,
    decimal? MinLength,
    decimal? MaxLength,
    int? MinYear,
    int? MaxYear,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Location);
