namespace SailNexus.Models.Atlas;

/// <summary>
/// A named waypoint along a <see cref="FamousVoyage"/> track — departure ports,
/// provisioning stops, key discoveries, dramatic events, and arrival.
/// 5-15 per voyage, separate from the dense GeoJSON track coordinates.
/// </summary>
public class VoyageWaypoint
{
    public int Id { get; set; }
    public int FamousVoyageId { get; set; }

    /// <summary>Display order along the route (0 = departure).</summary>
    public int SortOrder { get; set; }

    /// <summary>Human name: "Strait of Magellan", "Cape of Good Hope", "Tahiti".</summary>
    public string Name { get; set; } = string.Empty;

    public double Latitude { get; set; }
    public double Longitude { get; set; }

    /// <summary>What happened here, if notable. Null for routine provisioning stops.</summary>
    public string? EventDescription { get; set; }

    /// <summary>Free-text date: "November 1520", "June 1770". Null when unknown.</summary>
    public string? EventDate { get; set; }

    /// <summary>Kind of stop: Departure=0, Port=1, Discovery=2, Event=3, Arrival=4.</summary>
    public VoyageWaypointKind Kind { get; set; } = VoyageWaypointKind.Port;

    public virtual FamousVoyage FamousVoyage { get; set; } = null!;
}
