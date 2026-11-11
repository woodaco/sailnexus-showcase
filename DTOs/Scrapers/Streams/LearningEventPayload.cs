using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// kind=learning_event — adaptive-learning broadcast.
/// </summary>
public sealed record LearningEventPayload
{
    [JsonPropertyName("event_type")]
    public required string EventType { get; init; }

    [JsonPropertyName("domain")]
    public string? Domain { get; init; }

    [JsonPropertyName("impact")]
    public IReadOnlyDictionary<string, JsonElement> Impact { get; init; } = new Dictionary<string, JsonElement>();
}
