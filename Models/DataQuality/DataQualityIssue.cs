using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.DataQuality;

public class DataQualityIssue
{
    public int Id { get; set; }

    public int ListingId { get; set; }

    [Required]
    [MaxLength(50)]
    public string IssueType { get; set; } = "";

    [Required]
    public string Description { get; set; } = "";

    public string? SuggestedFix { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = "Open";

    public DateTime CreatedDate { get; set; }

    public DateTime? ResolvedDate { get; set; }

    [MaxLength(450)]
    public string? ResolvedBy { get; set; }

    public string? ResolutionNotes { get; set; }

    // Navigation property
    public virtual BoatListing? Listing { get; set; }
}
