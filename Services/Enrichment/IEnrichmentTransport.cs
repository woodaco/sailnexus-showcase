#nullable enable
using SailNexus.DTOs.Enrichment;

namespace SailNexus.Services.Enrichment;

/// <summary>Publishes EnrichmentRequestPayload to the <c>enrichment:requests</c>
/// Redis stream. Results come back asynchronously via EnrichmentResultsConsumer.</summary>
public interface IEnrichmentTransport
{
    Task PublishRequestAsync(EnrichmentRequestPayload payload, CancellationToken ct);
}
