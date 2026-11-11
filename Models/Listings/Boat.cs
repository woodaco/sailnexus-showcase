using SailNexus.Models.Boats;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

// Note: User is in SailNexus.Models namespace, available via partial namespace matching

/// <summary>
/// Master boat model/specifications - represents the boat design/model itself
/// Can be enriched with data from sailboatdata.com and other authoritative sources
/// </summary>
public class Boat
{
    public int Id { get; set; }

    // Primary Identity - used for matching listings to boats
    [Required]
    [MaxLength(100)]
    public required string Make { get; set; } // Catalina, Beneteau, Hunter, etc.

    [Required]
    [MaxLength(100)]
    public required string Model { get; set; } // 380, Oceanis 41, etc.

    public int? YearIntroduced { get; set; } // When this model was first introduced
    public int? YearDiscontinued { get; set; } // When production ended

    // Display Properties
    [MaxLength(200)]
    public string? Title { get; set; } // Display title for the boat model

    // Engine Properties
    [MaxLength(100)]
    public string? Engine { get; set; } // Engine make/model (free-form text)
    public int? EngineHP { get; set; }

    // Basic Specifications
    [Column(TypeName = "decimal(8,2)")]
    public decimal? LengthOverall { get; set; } // LOA in feet

    [Column(TypeName = "decimal(8,2)")]
    public decimal? LengthWaterline { get; set; } // LWL in feet

    [Column(TypeName = "decimal(8,2)")]
    public decimal? Beam { get; set; } // Width in feet

    [Column(TypeName = "decimal(8,2)")]
    public decimal? Draft { get; set; } // Depth in feet - can vary by keel option

    [Column(TypeName = "decimal(8,2)")]
    public decimal? DraftMinimum { get; set; } // Min draft (swing keel up, etc.)

    [Column(TypeName = "decimal(8,2)")]
    public decimal? DraftMaximum { get; set; } // Max draft (swing keel down, etc.)

    // Weight and Displacement
    [Column(TypeName = "decimal(12,2)")]
    public decimal? Displacement { get; set; } // Weight in pounds

    [Column(TypeName = "decimal(12,2)")]
    public decimal? Ballast { get; set; } // Ballast weight in pounds

    [Column(TypeName = "decimal(5,3)")]
    public decimal? BallastRatio { get; set; } // Ballast/Displacement ratio

    // Hull Configuration
    [MaxLength(50)]
    public string? HullType { get; set; } // Monohull, Catamaran, Trimaran

    [MaxLength(200)]
    public string? HullMaterial { get; set; } // Fiberglass, Steel, Aluminum, Wood, etc.

    [MaxLength(50)]
    public string? HullConfiguration { get; set; } // Full keel, Fin keel, etc.

    [MaxLength(50)]
    public string? KeelType { get; set; } // Full, Fin, Wing, Swing, etc.

    [MaxLength(100)]
    public string? KeelOptions { get; set; } // Multiple keel configurations available

    [MaxLength(100)]
    public string? HullTypeDetailed { get; set; } // "Fin with rudder on skeg", etc.

    [MaxLength(50)]
    public string? ConstructionMethod { get; set; } // "Ply with single chine or FG", etc.

    [MaxLength(50)]
    public string? BallastType { get; set; } // Iron, Lead, etc.

    // Sail Configuration
    [MaxLength(50)]
    public string? RigType { get; set; } // Sloop, Cutter, Ketch, Yawl, etc.

    [MaxLength(50)]
    public string? RiggingTypeDetailed { get; set; } // "Fractional Sloop", etc.

    [Column(TypeName = "decimal(8,2)")]
    public decimal? SailAreaMain { get; set; } // Mainsail area in sq ft

    [Column(TypeName = "decimal(8,2)")]
    public decimal? SailAreaJib { get; set; } // Jib/genoa area in sq ft

    [Column(TypeName = "decimal(8,2)")]
    public decimal? SailAreaTotal { get; set; } // Total sail area in sq ft

    [Column(TypeName = "decimal(8,2)")]
    public decimal? SailAreaReported { get; set; } // S.A. (reported) from sailboatdata

    [Column(TypeName = "decimal(8,2)")]
    public decimal? SailAreaFore { get; set; } // Foretriangle area in sq ft

    [Column(TypeName = "decimal(8,2)")]
    public decimal? SailAreaSpinnaker { get; set; } // Spinnaker area in sq ft

    [Column(TypeName = "decimal(5,3)")]
    public decimal? SailAreaDisplacementRatio { get; set; } // SA/D ratio

    // Sail area - can be set directly or computed from SailAreaTotal
    [Column(TypeName = "decimal(8,2)")]
    public decimal? SailArea { get; set; }

    // Sail plan measurements (from sailboatdata.com)
    [Column(TypeName = "decimal(6,2)")]
    public decimal? IMeasurement { get; set; } // Forestay height in feet

