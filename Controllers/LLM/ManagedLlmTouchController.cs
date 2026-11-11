using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.Services.Llm.Managed;

namespace SailNexus.Controllers.Llm;

/// <summary>
/// Single-purpose endpoint Python's router calls fire-and-forget on every
/// inference request that resolves to a managed instance. Stamps the
/// per-instance "last request" cache key (<c>managed-llm:lastreq:{id}</c>)
/// so <see cref="ManagedLlmIdleReaperHostedService"/> can correctly identify
/// idle instances and stop them.
///
/// Authenticated with the same Python-scraper API key used by
/// <c>/api/config/bootstrap/python</c> and the scraper-lifecycle endpoints
/// (<see cref="PolicyNames.ApiKeyScheme"/>, X-API-Key header).
///
/// The caller MUST treat this as fire-and-forget — the response is 204 on
/// success and never blocks the inference path. We deliberately do NOT
/// validate the instance exists in the DB: the cache key is harmless if
/// stamped against a deleted instance (TTL ages it out, idle reaper only
/// reads keys for Running rows).
/// </summary>
[ApiController]
[Route("api/managed-llm/instances")]
[Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
public class ManagedLlmTouchController : ControllerBase
{
    private readonly IManagedLlmHealthProbe _health;
    private readonly ILogger<ManagedLlmTouchController> _logger;

    public ManagedLlmTouchController(
        IManagedLlmHealthProbe health,
        ILogger<ManagedLlmTouchController> logger)
    {
        _health = health;
        _logger = logger;
    }

    /// <summary>
    /// Stamp the last-request timestamp for a managed instance. Returns 204
    /// even on cache failure — this is observability, not a critical path.
    /// </summary>
    [HttpPost("{instanceId:int}/touch")]
    public async Task<IActionResult> Touch(int instanceId, CancellationToken ct)
    {
        try
        {
            await _health.MarkInstanceRequestAsync(instanceId, ct);
        }
        catch (Exception exc)
        {
            // Never let a cache hiccup affect router throughput.
            _logger.LogDebug(exc,
                "Touch failed for managed instance {InstanceId} — swallowing", instanceId);
        }

        return NoContent();
    }
}
