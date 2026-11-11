#nullable enable
using System.Text.Json;
using SailNexus.DTOs.Enrichment;
using SailNexus.Monitoring;
using SailNexus.Services.Scrapers;
using StackExchange.Redis;

namespace SailNexus.Services.Enrichment;

/// <summary>
/// Background service that consumes <c>enrichment:results</c> from Redis and
/// drives BoatEnrichmentPipeline.ResumeAsync with the deserialized payload.
/// Messages that fail three delivery attempts are moved to the DLQ stream.
/// </summary>
public sealed class EnrichmentResultsConsumer : BackgroundService
{
    private const string PayloadField = "payload";
    private const string DlqReasonField = "dlq_reason";
    private const string DlqAtField = "dlq_at";
    private const int ReadBatchSize = 10;
    private const int PendingClaimBatchSize = 10;
    private const long StalePendingThresholdMs = 60_000;
    private static readonly TimeSpan ErrorBackoff = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan IdlePollDelay = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan ClaimInterval = TimeSpan.FromSeconds(60);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly IConnectionMultiplexer _redis;
    private readonly IServiceScopeFactory _scopes;
    private readonly IMetricsService _metrics;
    private readonly ILogger<EnrichmentResultsConsumer> _logger;
    private readonly string _consumerName;
    private DateTime _lastClaimAtUtc = DateTime.MinValue;

    public EnrichmentResultsConsumer(
        IConnectionMultiplexer redis,
        IServiceScopeFactory scopes,
        IMetricsService metrics,
        ILogger<EnrichmentResultsConsumer> logger)
    {
        _redis = redis;
        _scopes = scopes;
        _metrics = metrics;
        _logger = logger;
        _consumerName = $"{Environment.MachineName}-{Environment.ProcessId}";
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        _logger.LogInformation("EnrichmentResultsConsumer starting as {Consumer}", _consumerName);
        await EnsureConsumerGroupAsync();

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await ReadOnceAsync(ct);

                if (DateTime.UtcNow - _lastClaimAtUtc >= ClaimInterval)
                {
                    await ClaimStalePendingMessagesAsync(ct);
                    _lastClaimAtUtc = DateTime.UtcNow;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (RedisConnectionException ex)
            {
                _metrics.IncrementCounter(
                    ScraperIdempotencyService.RedisUnreachableMetric,
                    new[] { "service:enrichment-results-consumer", "op:read" });
                _logger.LogWarning(ex, "redis connection lost; backing off");
                await Task.Delay(ErrorBackoff, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "unhandled error in enrichment results consumer");
                await Task.Delay(ErrorBackoff, ct);
            }

            await Task.Delay(IdlePollDelay, ct);
        }

        _logger.LogInformation("EnrichmentResultsConsumer stopped");
    }

