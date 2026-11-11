using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// Compact summary of a Crawl4AI result attached to COMPLETED status.
/// </summary>
public sealed record CrawlResultSummary
{
    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("success")]
    public bool Success { get; init; } = true;

    [JsonPropertyName("status_code")]
    public int? StatusCode { get; init; }

    [JsonPropertyName("extracted_content")]
    public string? ExtractedContent { get; init; }

    [JsonPropertyName("media_count")]
    public int MediaCount { get; init; } = 0;

    [JsonPropertyName("link_count")]
    public int LinkCount { get; init; } = 0;

    [JsonPropertyName("duration_seconds")]
    public double? DurationSeconds { get; init; }
}
