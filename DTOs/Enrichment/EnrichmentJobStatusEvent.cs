#nullable enable
using SailNexus.Models.Enrichment;

namespace SailNexus.DTOs.Enrichment;

/// <summary>
/// Single SignalR event broadcast on every job status transition. Replaces
/// the legacy trio of EnrichmentRunStarted/JobStatusChanged/EnrichmentCompleted.
/// </summary>
public sealed record EnrichmentJobStatusEvent(
    int JobId,
    EnrichmentScope Scope,
    EnrichmentStatus Status,
    EnrichmentStage? Stage,
    ModerationStatus? Moderation,
    int? BoatId,
    int? BoatListingId,
    string? FailureReason,
    DateTime TimestampUtc);
