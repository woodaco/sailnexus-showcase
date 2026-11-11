using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Response from Python scraper service start scraping endpoint
/// </summary>
public class StartScrapingResponseDto
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("run_id")]
    public int RunId { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = "";

    [JsonPropertyName("session_id")]
    public string? SessionId { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("duration")]
    public double? Duration { get; set; }

    [JsonPropertyName("error_message")]
    public string? ErrorMessage { get; set; }

    [JsonPropertyName("extracted_content")]
    public object? ExtractedContent { get; set; }  // Can be string, dict, or array

    [JsonPropertyName("markdown")]
    public object? Markdown { get; set; }

    [JsonPropertyName("html")]
    public string? Html { get; set; }

    [JsonPropertyName("links")]
    public Dictionary<string, List<Dictionary<string, object>>>? Links { get; set; }

    [JsonPropertyName("media")]
    public Dictionary<string, List<Dictionary<string, object>>>? Media { get; set; }

    [JsonPropertyName("metadata")]
    public object? Metadata { get; set; }

    [JsonPropertyName("screenshot")]
    public string? Screenshot { get; set; }  // Base64 encoded

    [JsonPropertyName("pdf")]
    public string? Pdf { get; set; }  // Base64 encoded

    [JsonPropertyName("mhtml")]
    public string? Mhtml { get; set; }
}