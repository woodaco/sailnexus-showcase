using SailNexus.Attributes;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Boats;

/// <summary>
/// Request for submitting a new boat model by a user (full specifications)
/// </summary>
public class UserSubmittedBoatModelRequest
{
    // Primary Identity
    [Required(ErrorMessage = "Make is required")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Make must be between 2 and 100 characters")]
    [SafeContent]
    public string Make { get; set; } = "";

    [Required(ErrorMessage = "Model is required")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Model must be between 1 and 100 characters")]
    [SafeContent]
    public string Model { get; set; } = "";

    // Production Timeline
    [Range(1800, 2100, ErrorMessage = "Year Introduced must be between 1800 and 2100")]
    public int? YearIntroduced { get; set; }

    [Range(1800, 2100, ErrorMessage = "Year Discontinued must be between 1800 and 2100")]
    public int? YearDiscontinued { get; set; }

    // Basic Dimensions
    [Required(ErrorMessage = "Length is required")]
    [Range(1, 1000, ErrorMessage = "Length must be between 1 and 1,000 feet")]
    public decimal LengthOverall { get; set; }

    [Range(1, 1000, ErrorMessage = "LWL must be between 1 and 1,000 feet")]
    public decimal? LengthWaterline { get; set; }

    [Range(1, 200, ErrorMessage = "Beam must be between 1 and 200 feet")]
    public decimal? Beam { get; set; }

    [Range(0, 100, ErrorMessage = "Draft must be between 0 and 100 feet")]
    public decimal? Draft { get; set; }

    [Range(0, 100, ErrorMessage = "Draft Minimum must be between 0 and 100 feet")]
    public decimal? DraftMinimum { get; set; }

    [Range(0, 100, ErrorMessage = "Draft Maximum must be between 0 and 100 feet")]
    public decimal? DraftMaximum { get; set; }

    // Weight
    [Range(0, 9999999999, ErrorMessage = "Displacement must be between 0 and 9,999,999,999 lbs")]
    public decimal? Displacement { get; set; } // Pounds

    [Range(0, 9999999999, ErrorMessage = "Ballast must be between 0 and 9,999,999,999 lbs")]
    public decimal? Ballast { get; set; } // Pounds

    [StringLength(50)]
    public string? BallastType { get; set; } // Lead, Iron, etc.

    // Hull Configuration
    [StringLength(50)]
    public string? HullType { get; set; } // Monohull, Catamaran, Trimaran

    [StringLength(50)]
    public string? HullMaterial { get; set; } // Fiberglass, Steel, Aluminum, Wood

    [StringLength(50)]
    public string? HullConfiguration { get; set; }

    [StringLength(50)]
    public string? KeelType { get; set; } // Fin, Full, Wing, Swing

    [StringLength(100)]
    public string? KeelOptions { get; set; }

    [StringLength(100)]
    public string? HullTypeDetailed { get; set; }

    [StringLength(50)]
    public string? ConstructionMethod { get; set; }

    // Sail Configuration
    [StringLength(50)]
    public string? RigType { get; set; } // Sloop, Cutter, Ketch, Yawl

    [StringLength(50)]
    public string? RiggingTypeDetailed { get; set; }

    [Range(0, 99999, ErrorMessage = "Sail Area Main must be between 0 and 99,999 sq ft")]
    public decimal? SailAreaMain { get; set; } // Square feet

    [Range(0, 99999, ErrorMessage = "Sail Area Jib must be between 0 and 99,999 sq ft")]
    public decimal? SailAreaJib { get; set; }

    [Range(0, 99999, ErrorMessage = "Sail Area Total must be between 0 and 99,999 sq ft")]
    public decimal? SailAreaTotal { get; set; }

    [Range(0, 99999, ErrorMessage = "Sail Area Spinnaker must be between 0 and 99,999 sq ft")]
    public decimal? SailAreaSpinnaker { get; set; }

    [Range(0, 500, ErrorMessage = "Mast Height must be between 0 and 500 feet")]
    public decimal? MastHeight { get; set; }

    // Engine Specifications (factory standard)
    [StringLength(50)]
    public string? EngineStandard { get; set; }

    [StringLength(100)]
    public string? EngineMakeModel { get; set; }

    [Range(0, 9999, ErrorMessage = "Horsepower must be between 0 and 9,999")]
    public int? EngineHorsepowerStandard { get; set; }

    [StringLength(50)]
    public string? EngineFuelType { get; set; } // Diesel, Gas

    [StringLength(200)]
    public string? EngineOptions { get; set; }

    // Accommodations
    [Range(0, 99, ErrorMessage = "Berths must be between 0 and 99")]
    public int? Berths { get; set; }

    [Range(0, 99, ErrorMessage = "Cabins must be between 0 and 99")]
    public int? Cabins { get; set; }

    [Range(0, 99, ErrorMessage = "Heads must be between 0 and 99")]
    public int? Heads { get; set; }

    [Range(0, 99, ErrorMessage = "Showers must be between 0 and 99")]
    public int? Showers { get; set; }

    [StringLength(100)]
    public string? InteriorLayout { get; set; }

    [StringLength(100)]
    public string? GalleyType { get; set; }

    // Capacities
    [Range(0, 999999, ErrorMessage = "Fuel Capacity must be between 0 and 999,999 gallons")]
    public decimal? FuelCapacity { get; set; } // Gallons

    [Range(0, 999999, ErrorMessage = "Water Capacity must be between 0 and 999,999 gallons")]
    public decimal? WaterCapacity { get; set; } // Gallons

    [Range(0, 999999, ErrorMessage = "Holding Tank Capacity must be between 0 and 999,999 gallons")]
    public decimal? HoldingTankCapacity { get; set; } // Gallons

    // Performance
    [Range(0, 99, ErrorMessage = "Max Speed must be between 0 and 99 knots")]
    public decimal? MaxSpeed { get; set; } // Knots

    [Range(0, 99, ErrorMessage = "Cruising Speed must be between 0 and 99 knots")]
    public decimal? CruisingSpeed { get; set; } // Knots

    [Range(0, 99999, ErrorMessage = "Motor Range must be between 0 and 99,999 nautical miles")]
    public decimal? MotorRange { get; set; } // Nautical miles

    [Range(-999, 999, ErrorMessage = "PHRF Rating must be between -999 and 999")]
    public decimal? PHRFRating { get; set; }

    // Designer and Builder
    [StringLength(100)]
    [SafeContent]
    public string? Designer { get; set; }

    [StringLength(200)]
    [SafeContent]
    public string? DesignerFull { get; set; }

    [StringLength(100)]
    [SafeContent]
    public string? Builder { get; set; }

    [StringLength(50)]
    public string? BuildQuality { get; set; } // Production, Semi-custom, Custom

    [Range(0, 999999, ErrorMessage = "Units Built must be between 0 and 999,999")]
    public int? UnitsBuilt { get; set; }

    [StringLength(200)]
    [SafeContent]
    public string? BuilderHistory { get; set; }

    // Classification
    [StringLength(100)]
    public string? Category { get; set; } // Cruiser, Racer, Cruiser-Racer

    [StringLength(100)]
    public string? BoatType { get; set; }

    [StringLength(100)]
    public string? IntendedUse { get; set; } // Coastal, Offshore, Racing

    [StringLength(50)]
    public string? CECategory { get; set; } // A, B, C, D

    // External Data Sources (for verification)
    [ValidUrl]
    [StringLength(200)]
    public string? SailboatDataUrl { get; set; }

    [ValidUrl]
    [StringLength(200)]
    public string? WikipediaUrl { get; set; }

    [ValidUrl]
    [StringLength(500)]
    public string? OfficialWebsite { get; set; }

    // Additional Notes
    [StringLength(1000)]
    [SafeContent]
    public string? HistoricalNotes { get; set; }

    [StringLength(500)]
    [SafeContent]
    public string? Notes { get; set; }
}
