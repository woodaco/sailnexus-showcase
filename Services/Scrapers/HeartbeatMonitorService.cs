using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using StackExchange.Redis;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Background service that reads from the Redis "scraper:heartbeat" stream and monitors active scraper runs.
/// If a running scraper doesn't send a heartbeat for 2 minutes, the run is marked as Failed
/// with ScraperErrorCode.HeartbeatTimeout.
///
/// Uses StreamReadAsync (fire-and-forget pattern, no consumer group) and tracks _lastReadId
/// to avoid re-reading old entries.
///
/// Registered as singleton AND hosted service so other services can inject it to call TrackRun/UntrackRun.
/// </summary>
public class HeartbeatMonitorService : BackgroundService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<HeartbeatMonitorService> _logger;

    // Track last heartbeat per run (thread-safe)
    private readonly ConcurrentDictionary<int, DateTime> _lastHeartbeats = new();

    // Configuration
    private static readonly TimeSpan HeartbeatTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);

    // Stream constants
    private const string HeartbeatStreamKey = "scraper:heartbeat";
    private const string RunIdFieldName = "run_id";
    private const int HeartbeatReadBatchSize = 100;

    // SignalR group/status constants
    private const string MonitoringGroup = "MonitoringGroup";
    private const string ScraperRunGroupPrefix = "ScraperRun_";
    private const string FailedStatus = "Failed";
    private const string HeartbeatTimeoutReason = "HeartbeatTimeout";

    // Redis stream sentinel — "0-0" means "from the beginning of the stream".
    private const string StreamStartId = "0-0";

    // Track our last read position in the heartbeat stream
    // Initialized to StreamStartId; on first run we skip to the stream's latest entry ID
    private RedisValue _lastReadId = StreamStartId;
    private bool _initialized;

    public HeartbeatMonitorService(
        IConnectionMultiplexer redis,
        IServiceScopeFactory scopeFactory,
        ILogger<HeartbeatMonitorService> logger)
    {
        _redis = redis ?? throw new ArgumentNullException(nameof(redis));
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("HeartbeatMonitorService started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // 1. Read new heartbeats from Redis stream (fire-and-forget, no consumer group)
                await ReadHeartbeatsAsync();

                // 2. Check for timed-out runs
                await CheckForTimedOutRunsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal shutdown — exit cleanly
                break;
            }
            catch (RedisConnectionException ex)
            {
                _logger.LogWarning(ex, "Redis connection unavailable in heartbeat monitor, will retry");
            }
            catch (RedisTimeoutException ex)
            {
                _logger.LogWarning(ex, "Redis timeout in heartbeat monitor, will retry");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in heartbeat monitor loop");
            }

            try
            {
                await Task.Delay(CheckInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("HeartbeatMonitorService stopped");
    }

    /// <summary>
    /// Read new heartbeat entries from the Redis stream since our last read position.
    /// </summary>
    internal async Task ReadHeartbeatsAsync()
    {
        var db = _redis.GetDatabase();

        // On first call, skip to the end of the stream so we don't process stale heartbeats
        if (!_initialized)
        {
            _initialized = true;
            try
            {
                var info = await db.StreamInfoAsync(HeartbeatStreamKey);
                if (info.Length > 0)
                {
                    _lastReadId = info.LastEntry.Id;
                    _logger.LogDebug("Heartbeat stream initialized at position {LastId}", _lastReadId);
                    return;
                }
            }
            catch (RedisServerException)
            {
                // Stream doesn't exist yet - start from beginning, will be created on first heartbeat
                _logger.LogDebug("Heartbeat stream does not exist yet, will read from start when created");
                return;
            }
        }

        var entries = await db.StreamReadAsync(HeartbeatStreamKey, _lastReadId, count: HeartbeatReadBatchSize);

        if (entries == null || entries.Length == 0)
            return;

        foreach (var entry in entries)
        {
            _lastReadId = entry.Id;

            var runIdValue = entry.Values.FirstOrDefault(v => v.Name == RunIdFieldName);
            if (runIdValue.Name.IsNullOrEmpty)
                continue;

            var runIdStr = runIdValue.Value.ToString();
            if (int.TryParse(runIdStr, out var runId))
            {
                // Only update heartbeat for runs that were explicitly registered via TrackRun().
                // Stale or unknown run IDs in the Redis stream are ignored to prevent
                // phantom timeout errors for runs that don't exist in the database.
                if (_lastHeartbeats.ContainsKey(runId))
                {
                    _lastHeartbeats[runId] = DateTime.UtcNow;
                    _logger.LogDebug("Heartbeat received for run {RunId}", runId);
                }
                else
                {
                    _logger.LogDebug("Ignoring heartbeat for untracked run {RunId}", runId);
                }
            }
        }
    }

    internal async Task CheckForTimedOutRunsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var timedOutRuns = _lastHeartbeats
            .Where(kv => now - kv.Value > HeartbeatTimeout)
            .Select(kv => kv.Key)
            .ToList();

        foreach (var runId in timedOutRuns)
        {
            // Remove from tracking regardless of DB update success
            _lastHeartbeats.TryRemove(runId, out _);

            _logger.LogWarning("Run {RunId} timed out — no heartbeat for {Timeout}", runId, HeartbeatTimeout);

            try
            {
                await MarkRunAsTimedOutAsync(runId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to mark timed-out run {RunId} as failed in database", runId);
            }
        }
    }

    private async Task MarkRunAsTimedOutAsync(int runId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var runRepo = scope.ServiceProvider.GetRequiredService<IScraperRunRepository>();
        var scraperRepo = scope.ServiceProvider.GetRequiredService<IScraperConfigurationRepository>();
        var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<ScraperHub>>();

        var run = await runRepo.GetByIdWithConfigurationAsync(runId);
        if (run == null)
        {
            _logger.LogWarning("Run {RunId} not found in database during heartbeat timeout processing", runId);
            return;
        }

        // Only fail runs that are still Running — don't touch completed/cancelled runs
        if (run.Status != ScraperRunStatus.Running)
        {
            _logger.LogDebug("Run {RunId} is no longer Running (status: {Status}), skipping timeout", runId, run.Status);
            return;
        }

        run.Status = ScraperRunStatus.Failed;
        run.EndTime = DateTime.UtcNow;
        run.ErrorMessage = $"Heartbeat timeout — no heartbeat received for {HeartbeatTimeout.TotalMinutes} minutes (error code: {(int)ScraperErrorCode.HeartbeatTimeout})";
        await runRepo.UpdateAsync(run);

        if (run.ScraperConfiguration != null)
        {
            run.ScraperConfiguration.Status = ScraperStatus.Idle;
            run.ScraperConfiguration.FailedRuns++;
            run.ScraperConfiguration.UpdatedAt = DateTime.UtcNow;
            await scraperRepo.UpdateAsync(run.ScraperConfiguration);
        }

        _logger.LogWarning("Run {RunId} marked as Failed due to heartbeat timeout (ScraperErrorCode: {ErrorCode})",
            runId, ScraperErrorCode.HeartbeatTimeout);

        // Broadcast failure via SignalR
        try
        {
            var scraperId = run.ScraperConfigurationId.ToString();
            var payload = new
            {
                runId,
                reason = HeartbeatTimeoutReason,
                errorCode = (int)ScraperErrorCode.HeartbeatTimeout,
                timestamp = DateTime.UtcNow
            };

            await hubContext.Clients.Group(MonitoringGroup).SendAsync(
                SignalRMethods.Scraper.ReceiveScraperStatusUpdate,
                scraperId,
                FailedStatus,
                payload,
                ct);

            await hubContext.Clients.Group($"{ScraperRunGroupPrefix}{runId}").SendAsync(
                SignalRMethods.Scraper.ReceiveScraperStatusUpdate,
                scraperId,
                FailedStatus,
                payload,
                ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast heartbeat timeout for run {RunId} via SignalR", runId);
        }
    }

    public void TrackRun(int runId)
    {
        _lastHeartbeats[runId] = DateTime.UtcNow;
        _logger.LogDebug("Now tracking heartbeats for run {RunId}", runId);
    }

    public void UntrackRun(int runId)
    {
        _lastHeartbeats.TryRemove(runId, out _);
        _logger.LogDebug("Stopped tracking heartbeats for run {RunId}", runId);
    }
    public int TrackedRunCount => _lastHeartbeats.Count;

    public bool IsTracking(int runId) => _lastHeartbeats.ContainsKey(runId);
}
