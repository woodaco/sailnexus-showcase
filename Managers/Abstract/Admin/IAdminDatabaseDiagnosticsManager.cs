using SailNexus.DTOs.Admin;

namespace SailNexus.Managers.Abstract.Admin;

/// <summary>
/// Read-only status / diagnostics surface for admin database tooling.
/// Returns environment info, data-store connectivity, database statistics,
/// and post-reset verification snapshots. No destructive operations.
/// </summary>
public interface IAdminDatabaseDiagnosticsManager
{
    /// <summary>Environment info plus data-store connectivity status.</summary>
    Task<EnvironmentInfoDto> GetEnvironmentInfoAsync(CancellationToken ct = default);

    /// <summary>Snapshot of Redis, Qdrant, and Python-service connectivity.</summary>
    Task<DataStoreStatusDto> GetDataStoreStatusAsync(CancellationToken ct = default);

    /// <summary>Aggregate database row counts for the admin dashboard.</summary>
    Task<DatabaseStatusDto> GetDatabaseStatusAsync(CancellationToken ct = default);

    /// <summary>Cross-store snapshot used after a reset to confirm nothing was left behind.</summary>
    Task<VerifyCleanResultDto> VerifyCleanAsync(CancellationToken ct = default);

    /// <summary>True when destructive admin operations are permitted in the current environment.</summary>
    bool IsDestructiveOperationsAllowed();
}
