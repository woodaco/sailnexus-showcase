using SailNexus.DTOs.Atlas;

namespace SailNexus.Managers.Abstract.Atlas;

/// <summary>
/// Atlas codex entry reads: card grids, full entries, constellation
/// graph projection, and boat-matched curriculum. One of the six
/// narrow interfaces that replaced the <c>IAtlasManager</c>
/// god-interface (T-0688).
/// </summary>
public interface IAtlasEntryManager
{
    /// <summary>
    /// Published entries inside a pillar, optionally filtered to a
    /// single topic. Returns slim card-shaped DTOs (no body) for
    /// landing-page grids.
    /// </summary>
    Task<List<CodexEntryCardDto>> GetEntriesByPillarAsync(
        string pillarSlug,
        string? topicSlug,
        string? aspNetUserId,
        int limit,
        CancellationToken ct = default);

    /// <summary>
    /// Flat graph projection of every published entry — slim cards
    /// plus their prerequisite slug list — so the Constellation Atlas
    /// can lay out stars and prerequisite arcs in one payload.
    /// </summary>
    Task<List<ConstellationEntryDto>> GetAllEntriesForConstellationAsync(
        string? aspNetUserId,
        CancellationToken ct = default);

    /// <summary>
    /// Full entry by slug (with MDX body, citations, prereqs, related,
    /// and the caller's personal state if authenticated).
    /// Throws <see cref="KeyNotFoundException"/> if not found.
    /// </summary>
    Task<CodexEntryDto> GetEntryBySlugAsync(
        string slug,
        string? aspNetUserId,
        CancellationToken ct = default);

    /// <summary>
    /// Curriculum-shaped result: entries matched to a specific boat
    /// by its rig, keel, hull type, builder, designer, etc. Drives
    /// the Boat Detail "Lore" tab — "Prepare to sail this boat".
    /// Throws <see cref="KeyNotFoundException"/> if the boat does
    /// not exist.
    /// </summary>
    Task<BoatLoreDto> GetEntriesForBoatAsync(
        int boatId,
        string? aspNetUserId,
        CancellationToken ct = default);
}
