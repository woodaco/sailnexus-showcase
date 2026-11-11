using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Services.Scrapers;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Python → .NET lifecycle commands (cancel / acknowledge / force-cancel / query).
///
/// These endpoints are NOT fire-and-forget callbacks — those flow through
/// Redis Streams (`ScraperStreamConsumerService`). This controller exists
/// only for request-response interactions where Python asks .NET to change
/// state or answer a question.
///
/// T-0688 Wave E: the old <c>IScraperCallbackManager</c> god-interface was
/// split into narrow services; this controller now takes
/// <see cref="IScraperStatusCallbackService"/> for the GET scrapers list and
/// <see cref="IScraperRunCancellationService"/> for every cancel /
/// acknowledge / force-cancel endpoint. No behavioral changes — every
/// result shape + every signal-then-state-mutation ordering preserved.
///
/// Authenticated with <see cref="PolicyNames.ApiKeyScheme"/> (X-API-Key header)
/// and signed per <see cref="Services.Scrapers.PythonScraperAuthHandler"/>.
/// </summary>
[ApiController]
[Route("api/scrapers/lifecycle")]
[Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
public sealed class ScraperLifecycleController : ControllerBase
{
    private readonly IScraperStatusCallbackService _statusService;
    private readonly IScraperRunCancellationService _cancellationService;
    private readonly IScraperCancellationSignal _cancellationSignal;
    private readonly ILogger<ScraperLifecycleController> _logger;

    public ScraperLifecycleController(
        IScraperStatusCallbackService statusService,
        IScraperRunCancellationService cancellationService,
        IScraperCancellationSignal cancellationSignal,
        ILogger<ScraperLifecycleController> logger)
    {
        _statusService = statusService;
        _cancellationService = cancellationService;
        _cancellationSignal = cancellationSignal;
        _logger = logger;
    }

    /// <summary>List scrapers active enough for Python to know about.</summary>
    [HttpGet("scrapers")]
    public async Task<ActionResult<IReadOnlyList<ActiveScraperConfigDto>>> GetActiveScrapers()
    {
        var scrapers = await _statusService.GetActiveScrapersAsync();
        return Ok(scrapers);
    }

    /// <summary>Request graceful cancellation of a run. Sets DB state + Redis signal.</summary>
    [HttpPost("runs/{runId:int}/cancel")]
    public async Task<ActionResult<RunCancellationResult>> CancelRun(int runId)
    {
        await _cancellationSignal.RequestCancelAsync(runId, HttpContext.RequestAborted);
        var result = await _cancellationService.CancelRunAsync(runId);
        if (!result.Success && result.NotFound) return NotFound(result);
        if (!result.Success && result.InvalidState) return Conflict(result);
        return Ok(result);
    }

    /// <summary>Python acknowledges that it has observed the cancel signal and stopped work.</summary>
    [HttpPost("runs/{runId:int}/acknowledge-cancel")]
    public async Task<ActionResult<RunCancellationResult>> AcknowledgeCancel(int runId)
    {
        await _cancellationSignal.AcknowledgeAsync(runId, HttpContext.RequestAborted);
        var result = await _cancellationService.AcknowledgeCancellationAsync(runId);
        if (!result.Success && result.NotFound) return NotFound(result);
        return Ok(result);
    }

    /// <summary>Force-cancel a stuck run without waiting for Python acknowledgment.</summary>
    [HttpPost("runs/{runId:int}/force-cancel")]
    public async Task<ActionResult<RunCancellationResult>> ForceCancelRun(int runId)
    {
        await _cancellationSignal.RequestCancelAsync(runId, HttpContext.RequestAborted);
        var result = await _cancellationService.ForceCancelRunAsync(runId);
        if (!result.Success && result.NotFound) return NotFound(result);
        return Ok(result);
    }

    /// <summary>Cancel every currently-running scraper run (operator panic button).</summary>
    [HttpPost("runs/cancel-all")]
    public async Task<ActionResult<BulkCancellationResult>> CancelAllRuns()
    {
        var result = await _cancellationService.CancelAllRunsAsync();
        return Ok(result);
    }

    /// <summary>Force-cancel every currently-running scraper run.</summary>
    [HttpPost("runs/force-cancel-all")]
    public async Task<ActionResult<BulkCancellationResult>> ForceCancelAllRuns()
    {
        var result = await _cancellationService.ForceCancelAllRunsAsync();
        return Ok(result);
    }

    /// <summary>Cancel every in-flight run for a given scraper configuration.</summary>
    [HttpPost("scrapers/{scraperConfigId:int}/cancel")]
    public async Task<ActionResult<BulkCancellationResult>> CancelRunsByScraperConfig(int scraperConfigId)
    {
        var result = await _cancellationService.CancelRunsByScraperConfigAsync(scraperConfigId);
        return Ok(result);
    }
}
