namespace SailNexus.Models.Atlas;

/// <summary>
/// A historical voyage worth singling out — Slocum's Spray circumnavigation
/// (1895-98), Moitessier's "long way" (1968), Knox-Johnston's Suhaili
/// (1968), Ellen MacArthur's B&amp;Q solo record (2005), Chichester's
/// Gipsy Moth IV (1966-67), the 1851 America's Cup, Magellan/Elcano's
/// circumnavigation (1519-22), Cook's Endeavour (1768-71), and dozens
/// more across the 2000-year timeline.
///
/// The track is stored as GeoJSON so the frontend can animate it on
/// the History Atlas globe with a single polyline draw call.
/// </summary>
public class FamousVoyage
{
    public int Id { get; set; }

    /// <summary>URL-safe slug (e.g., "slocum-spray-1895", "macarthur-bq-2005").</summary>
    public string Slug { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public int StartYear { get; set; }
    public int EndYear { get; set; }

    /// <summary>Person who sailed it (or "various" for rally/race events).</summary>
    public string PersonName { get; set; } = string.Empty;

    /// <summary>Vessel name (e.g., "Spray", "Joshua", "Suhaili", "B&amp;Q").</summary>
    public string VesselName { get; set; } = string.Empty;

    /// <summary>
    /// GeoJSON FeatureCollection or LineString describing the track.
    /// The frontend reads this as-is and feeds it to Leaflet.
    /// </summary>
    public string TrackGeoJson { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    public int? LinkedCodexEntryId { get; set; }

    /// <summary>Total distance in nautical miles (approximate, for display).</summary>
    public int? DistanceNauticalMiles { get; set; }

    /// <summary>Crew size at departure.</summary>
    public int? CrewSize { get; set; }

    /// <summary>Vessel class: "Carrack", "Sloop", "Barque", "Knarr", etc.</summary>
    public string? VesselType { get; set; }

    /// <summary>One-liner about the vessel(s) used.</summary>
    public string? VesselDescription { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public virtual CodexEntry? LinkedCodexEntry { get; set; }
    public virtual ICollection<VoyageWaypoint> Waypoints { get; set; } = new List<VoyageWaypoint>();
}
