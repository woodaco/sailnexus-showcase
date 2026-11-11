using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Hubs;
using SailNexus.Models.Configuration;
using StackExchange.Redis;

namespace SailNexus.Services.Llm.Observability;

/// <summary>
/// Background service that reads the <c>llm:activity</c> Redis stream
/// (published by the Python <c>RedisStreamObserver</c>) and:
///
/// <list type="number">
///   <item>Applies the event to <see cref="ILlmActivityState"/>.</item>
///   <item>Persists terminal events (completed/failed/cancelled) to
///         <see cref="LlmRequestLog"/> with full audit columns
///         (Caller / CorrelationId / WorkerAttemptCount).</item>
///   <item>Fans out to <see cref="LlmActivityHub"/> groups
///         (<c>LlmAll</c>, <c>LlmServer:{id}</c>, <c>LlmCaller:{name}</c>).</item>
///   <item>Aggregates 1-minute roll-ups into <see cref="LlmActivityMinute"/>
///         every 60 s for the heatmap / 24h cost views.</item>
///   <item>Synthesises <c>request_failed(reason="lost")</c> events for
///         in-flight requests that age past the housekeeping TTL so
///         downstream clients clear the ghost UI.</item>
/// </list>
/// </summary>
public sealed class LlmActivityStreamConsumerService : BackgroundService
{
    internal const string StreamName = "llm:activity";
    internal const string ConsumerGroup = "dotnet-llm-activity";
    internal const string DlqStream = "llm:activity:dlq";

    private const int IdleBackoffMs = 250;
    private const int ActivePollDelayMs = 50;
    private const int ErrorBackoffMs = 1000;
    private const int ReadBatchSize = 64;
    private const long StalePendingThresholdMs = 60_000;
    private const int PendingClaimBatchSize = 32;
    private const int MaxDeliveryAttempts = 5;
    private const long DlqMaxLength = 10_000;

    private static readonly JsonDocumentOptions JsonOpts = new()
    {
        AllowTrailingCommas = true,
    };

    private readonly IConnectionMultiplexer _redis;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILlmActivityState _state;
    private readonly IHubContext<LlmActivityHub> _hub;
    private readonly ILogger<LlmActivityStreamConsumerService> _logger;
    private readonly ILlmActivityConsumerProbe _probe;
    private readonly string _consumerName;

    // Instance-scoped server-name cache so renames pick up on the next
    // topology refresh tick. Cleared at the top of every SeedTopologyAsync.
    private readonly Dictionary<int, string> _serverNameCache = new();
    private readonly SemaphoreSlim _serverNameCacheLock = new(1, 1);

    // 1-minute roll-up accumulator. Drains to LlmActivityMinutes every 60 s.
    private readonly object _rollupLock = new();
    private readonly Dictionary<(DateTime MinuteUtc, int ServerId), RollupBucket> _rollups = new();

    public LlmActivityStreamConsumerService(
        IConnectionMultiplexer redis,
        IServiceScopeFactory scopeFactory,
        ILlmActivityState state,
        IHubContext<LlmActivityHub> hub,
        ILogger<LlmActivityStreamConsumerService> logger,
        ILlmActivityConsumerProbe probe)
    {
        _redis = redis;
        _scopeFactory = scopeFactory;
        _state = state;
        _hub = hub;
        _logger = logger;
        _probe = probe;
        _consumerName = probe.ConsumerName;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "LlmActivityStreamConsumerService starting (consumer={Consumer}, stream={Stream})",
            _consumerName, StreamName);

        await EnsureConsumerGroupAsync();
        await SeedTopologyAsync(stoppingToken);

        // Background loops — sweep stale inflight, refresh topology, flush minute rollups.
        _ = Task.Run(() => HousekeepingLoopAsync(stoppingToken), stoppingToken);
        _ = Task.Run(() => TopologyRefreshLoopAsync(stoppingToken), stoppingToken);
        _ = Task.Run(() => MinuteRollupFlushLoopAsync(stoppingToken), stoppingToken);

