using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Boats;

public class BoatListingComparisonRequest
{
    /// <summary>
    /// IDs of boat listings to compare. The comparison view supports a
    /// maximum of <see cref="MaxComparisonBoats"/> boats; submitting more
    /// will be rejected with a 400 ProblemDetails response.
    /// </summary>
    [Required]
    [MinLength(1, ErrorMessage = "At least one boat ID is required.")]
    [MaxLength(MaxComparisonBoats, ErrorMessage = "A maximum of 3 boats may be compared at once.")]
    public List<int> BoatIds { get; set; } = new();

    public string? UserLocation { get; set; }

    public const int MaxComparisonBoats = 3;
}
