#nullable enable
using SailNexus.DTOs.Enrichment;

namespace SailNexus.Services.Enrichment;

public interface IBoatEnrichmentPipeline
{
    /// <summary>Run a job from the first stage or resume from <c>CurrentStage</c>.</summary>
    Task<EnrichmentResult> ExecuteAsync(int jobId, CancellationToken ct);

    /// <summary>Called by the Redis consumer when Python publishes match results.
    /// Merges matches into the job, advances the stage pointer, and continues
    /// the pipeline.</summary>
    Task<EnrichmentResult> ResumeAsync(int jobId, EnrichmentResultPayload payload, CancellationToken ct);
}
