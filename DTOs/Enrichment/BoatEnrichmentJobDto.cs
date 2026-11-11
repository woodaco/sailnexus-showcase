#nullable enable
using SailNexus.Models.Enrichment;

namespace SailNexus.DTOs.Enrichment;

public sealed record BoatEnrichmentJobDto(
    int Id,
    EnrichmentScope Scope,
    int? BoatId,
    int? BoatListingId,
    string? Make,
    string? Model,
    int? Year,
    int? ParentJobId,
    EnrichmentStatus Status,
    EnrichmentPriority Priority,
    EnrichmentStage? CurrentStage,
    ModerationStatus? Moderation,
    int? ModeratedByUserId,
    string? ModerationNotes,
    DateTime CreatedUtc,
    DateTime? StartedUtc,
    DateTime? CompletedUtc,
    int AttemptCount,
    int MaxAttempts,
    string? FailureReason,
    bool IsRetryable,
    int? SelectedMatchId,
    string? CorrelationId,
    int MatchCount);
