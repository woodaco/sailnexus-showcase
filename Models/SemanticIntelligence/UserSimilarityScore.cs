using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Stores computed user-to-user similarity scores for collaborative filtering.
/// These scores are pre-computed by the CollaborativeFilteringMatrixRebuildJob
/// and used for fast user-based recommendations.
/// </summary>
public class UserSimilarityScore
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// First user in the similarity pair (always the lower ID for consistency)
    /// </summary>
    public int UserId1 { get; set; }
    [ForeignKey(nameof(UserId1))]
    public virtual User? User1 { get; set; }

    /// <summary>
    /// Second user in the similarity pair (always the higher ID for consistency)
    /// </summary>
    public int UserId2 { get; set; }
    [ForeignKey(nameof(UserId2))]
    public virtual User? User2 { get; set; }

    /// <summary>
    /// Cosine similarity score between users based on interaction patterns (0.0 to 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal SimilarityScore { get; set; }

    /// <summary>
    /// Number of boat listings both users have interacted with
    /// Higher values indicate more reliable similarity scores
    /// </summary>
    public int SharedInteractionCount { get; set; }

    /// <summary>
    /// When this similarity score was computed
    /// </summary>
    public DateTime LastCalculated { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this similarity score expires (stale data should be recomputed)
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Whether this similarity is still considered valid
    /// </summary>
    public bool IsValid => DateTime.UtcNow < ExpiresAt;
}
