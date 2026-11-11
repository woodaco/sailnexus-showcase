using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Models.Configuration;
using SailNexus.Services.Llm.Managed;

namespace SailNexus.Controllers.Llm;

/// <summary>
/// Cold-start endpoint for the Python router. When the router catches a
/// connection-refused / 503 against a managed instance (typically because
/// <see cref="ManagedLlmIdleReaperHostedService"/> stopped it for being
/// idle), it calls this endpoint, awaits success, then retries the
/// inference request once on the same worker.
///
/// Authenticated with <see cref="PolicyNames.ApiKeyScheme"/> (X-API-Key,
/// same as the touch endpoint and /api/config/bootstrap/python).
///
/// Concurrency: <see cref="IManagedLlmLifecycle.StartAsync"/> takes a
/// per-instance lock so multiple racing router requests against the same
/// stopped instance fan into a single docker spawn. We do NOT impose an
/// outer semaphore here — the orchestrator's gate is the canonical
/// serialization point.
/// </summary>
[ApiController]
[Route("api/managed-llm/instances")]
[Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
public class ManagedLlmEnsureRunningController : ControllerBase
{
    private readonly SailboatNexusContext _db;
    private readonly IManagedLlmLifecycle _lifecycle;
    private readonly ILogger<ManagedLlmEnsureRunningController> _logger;

    public ManagedLlmEnsureRunningController(
        SailboatNexusContext db,
        IManagedLlmLifecycle lifecycle,
        ILogger<ManagedLlmEnsureRunningController> logger)
    {
        _db = db;
        _lifecycle = lifecycle;
        _logger = logger;
    }

    public sealed record EnsureRunningResponse(
        int InstanceId,
        string Status,
        string? Url,
        bool DidStart);

    /// <summary>
    /// Ensure the managed instance is Running.
    ///
    /// <list type="bullet">
    ///   <item>Already Running → 200 with current state, <c>didStart=false</c>.</item>
    ///   <item>Stopped/Crashed → call <c>StartAsync</c> (which awaits up to 90s for
    ///         readiness) → 200 with current state, <c>didStart=true</c>.</item>
    ///   <item>Start failed (timeout, missing model, docker error) → 503.</item>
    ///   <item>Instance row not found → 404.</item>
    /// </list>
    /// </summary>
    [HttpPost("{instanceId:int}/ensure-running")]
    public async Task<IActionResult> EnsureRunning(int instanceId, CancellationToken ct)
    {
        var instance = await _db.ManagedLlmInstances
            .Include(i => i.LlmServer)
            .FirstOrDefaultAsync(i => i.Id == instanceId, ct);

        if (instance is null)
        {
            return NotFound(new { error = $"Managed LLM instance {instanceId} not found." });
        }

        // Fast path — already up. The router only calls this endpoint
        // when it catches connection-refused, but a sibling call may
        // have already restarted it; treat already-Running as success.
        if (instance.Status == ManagedInstanceStatus.Running)
        {
            return Ok(new EnsureRunningResponse(
                InstanceId: instance.Id,
                Status: instance.Status.ToString(),
                Url: instance.LlmServer?.Url,
                DidStart: false));
        }

        // Anything else — Stopped / Crashed / Failed / Starting. The
        // orchestrator's per-instance gate makes Start idempotent
        // against concurrent callers; we just await it.
        try
        {
            await _lifecycle.StartAsync(instanceId, ct);
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc,
                "ensure-running: StartAsync failed for instance {InstanceId}", instanceId);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "managed instance failed to start",
                instanceId,
                detail = exc.Message,
            });
        }

        // Re-read status — StartAsync flips it to Running on success or
        // Failed on readiness timeout. We don't trust the in-memory
        // entity from before the call.
        var fresh = await _db.ManagedLlmInstances
            .Include(i => i.LlmServer)
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == instanceId, ct);

        if (fresh is null || fresh.Status != ManagedInstanceStatus.Running)
        {
            _logger.LogWarning(
                "ensure-running: instance {InstanceId} did not reach Running (status={Status}, lastError={LastError})",
                instanceId, fresh?.Status, fresh?.LastError);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "managed instance did not reach Running",
                instanceId,
                status = fresh?.Status.ToString(),
                lastError = fresh?.LastError,
            });
        }

        return Ok(new EnsureRunningResponse(
            InstanceId: fresh.Id,
            Status: fresh.Status.ToString(),
            Url: fresh.LlmServer?.Url,
            DidStart: true));
    }
}
