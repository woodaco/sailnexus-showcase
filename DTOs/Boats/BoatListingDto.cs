namespace SailNexus.DTOs.Boats;

/// <summary>
/// A scalar quantity carrying its unit so the frontend never has to guess
/// whether <c>42.5</c> means feet or meters. The canonical storage unit
/// across SailNexus is US/imperial (ft, lbs); when source data is metric
/// the converter at ingest normalises to imperial. This shape is the wire
/// contract that lets the UI render "42.5 ft (12.95 m)" deterministically.
/// </summary>
public sealed record Measurement(decimal Value, string Unit);

/// <summary>
/// DTO for boat listing - references boat model for specifications
/// </summary>
public class BoatListingDto
{
    private static Measurement? Imperial(decimal? value, string unit)
        => value.HasValue ? new Measurement(value.Value, unit) : null;

    public int Id { get; set; }
    public string? Title { get; set; }

    // Boat Model Reference - specifications come from linked boat model
    public int? BoatId { get; set; }
    public BoatDto? Boat { get; set; } // Linked boat model with specifications

    // Fallback identification when boat model not linked
    public string? Make { get; set; }
    public string? Model { get; set; }

    // Listing-specific data
    public int? Year { get; set; } // Year of this specific boat
    public decimal Price { get; set; }
    public decimal? OriginalPrice { get; set; }
    public decimal? PriceReduction { get; set; }
    public string Currency { get; set; } = "USD";

    // Location
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    // Source information
    public required string Source { get; set; }
    public required string SourceUrl { get; set; }
    public string? ExternalListingId { get; set; }

    // Listing details
    public string? Description { get; set; }
    public string? Condition { get; set; }
    public string? HullMaterial { get; set; }
    public string? HullConfiguration { get; set; }
    public string? RigType { get; set; }
    public string? KeelType { get; set; }

