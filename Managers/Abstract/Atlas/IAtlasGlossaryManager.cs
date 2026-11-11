using SailNexus.DTOs.Atlas;

namespace SailNexus.Managers.Abstract.Atlas;

/// <summary>
/// Atlas glossary reads and first-time-learn writes. One of the six
/// narrow interfaces that replaced the <c>IAtlasManager</c>
/// god-interface (T-0688).
/// </summary>
public interface IAtlasGlossaryManager
{
    /// <summary>All published glossary terms (cached client-side).</summary>
    Task<List<GlossaryTermDto>> GetGlossaryAsync(
        CancellationToken ct = default);

    /// <summary>
    /// Record a first-time glossary hover. Rate-limited per user per
    /// day to prevent event spam; subsequent hovers only bump the
    /// hover count. Returns <c>true</c> if a new term was learned
    /// (caller should show the "learned" toast).
    /// </summary>
    Task<bool> RecordGlossaryHoverAsync(
        string termSlug,
        string aspNetUserId,
        CancellationToken ct = default);
}