        _probe.MarkMainLoopRunning(true);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processed = 0;
                processed += await ClaimAndProcessStaleAsync(stoppingToken);
                processed += await ReadAndProcessAsync(stoppingToken);
                await Task.Delay(processed > 0 ? ActivePollDelayMs : IdleBackoffMs, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (RedisConnectionException ex)
            {
                _logger.LogWarning(ex, "Redis connection lost; backing off");
                await SafeDelay(ErrorBackoffMs, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in LLM activity consumer loop");
                await SafeDelay(ErrorBackoffMs, stoppingToken);
            }
        }

        _probe.MarkMainLoopRunning(false);
        _logger.LogInformation("LlmActivityStreamConsumerService stopping; final flush");
        try
        {
            await FlushRollupsAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            // Best-effort terminal flush on shutdown — we've already left the
            // consumer loop, so any failure here is one-time and not worth
            // rethrowing (would abort the host shutdown). Log so it shows up
            // in the shutdown trail.
            _logger.LogWarning(ex, "Final LLM activity rollup flush failed during shutdown");
        }
    }

    private async Task EnsureConsumerGroupAsync()
    {
        var db = _redis.GetDatabase();
        try
        {
            await db.StreamCreateConsumerGroupAsync(
                StreamName, ConsumerGroup, "0", createStream: true);
            _logger.LogDebug("Created consumer group {Group}", ConsumerGroup);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP"))
        {
            // Already exists — fine.
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to create consumer group {Group}", ConsumerGroup);
        }
    }

    private async Task<int> ReadAndProcessAsync(CancellationToken ct)
    {
        var db = _redis.GetDatabase();
        StreamEntry[] entries;
        try
        {
            entries = await db.StreamReadGroupAsync(
                StreamName, ConsumerGroup, _consumerName,
                position: ">", count: ReadBatchSize);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("NOGROUP"))
        {
            await EnsureConsumerGroupAsync();
            return 0;
        }

        if (entries is null || entries.Length == 0)
            return 0;

        foreach (var e in entries)
        {
            if (ct.IsCancellationRequested)
                break;
            await ProcessOneAsync(db, e, ct);
        }
        return entries.Length;
    }

    /// <summary>
    /// XAUTOCLAIM reclaims messages idle &gt; <see cref="StalePendingThresholdMs"/>
    /// from dead consumers and processes them right away. Without this
    /// follow-up the stream's pending list grows unboundedly.
    /// </summary>
    private async Task<int> ClaimAndProcessStaleAsync(CancellationToken ct)
    {
        var db = _redis.GetDatabase();
        try
        {
            var result = await db.ExecuteAsync(
                "XAUTOCLAIM",
                StreamName,
                ConsumerGroup,
                _consumerName,
                StalePendingThresholdMs,
                "0-0",
                "COUNT",
                PendingClaimBatchSize);

            if (result.IsNull)
                return 0;

            // XAUTOCLAIM reply: [next-cursor, [entries...], [deleted-ids...]]
            var outer = (RedisResult[]?)result;
            if (outer is null || outer.Length < 2)
                return 0;

            var entriesPart = outer[1];
            if (entriesPart.IsNull)
                return 0;
            var entryArr = (RedisResult[]?)entriesPart;
            if (entryArr is null || entryArr.Length == 0)
                return 0;

            var processed = 0;
            foreach (var raw in entryArr)
            {
                if (ct.IsCancellationRequested)
                    break;
                if (raw.IsNull)
                    continue;
                var parts = (RedisResult[]?)raw;
                if (parts is null || parts.Length < 2)
                    continue;
                var id = (string?)parts[0];
                if (string.IsNullOrEmpty(id))
                    continue;
                var fields = (RedisResult[]?)parts[1];
                if (fields is null)
                    continue;

                // Re-shape into a StreamEntry-equivalent for ProcessOneAsync.
                var nv = ParseFieldArray(fields);
                var entry = new StreamEntry(id, nv);
                LlmActivityMetrics.XAutoClaimTotal.Inc();
                await ProcessOneAsync(db, entry, ct);
                processed++;
            }
            return processed;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "XAUTOCLAIM failed");
            return 0;
        }
    }

    private static NameValueEntry[] ParseFieldArray(RedisResult[] flatFields)
    {
        // Redis returns fields as flat [name, value, name, value, …].
        var pairs = new List<NameValueEntry>(flatFields.Length / 2);
        for (var i = 0; i + 1 < flatFields.Length; i += 2)
        {
            var name = (string?)flatFields[i] ?? string.Empty;
            var value = (string?)flatFields[i + 1] ?? string.Empty;
            pairs.Add(new NameValueEntry(name, value));
        }
        return pairs.ToArray();
    }