    // Individual boat specifics (may vary from model specifications)
    public decimal? LengthOverall { get; set; } // This specific boat's length
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; } // This specific boat's draft
    public decimal? Displacement { get; set; } // This specific boat's weight

    // Unit-tagged sibling fields — same scalar values, but the wire shape
    // explicitly carries the unit so the frontend renders consistently for
    // both imperial- and metric-origin listings. Falls back to the linked
    // boat model's value when the listing-level scalar is null.
    public Measurement? LengthOverallMeasurement => Imperial(LengthOverall ?? Boat?.LengthOverall, "ft");
    public Measurement? BeamMeasurement => Imperial(Beam ?? Boat?.Beam, "ft");
    public Measurement? DraftMeasurement => Imperial(Draft ?? Boat?.Draft, "ft");
    public Measurement? DisplacementMeasurement => Imperial(Displacement ?? Boat?.Displacement, "lbs");
    public Measurement? BallastMeasurement => Imperial(Boat?.Ballast, "lbs");

    // Engine details for this specific boat
    public string? EngineMake { get; set; }
    public string? EngineModel { get; set; }
    public int? EngineHorsepower { get; set; }
    public int? EngineYear { get; set; }
    public int? EngineHours { get; set; }
    public string? EngineType { get; set; }

    // Tank capacities for this specific boat
    public decimal? FuelCapacity { get; set; }
    public decimal? WaterCapacity { get; set; }
    public decimal? HoldingCapacity { get; set; }

    // Additional boat specifications - get from linked boat model when available
    public string? Category => Boat?.Category;
    public decimal? Ballast => Boat?.Ballast;
    public int? EnginePower => Boat?.EngineHP ?? EngineHorsepower;
    public decimal? SailArea => Boat?.SailArea;
    public decimal? MastHeight => Boat?.MastHeight;
    public string? Keel => Boat?.KeelType;
    public string? Rig => Boat?.RiggingTypeDetailed ?? EffectiveRigType;
    public string? Designer => Boat?.Designer ?? EffectiveDesigner;
    public string? Builder => Boat?.Builder ?? EffectiveBuilder;
    public List<string>? Sails => Equipment; // Sails info typically in equipment

    // Computed properties that use boat model data when available
    public string EffectiveMake => Boat?.Make ?? Make ?? "Unknown";
    public string EffectiveModel => Boat?.Model ?? Model ?? "Unknown";
    public string? EffectiveDesigner => Boat?.DesignerFull ?? Boat?.Designer;
    public string? EffectiveBuilder => Boat?.Builder;
    public decimal? EffectiveComfortRatio => Boat?.ComfortRatio;
    public decimal? EffectiveCapsizeScreening => Boat?.CapsizeScreeningFormula;
    public decimal? EffectiveHullSpeed => Boat?.HullSpeed;
    public string? EffectiveHullType => Boat?.HullTypeDetailed;
    public string? EffectiveRigType => Boat?.RiggingTypeDetailed;

    // Accommodations for this specific boat
    public int? Cabins { get; set; }
    public int? Berths { get; set; }
    public int? Heads { get; set; }
    public int? Showers { get; set; }
    public string? GalleyType { get; set; }

    // Equipment specific to this listing (list of short strings, e.g. ["Windlass","Bimini"])
    public List<string>? Equipment { get; set; }
    public List<string>? Electronics { get; set; }
    public List<string>? Safety { get; set; }

    // Broker/Seller Information
    public string? BrokerName { get; set; }
    public string? BrokerCompany { get; set; }
    public string? BrokerPhone { get; set; }
    public string? BrokerEmail { get; set; }
    public string? SellerType { get; set; } // Dealer, Private Party, Broker, etc.

    // Contact Information (for user-submitted listings)
    public string? ContactName { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public bool ShowContactPublicly { get; set; }

    // Marina reference
    public int? MarinaId { get; set; }

    // Condition and Survey
    public DateTime? LastSurveyDate { get; set; }
    public string? Surveyor { get; set; }

    // Images and media
    public List<BoatImageDto> Images { get; set; } = new();
    public List<string> Videos { get; set; } = new();
    public List<string> Documents { get; set; } = new();
    public List<string> ImageUrls { get; set; } = new();

    // Main image URL for display
    public string? MainImageUrl { get; set; }

    // Image count for display and filtering
    public int ImageCount => Images?.Count ?? 0;

    // Deal scoring for recommendations
    public decimal? DealScore { get; set; }

    /// <summary>
    /// Attribution for <see cref="DealScore"/> — sample size, segment key,
    /// as-of timestamp, and which inputs actually contributed. Frontend
    /// renders this as a tooltip on the score badge.
    /// </summary>
    public ScoreBasis DealScoreBasis { get; set; } = new();

    // Ratings and analysis
    public BlueWaterRatingDto? BlueWaterRating { get; set; }
    public ComfortRatingDto? ComfortRating { get; set; }
    public MarketAnalysisDto? MarketAnalysis { get; set; }
    public ConditionAnalysisDto? ConditionAnalysis { get; set; }

    // Metadata
    public DateTime DateAdded { get; set; }
    public DateTime DateUpdated { get; set; }
    public DateTime? LastUpdatedDate { get; set; }
    public int ViewCount { get; set; }
    public int FavoriteCount { get; set; }
    public bool IsActive { get; set; }

    // Computed fields

    /// <summary>
    /// Fraction (0–1, 2 dp) of the core searchable specifications that are
    /// populated for this listing, using the linked boat-model value as a
    /// fallback where the listing-level scalar is null. Surfaces
    /// extraction/enrichment data quality so guests can sort by completeness
    /// and the spec-coverage analyzer has a per-listing target. The tracked
    /// set mirrors SpecCoverageAnalysisJob's searchable specs.
    /// </summary>
    public decimal SpecCompleteness
    {
        get
        {
            var present = 0;
            var total = 0;
            void Track(bool has) { total++; if (has) present++; }
            Track(LengthOverallMeasurement is not null);
            Track(BeamMeasurement is not null);
            Track(DraftMeasurement is not null);
            Track(DisplacementMeasurement is not null);
            Track(Year.HasValue);
            Track(!string.IsNullOrWhiteSpace(HullMaterial) || !string.IsNullOrWhiteSpace(EffectiveHullType));
            Track(!string.IsNullOrWhiteSpace(KeelType) || !string.IsNullOrWhiteSpace(Keel));
            Track(!string.IsNullOrWhiteSpace(Rig));
            Track(!string.IsNullOrWhiteSpace(EngineType) || EnginePower.HasValue);
            Track(Cabins.HasValue);
            return total == 0 ? 0m : Math.Round((decimal)present / total, 2);
        }
    }

    public decimal? PricePerFoot { get; set; }
    public int? AgeInYears { get; set; }
    public bool IsNewListing { get; set; }
    public bool IsPriceReduced { get; set; }
    public bool IsBlueWaterCapable { get; set; }
    public bool HasPriceReduction { get; set; }
    public decimal? DistanceFromSearch { get; set; }

    // User submission tracking
    public string? SubmissionStatus { get; set; }
    public bool IsUserSubmitted { get; set; }
    public string? ModerationNotes { get; set; }
}