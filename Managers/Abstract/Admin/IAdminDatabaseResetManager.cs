using SailNexus.DTOs.Admin;

namespace SailNexus.Managers.Abstract.Admin;

/// <summary>
/// Destructive reset / reseed operations: full database drops, scoped
/// reseeds, and configuration roll-forwards. Every method here permanently
/// mutates persistent state and should be gated by
/// <see cref="IAdminDatabaseDiagnosticsManager.IsDestructiveOperationsAllowed"/>.
/// </summary>
public interface IAdminDatabaseResetManager
{
    /// <summary>
    /// Drops and recreates both main + identity databases, clears Redis,
    /// clears Python-service data, and reseeds configuration / templates /
    /// boats / system jobs. Logs an admin audit record.
    /// </summary>
    Task<DatabaseResetResultDto> ResetAllDatabasesAsync(
        string userId,
        string userEmail,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default);

    /// <summary>Resets only the main application database, preserving identity/users.</summary>
    Task<DatabaseResetResultDto> ResetMainDatabaseAsync(CancellationToken ct = default);

    /// <summary>Clears boat-related tables in correct FK order and reseeds from extracted_listings.json.</summary>
    Task<BoatReseedResultDto> ReseedBoatsAsync(CancellationToken ct = default);

    /// <summary>Updates existing scraper configurations with complete settings; returns updated count.</summary>
    Task<int> UpdateScraperConfigsAsync(CancellationToken ct = default);
}
