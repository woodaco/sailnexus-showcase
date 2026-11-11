namespace SailNexus.Models.Atlas;

/// <summary>
/// A single question in a <see cref="Quiz"/>. Multiple-choice is the
/// Phase 0 default; later phases may add image-label, drag-ordering,
/// and free-response kinds. Correct answer is stored as a 1-indexed
/// position into <see cref="ChoicesJson"/>.
/// </summary>
public class QuizQuestion
{
    public int Id { get; set; }
    public int QuizId { get; set; }

    public string Prompt { get; set; } = string.Empty;

    /// <summary>
    /// JSON array of choice strings, e.g.
    /// <c>["Close-hauled", "Beam reach", "Broad reach", "Run"]</c>.
    /// </summary>
    public string ChoicesJson { get; set; } = "[]";

    /// <summary>1-indexed correct choice position.</summary>
    public int CorrectChoiceIndex { get; set; }

    /// <summary>Explanation shown after the user answers (right or wrong).</summary>
    public string? Explanation { get; set; }

    /// <summary>Optional image URL for image-based questions.</summary>
    public string? ImageUrl { get; set; }

    /// <summary>Sort order within the quiz pool.</summary>
    public int SortOrder { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }

    public virtual Quiz Quiz { get; set; } = null!;
}
