using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;
using Xunit;
using SailNexus.Managers.Concrete.Configuration;
using SailNexus.Managers.Abstract.Configuration;

namespace SailNexus.Tests.Unit.Configuration;

/// <summary>
/// Unit tests for the anti-bot slice of ConfigurationManager — proves that
/// Phase 0 DB foundation behaves correctly end-to-end: seeding on first
/// read, partial updates, reset-to-defaults, and domain strategy upsert +
/// rotation-scoped clears.
/// </summary>
public class AntiBotConfigurationManagerTests : IDisposable
{
    private readonly SailboatNexusContext _context;
    private readonly AntiBotConfigurationManager _sut;

    public AntiBotConfigurationManagerTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"AntiBotConfigTests_{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);

        var pythonReload = new Mock<IPythonConfigReloadNotifier>();
        var logger = new Mock<ILogger<AntiBotConfigurationManager>>();

        _sut = new AntiBotConfigurationManager(
            _context,
            pythonReload.Object,
            logger.Object);
    }

    public void Dispose()
    {
        _context.Dispose();
    }

    [Fact]
    public async Task GetAntiBotConfigurationAsync_CreatesRow_WhenMissing()
    {
        // Pre-condition: empty table
        var pre = await _context.AntiBotConfigurations.ToListAsync();
        Assert.True(pre.Count == 0, $"Pre-condition violated: AntiBotConfigurations table must be empty before first Get; found {pre.Count} rows");

        var config = await _sut.GetAntiBotConfigurationAsync();

        // Row created with defaults from the property initializers
        Assert.NotNull(config); // GetAntiBotConfigurationAsync must auto-seed and return a non-null row when the table is empty
        Assert.Equal("Auto", config.DefaultFetchStrategy);
        Assert.True(config.EnableSessionWarmup, "Seeded default EnableSessionWarmup must be true (matches property initializer)");
        Assert.Equal(1500, config.SessionTtlSeconds);
        Assert.Equal(2, config.RateLimitMaxConcurrentPerDomain);
        Assert.Contains("boats.com", config.ProtectedDomainsJson);
        Assert.StartsWith("Mozilla/5.0", config.CurrentChromeUaWindows);

        // Persisted
        var rows = await _context.AntiBotConfigurations.ToListAsync();
        Assert.True(rows.Count == 1, $"Get must persist exactly one config row; found {rows.Count}");
    }

    [Fact]
    public async Task GetAntiBotConfigurationAsync_ReturnsSameRow_OnSecondCall()
    {
        var first = await _sut.GetAntiBotConfigurationAsync();
        var second = await _sut.GetAntiBotConfigurationAsync();

        Assert.Equal(first.Id, second.Id);
        var rows = await _context.AntiBotConfigurations.ToListAsync();
        Assert.True(rows.Count == 1, $"Repeated Get calls must be idempotent — exactly one row should exist; found {rows.Count}");
    }

    [Fact]
    public async Task GetAntiBotConfigurationSafeAsync_ReturnsNull_WhenRowMissing()
    {
        // Safe variant does NOT create on miss — it's used by the Python
        // startup path and must tolerate an empty table.
        var config = await _sut.GetAntiBotConfigurationSafeAsync();
        Assert.Null(config); // Safe variant must NOT seed on miss — returning null is the contract the Python startup path relies on
    }

    [Fact]
    public async Task UpdateAntiBotConfigurationAsync_PartialUpdate_OnlyAppliesProvidedFields()
    {
        await _sut.GetAntiBotConfigurationAsync(); // seed defaults

        var req = new UpdateAntiBotConfigurationRequest
        {
            RateLimitMinDelayMs = 500,
            RateLimitMaxConcurrentPerDomain = 5,
            DefaultFetchStrategy = "ForceFlareSolverr"
            // All other fields left null → untouched
        };

        var updated = await _sut.UpdateAntiBotConfigurationAsync(req);

        Assert.Equal(500, updated.RateLimitMinDelayMs);
        Assert.Equal(5, updated.RateLimitMaxConcurrentPerDomain);
        Assert.Equal("ForceFlareSolverr", updated.DefaultFetchStrategy);
        // Untouched defaults still present
        Assert.Equal(4000, updated.RateLimitMaxDelayMs);
        Assert.Equal(1500, updated.SessionTtlSeconds);
    }

    [Fact]
    public async Task ResetAntiBotConfigurationToDefaultsAsync_ReplacesRow()
    {
        var original = await _sut.GetAntiBotConfigurationAsync();
        await _sut.UpdateAntiBotConfigurationAsync(new UpdateAntiBotConfigurationRequest
        {
            RateLimitMinDelayMs = 9999
        });

        var resetConfig = await _sut.ResetAntiBotConfigurationToDefaultsAsync();

        Assert.Equal(1500, resetConfig.RateLimitMinDelayMs);
        Assert.NotEqual(original.Id, resetConfig.Id); // new row inserted
        var rows = await _context.AntiBotConfigurations.ToListAsync();
        Assert.True(rows.Count == 1, $"Reset must leave exactly one config row (old replaced by new); found {rows.Count}");
    }

    [Fact]
    public async Task UpsertDomainStrategyAsync_InsertsNewRow_OnFirstSuccess()
    {
        var entry = await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "Boats.COM",
            NeedsFlareSolverr = true,
            UseProxy = false,
            LastProxyId = null,
            Success = true
        });

        Assert.Equal("boats.com", entry.Domain); // normalized — input "Boats.COM" must be lowercased on insert
        Assert.True(entry.NeedsFlareSolverr, "First-success upsert must persist NeedsFlareSolverr=true from the request");
        Assert.False(entry.UseProxy, "First-success upsert must persist UseProxy=false from the request");
        Assert.Equal(1, entry.SuccessCount);
        Assert.Equal(0, entry.FailureCount);
    }

    [Fact]
    public async Task UpsertDomainStrategyAsync_IncrementsCounters_OnSubsequentCalls()
    {
        await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "yachtworld.com",
            NeedsFlareSolverr = true,
            Success = true
        });
        await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "yachtworld.com",
            NeedsFlareSolverr = true,
            Success = true
        });
        var after = await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "yachtworld.com",
            Success = false
        });

        Assert.Equal(2, after.SuccessCount);
        Assert.Equal(1, after.FailureCount);
    }

    [Fact]
    public async Task UpsertDomainStrategyAsync_RejectsEmptyDomain()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest { Domain = "" }));
    }

    [Fact]
    public async Task GetDomainStrategiesAsync_EvictsRowsOlderThan24Hours()
    {
        await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "fresh.com",
            Success = true
        });
        await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "stale.com",
            Success = true
        });

        // Manually age out "stale.com"
        var stale = await _context.DomainStrategyCaches.FirstAsync(d => d.Domain == "stale.com");
        stale.UpdatedAt = DateTime.UtcNow.AddHours(-25);
        await _context.SaveChangesAsync();

        var strategies = await _sut.GetDomainStrategiesAsync();

        Assert.True(strategies.Count == 1, $"Eviction must leave only the fresh row in the returned strategies list; got {strategies.Count}");
        Assert.Equal("fresh.com", strategies[0].Domain);
        var staleRows = await _context.DomainStrategyCaches.Where(d => d.Domain == "stale.com").ToListAsync();
        Assert.True(staleRows.Count == 0, $"GetDomainStrategiesAsync must physically delete rows older than 24h; {staleRows.Count} stale rows remain");
    }

    [Fact]
    public async Task ClearDomainStrategiesForProxyAsync_RemovesOnlyTargetProxyRows()
    {
        await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "a.com",
            LastProxyId = 1,
            Success = true
        });
        await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "b.com",
            LastProxyId = 2,
            Success = true
        });
        await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "c.com",
            LastProxyId = 1,
            Success = true
        });

        var cleared = await _sut.ClearDomainStrategiesForProxyAsync(1);

        Assert.Equal(2, cleared);
        var remaining = await _context.DomainStrategyCaches.ToListAsync();
        Assert.True(remaining.Count == 1, $"Clear-by-proxy must remove only rows with LastProxyId=1 (a.com, c.com), leaving exactly one row (b.com); got {remaining.Count}");
        Assert.Equal("b.com", remaining[0].Domain);
    }

    [Fact]
    public async Task ClearAllDomainStrategiesAsync_RemovesEverything()
    {
        await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "a.com",
            Success = true
        });
        await _sut.UpsertDomainStrategyAsync(new UpsertDomainStrategyCacheRequest
        {
            Domain = "b.com",
            Success = true
        });

        var cleared = await _sut.ClearAllDomainStrategiesAsync();

        Assert.Equal(2, cleared);
        var remaining = await _context.DomainStrategyCaches.ToListAsync();
        Assert.True(remaining.Count == 0, $"ClearAll must remove every domain strategy row; {remaining.Count} remain");
    }
}
