using SailNexus.Models.Configuration;

namespace SailNexus.Services.UrlClassification;

/// <summary>
/// Service-layer facade over <see cref="UrlExclusionRule"/>. Handles the
/// admin CRUD operations and exposes the hot-path "is this URL excluded"
/// check used by the Python scraper bridge.
///
/// All reads hit a short-TTL (60 s) in-memory cache so the per-URL check
/// during crawl discovery never touches the database.
/// </summary>
public interface IUrlExclusionService
{
    // ── Admin CRUD ──────────────────────────────────────────────────────────
    Task<List<UrlExclusionRule>> ListAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<UrlExclusionRule?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<UrlExclusionRule> CreateAsync(UrlExclusionRule rule, CancellationToken cancellationToken = default);
    Task<UrlExclusionRule> UpdateAsync(int id, Action<UrlExclusionRule> mutate, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);

    // ── Hot path ────────────────────────────────────────────────────────────

    /// <summary>
    /// True if the given URL matches an active exclusion rule (global or
    /// per-domain). Uses the 60 s cache. Intended for sanity checks on the
    /// .NET side; the Python scraper has its own in-process cache fetched
    /// via the admin bulk endpoint.
    /// </summary>
    Task<bool> IsExcludedAsync(string url, CancellationToken cancellationToken = default);

    /// <summary>
    /// Drop the cached rule snapshot — called after writes so the next
    /// read reflects the change. Safe to call from multiple threads.
    /// </summary>
    void InvalidateCache();
}