    [Column(TypeName = "decimal(6,2)")]
    public decimal? JMeasurement { get; set; } // Foretriangle base in feet

    [Column(TypeName = "decimal(6,2)")]
    public decimal? PMeasurement { get; set; } // Mainsail luff in feet

    [Column(TypeName = "decimal(6,2)")]
    public decimal? EMeasurement { get; set; } // Mainsail foot in feet

    // Mast and rigging
    [Column(TypeName = "decimal(5,2)")]
    public decimal? MastHeight { get; set; } // Mast height in feet

    // Engine Specifications (factory standard)
    [MaxLength(50)]
    public string? EngineStandard { get; set; } // Standard engine type

    [MaxLength(100)]
    public string? EngineMakeModel { get; set; } // Standard engine make/model

    public int? EngineHorsepowerStandard { get; set; } // Standard HP

    [MaxLength(50)]
    public string? EngineFuelType { get; set; } // Diesel, Gas, etc.

    [MaxLength(200)]
    public string? EngineOptions { get; set; } // Alternative engine options

    // Accommodations (typical layout)
    public int? Berths { get; set; } // Typical sleeping capacity
    public int? Cabins { get; set; } // Number of cabins
    public int? Heads { get; set; } // Number of heads
    public int? Showers { get; set; } // Number of showers

    [Column(TypeName = "decimal(4,2)")]
    public decimal? Headroom { get; set; } // Cabin headroom in feet

    [MaxLength(100)]
    public string? InteriorLayout { get; set; } // 2-cabin, 3-cabin, etc.

    [MaxLength(100)]
    public string? GalleyType { get; set; } // U-shaped, L-shaped, straight, etc.

    // Capacities (factory specifications)
    [Column(TypeName = "decimal(8,2)")]
    public decimal? FuelCapacity { get; set; } // Gallons

    [Column(TypeName = "decimal(8,2)")]
    public decimal? WaterCapacity { get; set; } // Gallons

    [Column(TypeName = "decimal(8,2)")]
    public decimal? HoldingCapacity { get; set; } // Gallons

    [Column(TypeName = "decimal(8,2)")]
    public decimal? HoldingTankCapacity { get; set; } // Gallons

    // Performance Data
    [Column(TypeName = "decimal(5,2)")]
    public decimal? MaxSpeed { get; set; } // Knots under power

    [Column(TypeName = "decimal(5,2)")]
    public decimal? CruisingSpeed { get; set; } // Knots under power

    [Column(TypeName = "decimal(8,2)")]
    public decimal? MotorRange { get; set; } // Nautical miles under power

    [Column(TypeName = "decimal(5,2)")]
    public decimal? HullSpeed { get; set; } // Theoretical hull speed in knots

    // Sailboat Performance Calculations
    [Column(TypeName = "decimal(5,2)")]
    public decimal? ComfortRatio { get; set; } // Boat comfort ratio

    [Column(TypeName = "decimal(5,2)")]
    public decimal? CapsizeScreeningFormula { get; set; } // Capsize screening value

    [Column(TypeName = "decimal(5,2)")]
    public decimal? BalanceDisplacementRatio { get; set; } // Bal. / Displ. ratio

    [Column(TypeName = "decimal(5,2)")]
    public decimal? DisplacementLengthRatio { get; set; } // Disp: / Len ratio

    [Column(TypeName = "decimal(8,2)")]
    public decimal? PoundsPerInchImmersion { get; set; } // Pounds/Inch Immersion

    [Column(TypeName = "decimal(5,2)")]
    public decimal? StiffnessNumber { get; set; } // S# performance number

    // Designer and Builder Information
    [MaxLength(100)]
    public string? Designer { get; set; } // Naval architect

    [MaxLength(100)]
    public string? Builder { get; set; } // Boatyard (may differ from Make)

    [MaxLength(50)]
    public string? BuildQuality { get; set; } // Production, Semi-custom, Custom

    public int? UnitsBuilt { get; set; } // Total production numbers

    [MaxLength(200)]
    public string? BuilderHistory { get; set; } // Multiple builders like "Graves Yacht Yard (USA), Pearson Yachts"

    [MaxLength(200)]
    public string? DesignerFull { get; set; } // Full designer info like "C. Raymond Hunt"

    [MaxLength(500)]
    public string? ClassApprovals { get; set; } // "Class approved Fiberglass construction in 1967"

    [MaxLength(100)]
    public string? LastKnownBuilder { get; set; } // Last builder and location

    // External Data Integration
    [MaxLength(200)]
    public string? SailboatDataUrl { get; set; } // Link to sailboatdata.com

    [MaxLength(200)]
    public string? WikipediaUrl { get; set; } // Wikipedia link if available

    [MaxLength(500)]
    public string? OfficialWebsite { get; set; } // Manufacturer's page

