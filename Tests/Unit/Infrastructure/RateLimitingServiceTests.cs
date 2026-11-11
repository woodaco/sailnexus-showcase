using Moq;
using SailNexus.Infrastructure;
using StackExchange.Redis;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for RateLimitingService
/// Note: These tests mock the Redis backend to test the service logic
/// </summary>
public class RateLimitingServiceTests
{
    private readonly Mock<IConnectionMultiplexer> _mockRedis;
    private readonly Mock<IDatabase> _mockDatabase;
    private readonly Mock<ILogger<RateLimitingService>> _mockLogger;
    private readonly Mock<IStructuredLoggingService> _mockStructuredLogging;
    private readonly IConfiguration _configuration;

    public RateLimitingServiceTests()
    {
        _mockRedis = new Mock<IConnectionMultiplexer>();
        _mockDatabase = new Mock<IDatabase>();
        _mockLogger = new Mock<ILogger<RateLimitingService>>();
        _mockStructuredLogging = new Mock<IStructuredLoggingService>();
        _configuration = CreateConfiguration();

        _mockRedis.Setup(r => r.GetDatabase(It.IsAny<int>(), It.IsAny<object>()))
            .Returns(_mockDatabase.Object);
    }

    private static IConfiguration CreateConfiguration()
    {
        // Use real configuration with in-memory values - GetValue<T> extension requires this
        var configValues = new Dictionary<string, string?>
        {
            ["RateLimiting:KeyPrefix"] = "rl:",
            ["RateLimiting:DefaultUserLimit"] = "100",
            ["RateLimiting:DefaultUserWindowMinutes"] = "1",
            ["RateLimiting:DefaultIpLimit"] = "200",
            ["RateLimiting:DefaultIpWindowMinutes"] = "1",
            ["RateLimiting:ScraperOperationsLimit"] = "10",
            ["RateLimiting:ScraperOperationsWindowMinutes"] = "1"
        };

        return new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();
    }

    private RateLimitingService CreateService()
    {
        return new RateLimitingService(
            _mockRedis.Object,
            _mockLogger.Object,
            _mockStructuredLogging.Object,
            _configuration);
    }

    #region CheckRateLimitAsync Tests

    [Fact]
    public async Task CheckRateLimitAsync_FixedWindow_WhenUnderLimit_ShouldAllowRequest()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync((RedisValue)50);

        var result = await service.CheckRateLimitAsync("test-key", rule);

