using SailNexus.DTOs.Notifications;

namespace SailNexus.DTOs.Common;

public class UserPreferencesDto
{
    public string Currency { get; set; } = "USD";
    public string LengthUnit { get; set; } = "ft";
    public NotificationPreferencesDto Notifications { get; set; } = new();
    public PrivacyPreferencesDto Privacy { get; set; } = new();
    public DisplayPreferencesDto Display { get; set; } = new();
}