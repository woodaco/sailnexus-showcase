namespace SailNexus.DTOs.Analytics.DataQuality;

public class ConfigValidationResult
{
    public bool IsValid { get; set; }
    public List<string> ValidationMessages { get; set; } = new();
    public string ConfigType { get; set; } = "";
}
