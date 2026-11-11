using SailNexus.Models.Listings;

namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO representing a marina with its calculated distance from a reference point
/// </summary>
public class MarinaWithDistance
{
    public Marina Marina { get; set; } = new() { Name = "" };

    public decimal DistanceKm { get; set; }
}