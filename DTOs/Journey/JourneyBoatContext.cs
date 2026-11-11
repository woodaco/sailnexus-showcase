namespace SailNexus.DTOs.Journey;

/// <summary>
/// Minimal boat info attached to a boat-bound journey event. Keeps the payload small
/// while letting the frontend render a thumbnail and a clickable deep link without
/// additional fetches.
/// </summary>
public class JourneyBoatContext
{
    public int BoatListingId { get; set; }
    public string? Title { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal? LengthFeet { get; set; }
    public decimal? Price { get; set; }
    public string? Currency { get; set; }
    public string? ThumbnailUrl { get; set; }
}
