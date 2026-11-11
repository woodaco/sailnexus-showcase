using Microsoft.Extensions.Caching.Distributed;
using Moq;
using SailNexus.Monitoring;
using SailNexus.Services.Scrapers;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

public class ScraperIdempotencyServiceTests : TestBase, IDisposable
{
    private readonly Mock<IDistributedCache> _mockCache;
    private readonly Mock<IMetricsService> _mockMetrics;
    private readonly Mock<ILogger<ScraperIdempotencyService>> _mockLogger;
    private readonly ScraperIdempotencyService _sut;

    public ScraperIdempotencyServiceTests()
    {
        _mockCache = new Mock<IDistributedCache>();
        _mockMetrics = new Mock<IMetricsService>();
        _mockLogger = CreateMockLogger<ScraperIdempotencyService>();
        _sut = new ScraperIdempotencyService(_mockCache.Object, _mockMetrics.Object, _mockLogger.Object);
    }

    // IsProcessedAsync Tests

    [Fact]
    public async Task IsProcessedAsync_ReturnsFlase_ForNewMessage()
    {
        _mockCache
            .Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((byte[]?)null);

        var result = await _sut.IsProcessedAsync("status", "msg-001");

        Assert.False(result, "IsProcessedAsync should return false when cache miss (null bytes) for a never-seen message id");
    }

    [Fact]
    public async Task IsProcessedAsync_ReturnsTrue_AfterMarkProcessedAsync()
    {
        // Arrange - simulate cache containing the key after it was set
        var key = ScraperIdempotencyService.BuildKey("status", "msg-002");
        _mockCache
            .Setup(c => c.GetAsync(key, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new byte[] { 1 });

        var result = await _sut.IsProcessedAsync("status", "msg-002");

        Assert.True(result, "IsProcessedAsync should return true when cache contains the idempotency key");
    }

    // MarkProcessedAsync Tests

    [Fact]
    public async Task MarkProcessedAsync_UsesCorrectKeyFormat()
    {
        await _sut.MarkProcessedAsync("progress", "msg-123");

        _mockCache.Verify(c => c.SetAsync(
            "scraper:processed:progress:msg-123",
            It.IsAny<byte[]>(),
            It.IsAny<DistributedCacheEntryOptions>(),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task MarkProcessedAsync_UsesDefaultTtl_WhenNoTtlProvided()
    {
        DistributedCacheEntryOptions? capturedOptions = null;
        _mockCache
            .Setup(c => c.SetAsync(
                It.IsAny<string>(),
                It.IsAny<byte[]>(),
                It.IsAny<DistributedCacheEntryOptions>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, byte[], DistributedCacheEntryOptions, CancellationToken>(
                (_, _, options, _) => capturedOptions = options)
            .Returns(Task.CompletedTask);

        await _sut.MarkProcessedAsync("status", "msg-456");

        Assert.NotNull(capturedOptions);
        Assert.True(
            capturedOptions.AbsoluteExpirationRelativeToNow == TimeSpan.FromHours(2),
            $"Default idempotency TTL must be 2h to outlive scraper retry windows; got {capturedOptions.AbsoluteExpirationRelativeToNow}");
    }

    [Fact]
    public async Task MarkProcessedAsync_UsesCustomTtl_WhenProvided()
    {
        var customTtl = TimeSpan.FromMinutes(30);
        DistributedCacheEntryOptions? capturedOptions = null;
        _mockCache
            .Setup(c => c.SetAsync(
                It.IsAny<string>(),
                It.IsAny<byte[]>(),
                It.IsAny<DistributedCacheEntryOptions>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, byte[], DistributedCacheEntryOptions, CancellationToken>(
                (_, _, options, _) => capturedOptions = options)
            .Returns(Task.CompletedTask);

        await _sut.MarkProcessedAsync("status", "msg-789", customTtl);

        Assert.NotNull(capturedOptions);
        Assert.True(
            capturedOptions.AbsoluteExpirationRelativeToNow == customTtl,
            $"Caller-supplied TTL ({customTtl}) must be honored verbatim; got {capturedOptions.AbsoluteExpirationRelativeToNow}");
    }

    // Key Isolation Tests

    [Fact]
    public async Task DifferentStreams_CreateDifferentKeys()
    {
        // Arrange - stream A has the message, stream B does not
        var keyA = ScraperIdempotencyService.BuildKey("streamA", "msg-100");
        var keyB = ScraperIdempotencyService.BuildKey("streamB", "msg-100");

        _mockCache
            .Setup(c => c.GetAsync(keyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new byte[] { 1 });

        _mockCache
            .Setup(c => c.GetAsync(keyB, It.IsAny<CancellationToken>()))
            .ReturnsAsync((byte[]?)null);

        var resultA = await _sut.IsProcessedAsync("streamA", "msg-100");
        var resultB = await _sut.IsProcessedAsync("streamB", "msg-100");

        Assert.True(
            resultA && !resultB,
            $"Stream namespace isolation broken: streamA should be processed=true, streamB processed=false; got A={resultA}, B={resultB}");
        Assert.True(
            keyA != keyB,
            $"BuildKey must namespace by stream so identical messageIds in different streams cannot collide; both produced '{keyA}'");
    }

    [Fact]
    public void BuildKey_ProducesExpectedFormat()
    {
        var key = ScraperIdempotencyService.BuildKey("progress", "abc-def");

        Assert.True(
            key == "scraper:processed:progress:abc-def",
            $"Idempotency key format is a Redis-wide contract ('scraper:processed:{{stream}}:{{messageId}}'); got '{key}'");
    }

    // Graceful Failure Tests

    [Fact]
    public async Task IsProcessedAsync_ReturnsFalse_WhenCacheThrows()
    {
        _mockCache
            .Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Redis connection lost"));

        var result = await _sut.IsProcessedAsync("status", "msg-fail");

        // Assert - should not throw, returns false to avoid data loss
        Assert.False(
            result,
            "When Redis is unreachable, IsProcessedAsync must fail-open (return false) so messages are reprocessed rather than silently dropped");
    }

    [Fact]
    public async Task MarkProcessedAsync_DoesNotThrow_WhenCacheFails()
    {
        _mockCache
            .Setup(c => c.SetAsync(
                It.IsAny<string>(),
                It.IsAny<byte[]>(),
                It.IsAny<DistributedCacheEntryOptions>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Redis connection lost"));

        // Act & Assert - should not throw
        var exception = await Record.ExceptionAsync(() =>
            _sut.MarkProcessedAsync("status", "msg-fail"));

        Assert.True(
            exception is null,
            $"MarkProcessedAsync must swallow cache failures so a Redis outage doesn't crash the stream consumer; got {exception?.GetType().Name}: {exception?.Message}");
    }

    // Input Validation Tests

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task IsProcessedAsync_ThrowsOnInvalidStream(string? stream)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _sut.IsProcessedAsync(stream!, "msg-1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task IsProcessedAsync_ThrowsOnInvalidMessageId(string? messageId)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _sut.IsProcessedAsync("stream", messageId!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task MarkProcessedAsync_ThrowsOnInvalidStream(string? stream)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _sut.MarkProcessedAsync(stream!, "msg-1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task MarkProcessedAsync_ThrowsOnInvalidMessageId(string? messageId)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _sut.MarkProcessedAsync("stream", messageId!));
    }
}