    private async Task ProcessOneAsync(IDatabase db, StreamEntry entry, CancellationToken ct)
    {
        var messageId = entry.Id.ToString();
        try
        {
            var env = ParseEnvelope(entry);
            if (env is null)
            {
                LlmActivityMetrics.EventsTotal.WithLabels("unknown", "malformed").Inc();
                await db.StreamAcknowledgeAsync(StreamName, ConsumerGroup, entry.Id);
                return;
            }

            var mutated = _state.Apply(env);
            if (mutated)
            {
                LlmActivityMetrics.EventsTotal.WithLabels(env.Kind, "applied").Inc();

                if (ActivityEventKinds.IsTerminal(env.Kind))
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    await PersistTerminalAsync(env, ct);
                    LlmActivityMetrics.PersistDurationSeconds.Observe(sw.Elapsed.TotalSeconds);
                    AccumulateRollup(env);
                }
                if (env.Kind == ActivityEventKinds.ServerLoadUpdate)
                {
                    AccumulateLoadRollup(env);
                }

                if (LlmActivityHub.HasAnySubscribers)
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    await FanOutAsync(env);
                    LlmActivityMetrics.FanoutDurationSeconds.Observe(sw.Elapsed.TotalSeconds);
                }
            }
            else
            {
                // Apply returned false → dedup'd or filtered. Recording this
                // separately makes it obvious in dashboards when an upstream
                // bug is republishing the same event id in a loop.
                LlmActivityMetrics.EventsTotal.WithLabels(env.Kind, "dedup").Inc();
            }

            // Reactively expose the live subscriber count so the metrics
            // scrape always reflects current hub state, not stale snapshots.
            LlmActivityMetrics.HubSubscribers.WithLabels("all").Set(LlmActivityHub.AllSubscriberCount);
            LlmActivityMetrics.HubSubscribers.WithLabels("server").Set(LlmActivityHub.ServerSubscriberCount);
            LlmActivityMetrics.HubSubscribers.WithLabels("caller").Set(LlmActivityHub.CallerSubscriberCount);

