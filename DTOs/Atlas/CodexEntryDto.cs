using SailNexus.Models.Atlas;

namespace SailNexus.DTOs.Atlas;

/// <summary>
/// Full codex entry payload for the reader. Matches the shape the MDsveX
/// renderer expects.
/// </summary>
public class CodexEntryDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public int PillarId { get; set; }
    public string PillarSlug { get; set; } = string.Empty;
    public string PillarName { get; set; } = string.Empty;
    public int TopicId { get; set; }
    public string TopicSlug { get; set; } = string.Empty;
    public string TopicName { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string BodyMdx { get; set; } = string.Empty;

    public CodexDifficultyTier Difficulty { get; set; }
    public int EstimatedMinutes { get; set; }
    public CodexVisualKind VisualKind { get; set; }
    public string? HeroImageUrl { get; set; }
    public string? HeroImageAttribution { get; set; }
    public int? InteractiveLabId { get; set; }
    public string? InteractiveLabSlug { get; set; }

    /// <summary>
    /// Slug of the published quiz attached to this entry, when one exists.
    /// Derived from the AtlasQuizzes table joined on CodexEntryId. Null when
    /// the entry has no quiz. (W9-3 — replaces SPA-side slug inference.)
    /// </summary>
    public string? QuizSlug { get; set; }

    /// <summary>True when a published quiz exists for this entry. (W9-3)</summary>
    public bool HasQuiz { get; set; }

    public List<string> Tags { get; set; } = new();
    public List<string> PrerequisiteSlugs { get; set; } = new();
    public List<string> RelatedEntrySlugs { get; set; } = new();
    public List<string> BoatAnchorSpecs { get; set; } = new();
    public List<CodexCitationDto> Citations { get; set; } = new();

    public DateTime? PublishedDate { get; set; }
    public int Version { get; set; }

    /// <summary>Per-user state (null if unauthenticated).</summary>
    public UserCodexEntryStateDto? UserState { get; set; }

    // ── Adjacent chapter navigation ─────────────────────────────
    public string? PreviousSlug { get; set; }
    public string? PreviousTitle { get; set; }
    public string? NextSlug { get; set; }
    public string? NextTitle { get; set; }
}

public class CodexCitationDto
{
    public string Source { get; set; } = string.Empty;
    public string? Url { get; set; }
    public int? Year { get; set; }
    public string? Author { get; set; }
}

public class UserCodexEntryStateDto
{
    public CodexEntryStateKind State { get; set; }
    public int? LastQuizScorePct { get; set; }
    public int BestQuizScorePct { get; set; }
    public int QuizAttempts { get; set; }
    public bool IsBookmarked { get; set; }
    public DateTime? FirstReadAt { get; set; }
    public DateTime? LastReadAt { get; set; }
    public DateTime? MasteredAt { get; set; }
    public int ReadCount { get; set; }
}

/// <summary>
/// Listing-card-shaped DTO used by pillar/topic landing pages.
/// Slimmer than the full <see cref="CodexEntryDto"/> — no MDX body.
/// </summary>
public class CodexEntryCardDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string Summary { get; set; } = string.Empty;
    public int PillarId { get; set; }
    public string PillarSlug { get; set; } = string.Empty;
    public int TopicId { get; set; }
    public string TopicSlug { get; set; } = string.Empty;
    public CodexDifficultyTier Difficulty { get; set; }
    public int EstimatedMinutes { get; set; }
    public CodexVisualKind VisualKind { get; set; }
    public string? HeroImageUrl { get; set; }
    public bool HasInteractiveLab { get; set; }
    public CodexEntryStateKind UserState { get; set; } = CodexEntryStateKind.Unread;
}
