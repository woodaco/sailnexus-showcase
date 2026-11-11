#nullable enable
using SailNexus.Models.Enrichment;

namespace SailNexus.DTOs.Enrichment;

/// <summary>
/// Slim representation of a dead-lettered <see cref="BoatEnrichmentJob"/>
/// for the admin DLQ viewer. Surfaces only the diagnostic fields needed to
/// triage a stuck job; intentionally elides the full SailboatDataMatch
/// payload, moderation notes, and free-form correlation metadata so the
/// list endpoint does not leak verbose internals into the SPA. The full
/// job (with matches + notes) is fetched on demand via the existing
/// <c>GET /api/boatenrichment/jobs/{id}</c> when an operator clicks in.
/// </summary>
public sealed record DlqJobDto(
    int Id,
    EnrichmentScope Scope,
    int? BoatId,
    int? BoatListingId,
    string? Make,
    string? Model,
    int? Year,
    int? ParentJobId,
    EnrichmentPriority Priority,
    EnrichmentStage? CurrentStage,
    DateTime CreatedUtc,
    DateTime? StartedUtc,
    DateTime? CompletedUtc,
    int AttemptCount,
    int MaxAttempts,
    string? FailureReason);

/// <summary>
/// Result of replaying a dead-lettered enrichment job. <see cref="JobId"/>
/// is the same job re-queued (state flipped Pending → Queued, attempt
/// counter reset). The job's correlation id is cleared so a fresh Redis
/// streams round-trip can begin.
/// </summary>
public sealed record DlqReplayResultDto(
    int JobId,
    EnrichmentStatus Status,
    int AttemptCount,
    string Message);
