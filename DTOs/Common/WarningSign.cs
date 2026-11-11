using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class WarningSign
{
    [JsonPropertyName("warningSign")]
    public string WarningSignDescription { get; set; } = "";

    public string Significance { get; set; } = "";

    public string ActionRequired { get; set; } = "";

    public string RiskLevel { get; set; } = "";
}