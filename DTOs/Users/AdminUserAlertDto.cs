using SailNexus.Models.Alerts;

namespace SailNexus.DTOs.Users;

/// <summary>
/// Admin-facing alert subscription summary for the user-detail Price
/// Alerts tab. Mirrors the fields <see cref="SailNexus.DTOs.Alerts.AlertSubscriptionDto"/>
/// exposes but trimmed to what the admin panel renders — no preferences
/// override blob.
/// </summary>
public class AdminUserAlertDto
{
    public int Id { get; set; }
    public AlertSubscriptionKind Kind { get; set; }
    public string KindLabel { get; set; } = "";
    public string? Name { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public bool RequiresProTier { get; set; }
    public DateTime? PausedUntil { get; set; }

    /// <summary>
    /// Computed status label: Active | Paused | Seed-Pending | Inactive.
    /// </summary>
    public string Status { get; set; } = "Active";

    /// <summary>
    /// Best-effort human-readable criteria summary. Falls back to the
    /// Kind label when the criteria JSON cannot be summarized.
    /// </summary>
    public string CriteriaSummary { get; set; } = "";

    public string CriteriaJson { get; set; } = "{}";
    public DateTime? LastMatchedAt { get; set; }
    public int MatchCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
