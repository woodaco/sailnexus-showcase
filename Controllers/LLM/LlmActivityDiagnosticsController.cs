using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Hubs;
using SailNexus.Infrastructure;
using SailNexus.Services.Llm.Observability;
using StackExchange.Redis;
using System.Text.Json;

namespace SailNexus.Controllers.Llm;

/// <summary>
/// Operator-facing diagnostics for the LLM activity pipeline.
///
/// <para>
/// One read-only endpoint returns every piece of state we'd want to inspect
/// at 3 a.m. without shelling into Redis or attaching a debugger:
/// <list type="bullet">
///   <item>Stream depth (<c>XLEN llm:activity</c>) + DLQ depth.</item>
///   <item>Consumer group members with idle time.</item>
///   <item>Pending list length and oldest pending age.</item>
///   <item>Last 10 DLQ entries with reason.</item>
///   <item>In-memory cardinalities: server slots, in-flight, recent ring,
///         idempotency window, completion log, topology, roll-up pending.</item>
///   <item>Hub subscriber counts.</item>
///   <item>Consumer probe state: last seed time, last seed count, main-loop
///         running flag, last housekeeping error.</item>
/// </list>
/// </para>
///
/// <para>
/// Admin-only. Read-only. No cache — every hit recomputes.
/// </para>
/// </summary>
[ApiController]
[Route("api/llm/activity/diagnostics")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmActivityDiagnosticsController : ControllerBase
{
    private const string StreamName = "llm:activity";
    private const string ConsumerGroup = "dotnet-llm-activity";
    private const string DlqStream = "llm:activity:dlq";

    private readonly IConnectionMultiplexer _redis;
    private readonly ILlmActivityState _state;
    private readonly ILlmActivityConsumerProbe _probe;
    private readonly ILogger<LlmActivityDiagnosticsController> _logger;

    public LlmActivityDiagnosticsController(
        IConnectionMultiplexer redis,
        ILlmActivityState state,
        ILlmActivityConsumerProbe probe,
        ILogger<LlmActivityDiagnosticsController> logger)
    {
        _redis = redis;
        _state = state;
        _probe = probe;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<LlmActivityDiagnostics>>> GetAsync(CancellationToken ct)
    {
        var db = _redis.GetDatabase();

        long streamLen = 0, dlqLen = 0;
        try { streamLen = await db.StreamLengthAsync(StreamName); }
        catch (Exception ex) { _logger.LogDebug(ex, "XLEN llm:activity failed"); }
        try { dlqLen = await db.StreamLengthAsync(DlqStream); }
        catch (Exception ex) { _logger.LogDebug(ex, "XLEN llm:activity:dlq failed"); }

        var consumers = new List<DiagnosticsConsumer>();
        long pendingTotal = 0;
        long? oldestPendingMs = null;
        try
        {
            var info = await db.StreamPendingAsync(StreamName, ConsumerGroup);
            pendingTotal = info.PendingMessageCount;
            // OldestId/NewestId are stream IDs of the form "ts-seq"; convert ts → ms ago.
            if (!info.LowestPendingMessageId.IsNullOrEmpty)
            {
                oldestPendingMs = ComputePendingAgeMs(info.LowestPendingMessageId.ToString());
            }
            foreach (var c in info.Consumers)
            {
                consumers.Add(new DiagnosticsConsumer(
                    Name: c.Name.ToString(),
                    PendingCount: c.PendingMessageCount));
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "XPENDING llm:activity failed");
        }

        // XINFO CONSUMERS group gives us idle time — XPENDING-summary doesn't.
        try
        {
            var infoConsumers = await db.ExecuteAsync(
                "XINFO", "CONSUMERS", StreamName, ConsumerGroup);
            if (!infoConsumers.IsNull)
            {
                var arr = (RedisResult[]?)infoConsumers ?? Array.Empty<RedisResult>();
                var idleByName = new Dictionary<string, long>();
                foreach (var row in arr)
                {
                    var fields = (RedisResult[]?)row;
                    if (fields is null) continue;
                    string? name = null;
                    long idle = 0;
                    for (var i = 0; i + 1 < fields.Length; i += 2)
                    {
                        var k = (string?)fields[i];
                        if (k == "name") name = (string?)fields[i + 1];
                        else if (k == "idle") long.TryParse((string?)fields[i + 1], out idle);
                    }
                    if (!string.IsNullOrEmpty(name))
                        idleByName[name!] = idle;
                }
                for (var i = 0; i < consumers.Count; i++)
                {
                    if (idleByName.TryGetValue(consumers[i].Name, out var idle))
                    {
                        consumers[i] = consumers[i] with { IdleMs = idle };
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "XINFO CONSUMERS llm:activity failed");
        }

        // Last N DLQ entries with reason.
        var dlqTail = new List<DiagnosticsDlqEntry>();
        try
        {
            var lastEntries = await db.StreamRangeAsync(
                DlqStream, "-", "+", count: 10, messageOrder: Order.Descending);
            foreach (var e in lastEntries ?? Array.Empty<StreamEntry>())
            {
                var fields = e.Values.ToDictionary(v => v.Name.ToString(), v => v.Value.ToString());
                fields.TryGetValue("_dlq_reason", out var reason);
                fields.TryGetValue("kind", out var kind);
                fields.TryGetValue("id", out var id);
                fields.TryGetValue("occurred_at", out var occurred);
                dlqTail.Add(new DiagnosticsDlqEntry(
                    StreamId: e.Id.ToString(),
                    EventId: id,
                    Kind: kind,
                    OccurredAt: occurred,
                    Reason: reason));
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "XRANGE DLQ failed");
        }

        var stateDiag = _state.GetDiagnostics();

        return Ok(ApiResponse<LlmActivityDiagnostics>.Ok(new LlmActivityDiagnostics(
            Stream: new DiagnosticsStream(
                Length: streamLen,
                DlqLength: dlqLen,
                PendingTotal: pendingTotal,
                OldestPendingMs: oldestPendingMs,
                Consumers: consumers),
            State: stateDiag,
            Consumer: new DiagnosticsConsumerProbe(
                ConsumerName: _probe.ConsumerName,
                MainLoopRunning: _probe.MainLoopRunning,
                LastTopologySeedAtUtc: _probe.LastTopologySeedAtUtc,
                LastTopologyServerCount: _probe.LastTopologyServerCount,
                RollupPendingCount: _probe.RollupPendingCount,
                LastHousekeepingError: _probe.LastHousekeepingError),
            Hub: new DiagnosticsHub(
                AllSubscribers: LlmActivityHub.AllSubscriberCount,
                ServerSubscribers: LlmActivityHub.ServerSubscriberCount,
                CallerSubscribers: LlmActivityHub.CallerSubscriberCount,
                AnySubscribers: LlmActivityHub.HasAnySubscribers),
            DlqTail: dlqTail,
            AsOfUtc: DateTime.UtcNow)));
    }

    /// <summary>
    /// Replay a single DLQ entry back to <c>llm:activity</c>. Useful for
    /// re-processing after fixing a parser bug.
    /// </summary>
    [HttpPost("dlq/{streamId}/replay")]
    public async Task<IActionResult> ReplayDlq(string streamId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(streamId) || streamId.Length > 40)
            return BadRequest(ApiResponse<ReplayResponse>.ValidationError("invalid stream id"));
        try
        {
            var db = _redis.GetDatabase();
            var range = await db.StreamRangeAsync(DlqStream, streamId, streamId, count: 1);
            if (range is null || range.Length == 0)
                return NotFound(ApiResponse<ReplayResponse>.NotFound("dlq entry not found"));
            var entry = range[0];
            var fields = entry.Values
                .Where(v => v.Name != "_dlq_reason")
                .Select(v => new NameValueEntry(v.Name, v.Value))
                .ToArray();
            await db.StreamAddAsync(StreamName, fields, maxLength: 100_000, useApproximateMaxLength: true);
            await db.StreamDeleteAsync(DlqStream, new RedisValue[] { entry.Id });
            return Ok(ApiResponse<ReplayResponse>.Ok(new ReplayResponse(true, streamId)));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "DLQ replay failed for {Id}", streamId);
            return StatusCode(500, ApiResponse<ReplayResponse>.InternalError("replay failed"));
        }
    }

    /// <summary>
    /// Drop a single DLQ entry without replaying.
    /// </summary>
    [HttpDelete("dlq/{streamId}")]
    public async Task<IActionResult> DropDlq(string streamId)
    {
        if (string.IsNullOrWhiteSpace(streamId) || streamId.Length > 40)
            return BadRequest(ApiResponse<object>.ValidationError("invalid stream id"));
        try
        {
            var db = _redis.GetDatabase();
            await db.StreamDeleteAsync(DlqStream, new RedisValue[] { streamId });
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "DLQ delete failed for {Id}", streamId);
            return StatusCode(500, ApiResponse<object>.InternalError("delete failed"));
        }
    }

    /// <summary>
    /// Publish a synthetic envelope onto <c>llm:activity</c> for E2E
    /// verification. Only available in Development/Testing/E2E environments.
    /// Body matches the wire schema produced by Python's <c>activity_publisher</c>.
    /// </summary>
    [HttpPost("synth")]
    public async Task<IActionResult> Synth(
        [FromBody] SynthEnvelopeRequest req,
        [FromServices] IHostEnvironment env,
        CancellationToken ct)
    {
        if (!env.IsDevelopment() && !env.IsAnyTestEnvironment())
            return NotFound();
        if (req is null || string.IsNullOrEmpty(req.Kind))
            return BadRequest(ApiResponse<SynthPublishResponse>.ValidationError("kind required"));
        try
        {
            var db = _redis.GetDatabase();
            var eventId = req.EventId ?? Guid.NewGuid().ToString("N");
            var tsNs = (DateTime.UtcNow.Ticks * 100).ToString(); // ticks→ns approx
            var occurredAt = (req.OccurredAt ?? DateTime.UtcNow).ToString("o");

            var fields = new List<NameValueEntry>
            {
                new("v", "1"),
                new("id", eventId),
                new("kind", req.Kind),
                new("ts_ns", tsNs),
                new("occurred_at", occurredAt),
                new("payload", req.Payload is null
                    ? "{}"
                    : JsonSerializer.Serialize(req.Payload)),
            };
            if (req.ServerId is int sid)
                fields.Add(new("server_id", sid.ToString()));
            if (!string.IsNullOrEmpty(req.RequestId))
                fields.Add(new("request_id", req.RequestId));

            var id = await db.StreamAddAsync(
                StreamName,
                fields.ToArray(),
                maxLength: 100_000,
                useApproximateMaxLength: true);
            return Ok(ApiResponse<SynthPublishResponse>.Ok(new SynthPublishResponse(id.ToString(), eventId)));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "synth publish failed");
            return StatusCode(500, ApiResponse<SynthPublishResponse>.InternalError("synth publish failed"));
        }
    }

    private static long? ComputePendingAgeMs(string streamId)
    {
        // Stream ID is "<unix-ms>-<seq>". Use the ms part for age.
        var dash = streamId.IndexOf('-');
        if (dash <= 0) return null;
        if (!long.TryParse(streamId[..dash], out var ms)) return null;
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return Math.Max(0, nowMs - ms);
    }
}

