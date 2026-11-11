using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// Geographic regions for better location organization
/// Examples: "Chesapeake Bay", "Florida Keys", "San Francisco Bay"
/// </summary>
public class GeographicRegion
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public required string Name { get; set; }

    [MaxLength(50)]
    public string RegionType { get; set; } = "General"; // "Bay", "Coast", "Lake", "River", "Harbor"

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Column(TypeName = "decimal(10,8)")]
    public decimal? CenterLatitude { get; set; }

    [Column(TypeName = "decimal(11,8)")]
    public decimal? CenterLongitude { get; set; }

    // Bounding box for region
    [Column(TypeName = "decimal(10,8)")]
    public decimal? NorthBound { get; set; }

    [Column(TypeName = "decimal(10,8)")]
    public decimal? SouthBound { get; set; }

    [Column(TypeName = "decimal(11,8)")]
    public decimal? EastBound { get; set; }

    [Column(TypeName = "decimal(11,8)")]
    public decimal? WestBound { get; set; }

    [MaxLength(100)]
    public string? State { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; } = "United States";

    public bool IsActive { get; set; } = true;

    // Hierarchy support
    public int? ParentRegionId { get; set; }

    // Navigation Properties
    public virtual GeographicRegion? ParentRegion { get; set; }
    public virtual ICollection<GeographicRegion> ChildRegions { get; set; } = new List<GeographicRegion>();
    public virtual ICollection<Marina> Marinas { get; set; } = new List<Marina>();
}