            await db.StreamAcknowledgeAsync(StreamName, ConsumerGroup, entry.Id);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var deliveryCount = await GetDeliveryCountAsync(db, entry.Id);
            if (deliveryCount >= MaxDeliveryAttempts)
            {
                _logger.LogError(
                    ex, "LLM activity message {Id} exceeded {Max} attempts; DLQ",
                    messageId, MaxDeliveryAttempts);
                await MoveToDlqAsync(db, entry, ex.Message);
                LlmActivityMetrics.DlqTotal.Inc();
                LlmActivityMetrics.EventsTotal.WithLabels("unknown", "dlq").Inc();
                await db.StreamAcknowledgeAsync(StreamName, ConsumerGroup, entry.Id);
            }
            else
            {
                _logger.LogDebug(
                    ex, "LLM activity message {Id} failed (attempt {N}/{Max}); will retry",
                    messageId, deliveryCount, MaxDeliveryAttempts);
                LlmActivityMetrics.EventsTotal.WithLabels("unknown", "retry").Inc();
            }
        }
    }

    private static ActivityEventEnvelope? ParseEnvelope(StreamEntry entry)
    {
        string? GetField(string name)
        {
            foreach (var v in entry.Values)
            {
                if (v.Name == name)
                    return v.Value.ToString();
            }
            return null;
        }

        var kind = GetField("kind");
        if (string.IsNullOrEmpty(kind))
            return null;

        var version = GetField("v") ?? "1";
        var eventId = GetField("id") ?? entry.Id.ToString();
        var tsNsStr = GetField("ts_ns") ?? "0";
        _ = long.TryParse(tsNsStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tsNs);
        var occurredStr = GetField("occurred_at");

        // Force UTC parsing — RoundtripKind preserves the offset from the
        // ISO-8601 string, then ToUniversalTime() normalizes. Falling back
        // to AssumeUniversal handles unsuffixed strings deterministically.
        DateTime occurred;
        if (DateTime.TryParse(
                occurredStr,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var dt))
        {
            occurred = dt;
        }
        else
        {
            occurred = DateTime.UtcNow;
        }

        int? serverId = null;
        var sidStr = GetField("server_id");
        if (!string.IsNullOrEmpty(sidStr) && int.TryParse(sidStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sid))
            serverId = sid;

        var requestId = GetField("request_id");
        if (string.IsNullOrEmpty(requestId))
            requestId = null;

        var payloadStr = GetField("payload") ?? "{}";
        JsonElement payload;
        try
        {
            using var doc = JsonDocument.Parse(payloadStr, JsonOpts);
            payload = doc.RootElement.Clone();
        }
        catch
        {
            using var doc = JsonDocument.Parse("{}");
            payload = doc.RootElement.Clone();
        }

        return new ActivityEventEnvelope(
            Version: version,
            EventId: eventId,
            TimestampNs: tsNs,
            OccurredAt: occurred,
            Kind: kind,
            ServerId: serverId,
            RequestId: requestId,
            Payload: payload);
    }

    private async Task FanOutAsync(ActivityEventEnvelope env)
    {
        try
        {
            var wire = new
            {
                version = env.Version,
                eventId = env.EventId,
                timestampNs = env.TimestampNs,
                occurredAt = env.OccurredAt,
                kind = env.Kind,
                serverId = env.ServerId,
                requestId = env.RequestId,
                payload = env.Payload,
            };

            await _hub.Clients.Group("LlmAll").SendAsync(
                SignalRMethods.LlmActivity.ActivityEvent, wire);

            if (env.ServerId is int sid)
            {
                await _hub.Clients.Group($"LlmServer:{sid}").SendAsync(
                    SignalRMethods.LlmActivity.ActivityEvent, wire);
            }

            if (env.Payload.ValueKind == JsonValueKind.Object
                && env.Payload.TryGetProperty("caller", out var callerEl)
                && callerEl.ValueKind == JsonValueKind.String)
            {
                var caller = callerEl.GetString();
                if (!string.IsNullOrEmpty(caller))
                {
                    var safe = caller.Length > 80 ? caller[..80] : caller;
                    await _hub.Clients.Group($"LlmCaller:{safe}").SendAsync(
                        SignalRMethods.LlmActivity.ActivityEvent, wire);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "FanOut failed for kind={Kind}", env.Kind);
        }
    }

    private async Task PersistTerminalAsync(ActivityEventEnvelope env, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(env.RequestId))
            return;

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            var root = env.Payload;
            var success = env.Kind == ActivityEventKinds.RequestCompleted
                          && root.ValueKind == JsonValueKind.Object
                          && root.TryGetProperty("success", out var s)
                          && s.ValueKind == JsonValueKind.True;

            if (!Guid.TryParse(env.RequestId, out var requestGuid))
            {
                // Non-GUID correlation id — emit a synthesised GUID and
                // stash the raw value in CorrelationId so the audit
                // still traces back to the request from the originating
                // subsystem.
                requestGuid = Guid.NewGuid();
            }

            var existing = await db.LlmRequestLogs
                .FirstOrDefaultAsync(r => r.RequestId == requestGuid, ct);

            var serverName = await ResolveServerNameAsync(db, env.ServerId, ct);
            var caller = TryGetString(root, "caller");
            var correlation = TryGetString(root, "correlation_id") ?? env.RequestId;
            var attempts = TryGetInt(root, "router_failover_count") is int fc ? fc + 1 : (int?)null;

            if (existing is null)
            {
                var row = new LlmRequestLog
                {
                    RequestId = requestGuid,
                    ServerId = env.ServerId,
                    ServerUrl = string.Empty,
                    ServerName = serverName,
                    RequestTimestamp = env.OccurredAt,
                    Model = TryGetString(root, "model") ?? string.Empty,
                    OperationType = TryGetString(root, "op") ?? "generate",
                    Success = success,
                    ResponseTimestamp = env.OccurredAt,
                    PromptTokens = TryGetInt(root, "prompt_tokens"),
                    CompletionTokens = TryGetInt(root, "completion_tokens"),
                    TotalTokens = TryGetInt(root, "total_tokens"),
                    TotalDurationMs = TryGetDouble(root, "total_ms"),
                    QueueWaitMs = TryGetDouble(root, "queue_wait_ms"),
                    ResponsePreview = TryGetString(root, "response_preview"),
                    Caller = caller,
                    CorrelationId = correlation,
                    WorkerAttemptCount = attempts,
                    ErrorMessage = env.Kind == ActivityEventKinds.RequestFailed
                                        ? TryGetString(root, "message")
                                        : null,
                    ErrorCode = env.Kind switch
                    {
                        ActivityEventKinds.RequestCancelled => "cancelled",
                        ActivityEventKinds.RequestFailed => TryGetString(root, "kind"),
                        _ => null,
                    },
                };

                db.LlmRequestLogs.Add(row);
            }
            else
            {
                existing.Success = success;
                existing.ResponseTimestamp = env.OccurredAt;
                existing.PromptTokens ??= TryGetInt(root, "prompt_tokens");
                existing.CompletionTokens ??= TryGetInt(root, "completion_tokens");
                existing.TotalTokens ??= TryGetInt(root, "total_tokens");
                existing.TotalDurationMs ??= TryGetDouble(root, "total_ms");
                existing.QueueWaitMs ??= TryGetDouble(root, "queue_wait_ms");
                existing.ResponsePreview ??= TryGetString(root, "response_preview");
                existing.Caller ??= caller;
                existing.CorrelationId ??= correlation;
                existing.WorkerAttemptCount ??= attempts;
                if (string.IsNullOrEmpty(existing.ServerName))
                    existing.ServerName = serverName;
                if (!success)
                {
                    existing.ErrorMessage ??= TryGetString(root, "message");
                    existing.ErrorCode ??= env.Kind == ActivityEventKinds.RequestCancelled
                        ? "cancelled"
                        : TryGetString(root, "kind");
                }
            }

            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist terminal LLM event for {RequestId}", env.RequestId);
        }
    }

    private async Task<string?> ResolveServerNameAsync(SailboatNexusContext db, int? serverId, CancellationToken ct)
    {
        if (serverId is not int sid)
            return null;
        await _serverNameCacheLock.WaitAsync(ct);
        try
        {
            if (_serverNameCache.TryGetValue(sid, out var cached))
                return cached;
            var name = await db.LlmServers
                .Where(s => s.Id == sid)
                .Select(s => s.Name)
                .FirstOrDefaultAsync(ct);
            if (!string.IsNullOrEmpty(name))
                _serverNameCache[sid] = name;
            return name;
        }
        finally
        {
            _serverNameCacheLock.Release();
        }
    }

    private static async Task<long> GetDeliveryCountAsync(IDatabase db, RedisValue entryId)
    {
        try
        {
            var pending = await db.StreamPendingMessagesAsync(
                StreamName, ConsumerGroup,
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

    private async Task MoveToDlqAsync(IDatabase db, StreamEntry entry, string reason)
    {
        try
        {
            var fields = entry.Values
                .Select(v => new NameValueEntry(v.Name, v.Value))
                .Concat(new[] { new NameValueEntry("_dlq_reason", reason) })
                .ToArray();

            await db.StreamAddAsync(DlqStream, fields, maxLength: (int)DlqMaxLength, useApproximateMaxLength: true);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "DLQ move failed");
        }
    }

    private async Task SeedTopologyAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var servers = await db.LlmServers
                .AsNoTracking()
                .Where(s => s.IsEnabled)
                .Select(s => new LlmServerDescriptor(
                    s.Id, s.Name, s.Url, s.ServerType.ToString(), s.LoadedModels))
                .ToListAsync(ct);
            _state.SetServerRegistry(servers);

            // Invalidate the audit-write name cache so a rename in the DB
            // surfaces in the next persistence pass.
            await _serverNameCacheLock.WaitAsync(ct);
            try
            {
                _serverNameCache.Clear();
                foreach (var d in servers)
                {
                    if (!string.IsNullOrEmpty(d.Name))
                        _serverNameCache[d.ServerId] = d.Name;
                }
            }
            finally
            {
                _serverNameCacheLock.Release();
            }

            // Push the fresh topology to connected clients so the
            // dashboard server list refreshes on rename / add / remove
            // without a page reload.
            if (LlmActivityHub.HasAnySubscribers)
            {
                try
                {
                    await _hub.Clients.Group("LlmAll").SendAsync(
                        SignalRMethods.LlmActivity.RoutingTopology,
                        _state.GetTopologySnapshot(),
                        ct);
                }
                catch (Exception bex)
                {
                    _logger.LogDebug(bex, "topology broadcast failed");
                }
            }

            _probe.RecordTopologySeed(servers.Count);
            _logger.LogDebug("Seeded LlmActivityState topology with {N} servers", servers.Count);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Topology seed failed");
            _probe.RecordHousekeepingError($"topology-seed: {ex.Message}");
        }
    }

    private async Task TopologyRefreshLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(2), ct);
                await SeedTopologyAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Topology refresh tick failed");
            }
        }
    }

    private async Task HousekeepingLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), ct);
                var swept = _state.SweepStaleInflight(TimeSpan.FromMinutes(10));
                if (swept.Count > 0)
                {
                    _logger.LogInformation(
                        "Swept {N} stale in-flight LLM requests; synthesising failed events",
                        swept.Count);
                    foreach (var id in swept)
                    {
                        await SynthesiseLostRequestAsync(id);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Housekeeping tick failed");
            }
        }
    }

    /// <summary>
    /// Build a synthetic <c>request_failed</c> envelope for a swept inflight
    /// request, push it through Apply (no-op on inflight which is already
    /// removed) and broadcast it so clients clear their UI.
    /// </summary>
    private async Task SynthesiseLostRequestAsync(string requestId)
    {
        try
        {
            using var doc = JsonDocument.Parse("""{"kind":"lost","message":"request timed out without a terminal event"}""");
            var payload = doc.RootElement.Clone();
            var env = new ActivityEventEnvelope(
                Version: "1",
                EventId: $"synth-lost-{Guid.NewGuid():N}",
                TimestampNs: DateTime.UtcNow.Ticks,
                OccurredAt: DateTime.UtcNow,
                Kind: ActivityEventKinds.RequestFailed,
                ServerId: null,
                RequestId: requestId,
                Payload: payload);
            _state.Apply(env);
            LlmActivityMetrics.SynthLostTotal.Inc();
            if (LlmActivityHub.HasAnySubscribers)
                await FanOutAsync(env);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "synth lost-request failed");
        }
    }

    // ── minute roll-ups ────────────────────────────────────────

    private void AccumulateRollup(ActivityEventEnvelope env)
    {
        var sid = env.ServerId ?? 0;
        if (sid == 0)
            return;
        var minute = new DateTime(
            env.OccurredAt.Year, env.OccurredAt.Month, env.OccurredAt.Day,
            env.OccurredAt.Hour, env.OccurredAt.Minute, 0,
            DateTimeKind.Utc);

        var root = env.Payload;
        var totalMs = TryGetDouble(root, "total_ms") ?? 0;
        var queueWait = TryGetDouble(root, "queue_wait_ms") ?? 0;
        var totalTokens = TryGetInt(root, "total_tokens") ?? 0;
        var failed = env.Kind != ActivityEventKinds.RequestCompleted
                     || !(root.ValueKind == JsonValueKind.Object
                          && root.TryGetProperty("success", out var s)
                          && s.ValueKind == JsonValueKind.True);

        lock (_rollupLock)
        {
            var key = (minute, sid);
            if (!_rollups.TryGetValue(key, out var b))
            {
                b = new RollupBucket();
                _rollups[key] = b;
            }
            b.RequestCount++;
            if (failed)
                b.FailureCount++;
            b.TotalTokens += totalTokens;
            b.SumGenerationMs += totalMs;
            b.SumQueueWaitMs += queueWait;
        }
    }

    private void AccumulateLoadRollup(ActivityEventEnvelope env)
    {
        var sid = env.ServerId ?? 0;
        if (sid == 0)
            return;
        var minute = new DateTime(
            env.OccurredAt.Year, env.OccurredAt.Month, env.OccurredAt.Day,
            env.OccurredAt.Hour, env.OccurredAt.Minute, 0,
            DateTimeKind.Utc);
        var root = env.Payload;
        var cpu = TryGetDouble(root, "cpu_pct") ?? 0;
        var gpu = TryGetDouble(root, "gpu_pct") ?? 0;

        lock (_rollupLock)
        {
            var key = (minute, sid);
            if (!_rollups.TryGetValue(key, out var b))
            {
                b = new RollupBucket();
                _rollups[key] = b;
            }
            if (cpu > b.MaxCpuPct)
                b.MaxCpuPct = cpu;
            if (gpu > b.MaxGpuPct)
                b.MaxGpuPct = gpu;
        }
    }

    private async Task MinuteRollupFlushLoopAsync(CancellationToken ct)
    {
        // Flush every 60s. We flush only buckets whose minute is strictly
        // in the past — the current minute keeps accumulating.
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(60), ct);
                await FlushRollupsAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Minute rollup flush failed");
            }
        }
    }

    private async Task FlushRollupsAsync(CancellationToken ct)
    {
        var nowMinute = TruncateToMinute(DateTime.UtcNow);
        List<KeyValuePair<(DateTime MinuteUtc, int ServerId), RollupBucket>> toFlush;
        int pendingAfter;
        lock (_rollupLock)
        {
            toFlush = _rollups
                .Where(kvp => kvp.Key.MinuteUtc < nowMinute)
                .ToList();
            foreach (var kvp in toFlush)
                _rollups.Remove(kvp.Key);
            pendingAfter = _rollups.Count;
        }
        LlmActivityMetrics.RollupPending.Set(pendingAfter);
        _probe.RecordRollupPending(pendingAfter);
        if (toFlush.Count == 0)
            return;

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            foreach (var kvp in toFlush)
            {
                var key = kvp.Key;
                var b = kvp.Value;
                var existing = await db.LlmActivityMinutes
                    .FirstOrDefaultAsync(
                        r => r.MinuteUtc == key.MinuteUtc && r.ServerId == key.ServerId,
                        ct);
                if (existing is null)
                {
                    db.LlmActivityMinutes.Add(new LlmActivityMinute
                    {
                        MinuteUtc = key.MinuteUtc,
                        ServerId = key.ServerId,
                        RequestCount = b.RequestCount,
                        FailureCount = b.FailureCount,
                        TotalTokens = b.TotalTokens,
                        AvgGenerationMs = b.RequestCount > 0 ? b.SumGenerationMs / b.RequestCount : 0,
                        AvgQueueWaitMs = b.RequestCount > 0 ? b.SumQueueWaitMs / b.RequestCount : 0,
                        MaxCpuPct = b.MaxCpuPct,
                        MaxGpuPct = b.MaxGpuPct,
                    });
                }
                else
                {
                    // Merge — if a previous flush already wrote this minute
                    // and we got more events for it later, accumulate.
                    var newCount = existing.RequestCount + b.RequestCount;
                    if (newCount > 0)
                    {
                        existing.AvgGenerationMs =
                            (existing.AvgGenerationMs * existing.RequestCount + b.SumGenerationMs) / newCount;
                        existing.AvgQueueWaitMs =
                            (existing.AvgQueueWaitMs * existing.RequestCount + b.SumQueueWaitMs) / newCount;
                    }
                    existing.RequestCount = newCount;
                    existing.FailureCount += b.FailureCount;
                    existing.TotalTokens += b.TotalTokens;
                    if (b.MaxCpuPct > existing.MaxCpuPct)
                        existing.MaxCpuPct = b.MaxCpuPct;
                    if (b.MaxGpuPct > existing.MaxGpuPct)
                        existing.MaxGpuPct = b.MaxGpuPct;
                }
            }
            await db.SaveChangesAsync(ct);
            _logger.LogDebug("Flushed {N} minute roll-ups", toFlush.Count);
            LlmActivityMetrics.RollupFlushTotal.WithLabels("success").Inc(toFlush.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Minute roll-up DB write failed");
            LlmActivityMetrics.RollupFlushTotal.WithLabels("failure").Inc(toFlush.Count);
            // Put them back so we try again next tick.
            int requeued = 0;
            lock (_rollupLock)
            {
                foreach (var kvp in toFlush)
                {
                    if (!_rollups.ContainsKey(kvp.Key))
                    {
                        _rollups[kvp.Key] = kvp.Value;
                        requeued++;
                    }
                }
                LlmActivityMetrics.RollupPending.Set(_rollups.Count);
            }
            if (requeued > 0)
                LlmActivityMetrics.RollupFlushTotal.WithLabels("requeued").Inc(requeued);
        }
    }

    private static DateTime TruncateToMinute(DateTime utc) =>
        new(utc.Year, utc.Month, utc.Day, utc.Hour, utc.Minute, 0, DateTimeKind.Utc);

    private static async Task SafeDelay(int ms, CancellationToken ct)
    {
        try
        {
            await Task.Delay(ms, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    private static int? TryGetInt(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out var p)
        && p.ValueKind == JsonValueKind.Number
        && p.TryGetInt32(out var v)
            ? v
            : null;

    private static double? TryGetDouble(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out var p)
        && p.ValueKind == JsonValueKind.Number
        && p.TryGetDouble(out var v)
            ? v
            : null;

    private static string? TryGetString(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out var p)
        && p.ValueKind == JsonValueKind.String
            ? p.GetString()
            : null;

    private sealed class RollupBucket
    {
        public int RequestCount;
        public int FailureCount;
        public long TotalTokens;
        public double SumGenerationMs;
        public double SumQueueWaitMs;
        public double MaxCpuPct;
        public double MaxGpuPct;
    }
}
