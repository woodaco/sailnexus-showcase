namespace SailNexus.Models.Atlas;

/// <summary>
/// Tracking record for a content ingestion job — Wikipedia import,
/// Bowditch chapter import, LLM-assisted rewrite, or community submission.
/// Feeds into an admin review queue before the resulting
/// <see cref="CodexEntry"/> is flipped to <see cref="CodexStatus.Published"/>.
///
/// Jobs run through a state machine:
/// <c>Queued → Fetching → Rewriting → AwaitingReview → Published|Rejected</c>
/// with optional <c>Failed</c> on error. Phase 0 ships the table only;
/// the pipeline is wired up in Phase 8.
/// </summary>
public class AtlasAuthoringJob
{
    public int Id { get; set; }

    public AtlasAuthoringSource Source { get; set; }
    public AtlasAuthoringStatus Status { get; set; } = AtlasAuthoringStatus.Queued;

    /// <summary>Source URL or identifier (e.g., Wikipedia article title).</summary>
    public string SourceReference { get; set; } = string.Empty;

    /// <summary>Target pillar slug (hint — the LLM may reclassify).</summary>
    public string? TargetPillarSlug { get; set; }
    public string? TargetTopicSlug { get; set; }

    /// <summary>Raw fetched text (before rewrite).</summary>
    public string? RawText { get; set; }

    /// <summary>Rewritten MDX draft body (after LLM pass).</summary>
    public string? DraftBodyMdx { get; set; }

    public string? DraftTitle { get; set; }
    public string? DraftSummary { get; set; }

    /// <summary>JSON array of LLM-proposed tags.</summary>
    public string? DraftTagsJson { get; set; }

    /// <summary>If successfully published, FK to the resulting CodexEntry.</summary>
    public int? ResultingCodexEntryId { get; set; }

    public string? ErrorMessage { get; set; }
    public int AttemptCount { get; set; }

    /// <summary>Reviewer's verdict when AwaitingReview is acted on.</summary>
    public string? ReviewNotes { get; set; }
    public int? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }

    public virtual CodexEntry? ResultingCodexEntry { get; set; }
}
