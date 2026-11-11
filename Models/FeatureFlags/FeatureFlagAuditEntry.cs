namespace SailNexus.Models.FeatureFlags;

/// <summary>
/// Append-only audit row written on every feature-flag change, including
/// resets back to the registry default. Survives flag deletion (FK on user
/// is intentionally absent — we keep the denormalised user-name string).
/// </summary>
public sealed class FeatureFlagAuditEntry
{
    public long Id { get; set; }
    public string FlagName { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string NewValue { get; set; } = string.Empty;
    public DateTime ChangedAtUtc { get; set; }
    public string? ChangedByUserId { get; set; }
    public string? ChangedByUserName { get; set; }
    public string? Reason { get; set; }
}
