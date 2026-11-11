#nullable enable
using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Enrichment;

/// <summary>
/// Idempotency record for a single (job, stage, content-hash) execution.
/// Used by <see cref="Services.Enrichment.BoatEnrichmentPipeline"/> to short-circuit
/// duplicate stage executions caused by Hangfire retries, races, or resume paths.
/// </summary>
/// <remarks>
/// The <see cref="IdempotencyToken"/> is a SHA1 of
/// <c>$"{listingId}:{stage}:{contentHash}"</c> where <c>contentHash</c> is a stable
/// hash of the inputs the stage will use. A row with <see cref="Success"/> = true
/// means the stage already produced a durable result for those exact inputs, so
/// the pipeline must skip re-execution.
/// </remarks>
public sealed class BoatEnrichmentStageRun
{
    public int Id { get; set; }

    /// <summary>FK to BoatEnrichmentJob (the executing job).</summary>
    public int BoatEnrichmentJobId { get; set; }
    public BoatEnrichmentJob? BoatEnrichmentJob { get; set; }

    /// <summary>
    /// The "listing id" component of the token. For Listing scope this is the
    /// BoatListing.Id; for non-listing scopes the BoatEnrichmentJob.Id is used so
    /// every job-scope has a stable ownership key.
    /// </summary>
    public int ListingKey { get; set; }

    public EnrichmentStage Stage { get; set; }

    /// <summary>Stable SHA1 hex of the inputs the stage uses.</summary>
    [MaxLength(64)]
    public string ContentHash { get; set; } = string.Empty;

    /// <summary>
    /// SHA1 hex of <c>$"{listingKey}:{stage}:{contentHash}"</c>. Unique per execution.
    /// </summary>
    [MaxLength(64)]
    public string IdempotencyToken { get; set; } = string.Empty;

    public bool Success { get; set; }

    [MaxLength(2000)]
    public string? FailureReason { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedUtc { get; set; }
}
