using SailNexus.Attributes;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Boats;

public class SearchRequest
{
    public string? HullMaterial { get; set; }
    public string? FuelType { get; set; }
    public int? BedroomsFilter { get; set; }
    public int? BerthsFilter { get; set; }
    [StringLength(500)]
    [SafeContent]
    public string? Query { get; set; }

    [ValidPrice(0, 50000000)]
    public decimal? MinPrice { get; set; }

    [ValidPrice(0, 50000000)]
    public decimal? MaxPrice { get; set; }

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

    [StringLength(50)]
    public string? SortBy { get; set; }

    [StringLength(10)]
    public string? SortOrder { get; set; } = "asc";

    [Range(1, 100, ErrorMessage = "Page size must be between 1 and 100")]
    public int PageSize { get; set; } = 20;

    [Range(1, int.MaxValue, ErrorMessage = "Page number must be at least 1")]
    public int Page { get; set; } = 1;
}