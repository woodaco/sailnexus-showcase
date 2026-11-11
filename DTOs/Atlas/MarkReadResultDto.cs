using SailNexus.Models.Atlas;

namespace SailNexus.DTOs.Atlas;

/// <summary>
/// Result of a mark-read / mark-mastered write. Echoes the new entry
/// state and the (possibly-rank-advanced) progress snapshot so the
/// client can animate its XP bar and rank badge without a second
/// round-trip.
/// </summary>
public class MarkReadResultDto
{
    public int CodexEntryId { get; set; }
    public string CodexEntrySlug { get; set; } = string.Empty;
    public CodexEntryStateKind NewState { get; set; }
    public int XpAwarded { get; set; }
    public bool IsFirstRead { get; set; }
    public bool DidRankAdvance { get; set; }
    public AtlasRank? NewRank { get; set; }
    public UserAtlasProgressDto Progress { get; set; } = new();
}
