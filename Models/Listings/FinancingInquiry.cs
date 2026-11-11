using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// User inquiry for boat financing options
/// </summary>
public class FinancingInquiry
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

    [Column(TypeName = "decimal(18,2)")]
    public decimal BoatPrice { get; set; }

    /// <summary>
    /// Down payment percentage (e.g., 20 for 20%)
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal DownPaymentPercent { get; set; } = 20m;

    /// <summary>
    /// Loan term in months: 60, 120, 180, 240
    /// </summary>
    public int LoanTermMonths { get; set; } = 120;

    /// <summary>
    /// Credit score range: Excellent, Good, Fair, Poor
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string CreditScoreRange { get; set; } = "Good";

    /// <summary>
    /// Calculated estimated monthly payment
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal EstimatedMonthlyPayment { get; set; }

    /// <summary>
    /// Estimated APR based on credit tier
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal EstimatedAPR { get; set; }

    /// <summary>
    /// Whether user wants to be contacted by financing partner
    /// </summary>
    public bool WantsPartnerContact { get; set; }

    public DateTime RequestDate { get; set; } = DateTime.UtcNow;

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }
}
