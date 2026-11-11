namespace SailNexus.Models.Atlas;

/// <summary>
/// A quiz attached to a codex entry (or occasionally a multi-entry
/// "chart" covering a topic). Passing a quiz at ≥80% upgrades the
/// user's entry state to Mastered and awards a 2x XP bonus.
///
/// Quiz questions live in <see cref="QuizQuestion"/> so a single
/// quiz can have a pool larger than the number asked — the player
/// samples a subset each attempt to discourage memorization.
/// </summary>
public class Quiz
{
    public int Id { get; set; }

    /// <summary>URL-safe slug.</summary>
    public string Slug { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>Optional FK to a single codex entry.</summary>
    public int? CodexEntryId { get; set; }

    /// <summary>Number of questions to sample from the pool per attempt.</summary>
    public int QuestionsPerAttempt { get; set; } = 5;

    /// <summary>Passing score threshold (percent 0-100). Mastery requires this score.</summary>
    public int PassingScorePct { get; set; } = 80;

    public CodexStatus Status { get; set; } = CodexStatus.Draft;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }

    public virtual CodexEntry? CodexEntry { get; set; }
    public virtual ICollection<QuizQuestion> Questions { get; set; } = new List<QuizQuestion>();
}
