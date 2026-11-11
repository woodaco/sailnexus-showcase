namespace SailNexus.Infrastructure;

public interface IRateLimitingService
{
    /// <summary>
    /// Check if request is allowed based on rate limiting rules
    /// </summary>
    Task<RateLimitResult> CheckRateLimitAsync(string key, RateLimitRule rule, CancellationToken cancellationToken = default);

    Task<RateLimitResult> CheckUserRateLimitAsync(string userId, string endpoint, CancellationToken cancellationToken = default);

    Task<RateLimitResult> CheckIpRateLimitAsync(string ipAddress, string endpoint, CancellationToken cancellationToken = default);

    Task<RateLimitResult> CheckApiKeyRateLimitAsync(string apiKey, string endpoint, CancellationToken cancellationToken = default);

    Task<RateLimitResult> CheckGlobalRateLimitAsync(string endpoint, CancellationToken cancellationToken = default);

    Task RecordRequestAsync(string key, RateLimitRule rule, CancellationToken cancellationToken = default);

    Task<RateLimitStatus> GetRateLimitStatusAsync(string key, RateLimitRule rule, CancellationToken cancellationToken = default);

    Task ResetRateLimitAsync(string key, RateLimitRule rule, CancellationToken cancellationToken = default);

    Task<RateLimitStatistics> GetStatisticsAsync(TimeSpan period, CancellationToken cancellationToken = default);

    Task ConfigureRuleAsync(string name, RateLimitRule rule, CancellationToken cancellationToken = default);
}

public class RateLimitRule
{
    public string Name { get; set; } = string.Empty;
    public int Limit { get; set; }
    public TimeSpan Window { get; set; }
    public RateLimitType Type { get; set; } = RateLimitType.SlidingWindow;
    public string[] Endpoints { get; set; } = Array.Empty<string>();
    public RateLimitScope Scope { get; set; } = RateLimitScope.User;
    public bool Enabled { get; set; } = true;
    public int BurstLimit { get; set; } = 0; // 0 means no burst
    public TimeSpan BurstWindow { get; set; } = TimeSpan.FromMinutes(1);
    public string[] ExemptUserIds { get; set; } = Array.Empty<string>();
    public string[] ExemptIpAddresses { get; set; } = Array.Empty<string>();
    public RateLimitAction Action { get; set; } = RateLimitAction.Block;
    public int Priority { get; set; } = 0; // Higher priority rules are checked first
}

public class RateLimitResult
{
    public bool IsAllowed { get; set; }
    public int Limit { get; set; }
    public int Remaining { get; set; }
    public DateTime ResetTime { get; set; }
    public TimeSpan RetryAfter { get; set; }
    public string RuleName { get; set; } = string.Empty;
    public RateLimitAction Action { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class RateLimitStatus
{
    public string Key { get; set; } = string.Empty;
    public string RuleName { get; set; } = string.Empty;
    public int CurrentCount { get; set; }
    public int Limit { get; set; }
    public int Remaining { get; set; }
    public DateTime WindowStart { get; set; }
    public DateTime WindowEnd { get; set; }
    public DateTime NextReset { get; set; }
    public bool IsBlocked { get; set; }
    public TimeSpan? RetryAfter { get; set; }
}

/// <summary>
/// Rate limiting statistics
/// </summary>
public class RateLimitStatistics
{
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public TimeSpan Period { get; set; }
    public long TotalRequests { get; set; }
    public long AllowedRequests { get; set; }
    public long BlockedRequests { get; set; }
    public long ThrottledRequests { get; set; }
    public double BlockRate => TotalRequests > 0 ? (double)BlockedRequests / TotalRequests * 100 : 0;
    public Dictionary<string, long> RequestsByRule { get; set; } = new();
    public Dictionary<string, long> RequestsByEndpoint { get; set; } = new();
    public Dictionary<string, long> RequestsByUser { get; set; } = new();
    public Dictionary<string, long> RequestsByIp { get; set; } = new();
    public List<TopRateLimitedUser> TopBlockedUsers { get; set; } = new();
    public List<TopRateLimitedIp> TopBlockedIps { get; set; } = new();
}

public class TopRateLimitedUser
{
    public string UserId { get; set; } = string.Empty;
    public long BlockedRequests { get; set; }
    public long TotalRequests { get; set; }
    public DateTime LastBlocked { get; set; }
    public string MostBlockedEndpoint { get; set; } = string.Empty;
}

public class TopRateLimitedIp
{
    public string IpAddress { get; set; } = string.Empty;
    public long BlockedRequests { get; set; }
    public long TotalRequests { get; set; }
    public DateTime LastBlocked { get; set; }
    public string MostBlockedEndpoint { get; set; } = string.Empty;
}

/// <summary>
/// Rate limiting type
/// </summary>
public enum RateLimitType
{
    FixedWindow,
    SlidingWindow,
    TokenBucket,
    SlidingLog
}

/// <summary>
/// Rate limiting scope
/// </summary>
public enum RateLimitScope
{
    User,
    IpAddress,
    ApiKey,
    Global,
    Custom
}

/// <summary>
/// Rate limiting action
/// </summary>
public enum RateLimitAction
{
    Block,
    Throttle,
    Log,
    Warn
}
