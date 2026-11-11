using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Audit row for a clustering maintenance operation
/// (<see cref="Reconcile"/> or <see cref="Reindex"/>) triggered from
/// /admin/clusters/health or by a scheduled Hangfire job. Exposed read-only
/// to the admin UI as the maintenance-runs list and also drives the
/// Health page's "Last reconcile" badge.
/// </summary>
public class ClusterMaintenanceRun
{
    [Key]
    public int Id { get; set; }

    /// <summary>One of <see cref="ClusterMaintenanceRunKind"/>.</summary>
    public ClusterMaintenanceRunKind Kind { get; set; }

    /// <summary>"all" or "stale" for reindex; ignored for reconcile.</summary>
    [MaxLength(20)]
    public string? Scope { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    public DateTime? FinishedAt { get; set; }

    /// <summary>Final outcome — Succeeded, Failed, Cancelled.</summary>
    public ClusterMaintenanceRunStatus Status { get; set; } = ClusterMaintenanceRunStatus.Running;

    /// <summary>Total items the run was asked to touch (Qdrant points compared, boats enqueued).</summary>
    public int ItemsConsidered { get; set; }

    /// <summary>Items the run actually mutated (orphan Qdrant points deleted, boats re-embedded).</summary>
    public int ItemsAffected { get; set; }

    /// <summary>Items skipped because they were already current.</summary>
    public int ItemsSkipped { get; set; }

    /// <summary>Items the run tried to mutate but couldn't (HTTP failure, payload too big, …).</summary>
    public int ItemsFailed { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }

    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    /// <summary>AspNet user id of the admin who triggered the run, or "system" for scheduled jobs.</summary>
    [MaxLength(450)]
    public string TriggeredByUserId { get; set; } = "";
}

public enum ClusterMaintenanceRunKind
{
    Reconcile = 0,
    Reindex = 1,
}

public enum ClusterMaintenanceRunStatus
{
    Running = 0,
    Succeeded = 1,
    Failed = 2,
    Cancelled = 3,
}
