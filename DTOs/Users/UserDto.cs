using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Users;

public class UserDto
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? Avatar { get; set; }
    public string? Phone { get; set; }
    public string? Location { get; set; }
    public string? Bio { get; set; }

    // Boating profile
    public string? BoatingExperience { get; set; }
    /// <summary>Null on write = "leave unchanged"; a list (even empty) replaces. Always a list on read.</summary>
    public List<string>? PreferredBoatTypes { get; set; }
    /// <summary>Null on write = "leave unchanged"; a list (even empty) replaces. Always a list on read.</summary>
    public List<string>? SailingCertifications { get; set; }

    public string? Token { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime LastLoginDate { get; set; }

    // Search preferences
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public string? PreferredLocations { get; set; }
    public string? PreferredMakes { get; set; }
    public bool? OnlyBluewaterCapable { get; set; }
    public decimal? MinBluewaterRating { get; set; }

    // Notification preferences
    public bool EmailAlerts { get; set; } = true;
    public bool SMSAlerts { get; set; } = false;
    public bool PushNotifications { get; set; } = true;

    public List<string> Roles { get; set; } = new();
    public string Status { get; set; } = "Active"; // Computed: Active, Disabled, Pending
    public bool IsActive { get; set; } = true;

    // Two-Factor Authentication
    public bool TwoFactorEnabled { get; set; } = false;
    public DateTime? TwoFactorEnabledAt { get; set; }
    public DateTime? TwoFactorLastUsedAt { get; set; }

    public UserPreferencesDto Preferences { get; set; } = new();
    public UserSubscriptionDto Subscription { get; set; } = new();
    public UserStatsDto Stats { get; set; } = new();
}