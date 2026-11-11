using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Boats;

/// <summary>
/// Request for finding matching boat models as user types make/model
/// </summary>
public class BoatModelMatchRequest
{
    /// <summary>
    /// Boat manufacturer/make (e.g., "Catalina", "Beneteau")
    /// </summary>
    [Required(ErrorMessage = "Make is required")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Make must be between 2 and 100 characters")]
    public string Make { get; set; } = "";

    /// <summary>
    /// Boat model (e.g., "380", "Oceanis 41")
    /// </summary>
    [Required(ErrorMessage = "Model is required")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Model must be between 1 and 100 characters")]
    public string Model { get; set; } = "";

    /// <summary>
    /// Optional year for better matching accuracy
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Optional length in feet for better matching accuracy
    /// </summary>
    public decimal? LengthOverall { get; set; }

    /// <summary>
    /// Optional designer name for matching custom boats
    /// </summary>
    [StringLength(100)]
    public string? Designer { get; set; }

    /// <summary>
    /// Maximum number of suggestions to return (default 5)
    /// </summary>
    [Range(1, 20)]
    public int MaxSuggestions { get; set; } = 5;
}
