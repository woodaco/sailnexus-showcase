using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class PossibleMeaning
{
    public string Interpretation { get; set; } = "";

    [JsonPropertyName("confidence")]
    [Range(0, 100)]
    public int Confidence { get; set; }

    public List<string> Implications { get; set; } = new();

    public List<string> Examples { get; set; } = new();
}