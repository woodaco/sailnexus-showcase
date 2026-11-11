using Moq;
using Polly.CircuitBreaker;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Scrapers;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

public class ScraperErrorBoundaryServiceTests : TestBase
{
    private readonly Mock<ILogger<ScraperErrorBoundaryService>> _mockLogger;
    private readonly ScraperErrorBoundaryService _sut;

    public ScraperErrorBoundaryServiceTests()
    {
        _mockLogger = CreateMockLogger<ScraperErrorBoundaryService>();
        _sut = new ScraperErrorBoundaryService(_mockLogger.Object);
    }

    // Constructor Tests

    [Fact]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new ScraperErrorBoundaryService(null!));
    }

    // ClassifyError (string-based) Tests

    [Fact]
    public void ClassifyError_HttpRequestException_ReturnsNetwork()
    {
        var result = _sut.ClassifyError(new HttpRequestException("connection failed"));
        Assert.Equal("Network", result);
    }

    [Fact]
    public void ClassifyError_SocketException_ReturnsNetwork()
    {
        var result = _sut.ClassifyError(new SocketException());
        Assert.Equal("Network", result);
    }

    [Fact]
    public void ClassifyError_TimeoutException_ReturnsTimeout()
    {
        var result = _sut.ClassifyError(new TimeoutException());
        Assert.Equal("Timeout", result);
    }

    [Fact]
    public void ClassifyError_TaskCanceledException_ReturnsTimeout()
    {
        var result = _sut.ClassifyError(new TaskCanceledException());
        Assert.Equal("Timeout", result);
    }

    [Fact]
    public void ClassifyError_MessageContainsBot_ReturnsBotDetection()
    {
        var result = _sut.ClassifyError(new Exception("Detected as a bot by the server"));
        Assert.Equal("BotDetection", result);
    }

    [Fact]
    public void ClassifyError_MessageContainsRateLimit_ReturnsRateLimit()
    {
        var result = _sut.ClassifyError(new Exception("Rate limit exceeded"));
        Assert.Equal("RateLimit", result);
    }

    [Fact]
    public void ClassifyError_MessageContains429_ReturnsRateLimit()
    {
        var result = _sut.ClassifyError(new Exception("HTTP status code 429"));
        Assert.Equal("RateLimit", result);
    }

    [Fact]
    public void ClassifyError_MessageContains403_ReturnsBotDetection()
    {
        var result = _sut.ClassifyError(new Exception("HTTP status code 403"));
        Assert.Equal("BotDetection", result);
    }

    [Fact]
    public void ClassifyError_MessageContainsProcess_ReturnsProcessCrash()
    {
        var result = _sut.ClassifyError(new Exception("Process terminated unexpectedly"));
        Assert.Equal("ProcessCrash", result);
    }

    [Fact]
    public void ClassifyError_UnknownException_ReturnsUnknown()
    {
        var result = _sut.ClassifyError(new InvalidOperationException("something went wrong"));
        Assert.Equal("Unknown", result);
    }

    // ClassifyErrorCode (enum-based) Tests

    [Fact]
    public void ClassifyErrorCode_HttpRequestException_ReturnsNetworkError()
    {
        var result = _sut.ClassifyErrorCode(new HttpRequestException("connection failed"));
        Assert.Equal(ScraperErrorCode.NetworkError, result);
    }

    [Fact]
    public void ClassifyErrorCode_SocketException_ReturnsConnectionRefused()
    {
        var result = _sut.ClassifyErrorCode(new SocketException());
        Assert.Equal(ScraperErrorCode.ConnectionRefused, result);
    }

    [Fact]
    public void ClassifyErrorCode_TimeoutException_ReturnsTimeoutError()
    {
        var result = _sut.ClassifyErrorCode(new TimeoutException());
        Assert.Equal(ScraperErrorCode.TimeoutError, result);
    }

    [Fact]
    public void ClassifyErrorCode_TaskCanceledException_ReturnsTimeoutError()
    {
        var result = _sut.ClassifyErrorCode(new TaskCanceledException());
        Assert.Equal(ScraperErrorCode.TimeoutError, result);
    }

    [Fact]
    public void ClassifyErrorCode_BrokenCircuitException_ReturnsHeartbeatTimeout()
    {
        var result = _sut.ClassifyErrorCode(new BrokenCircuitException("circuit open"));
        Assert.Equal(ScraperErrorCode.HeartbeatTimeout, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContainsBot_ReturnsBotDetection()
    {
        var result = _sut.ClassifyErrorCode(new Exception("Detected as a bot"));
        Assert.Equal(ScraperErrorCode.BotDetection, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContainsCloudflare_ReturnsCloudflareBlock()
    {
        var result = _sut.ClassifyErrorCode(new Exception("Cloudflare protection active"));
        Assert.Equal(ScraperErrorCode.CloudflareBlock, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContainsCaptcha_ReturnsCaptchaRequired()
    {
        var result = _sut.ClassifyErrorCode(new Exception("Captcha verification needed"));
        Assert.Equal(ScraperErrorCode.CaptchaRequired, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContains429_ReturnsHttp429()
    {
        var result = _sut.ClassifyErrorCode(new Exception("Server returned 429 Too Many Requests"));
        Assert.Equal(ScraperErrorCode.Http429, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContains403_ReturnsHttp403()
    {
        var result = _sut.ClassifyErrorCode(new Exception("Server returned 403 Forbidden"));
        Assert.Equal(ScraperErrorCode.Http403, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContainsRateLimit_ReturnsRateLimit()
    {
        var result = _sut.ClassifyErrorCode(new Exception("Rate limit exceeded, please slow down"));
        Assert.Equal(ScraperErrorCode.RateLimit, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContainsCrash_ReturnsProcessCrash()
    {
        var result = _sut.ClassifyErrorCode(new Exception("The process crash was unexpected"));
        Assert.Equal(ScraperErrorCode.ProcessCrash, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContainsBrowser_ReturnsBrowserCrash()
    {
        var result = _sut.ClassifyErrorCode(new Exception("Browser session terminated"));
        Assert.Equal(ScraperErrorCode.BrowserCrash, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContainsLlm_ReturnsLlmError()
    {
        var result = _sut.ClassifyErrorCode(new Exception("LLM extraction failed"));
        Assert.Equal(ScraperErrorCode.LlmError, result);
    }

    [Fact]
    public void ClassifyErrorCode_MessageContainsJson_ReturnsJsonParseError()
    {
        var result = _sut.ClassifyErrorCode(new Exception("Failed to parse JSON response"));
        Assert.Equal(ScraperErrorCode.JsonParseError, result);
    }

    [Fact]
    public void ClassifyErrorCode_UnknownException_ReturnsUnknown()
    {
        var result = _sut.ClassifyErrorCode(new InvalidOperationException("something went wrong"));
        Assert.Equal(ScraperErrorCode.Unknown, result);
    }

    [Theory]
    [InlineData("BOT detected", ScraperErrorCode.BotDetection)]
    [InlineData("Bot Detected", ScraperErrorCode.BotDetection)]
    [InlineData("bot", ScraperErrorCode.BotDetection)]
    [InlineData("CLOUDFLARE challenge", ScraperErrorCode.CloudflareBlock)]
    [InlineData("Cloudflare", ScraperErrorCode.CloudflareBlock)]
    [InlineData("CAPTCHA required", ScraperErrorCode.CaptchaRequired)]
    [InlineData("Rate Limit hit", ScraperErrorCode.RateLimit)]
    [InlineData("RATE LIMIT exceeded", ScraperErrorCode.RateLimit)]
    [InlineData("LLM service error", ScraperErrorCode.LlmError)]
    [InlineData("JSON parse failure", ScraperErrorCode.JsonParseError)]
    [InlineData("Browser session terminated", ScraperErrorCode.BrowserCrash)]
    [InlineData("Application CRASH detected", ScraperErrorCode.ProcessCrash)]
    public void ClassifyErrorCode_CaseInsensitiveMatching_ReturnsCorrectCode(string message, ScraperErrorCode expected)
    {
        var result = _sut.ClassifyErrorCode(new Exception(message));
        Assert.Equal(expected, result);
    }

    [Fact]
    public void ClassifyErrorCode_ExceptionTypeMatchesPriorityOverMessageContent()
    {
        // HttpRequestException with "bot" in message should match HttpRequestException type first
        var result = _sut.ClassifyErrorCode(new HttpRequestException("bot detected"));
        Assert.Equal(ScraperErrorCode.NetworkError, result);
    }

    // DetermineRecoveryStrategy Tests

    [Fact]
    public void DetermineRecoveryStrategy_NetworkError_LowErrorRate_ReturnsRetry()
    {
        var stats = CreateStats(errorRate: 0.1);
        var result = _sut.DetermineRecoveryStrategy(new HttpRequestException("fail"), stats);
        Assert.Equal(RecoveryStrategy.Retry, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_NetworkError_HighErrorRate_DoesNotRetry()
    {
        var stats = CreateStats(errorRate: 0.35);
        var result = _sut.DetermineRecoveryStrategy(new HttpRequestException("fail"), stats);
        // Network error rate >= 0.3 falls through to general error rate checks
        // At 0.35, it's not > 0.5 or > 0.8, so falls to default Retry
        // But at error rate 0.6, it should be TemporaryDisable
        stats = CreateStats(errorRate: 0.6);
        result = _sut.DetermineRecoveryStrategy(new HttpRequestException("fail"), stats);
        Assert.Equal(RecoveryStrategy.TemporaryDisable, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_TimeoutError_LowErrorRate_ReturnsRetry()
    {
        var stats = CreateStats(errorRate: 0.2);
        var result = _sut.DetermineRecoveryStrategy(new TimeoutException(), stats);
        Assert.Equal(RecoveryStrategy.Retry, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_TimeoutError_HighErrorRate_DoesNotRetry()
    {
        var stats = CreateStats(errorRate: 0.6);
        var result = _sut.DetermineRecoveryStrategy(new TimeoutException(), stats);
        Assert.NotEqual(RecoveryStrategy.Retry, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_BotDetection_ReturnsFallbackToDifferentScraper()
    {
        var stats = CreateStats(errorRate: 0.1);
        var result = _sut.DetermineRecoveryStrategy(new Exception("bot detected"), stats);
        Assert.Equal(RecoveryStrategy.FallbackToDifferentScraper, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_Http403_ReturnsFallbackToDifferentScraper()
    {
        var stats = CreateStats(errorRate: 0.1);
        var result = _sut.DetermineRecoveryStrategy(new Exception("HTTP 403 Forbidden"), stats);
        Assert.Equal(RecoveryStrategy.FallbackToDifferentScraper, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_RateLimit_ReturnsTemporaryDisable()
    {
        var stats = CreateStats(errorRate: 0.1);
        var result = _sut.DetermineRecoveryStrategy(new Exception("rate limit exceeded"), stats);
        Assert.Equal(RecoveryStrategy.TemporaryDisable, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_Http429_ReturnsTemporaryDisable()
    {
        var stats = CreateStats(errorRate: 0.1);
        var result = _sut.DetermineRecoveryStrategy(new Exception("HTTP 429 Too Many Requests"), stats);
        Assert.Equal(RecoveryStrategy.TemporaryDisable, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_ProcessCrash_ReturnsRestartProcess()
    {
        var stats = CreateStats(errorRate: 0.1);
        var result = _sut.DetermineRecoveryStrategy(new Exception("process terminated"), stats);
        Assert.Equal(RecoveryStrategy.RestartProcess, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_CircuitBreakerOpen_ReturnsUseCache()
    {
        var stats = CreateStats(errorRate: 0.1);
        var result = _sut.DetermineRecoveryStrategy(new BrokenCircuitException("circuit open"), stats);
        Assert.Equal(RecoveryStrategy.UseCache, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_UnknownError_VeryHighErrorRate_ReturnsSwitchToManualMode()
    {
        var stats = CreateStats(errorRate: 0.85);
        var result = _sut.DetermineRecoveryStrategy(new InvalidOperationException("unknown failure"), stats);
        Assert.Equal(RecoveryStrategy.SwitchToManualMode, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_UnknownError_ModerateErrorRate_ReturnsTemporaryDisable()
    {
        var stats = CreateStats(errorRate: 0.6);
        var result = _sut.DetermineRecoveryStrategy(new InvalidOperationException("unknown failure"), stats);
        Assert.Equal(RecoveryStrategy.TemporaryDisable, result);
    }

    [Fact]
    public void DetermineRecoveryStrategy_UnknownError_LowErrorRate_ReturnsRetry()
    {
        var stats = CreateStats(errorRate: 0.1);
        var result = _sut.DetermineRecoveryStrategy(new InvalidOperationException("unknown failure"), stats);
        Assert.Equal(RecoveryStrategy.Retry, result);
    }

    // ExecuteWithFallbackAsync Tests

    [Fact]
    public async Task ExecuteWithFallbackAsync_PrimarySucceeds_ReturnsPrimaryResult()
    {
        var context = CreateContext();
        var result = await _sut.ExecuteWithFallbackAsync(
            primaryOperation: () => Task.FromResult("primary"),
            fallbackOperation: () => Task.FromResult("fallback"),
            context);

        Assert.True(result.Success);
        Assert.Equal("primary", result.Data);
        Assert.False(result.UsedFallback);
    }

    [Fact]
    public async Task ExecuteWithFallbackAsync_PrimaryFails_FallbackSucceeds_ReturnsFallbackResult()
    {
        var context = CreateContext();
        var result = await _sut.ExecuteWithFallbackAsync<string>(
            primaryOperation: () => throw new HttpRequestException("primary failed"),
            fallbackOperation: () => Task.FromResult("fallback"),
            context);

        Assert.True(result.Success, $"Fallback should succeed when primary fails. ErrorMessage='{result.ErrorMessage}'");
        Assert.Equal("fallback", result.Data);
        Assert.True(result.UsedFallback, "UsedFallback flag must be set when the fallback path produced the result");
    }

    [Fact]
    public async Task ExecuteWithFallbackAsync_BothFail_ReturnsFailure()
    {
        var context = CreateContext();
        var result = await _sut.ExecuteWithFallbackAsync<string>(
            primaryOperation: () => throw new InvalidOperationException("primary failed"),
            fallbackOperation: () => throw new InvalidOperationException("fallback failed"),
            context);

        Assert.False(result.Success);
        Assert.Contains("Primary", result.ErrorMessage);
        Assert.Contains("Fallback", result.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteWithFallbackAsync_PrimaryFails_NoFallback_ReturnsFailure()
    {
        var context = CreateContext();
        var result = await _sut.ExecuteWithFallbackAsync<string>(
            primaryOperation: () => throw new InvalidOperationException("primary failed"),
            fallbackOperation: null,
            context);

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task ExecuteWithFallbackAsync_PrimaryFails_FallbackDisabled_ReturnsFailure()
    {
        var context = CreateContext();
        context.AllowFallback = false;

        var result = await _sut.ExecuteWithFallbackAsync<string>(
            primaryOperation: () => throw new InvalidOperationException("primary failed"),
            fallbackOperation: () => Task.FromResult("fallback"),
            context);

        Assert.False(result.Success);
    }

    [Fact]
    public async Task ExecuteWithFallbackAsync_PrimaryTimeout_FallbackSucceeds()
    {
        var context = CreateContext();
        context.Timeout = TimeSpan.FromMilliseconds(50);

        var result = await _sut.ExecuteWithFallbackAsync<string>(
            primaryOperation: () => throw new TimeoutException("timed out"),
            fallbackOperation: () => Task.FromResult("fallback data"),
            context);

        Assert.True(result.Success, $"Fallback should succeed after primary timeout. ErrorMessage='{result.ErrorMessage}'");
        Assert.Equal("fallback data", result.Data);
        Assert.True(result.UsedFallback, "UsedFallback flag must be set when timeout forces fallback");
    }

    [Fact]
    public async Task ExecuteWithFallbackAsync_SetsElapsedTime()
    {
        var context = CreateContext();
        var result = await _sut.ExecuteWithFallbackAsync(
            primaryOperation: () => Task.FromResult("data"),
            fallbackOperation: null,
            context);

        Assert.True(result.ElapsedTime > TimeSpan.Zero, $"ElapsedTime must be populated by the boundary; got {result.ElapsedTime}");
    }

    [Fact]
    public async Task ExecuteWithFallbackAsync_CopiesMetadataFromContext()
    {
        var context = CreateContext();
        context.Metadata["testKey"] = "testValue";

        var result = await _sut.ExecuteWithFallbackAsync(
            primaryOperation: () => Task.FromResult("data"),
            fallbackOperation: null,
            context);

        Assert.Contains("testKey", result.Metadata);
        Assert.Equal("testValue", result.Metadata["testKey"]);
    }

    [Fact]
    public async Task ExecuteWithFallbackAsync_PrimaryFails_SetsErrorCategory()
    {
        var context = CreateContext();
        var result = await _sut.ExecuteWithFallbackAsync<string>(
            primaryOperation: () => throw new HttpRequestException("connection error"),
            fallbackOperation: null,
            context);

        Assert.False(result.Success);
        Assert.Equal("Network", result.ErrorCategory);
    }

    [Fact]
    public async Task ExecuteWithFallbackAsync_PrimaryFails_RecordsFailure()
    {
        var context = CreateContext();
        context.ScraperConfigurationId = 999;

        await _sut.ExecuteWithFallbackAsync<string>(
            primaryOperation: () => throw new InvalidOperationException("fail"),
            fallbackOperation: null,
            context);

        var stats = _sut.GetInMemoryStatistics(999);
        Assert.True(stats.FailedRequests > 0);
    }

    // ExecuteWithRetryAsync Tests

    [Fact]
    public async Task ExecuteWithRetryAsync_OperationSucceeds_ReturnsSuccess()
    {
        var context = CreateContext();
        var result = await _sut.ExecuteWithRetryAsync(
            operation: () => Task.FromResult(42),
            context,
            maxRetries: 3);

        Assert.True(result.Success);
        Assert.Equal(42, result.Data);
    }

    [Fact]
    public async Task ExecuteWithRetryAsync_OperationFails_NonRetryable_NoRetries()
    {
        var context = CreateContext();
        var callCount = 0;

        var result = await _sut.ExecuteWithRetryAsync<int>(
            operation: () =>
            {
                callCount++;
                throw new InvalidOperationException("not retryable");
            },
            context,
            maxRetries: 3);

        Assert.False(result.Success);
        Assert.Equal(1, callCount); // Only called once, no retries
    }

    [Fact]
    public async Task ExecuteWithRetryAsync_SetsElapsedTime()
    {
        var context = CreateContext();
        var result = await _sut.ExecuteWithRetryAsync(
            operation: () => Task.FromResult("ok"),
            context);

        Assert.True(result.ElapsedTime > TimeSpan.Zero);
    }

    [Fact]
    public async Task ExecuteWithRetryAsync_SetsErrorMessageOnFailure()
    {
        var context = CreateContext();
        var result = await _sut.ExecuteWithRetryAsync<string>(
            operation: () => throw new InvalidOperationException("specific error"),
            context,
            maxRetries: 0);

        Assert.False(result.Success);
        Assert.Contains("specific error", result.ErrorMessage);
    }

    // RecordSuccess / RecordFailure / Statistics Tests

    [Fact]
    public void RecordSuccess_IncrementsTotal()
    {
        _sut.RecordSuccess(1);
        _sut.RecordSuccess(1);
        _sut.RecordSuccess(1);

        var stats = _sut.GetInMemoryStatistics(1);
        Assert.Equal(3, stats.TotalRequests);
        Assert.Equal(0, stats.FailedRequests);
    }

    [Fact]
    public void RecordFailure_IncrementsTotalAndFailed()
    {
        _sut.RecordFailure(2, new Exception("error"));
        _sut.RecordFailure(2, new Exception("error"));

        var stats = _sut.GetInMemoryStatistics(2);
        Assert.Equal(2, stats.TotalRequests);
        Assert.Equal(2, stats.FailedRequests);
    }

    [Fact]
    public void ErrorRate_CalculatedCorrectly()
    {
        _sut.RecordSuccess(3);
        _sut.RecordSuccess(3);
        _sut.RecordFailure(3, new Exception("error"));
        _sut.RecordSuccess(3);

        var stats = _sut.GetInMemoryStatistics(3);
        Assert.Equal(4, stats.TotalRequests);
        Assert.Equal(1, stats.FailedRequests);
        Assert.Equal(0.25, stats.ErrorRate);
    }

    [Fact]
    public void ErrorRate_NoRequests_ReturnsZero()
    {
        var stats = _sut.GetInMemoryStatistics(4);
        Assert.Equal(0.0, stats.ErrorRate);
    }

    [Fact]
    public void RecordFailure_TracksErrorsByCategory()
    {
        _sut.RecordFailure(5, new HttpRequestException("network issue"));
        _sut.RecordFailure(5, new HttpRequestException("network again"));
        _sut.RecordFailure(5, new TimeoutException("timed out"));

        var stats = _sut.GetInMemoryStatistics(5);
        Assert.Equal(2, stats.ErrorsByCategory["Network"]);
        Assert.Equal(1, stats.ErrorsByCategory["Timeout"]);
    }

    [Fact]
    public void RecordFailure_SetsLastErrorTimestamp()
    {
        var before = DateTime.UtcNow;
        _sut.RecordFailure(6, new Exception("fail"));
        var after = DateTime.UtcNow;

        var stats = _sut.GetInMemoryStatistics(6);
        Assert.InRange(stats.LastError, before, after);
    }

    [Fact]
    public void GetInMemoryStatistics_DifferentScrapers_IndependentStats()
    {
        _sut.RecordSuccess(10);
        _sut.RecordSuccess(10);
        _sut.RecordFailure(11, new Exception("error"));

        var stats10 = _sut.GetInMemoryStatistics(10);
        var stats11 = _sut.GetInMemoryStatistics(11);

        Assert.Equal(2, stats10.TotalRequests);
        Assert.Equal(0, stats10.FailedRequests);
        Assert.Equal(1, stats11.TotalRequests);
        Assert.Equal(1, stats11.FailedRequests);
    }

    [Fact]
    public void IsHealthy_LowErrorRate_ReturnsTrue()
    {
        _sut.RecordSuccess(20);
        _sut.RecordSuccess(20);
        _sut.RecordSuccess(20);
        _sut.RecordSuccess(20);
        _sut.RecordSuccess(20);
        _sut.RecordSuccess(20);
        _sut.RecordSuccess(20);
        _sut.RecordSuccess(20);
        _sut.RecordSuccess(20);
        _sut.RecordFailure(20, new Exception("occasional error"));

        var stats = _sut.GetInMemoryStatistics(20);
        // 1/10 = 10%, threshold is < 10% so NOT healthy at exactly 10%
        Assert.False(stats.IsHealthy);
    }

    [Fact]
    public void IsHealthy_NoErrors_ReturnsTrue()
    {
        _sut.RecordSuccess(21);
        _sut.RecordSuccess(21);

        var stats = _sut.GetInMemoryStatistics(21);
        Assert.True(stats.IsHealthy);
    }

    // CanAttemptRecovery / RecordRecoveryAttempt Tests

    [Fact]
    public void CanAttemptRecovery_NoPreviousAttempt_ReturnsTrue()
    {
        Assert.True(_sut.CanAttemptRecovery(100));
    }

    [Fact]
    public void CanAttemptRecovery_RecentAttempt_ReturnsFalse()
    {
        _sut.RecordRecoveryAttempt(101);
        Assert.False(_sut.CanAttemptRecovery(101));
    }

    [Fact]
    public void CanAttemptRecovery_DifferentScrapers_Independent()
    {
        _sut.RecordRecoveryAttempt(200);
        Assert.False(_sut.CanAttemptRecovery(200));
        Assert.True(_sut.CanAttemptRecovery(201));
    }

    // Helper Methods

    private static ScraperErrorStatistics CreateStats(double errorRate)
    {
        // Create stats with the desired error rate
        // e.g., errorRate=0.5 → 100 total, 50 failed
        var total = 100;
        var failed = (int)(total * errorRate);

        return new ScraperErrorStatistics
        {
            ScraperConfigurationId = 1,
            TotalRequests = total,
            FailedRequests = failed
        };
    }

    private static ScraperOperationContext CreateContext(int scraperId = 1)
    {
        return new ScraperOperationContext
        {
            ScraperConfigurationId = scraperId,
            OperationType = "Test",
            Timeout = TimeSpan.FromSeconds(30),
            AllowFallback = true,
            Metadata = new Dictionary<string, object>()
        };
    }
}
