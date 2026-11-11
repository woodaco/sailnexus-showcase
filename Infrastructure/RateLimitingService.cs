using StackExchange.Redis;
using System.Collections.Concurrent;
using System.Text.Json;

namespace SailNexus.Infrastructure;

public class RateLimitingService : IRateLimitingService, IDisposable
{
    private readonly IDatabase _database;
    private readonly ILogger<RateLimitingService> _logger;
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly IConfiguration _configuration;
    private readonly string _keyPrefix;

    // In-memory cache for rate limit rules
    private readonly ConcurrentDictionary<string, RateLimitRule> _rules = new();
    private readonly Timer _statisticsTimer;
    private readonly ConcurrentDictionary<string, RateLimitStatistics> _statistics = new();

    public RateLimitingService(
        IConnectionMultiplexer redis,
        ILogger<RateLimitingService> logger,
        IStructuredLoggingService structuredLogging,
        IConfiguration configuration)
    {
        _database = redis.GetDatabase();
        _logger = logger;
        _structuredLogging = structuredLogging;
        _configuration = configuration;
        _keyPrefix = configuration.GetValue<string>("RateLimiting:KeyPrefix", "rl:");

        InitializeDefaultRules();

        _statisticsTimer = new Timer(CollectStatistics, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    public async Task<RateLimitResult> CheckRateLimitAsync(string key, RateLimitRule rule, CancellationToken cancellationToken = default)
    {
        try
        {
            var correlationId = _structuredLogging.GetCurrentCorrelationId();
            var redisKey = GetRedisKey(key, rule.Name);

            var result = rule.Type switch
            {
                RateLimitType.FixedWindow => await CheckFixedWindowAsync(redisKey, rule),
                RateLimitType.SlidingWindow => await CheckSlidingWindowAsync(redisKey, rule),
                RateLimitType.TokenBucket => await CheckTokenBucketAsync(redisKey, rule),
                RateLimitType.SlidingLog => await CheckSlidingLogAsync(redisKey, rule),
                _ => throw new ArgumentOutOfRangeException(nameof(rule.Type))
            };

            // Log rate limit check
            if (!result.IsAllowed)
            {
                _structuredLogging.LogBusinessOperation("RateLimitExceeded", "RateLimitingService",
                    LogLevel.Warning, $"Rate limit exceeded for key {key} with rule {rule.Name}",
                    correlationId: correlationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking rate limit for key {Key} with rule {Rule}", key, rule.Name);

            // Fail open - allow request if rate limiting service fails
            return new RateLimitResult
            {
                IsAllowed = true,
                Limit = rule.Limit,
                Remaining = rule.Limit,
                ResetTime = DateTime.UtcNow.Add(rule.Window),
                RuleName = rule.Name,
                Action = RateLimitAction.Log,
                Reason = "Rate limiting service unavailable"
            };
        }
    }

    public async Task<RateLimitResult> CheckUserRateLimitAsync(string userId, string endpoint, CancellationToken cancellationToken = default)
    {
        var rule = GetRuleForEndpoint(endpoint, RateLimitScope.User);
        if (rule == null || !rule.Enabled)
        {
            return new RateLimitResult { IsAllowed = true, Limit = int.MaxValue, Remaining = int.MaxValue };
        }

        // Check if user is exempt
        if (rule.ExemptUserIds.Contains(userId))
        {
            return new RateLimitResult { IsAllowed = true, Limit = int.MaxValue, Remaining = int.MaxValue };
        }

        var key = $"user:{userId}:{endpoint}";
        return await CheckRateLimitAsync(key, rule, cancellationToken);
    }

    public async Task<RateLimitResult> CheckIpRateLimitAsync(string ipAddress, string endpoint, CancellationToken cancellationToken = default)
    {
        var rule = GetRuleForEndpoint(endpoint, RateLimitScope.IpAddress);
        if (rule == null || !rule.Enabled)
        {
            return new RateLimitResult { IsAllowed = true, Limit = int.MaxValue, Remaining = int.MaxValue };
        }

        // Check if IP is exempt
        if (rule.ExemptIpAddresses.Contains(ipAddress))
        {
            return new RateLimitResult { IsAllowed = true, Limit = int.MaxValue, Remaining = int.MaxValue };
        }

        var key = $"ip:{ipAddress}:{endpoint}";
        return await CheckRateLimitAsync(key, rule, cancellationToken);
    }

    public async Task<RateLimitResult> CheckApiKeyRateLimitAsync(string apiKey, string endpoint, CancellationToken cancellationToken = default)
    {
        var rule = GetRuleForEndpoint(endpoint, RateLimitScope.ApiKey);
        if (rule == null || !rule.Enabled)
        {
            return new RateLimitResult { IsAllowed = true, Limit = int.MaxValue, Remaining = int.MaxValue };
        }

        var key = $"apikey:{apiKey}:{endpoint}";
        return await CheckRateLimitAsync(key, rule, cancellationToken);
    }

    public async Task<RateLimitResult> CheckGlobalRateLimitAsync(string endpoint, CancellationToken cancellationToken = default)
    {
        var rule = GetRuleForEndpoint(endpoint, RateLimitScope.Global);
        if (rule == null || !rule.Enabled)
        {
            return new RateLimitResult { IsAllowed = true, Limit = int.MaxValue, Remaining = int.MaxValue };
        }

        var key = $"global:{endpoint}";
        return await CheckRateLimitAsync(key, rule, cancellationToken);
    }

    public async Task RecordRequestAsync(string key, RateLimitRule rule, CancellationToken cancellationToken = default)
    {
        try
        {
            var redisKey = GetRedisKey(key, rule.Name);
            await RecordRequestInternalAsync(redisKey, rule);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recording request for key {Key} with rule {Rule}", key, rule.Name);
        }
    }

    public async Task<RateLimitStatus> GetRateLimitStatusAsync(string key, RateLimitRule rule, CancellationToken cancellationToken = default)
    {
        try
        {
            var redisKey = GetRedisKey(key, rule.Name);

            return rule.Type switch
            {
                RateLimitType.FixedWindow => await GetFixedWindowStatusAsync(redisKey, rule),
                RateLimitType.SlidingWindow => await GetSlidingWindowStatusAsync(redisKey, rule),
                RateLimitType.TokenBucket => await GetTokenBucketStatusAsync(redisKey, rule),
                RateLimitType.SlidingLog => await GetSlidingLogStatusAsync(redisKey, rule),
                _ => throw new ArgumentOutOfRangeException(nameof(rule.Type))
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting rate limit status for key {Key} with rule {Rule}", key, rule.Name);

            return new RateLimitStatus
            {
                Key = key,
                RuleName = rule.Name,
                Limit = rule.Limit,
                Remaining = rule.Limit,
                WindowStart = DateTime.UtcNow,
                WindowEnd = DateTime.UtcNow.Add(rule.Window),
                NextReset = DateTime.UtcNow.Add(rule.Window)
            };
        }
    }

    public async Task ResetRateLimitAsync(string key, RateLimitRule rule, CancellationToken cancellationToken = default)
    {
        try
        {
            var redisKey = GetRedisKey(key, rule.Name);
            await _database.KeyDeleteAsync(redisKey);

            _structuredLogging.LogBusinessOperation("RateLimitReset", "RateLimitingService",
                LogLevel.Information, $"Rate limit reset for key {key} with rule {rule.Name}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting rate limit for key {Key} with rule {Rule}", key, rule.Name);
        }
    }

    public async Task<RateLimitStatistics> GetStatisticsAsync(TimeSpan period, CancellationToken cancellationToken = default)
    {
        var endTime = DateTime.UtcNow;
        var startTime = endTime - period;

        var statistics = new RateLimitStatistics
        {
            Period = period,
            GeneratedAt = endTime
        };

        try
        {
            // Get statistics from Redis
            var statsKey = $"{_keyPrefix}stats:{startTime:yyyyMMddHHmm}-{endTime:yyyyMMddHHmm}";
            var statsJson = await _database.StringGetAsync(statsKey);

            if (statsJson.HasValue)
            {
                var cachedStats = JsonSerializer.Deserialize<RateLimitStatistics>(statsJson!);
                if (cachedStats != null)
                {
                    return cachedStats;
                }
            }

            // Calculate statistics from recent data
            statistics = await CalculateStatisticsAsync(startTime, endTime);

            // Cache the statistics
            await _database.StringSetAsync(statsKey, JsonSerializer.Serialize(statistics), TimeSpan.FromHours(1));

            return statistics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting rate limit statistics");
            return statistics;
        }
    }

    public async Task ConfigureRuleAsync(string name, RateLimitRule rule, CancellationToken cancellationToken = default)
    {
        try
        {
            rule.Name = name;
            _rules[name] = rule;

            // Persist rule to Redis
            var ruleKey = $"{_keyPrefix}rule:{name}";
            await _database.StringSetAsync(ruleKey, JsonSerializer.Serialize(rule));

            _structuredLogging.LogBusinessOperation("RuleConfigured", "RateLimitingService",
                LogLevel.Information, $"Rate limit rule configured: {name}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error configuring rate limit rule {Name}", name);
        }
    }

    private async Task<RateLimitResult> CheckFixedWindowAsync(string key, RateLimitRule rule)
    {
        var window = GetCurrentFixedWindow(rule.Window);
        var windowKey = $"{key}:{window}";

        var current = await _database.StringGetAsync(windowKey);
        var count = current.HasValue ? (int)current : 0;

        var isAllowed = count < rule.Limit;
        var remaining = Math.Max(0, rule.Limit - count);

        return new RateLimitResult
        {
            IsAllowed = isAllowed,
            Limit = rule.Limit,
            Remaining = remaining,
            ResetTime = GetNextFixedWindow(rule.Window),
            RuleName = rule.Name,
            Action = rule.Action,
            Reason = isAllowed ? "Allowed" : "Rate limit exceeded"
        };
    }

    private async Task<RateLimitResult> CheckSlidingWindowAsync(string key, RateLimitRule rule)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var windowStart = now - (long)rule.Window.TotalMilliseconds;

        // Remove old entries
        await _database.SortedSetRemoveRangeByScoreAsync(key, 0, windowStart);

        // Count current entries
        var count = await _database.SortedSetLengthAsync(key);

        var isAllowed = count < rule.Limit;
        var remaining = Math.Max(0, rule.Limit - (int)count);

        return new RateLimitResult
        {
            IsAllowed = isAllowed,
            Limit = rule.Limit,
            Remaining = remaining,
            ResetTime = DateTime.UtcNow.Add(rule.Window),
            RuleName = rule.Name,
            Action = rule.Action,
            Reason = isAllowed ? "Allowed" : "Rate limit exceeded"
        };
    }

    private async Task<RateLimitResult> CheckTokenBucketAsync(string key, RateLimitRule rule)
    {
        var script = @"
                local key = KEYS[1]
                local capacity = tonumber(ARGV[1])
                local tokens = tonumber(ARGV[2])
                local interval = tonumber(ARGV[3])
                local now = tonumber(ARGV[4])
                
                local bucket = redis.call('HMGET', key, 'tokens', 'last_refill')
                local current_tokens = tonumber(bucket[1]) or capacity
                local last_refill = tonumber(bucket[2]) or now
                
                local elapsed = now - last_refill
                local tokens_to_add = math.floor(elapsed / interval * tokens)
                current_tokens = math.min(capacity, current_tokens + tokens_to_add)
                
                local allowed = current_tokens >= 1
                if allowed then
                    current_tokens = current_tokens - 1
                end
                
                redis.call('HMSET', key, 'tokens', current_tokens, 'last_refill', now)
                redis.call('EXPIRE', key, interval * 2)
                
                return {allowed and 1 or 0, current_tokens}
            ";

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var result = await _database.ScriptEvaluateAsync(script, new RedisKey[] { key },
            new RedisValue[] { rule.Limit, rule.Limit, (int)rule.Window.TotalSeconds, now });

        var resultArray = (RedisValue[]?)result ?? Array.Empty<RedisValue>();
        var isAllowed = resultArray.Length > 0 && resultArray[0] == 1;
        var remaining = (int)resultArray[1];

        return new RateLimitResult
        {
            IsAllowed = isAllowed,
            Limit = rule.Limit,
            Remaining = remaining,
            ResetTime = DateTime.UtcNow.Add(rule.Window),
            RuleName = rule.Name,
            Action = rule.Action,
            Reason = isAllowed ? "Allowed" : "Rate limit exceeded"
        };
    }

    private async Task<RateLimitResult> CheckSlidingLogAsync(string key, RateLimitRule rule)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var windowStart = now - (long)rule.Window.TotalMilliseconds;

        // Remove old entries
        await _database.SortedSetRemoveRangeByScoreAsync(key, 0, windowStart);

        // Count current entries
        var count = await _database.SortedSetLengthAsync(key);

        var isAllowed = count < rule.Limit;
        var remaining = Math.Max(0, rule.Limit - (int)count);

        return new RateLimitResult
        {
            IsAllowed = isAllowed,
            Limit = rule.Limit,
            Remaining = remaining,
            ResetTime = DateTime.UtcNow.Add(rule.Window),
            RuleName = rule.Name,
            Action = rule.Action,
            Reason = isAllowed ? "Allowed" : "Rate limit exceeded"
        };
    }

    private async Task RecordRequestInternalAsync(string key, RateLimitRule rule)
    {
        switch (rule.Type)
        {
            case RateLimitType.FixedWindow:
                await RecordFixedWindowRequest(key, rule);
                break;
            case RateLimitType.SlidingWindow:
            case RateLimitType.SlidingLog:
                await RecordSlidingWindowRequest(key, rule);
                break;
            case RateLimitType.TokenBucket:
                // Token bucket is handled in the check method
                break;
        }
    }

    private async Task RecordFixedWindowRequest(string key, RateLimitRule rule)
    {
        var window = GetCurrentFixedWindow(rule.Window);
        var windowKey = $"{key}:{window}";

        await _database.StringIncrementAsync(windowKey);
        await _database.KeyExpireAsync(windowKey, rule.Window);
    }

    private async Task RecordSlidingWindowRequest(string key, RateLimitRule rule)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var uniqueId = Guid.NewGuid().ToString("N");

        await _database.SortedSetAddAsync(key, uniqueId, now);
        await _database.KeyExpireAsync(key, rule.Window);
    }

    private RateLimitRule? GetRuleForEndpoint(string endpoint, RateLimitScope scope)
    {
        return _rules.Values
            .Where(r => r.Scope == scope && r.Enabled)
            .Where(r => r.Endpoints.Length == 0 || r.Endpoints.Contains(endpoint))
            .OrderByDescending(r => r.Priority)
            .FirstOrDefault();
    }

    private void InitializeDefaultRules()
    {
        // Default API rate limiting rules
        var defaultRules = new[]
        {
            new RateLimitRule
            {
                Name = "default_user",
                Limit = _configuration.GetValue<int>("RateLimiting:DefaultUserLimit", 100),
                Window = TimeSpan.FromMinutes(_configuration.GetValue<int>("RateLimiting:DefaultUserWindowMinutes", 1)),
                Type = RateLimitType.SlidingWindow,
                Scope = RateLimitScope.User,
                Priority = 1
            },
            new RateLimitRule
            {
                Name = "default_ip",
                Limit = _configuration.GetValue<int>("RateLimiting:DefaultIpLimit", 200),
                Window = TimeSpan.FromMinutes(_configuration.GetValue<int>("RateLimiting:DefaultIpWindowMinutes", 1)),
                Type = RateLimitType.SlidingWindow,
                Scope = RateLimitScope.IpAddress,
                Priority = 2
            },
            new RateLimitRule
            {
                Name = "scraper_operations",
                Limit = _configuration.GetValue<int>("RateLimiting:ScraperOperationsLimit", 10),
                Window = TimeSpan.FromMinutes(_configuration.GetValue<int>("RateLimiting:ScraperOperationsWindowMinutes", 1)),
                Type = RateLimitType.TokenBucket,
                Scope = RateLimitScope.User,
                Endpoints = new[] { "/api/scrapers/run", "/api/scrapers/run-all", "/api/scraper-data" },
                Priority = 10
            }
        };

        foreach (var rule in defaultRules)
        {
            _rules[rule.Name] = rule;
        }
    }

    private string GetRedisKey(string key, string ruleName)
    {
        return $"{_keyPrefix}{ruleName}:{key}";
    }

    private long GetCurrentFixedWindow(TimeSpan window)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var windowSize = (long)window.TotalSeconds;
        return now / windowSize * windowSize;
    }

    private DateTime GetNextFixedWindow(TimeSpan window)
    {
        var current = GetCurrentFixedWindow(window);
        return DateTimeOffset.FromUnixTimeSeconds(current + (long)window.TotalSeconds).DateTime;
    }

    private Task<RateLimitStatistics> CalculateStatisticsAsync(DateTime startTime, DateTime endTime)
    {
        // This is a simplified implementation
        // In a real-world scenario, you'd collect this data from logs or metrics
        return Task.FromResult(new RateLimitStatistics
        {
            Period = endTime - startTime,
            TotalRequests = 0,
            AllowedRequests = 0,
            BlockedRequests = 0,
            ThrottledRequests = 0
        });
    }

    private async Task<RateLimitStatus> GetFixedWindowStatusAsync(string key, RateLimitRule rule)
    {
        var window = GetCurrentFixedWindow(rule.Window);
        var windowKey = $"{key}:{window}";

        var current = await _database.StringGetAsync(windowKey);
        var count = current.HasValue ? (int)current : 0;

        return new RateLimitStatus
        {
            Key = key,
            RuleName = rule.Name,
            CurrentCount = count,
            Limit = rule.Limit,
            Remaining = Math.Max(0, rule.Limit - count),
            WindowStart = DateTimeOffset.FromUnixTimeSeconds(window).DateTime,
            WindowEnd = DateTimeOffset.FromUnixTimeSeconds(window + (long)rule.Window.TotalSeconds).DateTime,
            NextReset = GetNextFixedWindow(rule.Window),
            IsBlocked = count >= rule.Limit
        };
    }

    private async Task<RateLimitStatus> GetSlidingWindowStatusAsync(string key, RateLimitRule rule)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var windowStart = now - (long)rule.Window.TotalMilliseconds;

        var count = await _database.SortedSetLengthAsync(key);

        return new RateLimitStatus
        {
            Key = key,
            RuleName = rule.Name,
            CurrentCount = (int)count,
            Limit = rule.Limit,
            Remaining = Math.Max(0, rule.Limit - (int)count),
            WindowStart = DateTimeOffset.FromUnixTimeMilliseconds(windowStart).DateTime,
            WindowEnd = DateTime.UtcNow,
            NextReset = DateTime.UtcNow.Add(rule.Window),
            IsBlocked = count >= rule.Limit
        };
    }

