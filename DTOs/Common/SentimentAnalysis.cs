using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class SentimentAnalysis
{
    public string OverallSentiment { get; set; } = "";

    public string UrgencyLevel { get; set; } = "";

    public string EnthusiasmLevel { get; set; } = "";

    [JsonPropertyName("pricesensitivity")]
    public string PriceSensitivity { get; set; } = "";

    public List<string> ExperienceIndicators { get; set; } = new();
}