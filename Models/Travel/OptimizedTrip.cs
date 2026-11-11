using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Travel;

/// <summary>
/// Saved optimized multi-boat trip plan for a user
/// </summary>
public class OptimizedTrip
{
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    /// <summary>
    /// User-provided name for this trip
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Number of boats in the trip
    /// </summary>
    public int BoatCount { get; set; }

    /// <summary>
    /// Total estimated cost for the trip
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalCost { get; set; }

    /// <summary>
    /// Total distance in miles
    /// </summary>
    public double TotalDistance { get; set; }

    /// <summary>
    /// Total time in hours (driving or total trip time)
    /// </summary>
    public double TotalTimeHours { get; set; }

    /// <summary>
    /// Recommended travel method: Driving or Flying
    /// </summary>
    [MaxLength(50)]
    public string RecommendedMethod { get; set; } = "Driving";

    /// <summary>
    /// Planned trip date
    /// </summary>
    public DateTime? TripDate { get; set; }

    /// <summary>
    /// User notes for the trip
    /// </summary>
    [MaxLength(2000)]
    public string? Notes { get; set; }

    /// <summary>
    /// JSON serialized full optimization details (TripOptimizationDto)
    /// </summary>
    public string? OptimizationDetailsJson { get; set; }

    /// <summary>
    /// When the trip was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When the trip was last updated
    /// </summary>
    public DateTime? UpdatedAt { get; set; }

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }
}
