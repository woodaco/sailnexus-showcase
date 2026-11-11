namespace SailNexus.DTOs.Boats;

/// <summary>
/// DTO for boat model/specifications - NOT for listings
/// Represents a boat design/model (e.g., Catalina 34, Beneteau Oceanis 41)
/// </summary>
public class BoatDto
{
    public int Id { get; set; }
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string? AlternateName { get; set; }

    // Production Information
    public int? YearIntroduced { get; set; }
    public int? YearDiscontinued { get; set; }

    // Basic Dimensions
    public decimal? LengthOverall { get; set; }
    public decimal? LengthWaterline { get; set; }
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; }
    public decimal? DraftMinimum { get; set; }
    public decimal? DraftMaximum { get; set; }

    // Weight and Displacement
    public decimal? Displacement { get; set; }
    public decimal? Ballast { get; set; }
    public string? BallastType { get; set; }

    // Sailing Specifications
    public decimal? SailArea { get; set; }
    public decimal? SailAreaReported { get; set; }
    public decimal? SailAreaMain { get; set; }
    public decimal? SailAreaJib { get; set; }
    public decimal? SailAreaSpinnaker { get; set; }
    public decimal? SailAreaTotal { get; set; }
    public decimal? MastHeight { get; set; }
    public string? HullType { get; set; }
    public string? HullTypeDetailed { get; set; }
    public string? HullMaterial { get; set; }
    public string? HullConfiguration { get; set; }
    public string? RigType { get; set; }
    public string? RiggingTypeDetailed { get; set; }
    public string? ConstructionMethod { get; set; }
    public string? KeelType { get; set; }
    public string? KeelOptions { get; set; }

    // Design Information
    public string? Designer { get; set; }
    public string? DesignerFull { get; set; }
    public string? Builder { get; set; }
    public string? BuilderHistory { get; set; }

    // Performance Metrics
    public decimal? ComfortRatio { get; set; }
    public decimal? CapsizeScreeningFormula { get; set; }
    public decimal? DisplacementLengthRatio { get; set; }
    public decimal? SailAreaDisplacementRatio { get; set; }
    public decimal? HullSpeed { get; set; }

    // Layout Specifications
    public int? Cabins { get; set; }
    public int? Berths { get; set; }
    public int? Heads { get; set; }
    public int? Showers { get; set; }
    public string? GalleyType { get; set; }
    public string? InteriorLayout { get; set; }

    // Engine and Systems
    public string? Engine { get; set; }
    public string? EngineType { get; set; }
    public int? EngineHP { get; set; }
    public string? EngineStandard { get; set; }
    public string? EngineMakeModel { get; set; }
    public int? EngineHorsepowerStandard { get; set; }
    public string? EngineFuelType { get; set; }
    public string? EngineOptions { get; set; }
    public decimal? FuelCapacity { get; set; }
    public decimal? WaterCapacity { get; set; }
    public decimal? HoldingCapacity { get; set; }
    public decimal? HoldingTankCapacity { get; set; }

    // Historical Data
    public string? HistoricalNotes { get; set; }
    public string? Description { get; set; }
    public int? UnitsBuilt { get; set; }

    // Performance
    public decimal? MaxSpeed { get; set; }
    public decimal? CruisingSpeed { get; set; }
    public decimal? MotorRange { get; set; }
    public decimal? PHRFRating { get; set; }

    // Classification
    public string? Category { get; set; }
    public string? BoatType { get; set; }
    public string? IntendedUse { get; set; }
    public string? CECategory { get; set; }
    public string? BuildQuality { get; set; }

    // External References
    public string? SailboatDataUrl { get; set; }
    public string? WikipediaUrl { get; set; }
    public string? OfficialWebsite { get; set; }

    // Notes
    public string? Notes { get; set; }

    // Metadata
    public bool IsActive { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? LastUpdatedDate { get; set; }

    // User submission tracking
    public string? SubmissionStatus { get; set; }
    public bool IsUserSubmitted { get; set; }
    public string? ModerationNotes { get; set; }

    // Related data
    public int ListingCount { get; set; } // How many listings reference this boat model
    public decimal? AverageListingPrice { get; set; }
    public decimal? MedianListingPrice { get; set; }

    // Images
    public List<BoatImageDto> Images { get; set; } = new();
    public string? PrimaryImageUrl { get; set; } // Quick access to primary image
}