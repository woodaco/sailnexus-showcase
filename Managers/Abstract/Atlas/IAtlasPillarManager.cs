using SailNexus.DTOs.Atlas;

namespace SailNexus.Managers.Abstract.Atlas;

/// <summary>
/// Atlas taxonomy reads: pillars and topics with per-user rollups.
/// One of the six narrow interfaces that replaced the
/// <c>IAtlasManager</c> god-interface (T-0688).
/// </summary>
public interface IAtlasPillarManager
{
    /// <summary>
    /// All pillars with per-user read/mastered counts rolled in.
    /// Unauthenticated callers receive zero-valued user counts.
    /// </summary>
    Task<List<PillarDto>> GetPillarsAsync(
        string? aspNetUserId,
        CancellationToken ct = default);

    /// <summary>Single pillar by slug with per-user rollups.</summary>
    Task<PillarDto> GetPillarBySlugAsync(
        string pillarSlug,
        string? aspNetUserId,
        CancellationToken ct = default);

    /// <summary>Topics inside a pillar.</summary>
    Task<List<TopicDto>> GetTopicsAsync(
        string pillarSlug,
        CancellationToken ct = default);
}
