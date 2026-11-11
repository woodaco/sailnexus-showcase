namespace SailNexus.DTOs.Admin;

public enum BoatNormalizationRunStatus
{
    Pending,
    Running,
    Completed,
    Failed,
}

/// <summary>
/// Live (or final) progress snapshot for a normalization run, stored in Redis
/// while the job is in flight. Returned by both the kick-off endpoint (so the
/// client has a sane initial state to render) and the polling endpoint.
/// </summary>
public sealed class BoatNormalizationRunProgressDto
{
    public required string RunId { get; set; }
    public bool DryRun { get; set; }
    public BoatNormalizationRunStatus Status { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int ListingsScanned { get; set; }
    public int ListingsUpdated { get; set; }
    public int BoatsScanned { get; set; }
    public int BoatsUpdated { get; set; }
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Response returned from POST /api/admin/boat-normalization/run.
/// </summary>
public sealed record BoatNormalizationRunStartedDto(
    string RunId,
    string HangfireJobId,
    BoatNormalizationRunProgressDto Progress);
