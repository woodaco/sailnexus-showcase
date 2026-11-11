using SailNexus.Models.Configuration;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Data-access seam for <see cref="UrlExclusionRule"/>. Services call this
/// rather than touching DbContext directly so the hot path ("fetch all active
/// rules for this domain") can be optimized / cached without leaking EF
/// concerns into callers.
/// </summary>
public interface IUrlExclusionRuleRepository
{
    /// <summary>
    /// All rules — used by the admin UI list view and by the Python-facing
    /// bulk-fetch endpoint that loads the full set into the scraper's
    /// in-memory cache.
    /// </summary>
    Task<List<UrlExclusionRule>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Active rules matching a domain (either domain-specific or global).
    /// Returned ordered by Priority (ascending = higher priority first).
    /// </summary>
    Task<List<UrlExclusionRule>> GetActiveForDomainAsync(string domain, CancellationToken cancellationToken = default);

    Task<UrlExclusionRule?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    void Add(UrlExclusionRule rule);

    void Update(UrlExclusionRule rule);

    void Remove(UrlExclusionRule rule);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
