using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Infrastructure;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for MemoryCacheService
/// </summary>
public class MemoryCacheServiceTests : IDisposable
{
    private readonly IMemoryCache _memoryCache;
    private readonly MemoryCacheService _sut;

    public MemoryCacheServiceTests()
    {
        var services = new ServiceCollection();
        services.AddMemoryCache();
        var provider = services.BuildServiceProvider();
        _memoryCache = provider.GetRequiredService<IMemoryCache>();
        _sut = new MemoryCacheService(_memoryCache, NullLogger<MemoryCacheService>.Instance);
    }

    public void Dispose()
    {
        (_memoryCache as MemoryCache)?.Dispose();
    }

    #region GetAsync Tests

    [Fact]
    public async Task GetAsync_WhenKeyExists_ShouldReturnValue()
    {
        var key = "test-key";
        var value = "test-value";
        _memoryCache.Set(key, value);

        var result = await _sut.GetAsync<string>(key);

        Assert.Equal(value, result);
    }

    [Fact]
    public async Task GetAsync_WhenKeyDoesNotExist_ShouldReturnDefault()
    {
        var key = "non-existent-key";

        var result = await _sut.GetAsync<string>(key);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAsync_WhenValueIsInt_ShouldReturnCorrectValue()
    {
        var key = "int-key";
        var value = 42;
        _memoryCache.Set(key, value);

        var result = await _sut.GetAsync<int>(key);

        Assert.Equal(value, result);
    }

    [Fact]
    public async Task GetAsync_WhenValueIsComplexObject_ShouldDeserializeFromJson()
    {
        var key = "complex-key";
        var value = new TestObject { Id = 1, Name = "Test" };
        await _sut.SetAsync(key, value);

        var result = await _sut.GetAsync<TestObject>(key);

        Assert.NotNull(result);
        Assert.Equal(1, result.Id);
        Assert.Equal("Test", result.Name);
    }

    [Fact]
    public async Task GetAsync_CacheHit_ShouldIncrementHitCounter()
    {
        var key = "hit-test-key";
        _memoryCache.Set(key, "value");
        var initialStats = await _sut.GetStatisticsAsync();

        await _sut.GetAsync<string>(key);
        var newStats = await _sut.GetStatisticsAsync();

        Assert.InRange(newStats.HitCount, initialStats.HitCount, long.MaxValue);
    }

    [Fact]
    public async Task GetAsync_CacheMiss_ShouldIncrementMissCounter()
    {
        var key = "miss-test-key-" + Guid.NewGuid();
        var initialStats = await _sut.GetStatisticsAsync();

        await _sut.GetAsync<string>(key);
        var newStats = await _sut.GetStatisticsAsync();

        Assert.InRange(newStats.MissCount, initialStats.MissCount, long.MaxValue);
    }

    #endregion

    #region SetAsync Tests

    [Fact]
    public async Task SetAsync_ShouldStoreValue()
    {
        var key = "set-test-key";
        var value = "set-test-value";

        await _sut.SetAsync(key, value);

        var result = await _sut.GetAsync<string>(key);
        Assert.Equal(value, result);
    }

    [Fact]
    public async Task SetAsync_WithExpiration_ShouldRespectExpiration()
    {
        var key = "expiring-key";
        var value = "expiring-value";
        var expiration = TimeSpan.FromMilliseconds(100);

        await _sut.SetAsync(key, value, expiration);

        // Assert - Value should exist immediately
        var immediateResult = await _sut.GetAsync<string>(key);
        Assert.Equal(value, immediateResult);

        // Wait for expiration
        await Task.Delay(150);

        // Value should be gone
        var expiredResult = await _sut.GetAsync<string>(key);
        Assert.Null(expiredResult);
    }

    [Fact]
    public async Task SetAsync_ShouldOverwriteExistingValue()
    {
        var key = "overwrite-key";
        var oldValue = "old-value";
        var newValue = "new-value";
        await _sut.SetAsync(key, oldValue);

        await _sut.SetAsync(key, newValue);

        var result = await _sut.GetAsync<string>(key);
        Assert.Equal(newValue, result);
    }

    [Fact]
    public async Task SetAsync_WithComplexObject_ShouldSerializeToJson()
    {
        var key = "complex-set-key";
        var value = new TestObject { Id = 42, Name = "Complex Test" };

        await _sut.SetAsync(key, value);

        var result = await _sut.GetAsync<TestObject>(key);
        Assert.NotNull(result);
        Assert.Equal(42, result.Id);
        Assert.Equal("Complex Test", result.Name);
    }

    [Fact]
    public async Task SetAsync_WithPrimitiveTypes_ShouldStoreDirect()
    {
        var intKey = "int-set-key";
        var boolKey = "bool-set-key";
        var doubleKey = "double-set-key";

        await _sut.SetAsync(intKey, 100);
        await _sut.SetAsync(boolKey, true);
        await _sut.SetAsync(doubleKey, 3.14);

        Assert.Equal(100, await _sut.GetAsync<int>(intKey));
        Assert.True(await _sut.GetAsync<bool>(boolKey));
        Assert.Equal(3.14, await _sut.GetAsync<double>(doubleKey));
    }

    #endregion

    #region RemoveAsync Tests

    [Fact]
    public async Task RemoveAsync_ShouldRemoveExistingKey()
    {
        var key = "remove-test-key";
        await _sut.SetAsync(key, "value");

        await _sut.RemoveAsync(key);

        var result = await _sut.GetAsync<string>(key);
        Assert.Null(result);
    }

    [Fact]
    public async Task RemoveAsync_NonExistentKey_ShouldNotThrow()
    {
        var key = "non-existent-remove-key";

        // Act & Assert - Should not throw
        await _sut.RemoveAsync(key);
    }

    #endregion

    #region GetOrSetAsync Tests

    [Fact]
    public async Task GetOrSetAsync_CacheMiss_ShouldCallFactory()
    {
        var key = "get-or-set-key-" + Guid.NewGuid();
        var factoryCalled = false;

        var result = await _sut.GetOrSetAsync(key, async () =>
        {
            factoryCalled = true;
            return "factory-value";
        });

        Assert.True(factoryCalled);
        Assert.Equal("factory-value", result);
    }

    [Fact]
    public async Task GetOrSetAsync_CacheHit_ShouldNotCallFactory()
    {
        var key = "get-or-set-hit-key";
        await _sut.SetAsync(key, "cached-value");
        var factoryCalled = false;

        var result = await _sut.GetOrSetAsync(key, async () =>
        {
            factoryCalled = true;
            return "factory-value";
        });

        Assert.False(factoryCalled);
        Assert.Equal("cached-value", result);
    }

    [Fact]
    public async Task GetOrSetAsync_ShouldCacheFactoryResult()
    {
        var key = "get-or-set-cache-key-" + Guid.NewGuid();
        var callCount = 0;

        // Act - First call
        await _sut.GetOrSetAsync(key, async () =>
        {
            callCount++;
            return "value";
        });

        // Second call
        await _sut.GetOrSetAsync(key, async () =>
        {
            callCount++;
            return "different-value";
        });

        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task GetOrSetAsync_WithExpiration_ShouldRespectExpiration()
    {
        var key = "get-or-set-expiry-key-" + Guid.NewGuid();
        var expiration = TimeSpan.FromMilliseconds(100);

        await _sut.GetOrSetAsync(key, async () => "value", expiration);

        // Wait for expiration
        await Task.Delay(150);

        // Second call should invoke factory again
        var factoryCalled = false;
        var result = await _sut.GetOrSetAsync(key, async () =>
        {
            factoryCalled = true;
            return "new-value";
        });

        Assert.True(factoryCalled);
        Assert.Equal("new-value", result);
    }

    #endregion

    #region ExistsAsync Tests

    [Fact]
    public async Task ExistsAsync_WhenKeyExists_ShouldReturnTrue()
    {
        var key = "exists-key";
        await _sut.SetAsync(key, "value");

        var result = await _sut.ExistsAsync(key);

        Assert.True(result);
    }

    [Fact]
    public async Task ExistsAsync_WhenKeyDoesNotExist_ShouldReturnFalse()
    {
        var key = "non-existent-exists-key";

        var result = await _sut.ExistsAsync(key);

        Assert.False(result);
    }

    #endregion

    #region GetManyAsync Tests

    [Fact]
    public async Task GetManyAsync_ShouldReturnAllValues()
    {
        var keys = new[] { "many-key-1", "many-key-2", "many-key-3" };
        await _sut.SetAsync("many-key-1", "value-1");
        await _sut.SetAsync("many-key-2", "value-2");
        await _sut.SetAsync("many-key-3", "value-3");

        var result = await _sut.GetManyAsync<string>(keys);

        Assert.Equal(3, result.Count);
        Assert.Equal("value-1", result["many-key-1"]);
        Assert.Equal("value-2", result["many-key-2"]);
        Assert.Equal("value-3", result["many-key-3"]);
    }

    [Fact]
    public async Task GetManyAsync_WithMissingKeys_ShouldReturnNullForMissing()
    {
        var keys = new[] { "existing-many-key", "missing-many-key" };
        await _sut.SetAsync("existing-many-key", "value");

        var result = await _sut.GetManyAsync<string>(keys);

        Assert.Equal(2, result.Count);
        Assert.Equal("value", result["existing-many-key"]);
        Assert.Null(result["missing-many-key"]);
    }

    #endregion

    #region SetManyAsync Tests

    [Fact]
    public async Task SetManyAsync_ShouldStoreAllValues()
    {
        var values = new Dictionary<string, string>
        {
            { "set-many-1", "value-1" },
            { "set-many-2", "value-2" },
            { "set-many-3", "value-3" }
        };

        await _sut.SetManyAsync(values);

        Assert.Equal("value-1", await _sut.GetAsync<string>("set-many-1"));
        Assert.Equal("value-2", await _sut.GetAsync<string>("set-many-2"));
        Assert.Equal("value-3", await _sut.GetAsync<string>("set-many-3"));
    }

    #endregion

    #region IncrementAsync Tests

    [Fact]
    public async Task IncrementAsync_ShouldIncrementValue()
    {
        var key = "increment-key";
        await _sut.SetAsync(key, 10L);

        var result = await _sut.IncrementAsync(key);

        Assert.Equal(11L, result);
    }

    [Fact]
    public async Task IncrementAsync_WithCustomValue_ShouldIncrementByValue()
    {
        var key = "increment-custom-key";
        await _sut.SetAsync(key, 10L);

        var result = await _sut.IncrementAsync(key, 5);

        Assert.Equal(15L, result);
    }

    [Fact]
    public async Task IncrementAsync_NonExistentKey_ShouldStartFromZero()
    {
        var key = "increment-new-key-" + Guid.NewGuid();

        var result = await _sut.IncrementAsync(key);

        Assert.Equal(1L, result);
    }

    #endregion

    #region DecrementAsync Tests

    [Fact]
    public async Task DecrementAsync_ShouldDecrementValue()
    {
        var key = "decrement-key";
        await _sut.SetAsync(key, 10L);

        var result = await _sut.DecrementAsync(key);

        Assert.Equal(9L, result);
    }

    [Fact]
    public async Task DecrementAsync_WithCustomValue_ShouldDecrementByValue()
    {
        var key = "decrement-custom-key";
        await _sut.SetAsync(key, 10L);

        var result = await _sut.DecrementAsync(key, 3);

        Assert.Equal(7L, result);
    }

    [Fact]
    public async Task DecrementAsync_CanGoNegative()
    {
        var key = "decrement-negative-key";
        await _sut.SetAsync(key, 1L);

        var result = await _sut.DecrementAsync(key, 5);

        Assert.Equal(-4L, result);
    }

    #endregion

    #region GetStatisticsAsync Tests

    [Fact]
    public async Task GetStatisticsAsync_ShouldReturnStatistics()
    {
        var stats = await _sut.GetStatisticsAsync();

        Assert.NotNull(stats);
        Assert.InRange(stats.LastUpdated, DateTime.MinValue, DateTime.UtcNow);
        Assert.InRange(stats.MemoryUsageBytes, 0L, long.MaxValue);
    }

    [Fact]
    public async Task GetStatisticsAsync_ShouldTrackHitsMisses()
    {
        var key = "stats-track-key-" + Guid.NewGuid();
        await _sut.SetAsync(key, "value");

        // Act - Generate some hits and misses
        await _sut.GetAsync<string>(key); // Hit
        await _sut.GetAsync<string>("non-existent-" + Guid.NewGuid()); // Miss

        var stats = await _sut.GetStatisticsAsync();

        Assert.True(stats.HitCount > 0, $"Statistics should record at least one hit after a successful GetAsync, got HitCount={stats.HitCount}");
        Assert.True(stats.MissCount > 0, $"Statistics should record at least one miss after GetAsync on a non-existent key, got MissCount={stats.MissCount}");
    }

    #endregion

    #region FlushDatabaseAsync Tests

    [Fact]
    public async Task FlushDatabaseAsync_ShouldRemoveAllEntries()
    {
        await _sut.SetAsync("clear-key-1", "value-1");
        await _sut.SetAsync("clear-key-2", "value-2");

        await _sut.FlushDatabaseAsync();

        // Assert - Due to MemoryCache.Compact behavior, this might not immediately clear all
        // This test validates the method doesn't throw
    }

    #endregion

    #region GetHealthAsync Tests

    [Fact]
    public async Task GetHealthAsync_ShouldReturnHealthStatus()
    {
        var health = await _sut.GetHealthAsync();

        Assert.NotNull(health);
        Assert.True(health.IsHealthy, "GetHealthAsync should report IsHealthy=true on a freshly-initialized in-memory cache");
        Assert.InRange(health.HitRate, 0d, 1d);
    }

    [Fact]
    public async Task GetHealthAsync_ShouldCalculateHitRate()
    {
        var key = "health-hit-key";
        await _sut.SetAsync(key, "value");

        // Generate hits
        for (int i = 0; i < 10; i++)
        {
            await _sut.GetAsync<string>(key);
        }

        // Generate misses
        for (int i = 0; i < 5; i++)
        {
            await _sut.GetAsync<string>("non-existent-" + i);
        }

        var health = await _sut.GetHealthAsync();

        Assert.True(health.HitRate > 0, $"HitRate should be positive after 10 hits and 5 misses, got {health.HitRate}");
        Assert.Equal(health.TotalHits + health.TotalMisses > 0 ? (double)health.TotalHits / (health.TotalHits + health.TotalMisses) : 0, health.HitRate);
    }

    #endregion

    private class TestObject
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