// ── DTOs ──────────────────────────────────────────────────────────────

public sealed record LlmActivityDiagnostics(
    DiagnosticsStream Stream,
    LlmActivityStateDiagnostics State,
    DiagnosticsConsumerProbe Consumer,
    DiagnosticsHub Hub,
    IReadOnlyList<DiagnosticsDlqEntry> DlqTail,
    DateTime AsOfUtc);

public sealed record DiagnosticsStream(
    long Length,
    long DlqLength,
    long PendingTotal,
    long? OldestPendingMs,
    IReadOnlyList<DiagnosticsConsumer> Consumers);

public sealed record DiagnosticsConsumer(
    string Name,
    long PendingCount,
    long? IdleMs = null);

public sealed record DiagnosticsConsumerProbe(
    string ConsumerName,
    bool MainLoopRunning,
    DateTime? LastTopologySeedAtUtc,
    int LastTopologyServerCount,
    int RollupPendingCount,
    string? LastHousekeepingError);

public sealed record DiagnosticsHub(
    int AllSubscribers,
    int ServerSubscribers,
    int CallerSubscribers,
    bool AnySubscribers);

public sealed record DiagnosticsDlqEntry(
    string StreamId,
    string? EventId,
    string? Kind,
    string? OccurredAt,
    string? Reason);

public sealed class SynthEnvelopeRequest
{
    public string Kind { get; set; } = string.Empty;
    public string? EventId { get; set; }
    public string? RequestId { get; set; }
    public int? ServerId { get; set; }
    public DateTime? OccurredAt { get; set; }
    public object? Payload { get; set; }
}

public record ReplayResponse(bool Replayed, string StreamId);
public record SynthPublishResponse(string StreamId, string? EventId);
