namespace SailNexus.DTOs.Semantic;

public class RuleActionParametersDto
{
    /// <summary>
    /// Action method
    /// </summary>
    public string Method { get; set; } = "";

    public string? TargetValue { get; set; }

    /// <summary>
    /// Modification type (add, remove, update, replace)
    /// </summary>
    public string ModificationType { get; set; } = "";

    /// <summary>
    /// Value to apply
    /// </summary>
    public object? Value { get; set; }

    /// <summary>
    /// Conditions for action
    /// </summary>
    public List<string> Conditions { get; set; } = new();

    public int ExecutionOrder { get; set; }

    public bool RollbackEnabled { get; set; }

    /// <summary>
    /// Notification settings
    /// </summary>
    public RuleNotificationSettingsDto Notifications { get; set; } = new();
}

public class RuleNotificationSettingsDto
{
    public bool Enabled { get; set; }
    public string? NotificationType { get; set; }
    public List<string> Recipients { get; set; } = new();
    public string? Template { get; set; }
}