using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class PriorityItem
{
    public string Criterion { get; set; } = "";

    public string Importance { get; set; } = "";

    [JsonPropertyName("weight")]
    [Range(1, 10)]
    public int Weight { get; set; }

    public string Reasoning { get; set; } = "";
}