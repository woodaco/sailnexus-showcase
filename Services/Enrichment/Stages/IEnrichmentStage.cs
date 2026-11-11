#nullable enable
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment.Stages;

/// <summary>
/// A single step in the enrichment pipeline. Stages are ordered by their
/// <see cref="Stage"/> property (the enum value is the sort key).
/// </summary>
public interface IEnrichmentStage
{
    EnrichmentStage Stage { get; }
    Task<StageOutcome> ExecuteAsync(EnrichmentContext ctx, CancellationToken ct);
}
