namespace SailNexus.Models.Atlas;

/// <summary>
/// Per-user × per-codex-entry state row. Used by the Atlas read collector
/// to generate <c>CodexEntryRead</c>/<c>CodexEntryMastered</c> journey
/// events, and by the frontend reader to render progress rings,
/// bookmark indicators, and quiz results.
/// </summary>
public class UserCodexEntryState
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int CodexEntryId { get; set; }

    public CodexEntryStateKind State { get; set; } = CodexEntryStateKind.Unread;

    public int? LastQuizScorePct { get; set; }
    public int BestQuizScorePct { get; set; }
    public int QuizAttempts { get; set; }

    public bool IsBookmarked { get; set; }

    public DateTime? FirstReadAt { get; set; }
    public DateTime? LastReadAt { get; set; }
    public DateTime? MasteredAt { get; set; }

    public int ReadCount { get; set; }

    /// <summary>Seconds spent in the reader (for future engagement analytics).</summary>
    public int SecondsSpent { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;

    public virtual CodexEntry CodexEntry { get; set; } = null!;
}
