namespace SailNexus.DTOs.Scrapers;

public class ConfigurationStatus
{
    public bool IsValidJson { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<string> MissingSettings { get; set; } = new();
    public List<string> InvalidSettings { get; set; } = new();
}