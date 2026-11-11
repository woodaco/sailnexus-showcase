using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// Represents a boat broker or dealer
/// Normalizes broker information instead of storing as strings in each listing
/// </summary>
public class Broker
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public required string Name { get; set; }

    [Required]
    [MaxLength(200)]
    public required string Company { get; set; }

    [MaxLength(50)]
    public string? LicenseNumber { get; set; }

    [Required]
    [MaxLength(20)]
    public required string Phone { get; set; }

    [Required]
    [MaxLength(255)]
    [EmailAddress]
    public required string Email { get; set; }

    [MaxLength(500)]
    public string? Website { get; set; }

    [MaxLength(2000)]
    public string? Biography { get; set; }

    [MaxLength(200)]
    public string? Languages { get; set; }

    [MaxLength(500)]
    public string? Specialties { get; set; }

    [Column(TypeName = "decimal(3,2)")]
    public decimal Rating { get; set; } = 0;

    public int ReviewCount { get; set; } = 0;

    public bool IsActive { get; set; } = true;

    [MaxLength(500)]
    public string? Address { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(50)]
    public string? State { get; set; }

    [MaxLength(20)]
    public string? PostalCode { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; } = "United States";

    [Column(TypeName = "decimal(10,8)")]
    public decimal? Latitude { get; set; }

    [Column(TypeName = "decimal(11,8)")]
    public decimal? Longitude { get; set; }

    // Metadata - standardized naming
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }

    // Navigation Properties
    public virtual ICollection<BoatListing> Listings { get; set; } = new List<BoatListing>();
    public virtual ICollection<BrokerReview> Reviews { get; set; } = new List<BrokerReview>();

    // Computed Properties
    [NotMapped]
    public string DisplayName => $"{Name} - {Company}";

    [NotMapped]
    public string FormattedAddress => !string.IsNullOrEmpty(City) && !string.IsNullOrEmpty(State)
        ? $"{City}, {State}"
        : Address ?? "";
}
