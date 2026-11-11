using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class CompletedVerification
{
    public string VerificationType { get; set; } = "";

    public string Result { get; set; } = "";

    [JsonPropertyName("confidence")]
    [Range(0, 100)]
    public int Confidence { get; set; }

    public DateTime VerificationDate { get; set; }

    public string Details { get; set; } = "";
}