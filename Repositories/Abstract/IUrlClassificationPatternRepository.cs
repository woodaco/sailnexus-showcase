using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Data-access seam for <see cref="UrlClassificationPattern"/>.
///
/// The learning service reads and writes through this interface; all query
/// shaping (filtering, ordering, staleness) happens here so the service
/// stays focused on the EMA / Wilson / promotion / blacklist math.
/// </summary>
public interface IUrlClassificationPatternRepository
{
    /// <summary>
    /// Look up a pattern by its stable (domain, templateHash) key.
    /// Returns null if no row exists — the service treats that as "first
    /// observation" and inserts on its next call.
    /// </summary>
    Task<UrlClassificationPattern?> GetByKeyAsync(string domain, string templateHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetch all active (non-blacklisted OR blacklisted-but-recent) patterns.
    /// Used by the Python bulk-fetch endpoint that primes the in-process
    /// cache on startup and every 5 minutes thereafter.
    /// </summary>
    Task<List<UrlClassificationPattern>> GetAllActiveAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetch patterns updated after <paramref name="since"/>. Used by the
    /// Python side as a delta refresh after its initial bulk load.
    /// </summary>
    Task<List<UrlClassificationPattern>> GetUpdatedSinceAsync(DateTime since, CancellationToken cancellationToken = default);

    void Add(UrlClassificationPattern pattern);

    void Update(UrlClassificationPattern pattern);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
