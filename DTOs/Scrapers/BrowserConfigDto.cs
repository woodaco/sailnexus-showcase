using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Browser configuration DTO matching Python BrowserConfig
/// </summary>
public class BrowserConfigDto
{
    [JsonPropertyName("headless")]
    public bool Headless { get; set; } = true;

    [JsonPropertyName("java_script_enabled")]
    public bool JavaScriptEnabled { get; set; } = true;

    [JsonPropertyName("user_agent")]
    public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    [JsonPropertyName("user_agent_mode")]
    public string? UserAgentMode { get; set; }
}