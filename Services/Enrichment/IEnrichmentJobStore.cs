#nullable enable
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment;

/// <summary>Thin repository abstraction over BoatEnrichmentJob for the pipeline.</summary>
public interface IEnrichmentJobStore
{
    Task<BoatEnrichmentJob?> LoadAsync(int jobId, CancellationToken ct);
    Task<BoatEnrichmentJob?> LoadByCorrelationIdAsync(string correlationId, CancellationToken ct);
    Task SaveAsync(BoatEnrichmentJob job, CancellationToken ct);
    Task<BoatEnrichmentJob> CreateAsync(BoatEnrichmentJob job, CancellationToken ct);
    Task<BoatEnrichmentJob?> FindDuplicateAsync(StartEnrichmentRunRequest req, CancellationToken ct);
    Task<(IReadOnlyList<BoatEnrichmentJob> Items, int Total)> QueryAsync(EnrichmentJobFilter filter, CancellationToken ct);
}
