namespace SailNexus.Models.FeatureFlags;

/// <summary>
/// Persisted runtime value for a feature flag. Rows only exist for flags
/// whose value has been explicitly overridden via the admin API; when a row
/// is absent, <see cref="SailNexus.Constants.FeatureFlagRegistry"/>'s
/// declared default applies.
/// </summary>
public sealed class FeatureFlagState
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
    public string? UpdatedByUserId { get; set; }
    public string? UpdatedByUserName { get; set; }
}
