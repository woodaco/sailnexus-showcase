using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// Request for a marine survey on a boat
/// </summary>
public class SurveyRequest
{
    public int Id { get; set; }

    /// <summary>
    /// Optional - user may not be logged in when requesting
    /// </summary>
    public int? UserId { get; set; }

    [Required]
    public int BoatListingId { get; set; }

    [Required]
    [MaxLength(100)]
    public string ContactName { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    [EmailAddress]
    public string ContactEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? ContactPhone { get; set; }

    /// <summary>
    /// Survey type: PrePurchase, Insurance, Condition, Appraisal
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string SurveyType { get; set; } = "PrePurchase";

    [MaxLength(200)]
    public string? PreferredSurveyor { get; set; }

    [Required]
    public DateTime PreferredStartDate { get; set; }

    public DateTime? PreferredEndDate { get; set; }

    [MaxLength(1000)]
    public string? SpecialRequirements { get; set; }

    /// <summary>
    /// Status: Pending, Scheduled, InProgress, Completed, Cancelled
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "Pending";

    public DateTime RequestDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Populated when the survey transitions to Scheduled or InProgress status
    /// (the survey now has a booked date). Null until then.
    /// </summary>
    public DateTime? ScheduledDate { get; set; }

    /// <summary>
    /// Populated when the survey transitions to Completed status. Null until then.
    /// </summary>
    public DateTime? CompletedDate { get; set; }

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }
}
