namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for the anti-bot fetch pipeline.
/// Single-row table — all anti-bot knobs (rate limiting, circuit breaker,
/// session TTLs, learner TTLs, timeout multipliers, protected domains,
/// current user agents) come from here.
/// </summary>
public class AntiBotConfiguration
{
    public int Id { get; set; }

    #region Fetch Strategy

    /// <summary>
    /// Default fetch strategy when a request does not specify one.
    /// One of: Auto, ForceFlareSolverr, DirectOnly.
    /// </summary>
    public string DefaultFetchStrategy { get; set; } = "Auto";

    /// <summary>
    /// If true, AntiBotFetcher.warmup_domains runs at the start of each
    /// scrape run for every unique domain in the URL list, establishing
    /// cf_clearance cookies before real requests go out.
    /// </summary>
    public bool EnableSessionWarmup { get; set; } = true;

    /// <summary>
    /// Per-domain warm-up budget in milliseconds. Failures inside this
    /// budget are logged and ignored (non-fatal).
    /// </summary>
    public int WarmupTimeoutMs { get; set; } = 10000;

    #endregion

    #region Session Pool

    /// <summary>
    /// FlareSolverr session idle TTL in seconds. Should be slightly less
    /// than Cloudflare's cf_clearance cookie life (~30 min) so we re-solve
    /// proactively instead of on a stale session.
    /// </summary>
    public int SessionTtlSeconds { get; set; } = 1500;

    /// <summary>
    /// Maximum concurrent FlareSolverr sessions per domain. Absolute value —
    /// independent of MaxConcurrentScrapers (those are global, this is
    /// per-origin). Default 3 keeps the per-domain footprint small enough
    /// to avoid anti-bot fingerprinting while still allowing useful parallelism.
    /// </summary>
    public int MaxSessionsPerDomain { get; set; } = 3;

    #endregion

    #region Rate Limiting

    /// <summary>
    /// Minimum delay between requests to the same domain in milliseconds.
    /// </summary>
    public int RateLimitMinDelayMs { get; set; } = 1500;

    /// <summary>
    /// Maximum delay between requests to the same domain in milliseconds.
    /// Actual delay is jittered uniformly in [min, max].
    /// </summary>
    public int RateLimitMaxDelayMs { get; set; } = 4000;

    /// <summary>
    /// Maximum concurrent in-flight requests per domain.
    /// </summary>
    public int RateLimitMaxConcurrentPerDomain { get; set; } = 2;

    #endregion

    #region Circuit Breaker

    /// <summary>
    /// Open-circuit duration in seconds for generic failures (connection,
    /// timeout, unknown).
    /// </summary>
    public int CircuitBreakerOpenSeconds { get; set; } = 60;

    /// <summary>
    /// Open-circuit duration in seconds after bot-detection thresholds are
    /// hit. Longer than the generic timeout because re-attempting fast
    /// looks worse.
    /// </summary>
    public int CircuitBreakerBotDetectionOpenSeconds { get; set; } = 300;

    /// <summary>
    /// Open-circuit duration in seconds after geo-block thresholds are hit.
    /// 0 means "stay open until proxy rotation clears the learner."
    /// </summary>
    public int CircuitBreakerGeoBlockOpenSeconds { get; set; } = 0;

    /// <summary>
    /// Open-circuit duration in seconds after Cloudflare-challenge
    /// thresholds are hit.
    /// </summary>
    public int CircuitBreakerCloudflareOpenSeconds { get; set; } = 120;

    /// <summary>
    /// Open-circuit duration in seconds after rate-limit thresholds are hit.
    /// </summary>
    public int CircuitBreakerRateLimitOpenSeconds { get; set; } = 180;

    #endregion

    #region Strategy Learner

    /// <summary>
    /// TTL for entries in the in-memory domain strategy learner, in
    /// seconds. After this, the learner re-probes the domain.
    /// Persistent storage in DomainStrategyCaches has a separate 24h TTL.
    /// </summary>
    public int StrategyLearnerTtlSeconds { get; set; } = 3600;

    #endregion

    #region Fetch Timeouts (Python anti-bot HTTP transport)

    /// <summary>
    /// Base FlareSolverr per-request browser timeout in milliseconds,
    /// before per-domain multipliers are applied.
    /// </summary>
    public int FetchTimeoutBaseMs { get; set; } = 60000;

    /// <summary>
    /// Hard cap on the multiplied FlareSolverr per-request browser timeout
    /// in milliseconds. Must be <= the container's BROWSER_TIMEOUT env
    /// (docker-compose sets that to 120000).
    /// </summary>
    public int FetchTimeoutCapMs { get; set; } = 120000;

    /// <summary>
    /// Extra wall-clock buffer added to the httpx client timeout on top of
    /// the FlareSolverr-internal maxTimeout. Prevents the HTTP call from
    /// aborting before FlareSolverr has a chance to reply.
    /// </summary>
    public int FetchHttpBufferMs { get; set; } = 30000;

