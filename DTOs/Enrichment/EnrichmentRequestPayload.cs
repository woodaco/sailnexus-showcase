#nullable enable
using SailNexus.Models.Enrichment;

namespace SailNexus.DTOs.Enrichment;

/// <summary>
/// Payload published to the <c>enrichment:requests</c> Redis stream. Consumed
/// by the Python enrichment stream consumer.
/// </summary>
public sealed record EnrichmentRequestPayload(
    string CorrelationId,
    int JobId,
    EnrichmentScope Scope,
    string Make,
    string Model,
    int? Year,
    bool CaptureDom);
