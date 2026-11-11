using SailNexus.Attributes;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Boats;

/// <summary>
/// Request for submitting a new boat listing by a user
/// </summary>
public class UserSubmittedListingRequest
{
    // Basic Listing Info
    [Required(ErrorMessage = "Title is required")]
    [StringLength(200, MinimumLength = 5, ErrorMessage = "Title must be between 5 and 200 characters")]
    [SafeContent]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Description is required")]
    [StringLength(5000, MinimumLength = 20, ErrorMessage = "Description must be between 20 and 5000 characters")]
    [SafeContent]
    public string Description { get; set; } = "";

    [Required(ErrorMessage = "Price is required")]
    [ValidPrice]
    public decimal Price { get; set; }

    [StringLength(50)]
    public string? Condition { get; set; } // Excellent, Good, Fair, Project

    // Boat Identification
    [Required(ErrorMessage = "Make is required")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Make must be between 2 and 100 characters")]
    [SafeContent]
    public string Make { get; set; } = "";

    [Required(ErrorMessage = "Model is required")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Model must be between 1 and 100 characters")]
    [SafeContent]
    public string Model { get; set; } = "";

    [Required(ErrorMessage = "Year is required")]
    [ValidBoatYear]
    public int Year { get; set; }

    /// <summary>
    /// ID of matched boat model (if user confirmed a match)
    /// </summary>
    public int? MatchedBoatId { get; set; }

    /// <summary>
    /// If true, create a new boat model from NewBoatModel data
    /// </summary>
    public bool CreateNewModel { get; set; } = false;

    /// <summary>
    /// New boat model data if creating inline
    /// </summary>
    public InlineBoatModelRequest? NewBoatModel { get; set; }

    // Dimensions (Length required)
    [Required(ErrorMessage = "Length is required")]
    [ValidBoatLength]
    public decimal LengthOverall { get; set; }

    [ValidBoatLength(1, 50)]
    public decimal? Beam { get; set; }

    [ValidBoatLength(0.5, 20)]
    public decimal? Draft { get; set; }

    public decimal? Displacement { get; set; } // Pounds

    // Engine Details
    [StringLength(50)]
    public string? EngineType { get; set; } // Diesel, Gas, Electric

    [StringLength(100)]
    public string? EngineMake { get; set; }

    public int? EngineHorsepower { get; set; }

    public int? EngineHours { get; set; }

    public int? EngineYear { get; set; }

    // Hull and Rig
    [StringLength(50)]
    public string? HullMaterial { get; set; } // Fiberglass, Steel, Aluminum, Wood

    [StringLength(50)]
    public string? HullConfiguration { get; set; } // Monohull, Catamaran, Trimaran

    [StringLength(50)]
    public string? RigType { get; set; } // Sloop, Cutter, Ketch

    [StringLength(50)]
    public string? KeelType { get; set; } // Fin, Full, Wing

    // Accommodations
    public int? Berths { get; set; }

    public int? Heads { get; set; }

    public int? Cabins { get; set; }

    // Capacities
    public decimal? FuelCapacity { get; set; } // Gallons

    public decimal? WaterCapacity { get; set; } // Gallons

    public decimal? HoldingTankCapacity { get; set; } // Gallons

    // Location (Required)
    [Required(ErrorMessage = "City is required")]
    [StringLength(100)]
    [SafeContent]
    public string City { get; set; } = "";

    [Required(ErrorMessage = "State is required")]
    [StringLength(50)]
    [SafeContent]
    public string State { get; set; } = "";

    [Required(ErrorMessage = "Country is required")]
    [StringLength(50)]
    [SafeContent]
    public string Country { get; set; } = "United States";

    /// <summary>
    /// Optional marina ID if selecting from known marinas
    /// </summary>
    public int? MarinaId { get; set; }

    // Seller Contact Info
    [Required(ErrorMessage = "Seller type is required")]
    [StringLength(20)]
    public string SellerType { get; set; } = "Owner"; // Owner, Broker, Dealer

    [Required(ErrorMessage = "Contact name is required")]
    [StringLength(100)]
    [SafeContent]
    public string ContactName { get; set; } = "";

    [Required(ErrorMessage = "Contact email is required")]
    [ValidEmail]
    public string ContactEmail { get; set; } = "";

    [ValidPhone]
    public string? ContactPhone { get; set; }

    /// <summary>
    /// Whether to show contact info publicly on the listing
    /// </summary>
    public bool ShowContactPublicly { get; set; } = true;

    // Additional Features (list of short strings, e.g. ["Windlass","Bimini"])
    [SafeContent]
    public List<string>? Equipment { get; set; }

    [SafeContent]
    public List<string>? Electronics { get; set; }

    [SafeContent]
    public List<string>? Safety { get; set; }
}

/// <summary>
/// Inline boat model creation during listing submission
/// </summary>
public class InlineBoatModelRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Make { get; set; } = "";

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Model { get; set; } = "";

    [Required]
    public decimal LengthOverall { get; set; }

    public decimal? Beam { get; set; }

    public decimal? Draft { get; set; }

    public decimal? Displacement { get; set; }

    [StringLength(100)]
    public string? Designer { get; set; }

    public int? YearIntroduced { get; set; }

    public int? YearDiscontinued { get; set; }

    [StringLength(50)]
    public string? HullMaterial { get; set; }

    [StringLength(50)]
    public string? HullType { get; set; }

    [StringLength(50)]
    public string? RigType { get; set; }

    [StringLength(50)]
    public string? KeelType { get; set; }

    public int? Berths { get; set; }

    public int? Cabins { get; set; }

    public int? Heads { get; set; }
}
