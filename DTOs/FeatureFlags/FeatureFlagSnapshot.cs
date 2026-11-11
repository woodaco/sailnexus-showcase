namespace SailNexus.DTOs.FeatureFlags;

/// <summary>
/// API representation of a single feature flag — definition metadata +
/// current persisted value (or default when no row exists).
/// </summary>
public sealed record FeatureFlagSnapshot(
    string Name,
    string Category,
    string Kind,                       // "Bool" | "String"
    object? CurrentValue,
    object? DefaultValue,
    bool IsOverridden,
    string Description,
    string? RequiresFlag,
    DateTime? UpdatedAtUtc,
    string? UpdatedByUserName);
