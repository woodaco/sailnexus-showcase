using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Notifications;

public class NotificationConditionDto
{
    public string Field { get; set; } = string.Empty; // ScraperConfigurationId, EventType, Severity, etc.
    public ConditionOperator Operator { get; set; }
    public string Value { get; set; } = string.Empty;
}