using Moq;
using SailNexus.Infrastructure;
using SailNexus.Services.Analytics;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Analytics;

/// <summary>
/// Verifies every invalidator entrypoint calls RemoveByPatternAsync with the
/// exact scope pattern from <see cref="AnalyticsCacheKeys"/> so future keygen
/// refactors can't silently orphan cache entries.
/// </summary>
public class AnalyticsCacheInvalidatorTests
{
    private readonly Mock<ICacheService> _cache;
    private readonly AnalyticsCacheInvalidator _sut;

    public AnalyticsCacheInvalidatorTests()
    {
        _cache = new Mock<ICacheService>(MockBehavior.Strict);
        _cache.Setup(c => c.RemoveByPatternAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _sut = new AnalyticsCacheInvalidator(_cache.Object, new Mock<ILogger<AnalyticsCacheInvalidator>>().Object);
    }

    [Fact]
    public async Task InvalidateListingScoped_WithoutMarketChange_HitsListingPatternOnly()
    {
        await _sut.InvalidateListingScopedAsync(42, marketAggregatesAlsoChanged: false);

        _cache.Verify(c => c.RemoveByPatternAsync(
            AnalyticsCacheKeys.ListingScopePattern(42), It.IsAny<CancellationToken>()), Times.Once);
        _cache.Verify(c => c.RemoveByPatternAsync(
            It.Is<string>(s => s.StartsWith("analytics:market")), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InvalidateListingScoped_WithMarketChange_AlsoHitsMarketAndSegment()
    {
        await _sut.InvalidateListingScopedAsync(42, marketAggregatesAlsoChanged: true);

        _cache.Verify(c => c.RemoveByPatternAsync(
            AnalyticsCacheKeys.ListingScopePattern(42), It.IsAny<CancellationToken>()), Times.Once);
        _cache.Verify(c => c.RemoveByPatternAsync(
            AnalyticsCacheKeys.MarketScopePattern(), It.IsAny<CancellationToken>()), Times.Once);
        // Market-wide invalidation also nukes segment-scoped rollups
        _cache.Verify(c => c.RemoveByPatternAsync(
            $"{AnalyticsCacheKeys.Root}:segment:*", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InvalidateUserScoped_HitsUserPattern()
    {
        await _sut.InvalidateUserScopedAsync(7);

        _cache.Verify(c => c.RemoveByPatternAsync(
            AnalyticsCacheKeys.UserScopePattern(7), It.IsAny<CancellationToken>()), Times.Once);
        _cache.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvalidateSegmentScoped_HitsSegmentPattern()
    {
        await _sut.InvalidateSegmentScopedAsync("cruisers-35ft");

        _cache.Verify(c => c.RemoveByPatternAsync(
            AnalyticsCacheKeys.SegmentScopePattern("cruisers-35ft"), It.IsAny<CancellationToken>()), Times.Once);
        _cache.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task InvalidateSegmentScoped_BlankKey_IsNoop(string? key)
    {
        await _sut.InvalidateSegmentScopedAsync(key!);

        _cache.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvalidateMarketWide_HitsMarketAndSegmentPatterns()
    {
        await _sut.InvalidateMarketWideAsync();

        _cache.Verify(c => c.RemoveByPatternAsync(
            AnalyticsCacheKeys.MarketScopePattern(), It.IsAny<CancellationToken>()), Times.Once);
        _cache.Verify(c => c.RemoveByPatternAsync(
            $"{AnalyticsCacheKeys.Root}:segment:*", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InvalidateAdmin_HitsAdminPattern()
    {
        await _sut.InvalidateAdminAsync();

        _cache.Verify(c => c.RemoveByPatternAsync(
            AnalyticsCacheKeys.AdminScopePattern(), It.IsAny<CancellationToken>()), Times.Once);
        _cache.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvalidateQuality_HitsQualityPattern()
    {
        await _sut.InvalidateQualityAsync();

        _cache.Verify(c => c.RemoveByPatternAsync(
            AnalyticsCacheKeys.QualityScopePattern(), It.IsAny<CancellationToken>()), Times.Once);
        _cache.VerifyNoOtherCalls();
    }
}
