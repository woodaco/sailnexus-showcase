namespace SailNexus.Models.Configuration;

/// <summary>
/// Persistent cache of what fetch strategy works for each domain,
/// written by the Python strategy learner via /api/anti-bot/learnings.
///
/// Purpose: skip the direct-HTTP probe on cold start for domains the
/// learner already knows the answer for. Rows older than 24h are
/// evicted on read so proxy/IP changes don't keep stale strategies
/// forever.
/// </summary>
public class DomainStrategyCache
{
    /// <summary>
    /// Normalized domain (urlparse(url).netloc.lower()).
    /// </summary>
    public string Domain { get; set; } = string.Empty;

    /// <summary>
    /// True = domain needs FlareSolverr (has Cloudflare/anti-bot)
    /// False = domain works with direct HTTP (no protection)
    /// null = unknown, will be re-probed
    /// </summary>
    public bool? NeedsFlareSolverr { get; set; }

    /// <summary>
    /// True = proxy worked (probably required)
    /// False = direct worked (proxy not needed)
    /// null = unknown
    /// </summary>
    public bool? UseProxy { get; set; }

    /// <summary>
    /// Proxy provider ID the current learning was made under.
    /// Null if direct HTTP worked. Used to invalidate on proxy rotation.
    /// </summary>
    public int? LastProxyId { get; set; }

    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }

    public DateTime LastSuccessAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
