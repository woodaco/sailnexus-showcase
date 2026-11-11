using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Boats;

public class NegotiationExpectedOutcome
{
    public decimal LikelyFinalPrice { get; set; }

    public string NegotiationDuration { get; set; } = "";

    [JsonPropertyName("successProbability")]
    [Range(0, 100)]
    public int SuccessProbability { get; set; }

    public List<string> AlternativeOptions { get; set; } = new();

    public List<string> RiskFactors { get; set; } = new();

    public ScenarioOutcome BestCaseScenario { get; set; } = new();

    public ScenarioOutcome WorstCaseScenario { get; set; } = new();

    public ScenarioOutcome MostLikelyScenario { get; set; } = new();
}