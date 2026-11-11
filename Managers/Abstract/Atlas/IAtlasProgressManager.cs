using SailNexus.DTOs.Atlas;

namespace SailNexus.Managers.Abstract.Atlas;

/// <summary>
/// Atlas codex-entry per-user write actions: mark-as-read and
/// bookmark toggle. One of the six narrow interfaces that replaced
/// the <c>IAtlasManager</c> god-interface (T-0688).
/// </summary>
public interface IAtlasProgressManager
{
    /// <summary>
    /// Upsert the user's state for an entry as Read (or no-op if
    /// already ≥ Read). Idempotent: only the first read awards XP
    /// and counts toward EntriesRead. Updates the progress cache row
    /// (streak, rank recompute) atomically.
    /// </summary>
    Task<MarkReadResultDto> MarkReadAsync(
        string entrySlug,
        string aspNetUserId,
        int secondsSpent,
        CancellationToken ct = default);

    /// <summary>
    /// Toggle the bookmark flag on a user's codex entry state. Creates
    /// the state row if it doesn't exist. Returns the new value.
    /// </summary>
    Task<bool> ToggleBookmarkAsync(
        string entrySlug,
        string aspNetUserId,
        CancellationToken ct = default);
}
