namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for boat data in recommendations when not linked to a specific listing
/// </summary>
public class RecommendationBoatDataDto
{
    public string ExternalId { get; set; } = "";

    /// <summary>
    /// Boat title
    /// </summary>
    public string Title { get; set; } = "";

    /// <summary>
    /// Boat make
    /// </summary>
    public string Make { get; set; } = "";

    /// <summary>
    /// Boat model
    /// </summary>
    public string Model { get; set; } = "";

    /// <summary>
    /// Year of manufacture
    /// </summary>
    public int? Year { get; set; }

    public decimal Price { get; set; }

    /// <summary>
    /// Length in feet
    /// </summary>
    public decimal? Length { get; set; }

    /// <summary>
    /// Beam in feet
    /// </summary>
    public decimal? Beam { get; set; }

    /// <summary>
    /// Draft in feet
    /// </summary>
    public decimal? Draft { get; set; }

    public string? BoatType { get; set; }

    public string? HullMaterial { get; set; }

    public string? EngineDetails { get; set; }

    public int? EngineHours { get; set; }

    public string? FuelType { get; set; }

    /// <summary>
    /// Location city
    /// </summary>
    public string? City { get; set; }

    /// <summary>
    /// Location state
    /// </summary>
    public string? State { get; set; }

    /// <summary>
    /// Location country
    /// </summary>
    public string? Country { get; set; }

    public string? Condition { get; set; }

    public string? Description { get; set; }

    public string? MainImageUrl { get; set; }

    /// <summary>
    /// Additional image URLs
    /// </summary>
    public List<string> ImageUrls { get; set; } = new();

    /// <summary>
    /// Key features
    /// </summary>
    public List<string> Features { get; set; } = new();

    public string? SourceUrl { get; set; }

    public DateTime? ListingDate { get; set; }

    /// <summary>
    /// Last updated date
    /// </summary>
    public DateTime? LastUpdated { get; set; }
}