using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Services.Llm.Observability;
using StackExchange.Redis;

namespace SailNexus.Controllers.Llm;

/// <summary>
/// REST surface for the LLM activity stream.
///
/// <para>
/// All endpoints are admin-only. Live updates come via
/// <see cref="Hubs.LlmActivityHub"/>; these endpoints are for cold-start
/// hydration on page load and reconnect-replay scenarios.
/// </para>
/// </summary>
[ApiController]
[Route("api/llm/activity")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmActivityController : ControllerBase
{
    private const string CancelKeyPrefix = "llm:cancel:";
    private static readonly TimeSpan CancelKeyTtl = TimeSpan.FromMinutes(5);

    private readonly ILlmActivityState _state;
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<LlmActivityController> _logger;

    public LlmActivityController(
        ILlmActivityState state,
        IConnectionMultiplexer redis,
        ILogger<LlmActivityController> logger)
    {
        _state = state;
        _redis = redis;
        _logger = logger;
    }

    /// <summary>
    /// Full live snapshot: every known server, every in-flight request,
    /// recent global event ring, and aggregates. Use on page load to
    /// hydrate the activity dashboard.
    /// </summary>
    [HttpGet("snapshot")]
    public ActionResult<ApiResponse<LlmActivitySnapshot>> GetSnapshot()
    {
        LlmActivityMetrics.SnapshotFetchTotal.WithLabels("snapshot").Inc();
        return Ok(ApiResponse<LlmActivitySnapshot>.Ok(_state.GetSnapshot()));
    }

    /// <summary>
    /// Topology only — server list + aggregates, no per-request detail.
    /// Cheaper than full snapshot; suited to the global indicator HUD
    /// on first paint.
    /// </summary>
    [HttpGet("topology")]
    public ActionResult<ApiResponse<LlmActivityTopology>> GetTopology()
    {
        LlmActivityMetrics.SnapshotFetchTotal.WithLabels("topology").Inc();
        return Ok(ApiResponse<LlmActivityTopology>.Ok(_state.GetTopologySnapshot()));
    }

    /// <summary>
    /// Per-server detail: in-flight set, recent event ring, current load.
    /// </summary>
    [HttpGet("server/{serverId:int}")]
    public ActionResult<ApiResponse<LlmServerActivity>> GetServer(int serverId)
    {
        var s = _state.GetServer(serverId);
        if (s is null)
            return NotFound(ApiResponse<LlmServerActivity>.NotFound($"Server {serverId} not found."));
        return Ok(ApiResponse<LlmServerActivity>.Ok(s));
    }

    /// <summary>
    /// Replay events since <paramref name="sinceMonotonicNs"/> (a value
    /// previously read from a server snapshot or hub event). Used to
    /// fill the gap when a client reconnects after a brief drop.
    /// </summary>
    [HttpGet("replay")]
    public ActionResult<ApiResponse<IReadOnlyList<ActivityEventEnvelope>>> Replay(
        [FromQuery] long sinceMonotonicNs = 0,
        [FromQuery] int limit = 500)
    {
        if (limit < 1 || limit > 1000)
            limit = 500;
        return Ok(ApiResponse<IReadOnlyList<ActivityEventEnvelope>>.Ok(_state.Replay(sinceMonotonicNs, limit)));
    }

    /// <summary>
    /// Request mid-stream cancellation of an in-flight LLM request.
    ///
    /// <para>
    /// Sets the Redis key <c>llm:cancel:{requestId}</c> with a 5-minute
    /// TTL. The Python worker polls this key between SSE chunks and
    /// aborts the upstream HTTP call when it sees the flag, emitting a
    /// <c>request_cancelled</c> event back through the stream.
    /// </para>
    /// </summary>
    [HttpPost("cancel/{requestId}")]
    public async Task<IActionResult> Cancel(string requestId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 100)
            return BadRequest(ApiResponse<object>.ValidationError("invalid request id"));

        try
        {
            var db = _redis.GetDatabase();
            await db.StringSetAsync(
                $"{CancelKeyPrefix}{requestId}",
                "1",
                expiry: CancelKeyTtl);
            _logger.LogInformation(
                "Cancel requested for LLM request {RequestId} by {User}",
                requestId, User.Identity?.Name ?? "unknown");
            return Accepted();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to set cancel key for {RequestId}", requestId);
            return StatusCode(503, ApiResponse<object>.ServiceUnavailable("cancellation signal could not be set"));
        }
    }
}
