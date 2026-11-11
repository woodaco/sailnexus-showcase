namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Resolves a user's saved-search id into a typed <see cref="SegmentFilter"/>.
/// Split out of the old god <c>IAnalyticsManager</c> (T-0688 Wave C) so any
/// controller that just needs to translate "savedSearchId" query param into a
/// segment record takes a single-method dependency instead of the entire
/// analytics god-interface.
/// </summary>
public interface ISegmentFilterResolver
{
    /// <summary>
    /// Resolves a user's saved-search id into a typed segment filter. Returns
    /// null if the search doesn't exist or belongs to a different user.
    /// </summary>
    Task<SegmentFilter?> LoadSegmentFilterAsync(int userId, int savedSearchId, CancellationToken cancellationToken = default);
}
