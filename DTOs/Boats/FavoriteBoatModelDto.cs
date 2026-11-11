namespace SailNexus.DTOs.Boats;

/// <summary>
/// DTO for favorite boat models (design/specifications, not listings for sale)
/// </summary>
public class FavoriteBoatModelDto
{
    /// <summary>
    /// The UserFavoriteBoat record ID (not the boat ID)
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The boat model ID
    /// </summary>
    public int BoatId { get; set; }

    public string? UserId { get; set; }

    // Boat model information
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? YearIntroduced { get; set; }
    public int? YearDiscontinued { get; set; }

    // Specifications
    public decimal? LengthOverall { get; set; }
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; }
    public decimal? Displacement { get; set; }
    public decimal? SailArea { get; set; }

    // Performance
    public decimal? ComfortRatio { get; set; }
    public decimal? CapsizeScreeningFormula { get; set; }
    public decimal? HullSpeed { get; set; }

    // Design info
    public string? Designer { get; set; }
    public string? Builder { get; set; }
    public string? HullType { get; set; }
    public string? RigType { get; set; }
    public string? Category { get; set; }

    // Image
    public string? PrimaryImageUrl { get; set; }

    // Listing stats for this boat model
    public int ListingCount { get; set; }
    public decimal? AverageListingPrice { get; set; }
    public decimal? MinListingPrice { get; set; }
    public decimal? MaxListingPrice { get; set; }

    // Favorite metadata
    public DateTime DateAdded { get; set; }
    public string? Notes { get; set; }
}
