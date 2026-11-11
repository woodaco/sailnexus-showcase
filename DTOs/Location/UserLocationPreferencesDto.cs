namespace SailNexus.DTOs.Location;

/// <summary>
/// User's location preferences for boat searching
/// </summary>
public class UserLocationPreferencesDto
{
    // Home location
    public decimal? HomeLatitude { get; set; }
    public decimal? HomeLongitude { get; set; }
    public string? HomeCity { get; set; }
    public string? HomeState { get; set; }
    public string? HomeCountry { get; set; }

    // Travel constraints
    public decimal MaxTravelDistance { get; set; } = 500m; // miles
    public decimal TravelBudget { get; set; } = 2000m; // dollars

    // Location type preferences
    public bool PreferCoastal { get; set; } = true;
    public bool PreferFreshwater { get; set; } = false;
    public bool PreferMajorMarinas { get; set; } = true;
    public bool AvoidHurricaneZones { get; set; } = false;
    public bool PreferNearAirports { get; set; } = false;

    // Geographic preferences
    public List<string> PreferredStates { get; set; } = new();
    public List<string> AvoidStates { get; set; } = new();
    public List<string> PreferredRegions { get; set; } = new();

    // Travel method preferences
    public bool WillingToFly { get; set; } = true;
    public bool PreferDrivable { get; set; } = true;
    public bool ConsiderShipping { get; set; } = false;
    public decimal MaxFlightCost { get; set; } = 500m;
}
