using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class RecognizedEntity
{
    public string Entity { get; set; } = "";

    public string Type { get; set; } = "";

    [JsonPropertyName("confidence")]
    [Range(0, 100)]
    public int Confidence { get; set; }

    public int Position { get; set; }

    public int Length { get; set; }
}