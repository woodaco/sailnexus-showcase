namespace SailNexus.DTOs.FeatureFlags;

public sealed record FeatureFlagAuditEntryDto(
    long Id,
    string FlagName,
    string? OldValue,
    string NewValue,
    DateTime ChangedAtUtc,
    string? ChangedByUserId,
    string? ChangedByUserName,
    string? Reason);
