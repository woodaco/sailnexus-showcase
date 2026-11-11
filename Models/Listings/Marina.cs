using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// Marina and harbor information for better location specificity
/// </summary>
public class Marina
{
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public required string Name { get; set; }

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

    [Required]
    [Column(TypeName = "decimal(10,8)")]
    public decimal Latitude { get; set; }

    [Required]
    [Column(TypeName = "decimal(11,8)")]
    public decimal Longitude { get; set; }

    [MaxLength(20)]
    public string? Phone { get; set; }

    [MaxLength(255)]
    public string? Website { get; set; }

    [MaxLength(255)]
    public string? Email { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? Amenities { get; set; } // JSON or comma-separated

    // Marina characteristics
    public int? SlipCount { get; set; }
    public decimal? MaxBeam { get; set; }
    public decimal? MaxLength { get; set; }
    public decimal? MaxDraft { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? DockageRate { get; set; } // Per foot per night

    public bool HasFuel { get; set; } = false;
    public bool HasPumpOut { get; set; } = false;
    public bool HasElectricity { get; set; } = false;
    public bool HasWater { get; set; } = false;
    public bool HasWifi { get; set; } = false;
    public bool HasShower { get; set; } = false;
    public bool HasLaundry { get; set; } = false;

    public bool IsActive { get; set; } = true;

    // Geographic relationship
    public int? GeographicRegionId { get; set; }

    // Metadata - standardized naming
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation Properties
    public virtual GeographicRegion? GeographicRegion { get; set; }
    public virtual ICollection<BoatListing> Listings { get; set; } = new List<BoatListing>();

    // Computed Properties
    [NotMapped]
    public string FormattedLocation => !string.IsNullOrEmpty(City) && !string.IsNullOrEmpty(State)
        ? $"{City}, {State}"
        : $"{Name}";

    [NotMapped]
    public string AmenitiesList => string.Join(", ", GetAmenities());

    private List<string> GetAmenities()
    {
        var amenities = new List<string>();
        if (HasFuel) amenities.Add("Fuel");
        if (HasPumpOut) amenities.Add("Pump-out");
        if (HasElectricity) amenities.Add("Electric");
        if (HasWater) amenities.Add("Water");
        if (HasWifi) amenities.Add("WiFi");
        if (HasShower) amenities.Add("Showers");
        if (HasLaundry) amenities.Add("Laundry");
        return amenities;
    }
}