    private async Task<RateLimitStatus> GetTokenBucketStatusAsync(string key, RateLimitRule rule)
    {
        var bucket = await _database.HashGetAllAsync(key);
        var tokens = bucket.FirstOrDefault(h => h.Name == "tokens").Value;
        var currentTokens = tokens.HasValue ? (int)tokens : rule.Limit;

        return new RateLimitStatus
        {
            Key = key,
            RuleName = rule.Name,
            CurrentCount = rule.Limit - currentTokens,
            Limit = rule.Limit,
            Remaining = currentTokens,
            WindowStart = DateTime.UtcNow,
            WindowEnd = DateTime.UtcNow.Add(rule.Window),
            NextReset = DateTime.UtcNow.Add(rule.Window),
            IsBlocked = currentTokens < 1
        };
    }

    private async Task<RateLimitStatus> GetSlidingLogStatusAsync(string key, RateLimitRule rule)
    {
        return await GetSlidingWindowStatusAsync(key, rule);
    }

    private void CollectStatistics(object? state)
    {
        try
        {
            // Collect and aggregate statistics
            _logger.LogDebug("Collecting rate limiting statistics");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error collecting rate limiting statistics");
        }
    }

    public void Dispose()
    {
        _statisticsTimer?.Dispose();
    }
}
