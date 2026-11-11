#nullable enable
namespace SailNexus.DTOs.Enrichment;

/// <summary>
/// Payload published to the <c>enrichment:results</c> Redis stream by the
/// Python service. Consumed by EnrichmentResultsConsumer.
/// </summary>
public sealed record EnrichmentResultPayload(
    string CorrelationId,
    int JobId,
    EnrichmentOutcome Outcome,
    IReadOnlyList<SailboatDataMatchDto> Matches,
    string? FailureReason);
