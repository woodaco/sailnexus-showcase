using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Journey Manager — IDesign Pattern: Manager handles internal orchestration and
/// database operations. Aggregates events from every activity source into the
/// single voyage timeline shape.
///
/// Phase 1 scope: paginated feed across three source collectors (boat views,
/// favorites, search activity). Later phases will add stages, milestones, insights,
/// threads, and a summary endpoint.
/// </summary>
public interface IJourneyManager
{
    /// <summary>
    /// Paginated voyage feed. Aggregates across all registered collectors (or a
    /// filtered subset if <see cref="JourneyQuery.Types"/> is set), sorts by
    /// timestamp descending, and returns a page.
    /// </summary>
    /// <param name="aspNetUserId">
    /// AspNetUserId string from the JWT. The manager resolves the internal
    /// <c>User.Id</c> once and passes both to collectors.
    /// </param>
    Task<JourneyResponse> GetJourneyAsync(
        string aspNetUserId,
        JourneyQuery query,
        CancellationToken ct = default);

    /// <summary>
    /// Bootstrap endpoint: returns events + stages + milestones + insights +
    /// threads in a single round-trip. Bounded to the last 365 days with a
    /// hard cap on event count so the response stays fast for power users.
    /// </summary>
    Task<JourneySummary> GetSummaryAsync(
        string aspNetUserId,
        CancellationToken ct = default);

    /// <summary>
    /// Stand-alone milestones endpoint for the Commendations panel when the
    /// user wants to refresh the achievements without reloading the whole voyage.
    /// </summary>
    Task<List<JourneyMilestone>> GetMilestonesAsync(
        string aspNetUserId,
        CancellationToken ct = default);

    /// <summary>
    /// Stand-alone insights endpoint used by the Insights view. Computes
    /// aggregate stats + narrative bullets from the full journey.
    /// </summary>
    Task<JourneyInsights> GetInsightsAsync(
        string aspNetUserId,
        CancellationToken ct = default);
}
