#nullable enable
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment;

public interface IEnrichmentBroadcaster
{
    Task BroadcastAsync(BoatEnrichmentJob job, CancellationToken ct);
}
