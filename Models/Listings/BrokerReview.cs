using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// User reviews and ratings for brokers
/// </summary>
public class BrokerReview
{
    public int Id { get; set; }

    public int BrokerId { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; }

    [MaxLength(2000)]
    public string? Comment { get; set; }

    [MaxLength(100)]
    public string? ReviewerName { get; set; }

    [MaxLength(200)]
    public string? Title { get; set; }

    [MaxLength(3000)]
    public string? ReviewText { get; set; }

    [MaxLength(500)]
    public string? TransactionType { get; set; } // "purchase", "sale", "consultation"

    public DateTime ReviewDate { get; set; } = DateTime.UtcNow;

    public bool IsVerified { get; set; } = false; // Verified purchase/interaction

    // Moderation
    public bool IsApproved { get; set; } = true;
    public bool IsFlagged { get; set; } = false;
    public string? ModerationNotes { get; set; }

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BrokerId))]
    public virtual Broker Broker { get; set; } = null!;
}