    [MaxLength(500)]
    public string? AssociationLinks { get; set; } // JSON array of class association links

    [MaxLength(4000)]
    public string? HistoricalNotes { get; set; } // Notes like "Hunt began racing the prototype in 1940"

    // Ratings and Classifications
    [Column(TypeName = "decimal(5,2)")]
    public decimal? PHRFRating { get; set; } // PHRF handicap rating

    [MaxLength(50)]
    public string? CECategory { get; set; } // CE category (A, B, C, D)

    // General category for boat type classification
    [MaxLength(100)]
    public string? Category { get; set; } // Sailboat, Motorboat, Catamaran, etc.

    [MaxLength(100)]
    public string? BoatType { get; set; } // Cruiser, Racer, Cruiser-Racer, etc.

    [MaxLength(100)]
    public string? IntendedUse { get; set; } // Coastal, Offshore, Racing, etc.

    // Market Information
    [Column(TypeName = "decimal(10,2)")]
    public decimal? OriginalPrice { get; set; } // MSRP when new

    [Column(TypeName = "decimal(10,2)")]
    public decimal? CurrentMarketValueLow { get; set; } // Market value range

    [Column(TypeName = "decimal(10,2)")]
    public decimal? CurrentMarketValueHigh { get; set; } // Market value range

    // Data Quality and Sources
    [Column(TypeName = "decimal(3,2)")]
    public decimal DataQualityScore { get; set; } = 0.5m; // 0-1 confidence in data

    [MaxLength(500)]
    public string? DataSources { get; set; } // JSON list of data sources

    public DateTime LastEnrichedDate { get; set; } = DateTime.UtcNow;

    // Metadata
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime LastUpdatedDate { get; set; } = DateTime.UtcNow;

    // Status
    public bool IsActive { get; set; } = true;

    [MaxLength(500)]
    public string? Notes { get; set; } // Any additional notes or variations

    // User Submission Tracking
    /// <summary>
    /// User who submitted this boat model (null for system/scraped)
    /// </summary>
    public int? SubmittedByUserId { get; set; }

    /// <summary>
    /// Whether this boat model was submitted by a user
    /// </summary>
    public bool IsUserSubmitted { get; set; } = false;

    /// <summary>
    /// Submission status: Pending, Approved, Rejected
    /// </summary>
    [MaxLength(20)]
    public string SubmissionStatus { get; set; } = "Approved";

    /// <summary>
    /// Date when the submission was approved/rejected
    /// </summary>
    public DateTime? ApprovedDate { get; set; }

    /// <summary>
    /// Admin user who approved/rejected the submission
    /// </summary>
    public int? ApprovedByUserId { get; set; }

    /// <summary>
    /// Moderation notes (typically set when rejected, explaining why)
    /// </summary>
    [MaxLength(1000)]
    public string? ModerationNotes { get; set; }

    // Navigation Properties
    public virtual User? SubmittedByUser { get; set; } // User who submitted this boat model
    public virtual User? ApprovedByUser { get; set; } // Admin who approved this boat model
    public virtual ICollection<BoatListing> Listings { get; set; } = new List<BoatListing>();
    public virtual ICollection<BoatImage> Images { get; set; } = new List<BoatImage>();
    public virtual ICollection<UserFavoriteBoat> UserFavoriteBoats { get; set; } = new List<UserFavoriteBoat>();

    // Computed Properties
    [NotMapped]
    public string FullName => $"{Make} {Model}";

    [NotMapped]
    public string ProductionYears => YearIntroduced.HasValue && YearDiscontinued.HasValue
        ? $"{YearIntroduced}-{YearDiscontinued}"
        : YearIntroduced.HasValue
            ? $"{YearIntroduced}+"
            : "Unknown";

    [NotMapped]
    public decimal? DisplacementToLengthRatio =>
        LengthOverall.HasValue && LengthOverall > 0 && Displacement.HasValue ?
            Displacement.Value / (decimal)Math.Pow((double)LengthOverall.Value, 3) * 100 : null;

    [NotMapped]
    public decimal? PricePerFoot =>
        LengthOverall.HasValue && LengthOverall > 0 && OriginalPrice.HasValue ?
            OriginalPrice.Value / LengthOverall.Value : null;

    // Enrichment tracking
    [MaxLength(100)]
    public string? EnrichmentSource { get; set; } // sailboatdata.com, ybw.com, etc.

    public DateTime? LastEnriched { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? EnrichmentQualityScore { get; set; } // 0-100 score

    /// <summary>
    /// If this boat was created from a SailboatDataMatch enrichment,
    /// link back to it for DOM preview and audit trail
    /// </summary>
    public int? SourceMatchId { get; set; }
    public virtual Models.Enrichment.SailboatDataMatch? SourceMatch { get; set; }
}
