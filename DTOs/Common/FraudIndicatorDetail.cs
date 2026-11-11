using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class FraudIndicatorDetail
{
    public string Type { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    [JsonPropertyName("confidence")]
    [Range(0, 100)]
    public int Confidence { get; set; }

    public string RecommendedAction { get; set; } = "";

    public List<string> Evidence { get; set; } = new();

    public List<string> SimilarCases { get; set; } = new();

    public List<string> PreventionMeasures { get; set; } = new();
}