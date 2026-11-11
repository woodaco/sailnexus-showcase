using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class AuthenticityDecisionFramework
{
    [JsonPropertyName("goNoGoThresholds")]
    public GoNoGoThresholds Thresholds { get; set; } = new();

    public List<DecisionCriterion> DecisionCriteria { get; set; } = new();

    public string RiskTolerance { get; set; } = "";

    public List<string> ContingencyActions { get; set; } = new();
}