    /// <summary>
    /// httpx connect/write/pool sub-timeouts for the direct-HTTP fetch
    /// path in milliseconds. The read sub-timeout uses the per-request
    /// page timeout.
    /// </summary>
    public int DirectHttpConnectTimeoutMs { get; set; } = 15000;

    /// <summary>
    /// FlareSolverr management-call timeouts (milliseconds) for the
    /// sessions.create / sessions.destroy / sessions.list / sessions
    /// health-check transport. These are short-lived control-plane RPCs
    /// distinct from the long-lived request.get fetch path.
    /// </summary>
    public int FlareSolverrCreateSessionTimeoutMs { get; set; } = 30000;
    public int FlareSolverrDestroySessionTimeoutMs { get; set; } = 15000;
    public int FlareSolverrListSessionsTimeoutMs { get; set; } = 10000;
    public int FlareSolverrHealthCheckTimeoutMs { get; set; } = 5000;

    #endregion

    #region Session Pool Background Maintenance

    /// <summary>
    /// Interval in seconds between SessionPool cleanup-loop sweeps for
    /// idle/expired FlareSolverr sessions.
    /// </summary>
    public int SessionCleanupIntervalSeconds { get; set; } = 60;

    #endregion

    #region Circuit Breaker Failure Thresholds

    /// <summary>
    /// Number of generic / connection / browser-error-page failures
    /// tolerated per domain before the circuit opens.
    /// </summary>
    public int CircuitBreakerGenericFailureThreshold { get; set; } = 5;

    /// <summary>
    /// Number of Cloudflare-challenge classifications tolerated per
    /// domain before the circuit opens.
    /// </summary>
    public int CircuitBreakerCloudflareFailureThreshold { get; set; } = 5;

    /// <summary>
    /// Number of bot-detection classifications tolerated per domain
    /// before the circuit opens. Lower than generic because retrying
    /// fast burns the proxy's reputation.
    /// </summary>
    public int CircuitBreakerBotDetectionFailureThreshold { get; set; } = 3;

    /// <summary>
    /// Number of geo-block classifications tolerated per domain before
    /// the circuit opens. Lowest because rotation is the only fix.
    /// </summary>
    public int CircuitBreakerGeoBlockFailureThreshold { get; set; } = 2;

    /// <summary>
    /// Number of rate-limit classifications tolerated per domain before
    /// the circuit opens.
    /// </summary>
    public int CircuitBreakerRateLimitFailureThreshold { get; set; } = 2;

    #endregion

    #region Domain-specific policies (JSON)

    /// <summary>
    /// JSON object: { "domain.com": multiplier, ... }
    /// Multiplier applied to the base request timeout for known-slow
    /// Cloudflare sites.
    /// </summary>
    public string DomainTimeoutMultipliersJson { get; set; } =
        "{\"boats.com\":2.0,\"yachtworld.com\":1.5,\"boattrader.com\":1.5,\"boatshed.com\":1.25,\"marinetrader.com\":1.25,\"sailboatlistings.com\":1.5}";

    /// <summary>
    /// JSON object: { "domain.com": "protection_type", ... }
    /// Known protected domains mapped to their protection type
    /// (cloudflare, incapsula, akamai, geo_blocking, etc.).
    /// Used by the strategy learner to skip the direct-HTTP probe and
    /// go straight to FlareSolverr for known-protected sites.
    /// </summary>
    public string ProtectedDomainsJson { get; set; } =
        "{\"yachtworld.com\":\"cloudflare\",\"boats.com\":\"cloudflare\",\"boattrader.com\":\"cloudflare\",\"boatshed.com\":\"cloudflare\",\"boatshow.com\":\"cloudflare\",\"marinetrader.com\":\"incapsula\",\"boat24.com\":\"akamai\",\"sailboatlistings.com\":\"geo_blocking\"}";

    /// <summary>
    /// JSON object: { "domain.com": { "requires_residential": bool, "requires_us_ip": bool, "reason": "..." }, ... }
    /// Domain-specific proxy recommendations surfaced as warnings when the
    /// active proxy does not match. Non-blocking — requests proceed
    /// regardless and learn from actual failures.
    /// </summary>
    public string DomainProxyRequirementsJson { get; set; } =
        "{\"sailboatlistings.com\":{\"requires_residential\":true,\"requires_us_ip\":true,\"reason\":\"Site may block datacenter IPs and non-US traffic\"}}";

    #endregion

    #region User Agent Registry

    /// <summary>
    /// Current Chrome on Windows UA string. Keep in sync with the
    /// stable Chrome release.
    /// </summary>
    public string CurrentChromeUaWindows { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36";

    /// <summary>
    /// Current Chrome on macOS UA string.
    /// </summary>
    public string CurrentChromeUaMac { get; set; } =
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36";

    /// <summary>
    /// Current Firefox on Windows UA string.
    /// </summary>
    public string CurrentFirefoxUaWindows { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:130.0) Gecko/20100101 Firefox/130.0";

    #endregion

    #region Audit Fields

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}
