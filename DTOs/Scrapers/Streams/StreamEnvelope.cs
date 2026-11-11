using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers.Streams;

/// <summary>
/// Uniform wrapper around every stream message.
/// The C# consumer deserializes the field layout; payload JSON is
/// discriminated by <c>kind</c>.
/// </summary>
public sealed record StreamEnvelope<TPayload>(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("run_id")] int RunId,
    [property: JsonPropertyName("scraper_id")] int? ScraperId,
    [property: JsonPropertyName("correlation_id")] string CorrelationId,
    [property: JsonPropertyName("occurred_at")] DateTime OccurredAt,
    [property: JsonPropertyName("payload")] TPayload Payload)
    where TPayload : notnull;
