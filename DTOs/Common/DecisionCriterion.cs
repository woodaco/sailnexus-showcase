using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class DecisionCriterion
{
    public string Criterion { get; set; } = "";

    [JsonPropertyName("weight")]
    [Range(1, 10)]
    public int Weight { get; set; }

    public string Threshold { get; set; } = "";

    public string Measurement { get; set; } = "";
}