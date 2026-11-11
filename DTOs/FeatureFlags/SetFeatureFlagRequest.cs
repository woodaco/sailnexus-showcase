namespace SailNexus.DTOs.FeatureFlags;

public sealed record SetFeatureFlagRequest(object? Value, string? Reason);
