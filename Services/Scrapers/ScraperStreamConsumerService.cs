using SailNexus.Monitoring;
using StackExchange.Redis;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Background service that reads typed envelopes from Redis Streams and
/// dispatches them via <see cref="IStreamMessageDispatcher"/>.
///
/// Every stream frame follows the envelope shape published by the Python
/// <c>RedisStreamPublisher</c>: flat Redis hash with <c>kind</c>,
/// <c>run_id</c>, optional <c>scraper_id</c>, <c>correlation_id</c>,
/// <c>occurred_at</c>, <c>timestamp</c>, <c>payload</c> (JSON or gzip+
/// base64 when <c>payload_compressed == "1"</c>).
///
/// Consumer-group delivery gives at-least-once semantics; idempotency is
/// enforced by <see cref="IScraperIdempotencyService"/> keyed on
/// (stream, message id). Terminal status transitions additionally clear
/// the per-run cancellation key (owned by
/// <see cref="StreamMessageDispatcher"/>).
///
/// Note: <c>scraper:progress</c> and <c>scraper:heartbeat</c> are
/// fire-and-forget on the publisher side; progress is NOT read here
/// (historical behavior), heartbeats are owned by
/// <c>HeartbeatMonitorService</c>. Do not add them to
/// <see cref="AckRequiredStreams"/>.
///
/// T-0688 Wave D: dispatch logic moved to <see cref="IStreamMessageDispatcher"/>
/// — this class now owns only the polling loop, ACK/idempotency, DLQ, and
/// XAUTOCLAIM behavior.
/// </summary>
public sealed class ScraperStreamConsumerService : BackgroundService
{
    // Stream keys — mirror scraper_service/streams/stream_constants.py
    public const string StreamStatus = "scraper:status";
    public const string StreamProgress = "scraper:progress";
    public const string StreamListings = "scraper:listings";
    public const string StreamSemantic = "scraper:semantic";
    public const string StreamHeartbeat = "scraper:heartbeat";
    public const string StreamErrors = "scraper:errors";
    public const string StreamEnrichment = "scraper:enrichment";
    public const string StreamFixture = "scraper:fixture";
    public const string StreamWorker = "scraper:worker";
    public const string StreamLearningRules = "scraper:learning_rules";
    public const string ConsumerGroup = "scraper-dotnet-consumer";

    // Polling and claiming configuration
    private const int PollDelayMs = 100;
    private const int ErrorBackoffMs = 1000;
    private const int ReadBatchSize = 10;
    private const long StalePendingThresholdMs = 60_000;
    private const int PendingClaimBatchSize = 10;

    // Poison-message handling: after this many failed deliveries we move the
    // entry to <stream>:dlq and ACK so it stops looping forever.
    internal const int MaxDeliveryAttempts = 3;
    internal const int MaxStreamLength = 1_000_000;
    internal const string DlqSuffix = ":dlq";

    private static readonly string[] AckRequiredStreams =
    {
        StreamStatus,
        StreamListings,
        StreamSemantic,
        StreamErrors,
        StreamEnrichment,
        StreamFixture,
        StreamWorker,
        StreamLearningRules,
    };

    private readonly IConnectionMultiplexer _redis;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IScraperIdempotencyService _idempotency;
    private readonly IMetricsService _metrics;
    private readonly ILogger<ScraperStreamConsumerService> _logger;
    private readonly string _consumerName;

    public ScraperStreamConsumerService(
        IConnectionMultiplexer redis,
        IServiceScopeFactory scopeFactory,
        IScraperIdempotencyService idempotency,
        IMetricsService metrics,
        ILogger<ScraperStreamConsumerService> logger)
    {
        _redis = redis ?? throw new ArgumentNullException(nameof(redis));
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _idempotency = idempotency ?? throw new ArgumentNullException(nameof(idempotency));
        _metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _consumerName = $"{Environment.MachineName}-{Environment.ProcessId}";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "ScraperStreamConsumerService starting with consumer name: {ConsumerName}",
            _consumerName);

