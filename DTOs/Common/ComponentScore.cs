using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class ComponentScore
{
    [JsonPropertyName("score")]
    [Range(0, 100)]
    public int Score { get; set; }

    public List<string>? Issues { get; set; }
}