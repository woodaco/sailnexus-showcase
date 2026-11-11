using SailNexus.Attributes;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Boats;

public class CreateListingRequest
{
    [Required(ErrorMessage = "Title is required")]
    [StringLength(200, MinimumLength = 5, ErrorMessage = "Title must be between 5 and 200 characters")]
    [SafeContent]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Description is required")]
    [StringLength(5000, MinimumLength = 20, ErrorMessage = "Description must be between 20 and 5000 characters")]
    [SafeContent]
    public string Description { get; set; } = "";

    [Required(ErrorMessage = "Price is required")]
    [ValidPrice]
    public decimal Price { get; set; }

    [Required(ErrorMessage = "Make is required")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Make must be between 2 and 50 characters")]
    [SafeContent]
    public string Make { get; set; } = "";

    [Required(ErrorMessage = "Model is required")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Model must be between 2 and 100 characters")]
    [SafeContent]
    public string Model { get; set; } = "";

    [ValidBoatYear]
    public int? Year { get; set; }

    [ValidBoatLength]
    public decimal? LengthOverall { get; set; }

    [ValidBoatLength(1, 50)]
    public decimal? Beam { get; set; }

    [ValidBoatLength(0.5, 20)]
    public decimal? Draft { get; set; }

    [StringLength(100)]
    [SafeContent]
    public string? City { get; set; }

    [StringLength(50)]
    [SafeContent]
    public string? State { get; set; }

    [StringLength(50)]
    [SafeContent]
    public string? Country { get; set; }

    [StringLength(100)]
    [SafeContent]
    public string? BrokerName { get; set; }

    [StringLength(100)]
    [SafeContent]
    public string? BrokerCompany { get; set; }

    [ValidPhone]
    public string? BrokerPhone { get; set; }

    [ValidEmail]
    public string? BrokerEmail { get; set; }

    [SafeContent]
    public List<string>? Equipment { get; set; }

    [SafeContent]
    public List<string>? Electronics { get; set; }

    [SafeContent]
    public List<string>? Safety { get; set; }

    [ValidUrl]
    public string? SourceUrl { get; set; }
}