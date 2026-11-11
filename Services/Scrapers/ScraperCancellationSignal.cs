using StackExchange.Redis;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Redis-backed implementation of <see cref="IScraperCancellationSignal"/>.
///
/// Key layout:
///   scraper:run:{runId}:cancel_requested  → value "1" (requested) or "ack" (acknowledged)
///
/// TTL: 24h — long enough to cover any reasonable run, short enough to
/// self-clean abandoned entries if <see cref="ClearAsync"/> is never called.
/// </summary>
public sealed class ScraperCancellationSignal : IScraperCancellationSignal
{
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<ScraperCancellationSignal> _logger;

    private static readonly TimeSpan KeyTtl = TimeSpan.FromHours(24);
    private const string ValueRequested = "1";
    private const string ValueAcknowledged = "ack";

    public ScraperCancellationSignal(
        IConnectionMultiplexer redis,
        ILogger<ScraperCancellationSignal> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    private static RedisKey Key(int runId) => $"scraper:run:{runId}:cancel_requested";

    public async Task RequestCancelAsync(int runId, CancellationToken ct = default)
    {
        var db = _redis.GetDatabase();
        await db.StringSetAsync(Key(runId), ValueRequested, KeyTtl);
        _logger.LogInformation("Cancellation requested for run {RunId}", runId);
    }

    public async Task<bool> IsCancelRequestedAsync(int runId, CancellationToken ct = default)
    {
        var db = _redis.GetDatabase();
        return await db.KeyExistsAsync(Key(runId));
    }

    public async Task AcknowledgeAsync(int runId, CancellationToken ct = default)
    {
        var db = _redis.GetDatabase();
        await db.StringSetAsync(Key(runId), ValueAcknowledged, KeyTtl);
        _logger.LogInformation("Cancellation acknowledged for run {RunId}", runId);
    }

    public async Task ClearAsync(int runId, CancellationToken ct = default)
    {
        var db = _redis.GetDatabase();
        var removed = await db.KeyDeleteAsync(Key(runId));
        if (removed)
        {
            _logger.LogDebug("Cancellation key cleared for run {RunId}", runId);
        }
    }
}
