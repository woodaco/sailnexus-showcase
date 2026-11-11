using SailNexus.Models.Atlas;

namespace SailNexus.DTOs.Atlas;

/// <summary>
/// Graph-shaped projection of a codex entry for the Constellation
/// Atlas WebGL layer. Includes the minimum data the client needs to
/// place, color, and link every star in one payload — title, pillar,
/// difficulty, user state, and the slugs of its prerequisite arcs.
/// </summary>
public class ConstellationEntryDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int PillarId { get; set; }
    public string PillarSlug { get; set; } = string.Empty;
    public int TopicId { get; set; }
    public string TopicSlug { get; set; } = string.Empty;
    public CodexDifficultyTier Difficulty { get; set; }
    public int EstimatedMinutes { get; set; }
    public CodexEntryStateKind UserState { get; set; } = CodexEntryStateKind.Unread;
    public List<string> PrerequisiteSlugs { get; set; } = new();
}
