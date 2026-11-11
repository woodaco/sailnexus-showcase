namespace SailNexus.DTOs.Atlas;

/// <summary>
/// One-shot payload for the History Atlas globe. Contains every
/// historical port and every famous voyage so the Leaflet map +
/// era slider can render without pagination.
/// </summary>
public class HistoryAtlasDataDto
{
    public List<HistoricalPortDto> Ports { get; set; } = new();
    public List<FamousVoyageDto> Voyages { get; set; } = new();
}

public class HistoricalPortDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int EraStartYear { get; set; }
    public int EraEndYear { get; set; }
    public string Summary { get; set; } = string.Empty;
    public int? LinkedCodexEntryId { get; set; }
    public string? LinkedCodexEntrySlug { get; set; }
    public string? CulturalArtworkUrl { get; set; }
    public string? CulturalArtworkAttribution { get; set; }
}

public class FamousVoyageDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int StartYear { get; set; }
    public int EndYear { get; set; }
    public string PersonName { get; set; } = string.Empty;
    public string VesselName { get; set; } = string.Empty;
    public string TrackGeoJson { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public int? LinkedCodexEntryId { get; set; }
    public string? LinkedCodexEntrySlug { get; set; }
    public int? DistanceNauticalMiles { get; set; }
    public int? CrewSize { get; set; }
    public string? VesselType { get; set; }
    public string? VesselDescription { get; set; }
    public List<VoyageWaypointDto> Waypoints { get; set; } = new();
}

public class VoyageWaypointDto
{
    public int Id { get; set; }
    public int SortOrder { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? EventDescription { get; set; }
    public string? EventDate { get; set; }
    public int Kind { get; set; }
}
