namespace SailNexus.DTOs.Boats;

/// <summary>
/// A boat model suggestion returned from the matching engine
/// </summary>
public class BoatModelSuggestionDto
{
    /// <summary>
    /// ID of the matched boat model
    /// </summary>
    public int BoatId { get; set; }

    /// <summary>
    /// Boat manufacturer
    /// </summary>
    public string Make { get; set; } = "";

    /// <summary>
    /// Boat model name
    /// </summary>
    public string Model { get; set; } = "";

    /// <summary>
    /// Full display name (e.g., "Catalina 380")
    /// </summary>
    public string FullName { get; set; } = "";

    /// <summary>
    /// Confidence score from 0.0 to 1.0
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// How the match was determined (Exact, Fuzzy, Designer, Specification)
    /// </summary>
    public string MatchMethod { get; set; } = "";

    /// <summary>
    /// Human-readable explanation of the match
    /// </summary>
    public string? MatchReason { get; set; }

    /// <summary>
    /// Note about input normalization (e.g., "Catilna → Catalina")
    /// </summary>
    public string? NormalizationNote { get; set; }

    // Key specs for user verification
    /// <summary>
    /// Length overall in feet
    /// </summary>
    public decimal? LengthOverall { get; set; }

    /// <summary>
    /// Year production started
    /// </summary>
    public int? YearIntroduced { get; set; }

    /// <summary>
    /// Year production ended (null if still in production)
    /// </summary>
    public int? YearDiscontinued { get; set; }

    /// <summary>
    /// Boat designer
    /// </summary>
    public string? Designer { get; set; }

    /// <summary>
    /// Primary image URL for visual confirmation
    /// </summary>
    public string? PrimaryImageUrl { get; set; }

    /// <summary>
    /// Rig type (Sloop, Cutter, Ketch, etc.)
    /// </summary>
    public string? RigType { get; set; }

    /// <summary>
    /// Hull type (Monohull, Catamaran, etc.)
    /// </summary>
    public string? HullType { get; set; }
}
