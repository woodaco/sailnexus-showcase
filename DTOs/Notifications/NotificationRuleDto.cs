namespace SailNexus.DTOs.Notifications;

public class NotificationRuleDto
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    // Conditions
    public List<NotificationConditionDto> Conditions { get; set; } = new();

    // Actions
    public List<NotificationActionDto> Actions { get; set; } = new();

    // Schedule
    public string? CronExpression { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}