#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Models.Listings;

namespace SailNexus.Models.Enrichment;

/// <summary>
/// Single entity for all boat enrichment work. A job is a single unit of
/// enrichment work with a scope (single boat, listing, model fan-out, or
/// fleet sweep).
/// </summary>
public sealed class BoatEnrichmentJob
{
    public int Id { get; set; }

    public EnrichmentScope Scope { get; set; }

    /// <summary>FK to Boat — always set when the job operates on an existing boat record.</summary>
    public int? BoatId { get; set; }
    public Boat? Boat { get; set; }

    /// <summary>FK to BoatListing — set only when Scope = Listing.</summary>
    public int? BoatListingId { get; set; }
    public BoatListing? BoatListing { get; set; }

    [MaxLength(100)]
    public string? Make { get; set; }

    [MaxLength(100)]
    public string? Model { get; set; }

    public int? Year { get; set; }

    /// <summary>Parent job for fan-out scopes (Model, Fleet) — children are SingleBoat jobs.</summary>
    public int? ParentJobId { get; set; }
    public BoatEnrichmentJob? ParentJob { get; set; }

    public EnrichmentStatus Status { get; set; } = EnrichmentStatus.Pending;
    public EnrichmentPriority Priority { get; set; } = EnrichmentPriority.Normal;
    public EnrichmentStage? CurrentStage { get; set; }

    /// <summary>Only populated for Scope = Listing when multiple matches require human review.</summary>
    public ModerationStatus? Moderation { get; set; }

    public int? ModeratedByUserId { get; set; }

    /// <summary>
    /// W4-5: the User who triggered this enrichment job. Null when the job
    /// was started by a system path (scheduler / fan-out child / fleet
    /// sweep). Used by <c>IEnrichmentBroadcaster</c> to fan progress
    /// updates to the requester's User SignalR group instead of broadcasting
    /// every job's status to every admin.
    /// </summary>
    public int? RequestedByUserId { get; set; }

    [MaxLength(2000)]
    public string? ModerationNotes { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? StartedUtc { get; set; }
    public DateTime? CompletedUtc { get; set; }

    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 3;

    [MaxLength(2000)]
    public string? FailureReason { get; set; }

    public bool IsRetryable { get; set; }

    /// <summary>The SailboatDataMatch chosen for this job. Applied by the PersistenceStage.</summary>
    public int? SelectedMatchId { get; set; }
    public SailboatDataMatch? SelectedMatch { get; set; }

    /// <summary>Correlation ID threaded through the Redis Streams request/response round-trip.</summary>
    [MaxLength(64)]
    public string? CorrelationId { get; set; }

    /// <summary>If true, dedup is bypassed and any existing pending/running job for the same
    /// target is cancelled when this job starts.</summary>
    public bool ForceRefresh { get; set; }

    public ICollection<BoatEnrichmentJob> ChildJobs { get; set; } = new List<BoatEnrichmentJob>();
    public ICollection<SailboatDataMatch> Matches { get; set; } = new List<SailboatDataMatch>();
}

public enum EnrichmentScope
{
    SingleBoat = 1,
    Listing = 2,
    Model = 3,
    Fleet = 4,
}

public enum EnrichmentStatus
{
    Pending = 0,
    Queued = 1,
    Running = 2,
    AwaitingCallback = 3,
    AwaitingModeration = 4,
    Completed = 5,
    Failed = 6,
    DeadLettered = 7,
    Cancelled = 8,
}

public enum EnrichmentPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Critical = 3,
}

public enum EnrichmentStage
{
    SpecResolution = 1,
    PerformanceRatios = 2,
    Description = 3,
    Validation = 4,
    Persistence = 5,
}

public enum ModerationStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    AutoApproved = 3,
}