        await EnsureConsumerGroupsExistAsync();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReadAndProcessMessagesAsync(stoppingToken);
                await ClaimStalePendingMessagesAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (RedisConnectionException ex)
            {
                _metrics.IncrementCounter(
                    ScraperIdempotencyService.RedisUnreachableMetric,
                    new[] { "service:scraper-stream-consumer", "op:read" });
                _logger.LogWarning(ex, "Redis connection lost. Backing off before retry");
                await SafeDelay(ErrorBackoffMs, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in stream consumer loop");
                await SafeDelay(ErrorBackoffMs, stoppingToken);
            }

            await SafeDelay(PollDelayMs, stoppingToken);
        }

        _logger.LogInformation("ScraperStreamConsumerService stopped");
    }

    internal async Task EnsureConsumerGroupsExistAsync()
    {
        var db = _redis.GetDatabase();

        foreach (var stream in AckRequiredStreams)
        {
            try
            {
                await db.StreamCreateConsumerGroupAsync(
                    stream, ConsumerGroup, "0", createStream: true);

                _logger.LogDebug("Created consumer group {Group} for stream {Stream}", ConsumerGroup, stream);
            }
            catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP"))
            {
                _logger.LogDebug(
                    "Consumer group {Group} already exists for stream {Stream}",
                    ConsumerGroup, stream);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to create consumer group {Group} for stream {Stream}. Will retry on next loop",
                    ConsumerGroup, stream);
            }
        }
    }

    internal async Task ReadAndProcessMessagesAsync(CancellationToken stoppingToken)
    {
        var db = _redis.GetDatabase();

        foreach (var stream in AckRequiredStreams)
        {
            if (stoppingToken.IsCancellationRequested)
                break;

            try
            {
                var entries = await db.StreamReadGroupAsync(
                    stream, ConsumerGroup, _consumerName,
                    position: ">",
                    count: ReadBatchSize);

                if (entries == null || entries.Length == 0)
                    continue;

                foreach (var entry in entries)
                {
                    if (stoppingToken.IsCancellationRequested)
                        break;

                    await ProcessMessageAsync(db, stream, entry, stoppingToken);
                }
            }
            catch (RedisServerException ex) when (ex.Message.Contains("NOGROUP"))
            {
                _logger.LogWarning(
                    "Consumer group {Group} not found for stream {Stream}. Re-creating",
                    ConsumerGroup, stream);
                await EnsureConsumerGroupsExistAsync();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reading from stream {Stream}", stream);
            }
        }
    }

    internal async Task ProcessMessageAsync(
        IDatabase db, string stream, StreamEntry entry, CancellationToken stoppingToken)
    {
        var messageId = entry.Id.ToString();

        try
        {
            if (await _idempotency.IsProcessedAsync(stream, messageId))
            {
                _logger.LogDebug("Skipping duplicate message {MessageId} on {Stream}", messageId, stream);
                await db.StreamAcknowledgeAsync(stream, ConsumerGroup, entry.Id);
                return;
            }

            var fields = ParseStreamEntry(entry);

            using (var scope = _scopeFactory.CreateScope())
            {
                var dispatcher = scope.ServiceProvider.GetRequiredService<IStreamMessageDispatcher>();
                await dispatcher.DispatchAsync(stream, fields, stoppingToken);
            }

            await _idempotency.MarkProcessedAsync(stream, messageId);
            await db.StreamAcknowledgeAsync(stream, ConsumerGroup, entry.Id);

            _logger.LogDebug("Successfully processed message {MessageId} on {Stream}", messageId, stream);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Track delivery count. If we've exceeded the poison-message
            // threshold, DLQ + ACK so this entry stops looping forever.
            // Otherwise leave un-ACKed; XAUTOCLAIM will redeliver it.
            var deliveryCount = await GetDeliveryCountAsync(db, stream, entry.Id);

            if (deliveryCount >= MaxDeliveryAttempts)
            {
                _logger.LogError(
                    ex,
                    "Message {MessageId} on {Stream} exceeded {Max} delivery attempts. Moving to DLQ",
                    messageId, stream, MaxDeliveryAttempts);

                await MoveToDlqAsync(db, stream, entry,
                    $"{deliveryCount} failed deliveries: {ex.Message}");
            }
            else
            {
                _logger.LogError(
                    ex,
                    "Failed to process message {MessageId} on {Stream} (attempt {Attempt}/{Max}). Message will be retried",
                    messageId, stream, deliveryCount, MaxDeliveryAttempts);
            }
        }
    }

    private async Task MoveToDlqAsync(
        IDatabase db, string stream, StreamEntry entry, string reason)
    {
        try
        {
            var fields = entry.Values
                .Select(v => new NameValueEntry(v.Name, v.Value))
                .Concat(new[]
                {
                    new NameValueEntry("dlq_reason", reason),
                    new NameValueEntry("dlq_source_stream", stream),
                    new NameValueEntry("dlq_source_id", entry.Id.ToString()),
                    new NameValueEntry("dlq_at", DateTime.UtcNow.ToString("o")),
                })
                .ToArray();

            await db.StreamAddAsync(
                stream + DlqSuffix,
                fields,
                maxLength: MaxStreamLength,
                useApproximateMaxLength: true);

            await db.StreamAcknowledgeAsync(stream, ConsumerGroup, entry.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to move message {MessageId} from {Stream} to DLQ. Message will remain pending",
                entry.Id, stream);
        }
    }

    private static async Task<long> GetDeliveryCountAsync(
        IDatabase db, string stream, RedisValue entryId)
    {
        try
        {
            var pending = await db.StreamPendingMessagesAsync(
                stream, ConsumerGroup,
                count: 1,
                consumerName: RedisValue.Null,
                minId: entryId,
                maxId: entryId);

            return pending.FirstOrDefault().DeliveryCount;
        }
        catch
        {
            return 0;
        }
    }

    internal async Task ClaimStalePendingMessagesAsync(CancellationToken stoppingToken)
    {
        var db = _redis.GetDatabase();

        foreach (var stream in AckRequiredStreams)
        {
            if (stoppingToken.IsCancellationRequested)
                break;

            try
            {
                var pendingInfo = await db.StreamPendingAsync(stream, ConsumerGroup);

                if (pendingInfo.PendingMessageCount == 0)
                    continue;

                var lowestId = pendingInfo.LowestPendingMessageId;
                var highestId = pendingInfo.HighestPendingMessageId;

                var pendingIds = await GetPendingMessageIdsAsync(db, stream, lowestId, highestId);

                if (pendingIds.Length == 0)
                    continue;

                var claimed = await db.StreamClaimAsync(
                    stream, ConsumerGroup, _consumerName,
                    minIdleTimeInMs: StalePendingThresholdMs,
                    messageIds: pendingIds);

                if (claimed.Length > 0)
                {
                    _logger.LogInformation(
                        "Claimed {Count} stale pending messages from stream {Stream}",
                        claimed.Length, stream);

                    foreach (var entry in claimed)
                    {
                        if (stoppingToken.IsCancellationRequested)
                            break;

                        await ProcessMessageAsync(db, stream, entry, stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error claiming stale messages from stream {Stream}", stream);
            }
        }
    }

    private static async Task<RedisValue[]> GetPendingMessageIdsAsync(
        IDatabase db, string stream, RedisValue lowestId, RedisValue highestId)
    {
        var entries = await db.StreamRangeAsync(stream, lowestId, highestId, PendingClaimBatchSize);

        if (entries == null || entries.Length == 0)
            return Array.Empty<RedisValue>();

        return entries.Select(e => (RedisValue)e.Id.ToString()).ToArray();
    }

    /// <summary>
    /// Public so tests can build the same field dictionary the dispatcher
    /// consumes. Kept as a static method on the consumer (rather than on
    /// the dispatcher) because the test suite already locks this in.
    /// </summary>
    public static Dictionary<string, string> ParseStreamEntry(StreamEntry entry)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var nv in entry.Values)
        {
            dict[nv.Name.ToString()] = nv.Value.ToString();
        }
        return dict;
    }

    private static async Task SafeDelay(int milliseconds, CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(milliseconds, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Swallow — caller checks the token
        }
    }
}
