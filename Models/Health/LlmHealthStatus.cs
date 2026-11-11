namespace SailNexus.Models.Health;

/// <summary>
/// Health status for LLM service
/// </summary>
public class LlmHealthStatus
{
    public bool IsHealthy { get; set; }
    public string Status { get; set; } = "Unknown";
    public string? Version { get; set; }
    public DateTime LastChecked { get; set; }
    public TimeSpan ResponseTime { get; set; }
    public string? ErrorMessage { get; set; }
    public int AvailableModels { get; set; }
    public List<string> LoadedModels { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();

    /// <summary>
    /// The configured model name from application settings
    /// </summary>
    public string? ConfiguredModel { get; set; }
}
