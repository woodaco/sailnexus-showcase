namespace SailNexus.DTOs.Semantic;

public class ClusterItemContentDto
{
    /// <summary>
    /// Boat title or name
    /// </summary>
    public string Title { get; set; } = "";

    /// <summary>
    /// Boat price
    /// </summary>
    public decimal? Price { get; set; }

    /// <summary>
    /// Boat length in feet
    /// </summary>
    public decimal? Length { get; set; }

    /// <summary>
    /// Year of manufacture
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Boat make/manufacturer
    /// </summary>
    public string? Make { get; set; }

    /// <summary>
    /// Boat model
    /// </summary>
    public string? Model { get; set; }

    /// <summary>
    /// Boat type (sailboat, powerboat, etc.)
    /// </summary>
    public string? BoatType { get; set; }

    /// <summary>
    /// Location city
    /// </summary>
    public string? City { get; set; }

    /// <summary>
    /// Location state
    /// </summary>
    public string? State { get; set; }

    public int? EngineHours { get; set; }

    public string? EngineType { get; set; }

    public string? FuelType { get; set; }

    public string? HullMaterial { get; set; }

    /// <summary>
    /// Condition description
    /// </summary>
    public string? Condition { get; set; }

    /// <summary>
    /// Key features list
    /// </summary>
    public List<string> Features { get; set; } = new();

    /// <summary>
    /// Brief description
    /// </summary>
    public string? Description { get; set; }

    public string? SourceUrl { get; set; }

    public DateTime? ListingDate { get; set; }
}