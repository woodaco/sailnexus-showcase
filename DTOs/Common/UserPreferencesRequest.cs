namespace SailNexus.DTOs.Common;

public class UserPreferencesRequest
{
    public List<string> PreferredMakes { get; set; } = new();
    public List<string> PreferredLocations { get; set; } = new();
    public List<string> RequiredFeatures { get; set; } = new();
    public List<string> AvoidFeatures { get; set; } = new();
    public List<string> PreferredBoatTypes { get; set; } = new();

    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }

    public string? IntendedUse { get; set; }
    public int ExperienceLevel { get; set; } = 1;
    public decimal RiskTolerance { get; set; } = 5;
    public bool PrefersNewBoats { get; set; }
    public bool PrefersProjectBoats { get; set; }
    public decimal MaxTravelDistance { get; set; } = 100;
    public bool BluewaterCruising { get; set; }

    public string? HomeLocation { get; set; }
    public bool EmailNotifications { get; set; } = true;
    public bool SmsNotifications { get; set; } = false;
}

public class ResetPasswordRequest
{
    public string UserId { get; set; } = "";
    public string Email { get; set; } = "";
    public string Token { get; set; } = "";
    public string NewPassword { get; set; } = "";
}