        Assert.True(result.IsAllowed, $"Fixed-window request at 50/100 should be allowed; reason='{result.Reason}'");
        Assert.Equal(100, result.Limit);
        Assert.Equal(50, result.Remaining);
    }

    [Fact]
    public async Task CheckRateLimitAsync_FixedWindow_WhenAtLimit_ShouldBlockRequest()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync((RedisValue)100);

        var result = await service.CheckRateLimitAsync("test-key", rule);

        Assert.False(result.IsAllowed, $"Fixed-window request at 100/100 should be blocked; reason='{result.Reason}', remaining={result.Remaining}");
        Assert.Equal(0, result.Remaining);
    }

    [Fact]
    public async Task CheckRateLimitAsync_SlidingWindow_WhenUnderLimit_ShouldAllowRequest()
    {
        var service = CreateService();
        var rule = CreateSlidingWindowRule(100);

        _mockDatabase.Setup(d => d.SortedSetRemoveRangeByScoreAsync(
            It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(0);

        _mockDatabase.Setup(d => d.SortedSetLengthAsync(It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(50);

        var result = await service.CheckRateLimitAsync("test-key", rule);

        Assert.True(result.IsAllowed, $"Sliding-window request with set length 50/100 should be allowed; reason='{result.Reason}'");
        Assert.Equal(50, result.Remaining);
    }

    [Fact]
    public async Task CheckRateLimitAsync_SlidingWindow_WhenAtLimit_ShouldBlockRequest()
    {
        var service = CreateService();
        var rule = CreateSlidingWindowRule(100);

        _mockDatabase.Setup(d => d.SortedSetRemoveRangeByScoreAsync(
            It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(0);

        _mockDatabase.Setup(d => d.SortedSetLengthAsync(It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(100);

        var result = await service.CheckRateLimitAsync("test-key", rule);

        Assert.False(result.IsAllowed, $"Sliding-window at set-length 100/100 should be blocked; reason='{result.Reason}', remaining={result.Remaining}");
        Assert.Equal(0, result.Remaining);
    }

    [Fact]
    public async Task CheckRateLimitAsync_TokenBucket_WhenTokensAvailable_ShouldAllowRequest()
    {
        var service = CreateService();
        var rule = CreateTokenBucketRule(100);

        _mockDatabase.Setup(d => d.ScriptEvaluateAsync(
            It.IsAny<string>(), It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(RedisResult.Create(new RedisValue[] { 1, 99 }));

        var result = await service.CheckRateLimitAsync("test-key", rule);

        Assert.True(result.IsAllowed, $"Token bucket script returning [allowed=1, remaining=99] should allow the request; reason='{result.Reason}'");
        Assert.Equal(99, result.Remaining);
    }

    [Fact]
    public async Task CheckRateLimitAsync_TokenBucket_WhenNoTokens_ShouldBlockRequest()
    {
        var service = CreateService();
        var rule = CreateTokenBucketRule(100);

        _mockDatabase.Setup(d => d.ScriptEvaluateAsync(
            It.IsAny<string>(), It.IsAny<RedisKey[]>(), It.IsAny<RedisValue[]>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(RedisResult.Create(new RedisValue[] { 0, 0 }));

        var result = await service.CheckRateLimitAsync("test-key", rule);

        Assert.False(result.IsAllowed, $"Token bucket script returning [allowed=0, remaining=0] should block the request; reason='{result.Reason}'");
        Assert.Equal(0, result.Remaining);
    }

    [Fact]
    public async Task CheckRateLimitAsync_WhenRedisThrows_ShouldFailOpen()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Connection failed"));

        var result = await service.CheckRateLimitAsync("test-key", rule);

        // Assert - Should fail open (allow request) when Redis is unreachable
        Assert.True(result.IsAllowed, $"Service must fail open when Redis throws RedisConnectionException; got IsAllowed=false, reason='{result.Reason}'");
        Assert.Equal(100, result.Limit);
        Assert.Contains("unavailable", result.Reason.ToLower());
    }

    [Fact]
    public async Task CheckRateLimitAsync_ShouldLogWhenLimitExceeded()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync((RedisValue)100);

        _mockStructuredLogging.Setup(s => s.GetCurrentCorrelationId()).Returns("test-correlation");

        await service.CheckRateLimitAsync("test-key", rule);

        _mockStructuredLogging.Verify(
            s => s.LogBusinessOperation(
                "RateLimitExceeded",
                "RateLimitingService",
                LogLevel.Warning,
                It.IsAny<string>(),
                null,
                It.IsAny<string?>()),
            Times.Once);
    }

    #endregion

    #region CheckUserRateLimitAsync Tests

    [Fact]
    public async Task CheckUserRateLimitAsync_ShouldCheckWithUserKey()
    {
        var service = CreateService();

        _mockDatabase.Setup(d => d.SortedSetRemoveRangeByScoreAsync(
            It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(0);

        _mockDatabase.Setup(d => d.SortedSetLengthAsync(It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(10);

        var result = await service.CheckUserRateLimitAsync("user123", "/api/test");

        Assert.True(result.IsAllowed, $"User 'user123' at 10/limit on /api/test should be allowed; reason='{result.Reason}'");
    }

    [Fact]
    public async Task CheckUserRateLimitAsync_WhenUserExempt_ShouldAlwaysAllow()
    {
        var service = CreateService();

        // Configure rule with exempt user - use higher priority than default rules (which use Priority = 1)
        var rule = new RateLimitRule
        {
            Name = "test_rule",
            Limit = 1,
            Window = TimeSpan.FromMinutes(1),
            Type = RateLimitType.SlidingWindow,
            Scope = RateLimitScope.User,
            Enabled = true,
            ExemptUserIds = new[] { "exempt-user" },
            Priority = 100  // Higher than default_user (Priority=1) to ensure this rule is selected
        };

        await service.ConfigureRuleAsync("test_rule", rule);

        var result = await service.CheckUserRateLimitAsync("exempt-user", "/api/test");

        Assert.True(result.IsAllowed, $"Exempt user 'exempt-user' configured in ExemptUserIds must always be allowed; reason='{result.Reason}', limit={result.Limit}");
        Assert.Equal(int.MaxValue, result.Limit);
    }

    #endregion

    #region CheckIpRateLimitAsync Tests

    [Fact]
    public async Task CheckIpRateLimitAsync_ShouldCheckWithIpKey()
    {
        var service = CreateService();

        _mockDatabase.Setup(d => d.SortedSetRemoveRangeByScoreAsync(
            It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(0);

        _mockDatabase.Setup(d => d.SortedSetLengthAsync(It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(10);

        var result = await service.CheckIpRateLimitAsync("192.168.10.1", "/api/test");

        Assert.True(result.IsAllowed, $"IP 192.168.10.1 at 10/limit on /api/test should be allowed; reason='{result.Reason}'");
    }

    [Fact]
    public async Task CheckIpRateLimitAsync_WhenIpExempt_ShouldAlwaysAllow()
    {
        var service = CreateService();

        var rule = new RateLimitRule
        {
            Name = "ip_test_rule",
            Limit = 1,
            Window = TimeSpan.FromMinutes(1),
            Type = RateLimitType.SlidingWindow,
            Scope = RateLimitScope.IpAddress,
            Enabled = true,
            ExemptIpAddresses = new[] { "10.0.0.1" }
        };

        await service.ConfigureRuleAsync("ip_test_rule", rule);

        var result = await service.CheckIpRateLimitAsync("10.0.0.1", "/api/test");

        Assert.True(result.IsAllowed, $"Exempt IP 10.0.0.1 configured in ExemptIpAddresses must always be allowed; reason='{result.Reason}', limit={result.Limit}");
    }

    #endregion

    #region CheckApiKeyRateLimitAsync Tests

    [Fact]
    public async Task CheckApiKeyRateLimitAsync_ShouldCheckWithApiKeyKey()
    {
        var service = CreateService();

        _mockDatabase.Setup(d => d.SortedSetRemoveRangeByScoreAsync(
            It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(0);

        _mockDatabase.Setup(d => d.SortedSetLengthAsync(It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(5);

        var result = await service.CheckApiKeyRateLimitAsync("api-key-123", "/api/test");

        Assert.True(result.IsAllowed, $"API key 'api-key-123' at 5/limit on /api/test should be allowed; reason='{result.Reason}'");
    }

    #endregion

    #region CheckGlobalRateLimitAsync Tests

    [Fact]
    public async Task CheckGlobalRateLimitAsync_ShouldCheckGlobalLimit()
    {
        var service = CreateService();

        _mockDatabase.Setup(d => d.SortedSetRemoveRangeByScoreAsync(
            It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(0);

        _mockDatabase.Setup(d => d.SortedSetLengthAsync(It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(500);

        var result = await service.CheckGlobalRateLimitAsync("/api/test");

        Assert.True(result.IsAllowed, $"Global limit at set-length 500 on /api/test should be allowed; reason='{result.Reason}', limit={result.Limit}");
    }

    #endregion

    #region RecordRequestAsync Tests

    [Fact]
    public async Task RecordRequestAsync_FixedWindow_ShouldIncrementCounter()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.StringIncrementAsync(It.IsAny<RedisKey>(), It.IsAny<long>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(1);
        _mockDatabase.Setup(d => d.KeyExpireAsync(It.IsAny<RedisKey>(), It.IsAny<TimeSpan>(), It.IsAny<ExpireWhen>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        await service.RecordRequestAsync("test-key", rule);

        _mockDatabase.Verify(
            d => d.StringIncrementAsync(It.IsAny<RedisKey>(), It.IsAny<long>(), It.IsAny<CommandFlags>()),
            Times.Once);
    }

    [Fact]
    public async Task RecordRequestAsync_SlidingWindow_ShouldAddToSortedSet()
    {
        var service = CreateService();
        var rule = CreateSlidingWindowRule(100);

        // The actual Redis API uses SortedSetWhen instead of When for SortedSetAddAsync
        _mockDatabase.Setup(d => d.SortedSetAddAsync(
            It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<double>(), It.IsAny<SortedSetWhen>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);
        _mockDatabase.Setup(d => d.KeyExpireAsync(It.IsAny<RedisKey>(), It.IsAny<TimeSpan>(), It.IsAny<ExpireWhen>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        await service.RecordRequestAsync("test-key", rule);

        _mockDatabase.Verify(
            d => d.SortedSetAddAsync(
                It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<double>(), It.IsAny<SortedSetWhen>(), It.IsAny<CommandFlags>()),
            Times.Once);
    }

    [Fact]
    public async Task RecordRequestAsync_WhenRedisThrows_ShouldNotRethrow()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.StringIncrementAsync(It.IsAny<RedisKey>(), It.IsAny<long>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Connection failed"));

        // Act & Assert - Should not throw
        await service.RecordRequestAsync("test-key", rule);
    }

    #endregion

    #region GetRateLimitStatusAsync Tests

    [Fact]
    public async Task GetRateLimitStatusAsync_FixedWindow_ShouldReturnStatus()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync((RedisValue)50);

        var status = await service.GetRateLimitStatusAsync("test-key", rule);

        // The Key in status includes the Redis key prefix (rl:rulename:key)
        Assert.Contains("test-key", status.Key);
        Assert.Equal(100, status.Limit);
        Assert.Equal(50, status.Remaining);
        Assert.Equal(50, status.CurrentCount);
    }

    [Fact]
    public async Task GetRateLimitStatusAsync_SlidingWindow_ShouldReturnStatus()
    {
        var service = CreateService();
        var rule = CreateSlidingWindowRule(100);

        _mockDatabase.Setup(d => d.SortedSetLengthAsync(It.IsAny<RedisKey>(), It.IsAny<double>(), It.IsAny<double>(), It.IsAny<Exclude>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(30);

        var status = await service.GetRateLimitStatusAsync("test-key", rule);

        // The Key in status includes the Redis key prefix (rl:rulename:key)
        Assert.Contains("test-key", status.Key);
        Assert.Equal(100, status.Limit);
        Assert.Equal(70, status.Remaining);
    }

    [Fact]
    public async Task GetRateLimitStatusAsync_TokenBucket_ShouldReturnStatus()
    {
        var service = CreateService();
        var rule = CreateTokenBucketRule(100);

        _mockDatabase.Setup(d => d.HashGetAllAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(new HashEntry[] { new HashEntry("tokens", 75) });

        var status = await service.GetRateLimitStatusAsync("test-key", rule);

        Assert.Equal(75, status.Remaining);
    }

    [Fact]
    public async Task GetRateLimitStatusAsync_WhenRedisThrows_ShouldReturnDefaultStatus()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ThrowsAsync(new Exception("Redis error"));

        var status = await service.GetRateLimitStatusAsync("test-key", rule);

        Assert.Equal(100, status.Limit);
        Assert.Equal(100, status.Remaining);
    }

    #endregion

    #region ResetRateLimitAsync Tests

    [Fact]
    public async Task ResetRateLimitAsync_ShouldDeleteKey()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.KeyDeleteAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        await service.ResetRateLimitAsync("test-key", rule);

        _mockDatabase.Verify(
            d => d.KeyDeleteAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()),
            Times.Once);
    }

    [Fact]
    public async Task ResetRateLimitAsync_ShouldLogOperation()
    {
        var service = CreateService();
        var rule = CreateFixedWindowRule(100);

        _mockDatabase.Setup(d => d.KeyDeleteAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        await service.ResetRateLimitAsync("test-key", rule);

        _mockStructuredLogging.Verify(
            s => s.LogBusinessOperation(
                "RateLimitReset",
                "RateLimitingService",
                LogLevel.Information,
                It.IsAny<string>(),
                null,
                null),
            Times.Once);
    }

    #endregion

    #region GetStatisticsAsync Tests

    [Fact]
    public async Task GetStatisticsAsync_ShouldReturnStatistics()
    {
        var service = CreateService();
        var period = TimeSpan.FromHours(1);

        _mockDatabase.Setup(d => d.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(RedisValue.Null);

        var stats = await service.GetStatisticsAsync(period);

        Assert.NotNull(stats);
        Assert.Equal(period, stats.Period);
        Assert.True(stats.TotalRequests >= 0, $"TotalRequests should be non-negative; got {stats.TotalRequests}");
        Assert.True(stats.BlockedRequests >= 0, $"BlockedRequests should be non-negative; got {stats.BlockedRequests}");
    }

    #endregion

    #region ConfigureRuleAsync Tests

    [Fact]
    public async Task ConfigureRuleAsync_ShouldStoreRule()
    {
        var service = CreateService();
        var rule = new RateLimitRule
        {
            Limit = 500,
            Window = TimeSpan.FromMinutes(5),
            Type = RateLimitType.TokenBucket,
            Scope = RateLimitScope.User,
            Enabled = true
        };

        // Setup mock with correct overload signature: (key, value, expiry, keepTtl, when, flags)
        _mockDatabase.Setup(d => d.StringSetAsync(
            It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), It.IsAny<bool>(), It.IsAny<When>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        await service.ConfigureRuleAsync("custom_rule", rule);

        _mockDatabase.Verify(
            d => d.StringSetAsync(
                It.Is<RedisKey>(k => k.ToString().Contains("custom_rule")),
                It.IsAny<RedisValue>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<bool>(),
                It.IsAny<When>(),
                It.IsAny<CommandFlags>()),
            Times.Once);
    }

    [Fact]
    public async Task ConfigureRuleAsync_ShouldLogOperation()
    {
        var service = CreateService();
        var rule = new RateLimitRule
        {
            Limit = 500,
            Window = TimeSpan.FromMinutes(5),
            Type = RateLimitType.SlidingWindow,
            Enabled = true
        };

        // Setup mock with correct overload signature: (key, value, expiry, keepTtl, when, flags)
        _mockDatabase.Setup(d => d.StringSetAsync(
            It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), It.IsAny<bool>(), It.IsAny<When>(), It.IsAny<CommandFlags>()))
            .ReturnsAsync(true);

        await service.ConfigureRuleAsync("logged_rule", rule);

        _mockStructuredLogging.Verify(
            s => s.LogBusinessOperation(
                "RuleConfigured",
                "RateLimitingService",
                LogLevel.Information,
                It.Is<string>(m => m.Contains("logged_rule")),
                null,
                null),
            Times.Once);
    }

    #endregion

    #region Helper Methods

    private static RateLimitRule CreateFixedWindowRule(int limit)
    {
        return new RateLimitRule
        {
            Name = "test_fixed_window",
            Limit = limit,
            Window = TimeSpan.FromMinutes(1),
            Type = RateLimitType.FixedWindow,
            Scope = RateLimitScope.User,
            Enabled = true,
            Action = RateLimitAction.Block
        };
    }

    private static RateLimitRule CreateSlidingWindowRule(int limit)
    {
        return new RateLimitRule
        {
            Name = "test_sliding_window",
            Limit = limit,
            Window = TimeSpan.FromMinutes(1),
            Type = RateLimitType.SlidingWindow,
            Scope = RateLimitScope.User,
            Enabled = true,
            Action = RateLimitAction.Block
        };
    }

    private static RateLimitRule CreateTokenBucketRule(int limit)
    {
        return new RateLimitRule
        {
            Name = "test_token_bucket",
            Limit = limit,
            Window = TimeSpan.FromMinutes(1),
            Type = RateLimitType.TokenBucket,
            Scope = RateLimitScope.User,
            Enabled = true,
            Action = RateLimitAction.Block
        };
    }

    #endregion
}
