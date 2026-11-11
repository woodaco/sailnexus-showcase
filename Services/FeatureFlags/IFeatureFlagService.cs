using SailNexus.Constants;
using SailNexus.DTOs.FeatureFlags;

namespace SailNexus.Services.FeatureFlags;

public sealed class FeatureFlagChangedEventArgs : EventArgs
{
    public FeatureFlagKey Key { get; init; }
    public object? NewValue { get; init; }
    public object? PreviousValue { get; init; }
}

/// <summary>
/// Single in-process accessor for feature flag values. Backed by a DB-loaded
/// in-memory cache; writes go through the same service so cache, audit log,
/// and SignalR broadcast stay in lockstep.
/// </summary>
public interface IFeatureFlagService
{
    /// <summary>
    /// Hot-path read for a boolean flag. Throws if the flag is not a Bool kind.
    /// </summary>
    bool IsEnabled(FeatureFlagKey key);

    /// <summary>
    /// Hot-path read for a string flag. Returns null when no override is set
    /// and the default is null. Throws if the flag is not a String kind.
    /// </summary>
    string? GetString(FeatureFlagKey key);

    Task<IReadOnlyList<FeatureFlagSnapshot>> GetAllAsync(CancellationToken ct);
    Task<FeatureFlagSnapshot> GetAsync(FeatureFlagKey key, CancellationToken ct);

    Task<FeatureFlagSnapshot> SetAsync(
        FeatureFlagKey key,
        object? newValue,
        string? changedByUserId,
        string? changedByUserName,
        string? reason,
        CancellationToken ct);

    Task<FeatureFlagSnapshot> ResetAsync(
        FeatureFlagKey key,
        string? changedByUserId,
        string? changedByUserName,
        string? reason,
        CancellationToken ct);

    Task<IReadOnlyList<FeatureFlagAuditEntryDto>> GetHistoryAsync(
        FeatureFlagKey? key,
        int skip,
        int take,
        CancellationToken ct);

    /// <summary>
    /// Loads all rows from the DB into the in-memory cache. Called once at
    /// startup by <see cref="FeatureFlagSeeder"/> after migrations apply.
    /// </summary>
    Task InitializeAsync(CancellationToken ct);

    event EventHandler<FeatureFlagChangedEventArgs>? Changed;
}
