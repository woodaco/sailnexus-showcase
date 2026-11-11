using SailNexus.Attributes;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Request DTO for creating a search-based alert with filter criteria.
/// </summary>
public class CreateAlertRequest
{
    [Required(ErrorMessage = "Alert name is required")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Alert name must be between 3 and 100 characters")]
    [SafeContent]
    public string Name { get; set; } = "";

    [ValidPrice(0, 50000000)]
    public decimal? MaxPrice { get; set; }

    [ValidPrice(0, 50000000)]
    public decimal? MinPrice { get; set; }

    [ValidBoatLength]
    public decimal? MinLength { get; set; }

    [ValidBoatLength]
    public decimal? MaxLength { get; set; }

    [ValidBoatYear]
    public int? MinYear { get; set; }

    [ValidBoatYear]
    public int? MaxYear { get; set; }

    [StringLength(50)]
    [SafeContent]
    public string? Make { get; set; }

    [StringLength(100)]
    [SafeContent]
    public string? Model { get; set; }

    [StringLength(100)]
    [SafeContent]
    public string? Location { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    [Required]
    [ValidEmail]
    public string NotificationEmail { get; set; } = "";
}