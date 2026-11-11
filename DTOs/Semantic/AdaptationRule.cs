namespace SailNexus.DTOs.Semantic;

public class AdaptationRule
{
    public string RuleId { get; set; } = "";

    /// <summary>
    /// Rule type (extraction, validation, transformation)
    /// </summary>
    public string RuleType { get; set; } = "";

    /// <summary>
    /// Rule condition/trigger
    /// </summary>
    public string Condition { get; set; } = "";

    /// <summary>
    /// Rule action to perform
    /// </summary>
    public string Action { get; set; } = "";

    /// <summary>
    /// Rule priority weight
    /// </summary>
    public decimal Priority { get; set; }

    /// <summary>
    /// Whether this is a new rule (vs updated)
    /// </summary>
    public bool IsNewRule { get; set; }

    /// <summary>
    /// Previous rule configuration if updated
    /// </summary>
    public string? PreviousConfiguration { get; set; }

    /// <summary>
    /// New rule configuration
    /// </summary>
    public string NewConfiguration { get; set; } = "";

    /// <summary>
    /// Success rate of this rule
    /// </summary>
    public decimal SuccessRate { get; set; }

    /// <summary>
    /// Performance impact metrics
    /// </summary>
    public RulePerformanceMetrics Performance { get; set; } = new();
}