    private async Task EnsureConsumerGroupAsync()
    {
        var db = _redis.GetDatabase();
        try
        {
            await db.StreamCreateConsumerGroupAsync(
                EnrichmentStreams.ResultsStream,
                EnrichmentStreams.DotnetConsumerGroup,
                "0",
                createStream: true);
            _logger.LogDebug("created consumer group for {Stream}", EnrichmentStreams.ResultsStream);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP"))
        {
            // Pre-existing, fine.
        }
    }

    private async Task ReadOnceAsync(CancellationToken ct)
    {
        var db = _redis.GetDatabase();
        var entries = await db.StreamReadGroupAsync(
            EnrichmentStreams.ResultsStream,
            EnrichmentStreams.DotnetConsumerGroup,
            _consumerName,
            position: ">",
            count: ReadBatchSize);

        if (entries is null || entries.Length == 0) return;

        foreach (var entry in entries)
        {
            if (ct.IsCancellationRequested) break;
            await DispatchAsync(db, entry, ct);
        }
    }

    private async Task DispatchAsync(IDatabase db, StreamEntry entry, CancellationToken ct)
    {
        var payloadField = entry[PayloadField];
        if (payloadField.IsNullOrEmpty)
        {
            _logger.LogWarning("message {Id} missing payload field; acking and discarding", entry.Id);
            await db.StreamAcknowledgeAsync(
                EnrichmentStreams.ResultsStream, EnrichmentStreams.DotnetConsumerGroup, entry.Id);
            return;
        }

        EnrichmentResultPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<EnrichmentResultPayload>(
                payloadField.ToString(), JsonOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "malformed enrichment result payload {Id}; moving to DLQ", entry.Id);
            await MoveToDlqAsync(db, entry, "malformed json");
            return;
        }

        if (payload is null)
        {
            _logger.LogWarning("null enrichment result payload {Id}; moving to DLQ", entry.Id);
            await MoveToDlqAsync(db, entry, "null payload");
            return;
        }

        using var scope = _scopes.CreateScope();
        var pipeline = scope.ServiceProvider.GetRequiredService<IBoatEnrichmentPipeline>();

        try
        {
            await pipeline.ResumeAsync(payload.JobId, payload, ct);
            await db.StreamAcknowledgeAsync(
                EnrichmentStreams.ResultsStream, EnrichmentStreams.DotnetConsumerGroup, entry.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "failed to dispatch enrichment result for job {JobId}", payload.JobId);

            // Check how many times this message has been delivered. At the limit,
            // DLQ + ACK so the message does not loop forever.
            var pending = await db.StreamPendingMessagesAsync(
                EnrichmentStreams.ResultsStream,
                EnrichmentStreams.DotnetConsumerGroup,
                count: 1,
                consumerName: _consumerName,
                minId: entry.Id,
                maxId: entry.Id);

            var deliveryCount = pending.FirstOrDefault().DeliveryCount;
            if (deliveryCount >= EnrichmentStreams.MaxDeliveryAttempts)
            {
                await MoveToDlqAsync(db, entry, $"{deliveryCount} failed deliveries: {ex.Message}");
            }
            // Otherwise: do not ACK — the message will be redelivered on next read.
        }
    }

    private async Task MoveToDlqAsync(IDatabase db, StreamEntry entry, string reason)
    {
        var fields = entry.Values
            .Select(v => new NameValueEntry(v.Name, v.Value))
            .Concat(new[]
            {
                new NameValueEntry(DlqReasonField, reason),
                new NameValueEntry(DlqAtField, DateTime.UtcNow.ToString("o")),
            })
            .ToArray();

        await db.StreamAddAsync(
            EnrichmentStreams.DeadLetterStream,
            fields,
            maxLength: EnrichmentStreams.MaxStreamLength,
            useApproximateMaxLength: true);

        await db.StreamAcknowledgeAsync(
            EnrichmentStreams.ResultsStream,
            EnrichmentStreams.DotnetConsumerGroup,
            entry.Id);
    }

    /// <summary>
    /// Reclaim pending entries idle longer than <see cref="StalePendingThresholdMs"/>.
    /// Defends against a worker crash mid-process: without this, an entry
    /// pulled by a now-dead consumer would sit pending forever. Runs every
    /// 60s (see <see cref="ClaimInterval"/>) on the same loop as ReadOnceAsync.
    /// Mirrors the XAUTOCLAIM pattern in ScraperStreamConsumerService.
    /// </summary>
    private async Task ClaimStalePendingMessagesAsync(CancellationToken ct)
    {
        var db = _redis.GetDatabase();

        try
        {
            var pendingInfo = await db.StreamPendingAsync(
                EnrichmentStreams.ResultsStream, EnrichmentStreams.DotnetConsumerGroup);

            if (pendingInfo.PendingMessageCount == 0) return;

            var lowestId = pendingInfo.LowestPendingMessageId;
            var highestId = pendingInfo.HighestPendingMessageId;

            var entries = await db.StreamRangeAsync(
                EnrichmentStreams.ResultsStream, lowestId, highestId, PendingClaimBatchSize);

            if (entries == null || entries.Length == 0) return;

            var ids = entries.Select(e => (RedisValue)e.Id.ToString()).ToArray();

            var claimed = await db.StreamClaimAsync(
                EnrichmentStreams.ResultsStream,
                EnrichmentStreams.DotnetConsumerGroup,
                _consumerName,
                minIdleTimeInMs: StalePendingThresholdMs,
                messageIds: ids);

            if (claimed.Length == 0) return;

            _logger.LogInformation(
                "Claimed {Count} stale pending enrichment results", claimed.Length);

            foreach (var entry in claimed)
            {
                if (ct.IsCancellationRequested) break;
                await DispatchAsync(db, entry, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "error reclaiming stale enrichment-result pending entries");
        }
    }
}
