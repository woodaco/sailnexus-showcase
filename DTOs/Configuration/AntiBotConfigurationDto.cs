namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO mirror of AntiBotConfiguration. Used by the admin UI to read/update
/// the single row, and by the Python scraper service to fetch the active
/// config on startup + refresh.
/// </summary>
public class AntiBotConfigurationDto
{
    public int Id { get; set; }

    // Fetch Strategy
    public string DefaultFetchStrategy { get; set; } = "Auto";
    public bool EnableSessionWarmup { get; set; } = true;
    public int WarmupTimeoutMs { get; set; } = 10000;

    // Session Pool
    public int SessionTtlSeconds { get; set; } = 1500;
    public int MaxSessionsPerDomain { get; set; } = 3;

    // Rate Limiting
    public int RateLimitMinDelayMs { get; set; } = 1500;
    public int RateLimitMaxDelayMs { get; set; } = 4000;
    public int RateLimitMaxConcurrentPerDomain { get; set; } = 2;

    // Circuit Breaker
    public int CircuitBreakerOpenSeconds { get; set; } = 60;
    public int CircuitBreakerBotDetectionOpenSeconds { get; set; } = 300;
    public int CircuitBreakerGeoBlockOpenSeconds { get; set; }
    public int CircuitBreakerCloudflareOpenSeconds { get; set; } = 120;
    public int CircuitBreakerRateLimitOpenSeconds { get; set; } = 180;

    // Strategy Learner
    public int StrategyLearnerTtlSeconds { get; set; } = 3600;

    // Fetch Timeouts
    public int FetchTimeoutBaseMs { get; set; } = 60000;
    public int FetchTimeoutCapMs { get; set; } = 120000;
    public int FetchHttpBufferMs { get; set; } = 30000;
    public int DirectHttpConnectTimeoutMs { get; set; } = 15000;
    public int FlareSolverrCreateSessionTimeoutMs { get; set; } = 30000;
    public int FlareSolverrDestroySessionTimeoutMs { get; set; } = 15000;
    public int FlareSolverrListSessionsTimeoutMs { get; set; } = 10000;
    public int FlareSolverrHealthCheckTimeoutMs { get; set; } = 5000;

    // Session Pool Background Maintenance
    public int SessionCleanupIntervalSeconds { get; set; } = 60;

    // Circuit Breaker Failure Thresholds
    public int CircuitBreakerGenericFailureThreshold { get; set; } = 5;
    public int CircuitBreakerCloudflareFailureThreshold { get; set; } = 5;
    public int CircuitBreakerBotDetectionFailureThreshold { get; set; } = 3;
    public int CircuitBreakerGeoBlockFailureThreshold { get; set; } = 2;
    public int CircuitBreakerRateLimitFailureThreshold { get; set; } = 2;

    // Domain policies
    public string DomainTimeoutMultipliersJson { get; set; } = "{}";
    public string ProtectedDomainsJson { get; set; } = "{}";
    public string DomainProxyRequirementsJson { get; set; } = "{}";

    // UA Registry
    public string CurrentChromeUaWindows { get; set; } = string.Empty;
    public string CurrentChromeUaMac { get; set; } = string.Empty;
    public string CurrentFirefoxUaWindows { get; set; } = string.Empty;

    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Request DTO for updating AntiBotConfiguration from the admin UI.
/// All fields optional — only provided fields are applied.
/// </summary>
public class UpdateAntiBotConfigurationRequest
{
    public string? DefaultFetchStrategy { get; set; }
    public bool? EnableSessionWarmup { get; set; }
    public int? WarmupTimeoutMs { get; set; }

    public int? SessionTtlSeconds { get; set; }
    public int? MaxSessionsPerDomain { get; set; }

    public int? RateLimitMinDelayMs { get; set; }
    public int? RateLimitMaxDelayMs { get; set; }
    public int? RateLimitMaxConcurrentPerDomain { get; set; }

    public int? CircuitBreakerOpenSeconds { get; set; }
    public int? CircuitBreakerBotDetectionOpenSeconds { get; set; }
    public int? CircuitBreakerGeoBlockOpenSeconds { get; set; }
    public int? CircuitBreakerCloudflareOpenSeconds { get; set; }
    public int? CircuitBreakerRateLimitOpenSeconds { get; set; }

    public int? StrategyLearnerTtlSeconds { get; set; }

    public int? FetchTimeoutBaseMs { get; set; }
    public int? FetchTimeoutCapMs { get; set; }
    public int? FetchHttpBufferMs { get; set; }
    public int? DirectHttpConnectTimeoutMs { get; set; }
    public int? FlareSolverrCreateSessionTimeoutMs { get; set; }
    public int? FlareSolverrDestroySessionTimeoutMs { get; set; }
    public int? FlareSolverrListSessionsTimeoutMs { get; set; }
    public int? FlareSolverrHealthCheckTimeoutMs { get; set; }

    public int? SessionCleanupIntervalSeconds { get; set; }

    public int? CircuitBreakerGenericFailureThreshold { get; set; }
    public int? CircuitBreakerCloudflareFailureThreshold { get; set; }
    public int? CircuitBreakerBotDetectionFailureThreshold { get; set; }
    public int? CircuitBreakerGeoBlockFailureThreshold { get; set; }
    public int? CircuitBreakerRateLimitFailureThreshold { get; set; }

    public string? DomainTimeoutMultipliersJson { get; set; }
    public string? ProtectedDomainsJson { get; set; }
    public string? DomainProxyRequirementsJson { get; set; }

    public string? CurrentChromeUaWindows { get; set; }
    public string? CurrentChromeUaMac { get; set; }
    public string? CurrentFirefoxUaWindows { get; set; }
}

/// <summary>
/// Read-only view of a persisted DomainStrategyCache entry. Exposed so the
/// admin UI can show what the learner has decided for each domain.
/// </summary>
public class DomainStrategyCacheDto
{
    public string Domain { get; set; } = string.Empty;
    public bool? NeedsFlareSolverr { get; set; }
    public bool? UseProxy { get; set; }
    public int? LastProxyId { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public DateTime LastSuccessAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Upsert payload written by the Python scraper service whenever the
/// in-memory strategy learner decides a new outcome for a domain. Used
/// to persist learnings across cold starts.
/// </summary>
public class UpsertDomainStrategyCacheRequest
{
    public string Domain { get; set; } = string.Empty;
    public bool? NeedsFlareSolverr { get; set; }
    public bool? UseProxy { get; set; }
    public int? LastProxyId { get; set; }
    public bool Success { get; set; }
}

/// <summary>
/// Admin-driven per-domain policy override. Sent from the Anti-Bot admin
/// UI when an operator wants to force a fetch strategy or pin a specific
/// proxy provider for a single domain — bypassing the strategy learner's
/// own decision. Counters (SuccessCount / FailureCount) are NOT touched.
/// </summary>
public class SetDomainPolicyRequest
{
    /// <summary>
    /// Normalized domain (e.g. "boats.com"). The controller binds this from
    /// the route, but it is also accepted in the body for non-route callers.
    /// </summary>
    public string Domain { get; set; } = string.Empty;

    /// <summary>
    /// Fetch strategy override. One of: "auto", "playwright", "flaresolverr",
    /// "direct". "auto" clears the persisted strategy and re-enables the
    /// learner for this domain.
    /// </summary>
    public string FetchStrategy { get; set; } = "auto";

    /// <summary>
    /// Proxy pool / provider id to pin for this domain. Null means clear the
    /// pin and let the system pick.
    /// </summary>
    public int? ProxyPoolId { get; set; }
}
