using SailNexus.DTOs.Admin;

namespace SailNexus.Managers.Abstract.Admin;

/// <summary>
/// Targeted cache / data clears and maintenance triggers. Each method is
/// scoped — clears one cache, one table family, or kicks off one job —
/// so callers can compose recovery flows without invoking a full reset.
/// </summary>
public interface IAdminDatabaseClearManager
{
    /// <summary>Clears the Python-service visited-URLs registry to allow re-scraping.</summary>
    Task<PythonServiceClearResultDto> ClearVisitedUrlsAsync(CancellationToken ct = default);

    /// <summary>Flushes both ASP.NET and Python-service Redis caches.</summary>
    Task<RedisClearResultDto> ClearRedisCacheAsync(CancellationToken ct = default);

    /// <summary>Clears Qdrant vector collections (via Python; falls back to direct HTTP).</summary>
    Task<PythonServiceClearResultDto> ClearQdrantAsync(CancellationToken ct = default);

    /// <summary>Clears learned scraping patterns (keeps visited URLs).</summary>
    Task<PythonServiceClearResultDto> ClearPatternsAsync(CancellationToken ct = default);

    /// <summary>Clears analytics + metrics tables without touching boat data.</summary>
    Task<ClearResultDto> ClearAnalyticsAsync(CancellationToken ct = default);

    /// <summary>Clears scraper-related rows (runs, captures, statistics, alerts) without touching boats.</summary>
    Task<ClearResultDto> ClearScraperDataAsync(CancellationToken ct = default);

    /// <summary>Enqueues a Hangfire geocoding job for listings missing coordinates.</summary>
    Task<GeocodingTriggerResultDto> TriggerGeocodingAsync(int batchSize, CancellationToken ct = default);
}
