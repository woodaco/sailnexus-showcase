using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Boats;

/// <summary>
/// Request DTO for comparing boat models. The comparison view supports a
/// maximum of <see cref="MaxComparisonBoats"/> boats; submitting more will
/// be rejected with a 400 ProblemDetails response.
/// </summary>
public class BoatComparisonRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "At least one boat ID is required.")]
    [MaxLength(MaxComparisonBoats, ErrorMessage = "A maximum of 3 boats may be compared at once.")]
    public required List<int> BoatIds { get; set; }

    public List<string>? ComparisonFields { get; set; }

    public const int MaxComparisonBoats = 3;
}
