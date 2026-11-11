using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=dom_capture — raw DOM capture attached to an enrichment run.
/// </summary>
public sealed record DomCapturePayload
{
    [JsonPropertyName("scraper_id")]
    public required int ScraperId { get; init; }

    [JsonPropertyName("url")]
    public required string Url { get; init; }

    [JsonPropertyName("capture_id")]
    public required string CaptureId { get; init; }

    [JsonPropertyName("full_html_base64")]
    public string? FullHtmlBase64 { get; init; }

    [JsonPropertyName("screenshot_base64")]
    public string? ScreenshotBase64 { get; init; }

    [JsonPropertyName("metadata")]
    public IReadOnlyDictionary<string, JsonElement> Metadata { get; init; } = new Dictionary<string, JsonElement>();
}
