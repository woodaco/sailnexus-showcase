namespace SailNexus.DTOs.Boats;

/// <summary>
/// Request DTO for searching boat models/specifications
/// </summary>
public class BoatSearchRequest
{
    // Text search
    public string? Search { get; set; }

    // Model is the only singular still kept — there is no Models plural counterpart on
    // the boat-model search; every other singular has been collapsed into its plural.
    public string? Model { get; set; }

    // Array variants for multi-select
    public List<string>? Makes { get; set; }
    public List<string>? HullTypes { get; set; }
    public List<string>? HullMaterials { get; set; }
    public List<string>? RigTypes { get; set; }
    public List<string>? KeelTypes { get; set; }
    public List<string>? Designers { get; set; }
    public List<string>? Builders { get; set; }
    public List<string>? Categories { get; set; }
    public List<string>? BuildQualities { get; set; }
    public List<string>? CECategories { get; set; }
    public List<string>? FuelTypes { get; set; }

    // Length/Year/Displacement ranges (existing)
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public decimal? MinDisplacement { get; set; }
    public decimal? MaxDisplacement { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }

    // Dimension ranges
    public decimal? MinBeam { get; set; }
    public decimal? MaxBeam { get; set; }
    public decimal? MinDraft { get; set; }
    public decimal? MaxDraft { get; set; }
    public decimal? MinBallast { get; set; }
    public decimal? MaxBallast { get; set; }

    // Performance ranges
    public decimal? MinComfortRatio { get; set; }
    public decimal? MaxComfortRatio { get; set; }
    public decimal? MaxCapsizeRatio { get; set; }
    public decimal? MinCapsizeScreening { get; set; }
    public decimal? MaxCapsizeScreening { get; set; }
    public decimal? MinPHRFRating { get; set; }
    public decimal? MaxPHRFRating { get; set; }
    public decimal? MinHullSpeed { get; set; }
    public decimal? MaxHullSpeed { get; set; }
    public decimal? MinSailAreaTotal { get; set; }
    public decimal? MaxSailAreaTotal { get; set; }
    public decimal? MinSADisplacementRatio { get; set; }
    public decimal? MaxSADisplacementRatio { get; set; }
    public decimal? MinDisplacementLengthRatio { get; set; }
    public decimal? MaxDisplacementLengthRatio { get; set; }
    public decimal? MinBallastRatio { get; set; }
    public decimal? MaxBallastRatio { get; set; }

    // Accommodations
    public int? MinBerths { get; set; }
    public int? MinCabins { get; set; }
    public int? MinHeads { get; set; }

    // Engine
    public int? MinEngineHP { get; set; }
    public int? MaxEngineHP { get; set; }

    // Capacities
    public decimal? MinFuelCapacity { get; set; }
    public decimal? MaxFuelCapacity { get; set; }
    public decimal? MinWaterCapacity { get; set; }
    public decimal? MaxWaterCapacity { get; set; }

    // Construction/Market
    public int? MinUnitsBuilt { get; set; }
    public int? MaxUnitsBuilt { get; set; }

    // Blue water - continuous threshold (replaces boolean-only)
    public bool? BlueWaterCapable { get; set; }
    public decimal? MinBluewaterRating { get; set; }

    // Sorting and pagination
    public string SortBy { get; set; } = "name";
    public string SortDirection { get; set; } = "asc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
