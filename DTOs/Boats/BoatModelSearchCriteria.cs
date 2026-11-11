namespace SailNexus.DTOs.Boats;

/// <summary>
/// Search criteria for boat models/specifications (not listings).
/// Used for saved searches targeting the Boats table.
/// </summary>
public class BoatModelSearchCriteria
{
    /// <summary>
    /// Free text search query across make, model, designer fields
    /// </summary>
    public string? Query { get; set; }

    /// <summary>
    /// Single make filter
    /// </summary>
    public string? Make { get; set; }

    /// <summary>
    /// Multiple makes filter
    /// </summary>
    public List<string>? Makes { get; set; }

    /// <summary>
    /// Model name filter
    /// </summary>
    public string? Model { get; set; }

    /// <summary>
    /// Naval architect/designer filter
    /// </summary>
    public string? Designer { get; set; }

    /// <summary>
    /// Boatyard/builder filter
    /// </summary>
    public string? Builder { get; set; }

    /// <summary>
    /// Single hull type filter (Monohull, Catamaran, Trimaran)
    /// </summary>
    public string? HullType { get; set; }

    /// <summary>
    /// Multiple hull types filter
    /// </summary>
    public List<string>? HullTypes { get; set; }

    /// <summary>
    /// Single rig type filter (Sloop, Cutter, Ketch, etc.)
    /// </summary>
    public string? RigType { get; set; }

    /// <summary>
    /// Multiple rig types filter
    /// </summary>
    public List<string>? RigTypes { get; set; }

    /// <summary>
    /// Single keel type filter (Full, Fin, Wing, etc.)
    /// </summary>
    public string? KeelType { get; set; }

    /// <summary>
    /// Multiple keel types filter
    /// </summary>
    public List<string>? KeelTypes { get; set; }

    /// <summary>
    /// Boat category filter (Sailboat, Cruiser, Racer, etc.)
    /// </summary>
    public string? Category { get; set; }

    /// <summary>
    /// Minimum length overall in feet
    /// </summary>
    public decimal? MinLength { get; set; }

    /// <summary>
    /// Maximum length overall in feet
    /// </summary>
    public decimal? MaxLength { get; set; }

    /// <summary>
    /// Minimum year introduced
    /// </summary>
    public int? MinYear { get; set; }

    /// <summary>
    /// Maximum year discontinued (or current year if still in production)
    /// </summary>
    public int? MaxYear { get; set; }

    /// <summary>
    /// Minimum displacement in pounds
    /// </summary>
    public decimal? MinDisplacement { get; set; }

    /// <summary>
    /// Maximum displacement in pounds
    /// </summary>
    public decimal? MaxDisplacement { get; set; }

    /// <summary>
    /// Minimum draft in feet
    /// </summary>
    public decimal? MinDraft { get; set; }

    /// <summary>
    /// Maximum draft in feet
    /// </summary>
    public decimal? MaxDraft { get; set; }

    /// <summary>
    /// Minimum beam in feet
    /// </summary>
    public decimal? MinBeam { get; set; }

    /// <summary>
    /// Maximum beam in feet
    /// </summary>
    public decimal? MaxBeam { get; set; }

    /// <summary>
    /// Minimum comfort ratio
    /// </summary>
    public decimal? MinComfortRatio { get; set; }

    /// <summary>
    /// Maximum capsize screening formula value (lower is safer)
    /// </summary>
    public decimal? MaxCapsizeRatio { get; set; }

    /// <summary>
    /// Filter for boats suitable for bluewater cruising
    /// </summary>
    public bool? BlueWaterCapable { get; set; }

    /// <summary>
    /// Minimum number of berths
    /// </summary>
    public int? MinBerths { get; set; }

    /// <summary>
    /// Minimum number of cabins
    /// </summary>
    public int? MinCabins { get; set; }

    /// <summary>
    /// Sort field (make, model, length, year, displacement, comfort)
    /// </summary>
    public string SortBy { get; set; } = "make";

    /// <summary>
    /// Sort direction (asc, desc)
    /// </summary>
    public string SortDirection { get; set; } = "asc";
}
