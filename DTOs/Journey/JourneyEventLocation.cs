namespace SailNexus.DTOs.Journey;

/// <summary>
/// Geographic context attached to a journey event. Every field is optional because
/// some listings have no coordinates or only a partial location.
/// </summary>
public class JourneyEventLocation
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? MarinaName { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }

    /// <summary>
    /// Convenience label used by the HUD readout and popover. Built from the most
    /// specific of marina → city → state → country.
    /// </summary>
    public string? DisplayName { get; set; }
}
