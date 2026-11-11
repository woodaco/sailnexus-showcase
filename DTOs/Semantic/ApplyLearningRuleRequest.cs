namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for applying learning rules
/// </summary>
public class ApplyLearningRuleRequest
{
    public Dictionary<string, object> Context { get; set; } = new();
}