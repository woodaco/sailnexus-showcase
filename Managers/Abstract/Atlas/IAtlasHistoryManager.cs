using SailNexus.DTOs.Atlas;

namespace SailNexus.Managers.Abstract.Atlas;

/// <summary>
/// Atlas history globe data + per-user history interactions, lab
/// completion, and the aggregated progress snapshot read. One of the
/// six narrow interfaces that replaced the <c>IAtlasManager</c>
/// god-interface (T-0688).
/// </summary>
public interface IAtlasHistoryManager
{
    /// <summary>All historical ports and famous voyages for the History Atlas globe.</summary>
    Task<HistoryAtlasDataDto> GetHistoryAtlasDataAsync(CancellationToken ct = default);

    /// <summary>Per-user snapshot (XP, rank, streak, per-pillar progress).</summary>
    Task<UserAtlasProgressDto> GetUserProgressAsync(
        string aspNetUserId,
        CancellationToken ct = default);

    /// <summary>
    /// Record an interactive lab completion. Upserts user state, awards XP
    /// (100 base + 50 mastery bonus if score >= 90%), and broadcasts events.
    /// </summary>
    Task<LabCompletionResultDto> RecordLabCompletionAsync(
        string labSlug,
        string aspNetUserId,
        int scorePct,
        CancellationToken ct = default);

    /// <summary>
    /// All published interactive labs as slim summary cards, with the
    /// caller's per-lab state attached when authenticated. Anonymous
    /// callers get the same list with <c>UserState = null</c>.
    /// </summary>
    Task<List<AtlasLabSummaryDto>> GetLabsAsync(
        string? aspNetUserId,
        CancellationToken ct = default);

    /// <summary>
    /// Full detail for a single lab including config JSON, with the
    /// caller's attempt history attached when authenticated.
    /// </summary>
    Task<AtlasLabDetailDto> GetLabBySlugAsync(
        string labSlug,
        string? aspNetUserId,
        CancellationToken ct = default);

    /// <summary>
    /// Record a historical port dock (first-time only awards 5 XP).
    /// </summary>
    Task<HistoryInteractionResultDto> RecordPortDockAsync(
        int portId,
        string aspNetUserId,
        CancellationToken ct = default);

    /// <summary>
    /// Record a famous voyage exploration (first-time only awards 10 XP).
    /// </summary>
    Task<HistoryInteractionResultDto> RecordVoyageExploreAsync(
        int voyageId,
        string aspNetUserId,
        CancellationToken ct = default);
}
