using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Infrastructure;
using SailNexus.Services.Integration;
using System.Text;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Proxy controller for the Python fixture pipeline.
/// Forwards requests to the Python scraper service and relays responses.
/// All pipeline logic lives in the Python service; this is a thin HTTP
/// proxy with admin auth. Real-time fixture-pipeline status updates fan
/// out from the `scraper:fixture` stream consumer
/// (<c>ScraperFixtureCallbackService.ProcessFixturePipelineAsync</c>), not
/// from this controller.
/// </summary>
[ApiController]
[Route("api/admin/fixture-pipeline")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class FixturePipelineController : ControllerBase
{
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ILogger<FixturePipelineController> _logger;
    private readonly IWebHostEnvironment _environment;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public FixturePipelineController(
        IPythonScraperHttpClient pythonClient,
        ILogger<FixturePipelineController> logger,
        IWebHostEnvironment environment,
        IServiceDiscoveryService serviceDiscovery)
    {
        _pythonClient = pythonClient;
        _logger = logger;
        _environment = environment;
        _serviceDiscovery = serviceDiscovery;
    }

    // GET endpoints (read-only proxy)

    [HttpGet("status")]
    public Task<IActionResult> GetStatus(CancellationToken cancellationToken = default)
        // Short GET timeout for status — if python is still booting we don't
        // want the admin dashboard poll to hang waiting for a socket.
        => ProxyGetAsync("/api/v1/fixtures/status", cancellationToken, shortCircuitWhenPythonCold: true, timeout: TimeSpan.FromSeconds(3));

    [HttpGet("subprocess-output")]
    public Task<IActionResult> GetSubprocessOutput(CancellationToken cancellationToken = default)
        => ProxyGetAsync("/api/v1/fixtures/status/subprocess-output", cancellationToken, shortCircuitWhenPythonCold: true);

    [HttpGet("run-history")]
    public Task<IActionResult> GetRunHistory(CancellationToken cancellationToken = default)
        => ProxyGetAsync("/api/v1/fixtures/run-history", cancellationToken, shortCircuitWhenPythonCold: true);

    [HttpGet("extraction-progress")]
    public Task<IActionResult> GetExtractionProgress(CancellationToken cancellationToken = default)
        => ProxyGetAsync("/api/v1/fixtures/extraction-progress", cancellationToken, shortCircuitWhenPythonCold: true);

    // POST endpoints (proxy + SignalR notification)

    [HttpPost("capture")]
    public Task<IActionResult> TriggerCapture(CancellationToken cancellationToken = default)
        => ProxyPostAsync("/api/v1/fixtures/capture", cancellationToken);

    [HttpPost("extract")]
    public Task<IActionResult> TriggerExtraction(CancellationToken cancellationToken = default)
        => ProxyPostAsync("/api/v1/fixtures/extract", cancellationToken);

    [HttpPost("run")]
    public Task<IActionResult> TriggerFullRun(CancellationToken cancellationToken = default)
        => ProxyPostAsync("/api/v1/fixtures/run", cancellationToken);

    [HttpPost("cancel")]
    public Task<IActionResult> CancelPipeline(CancellationToken cancellationToken = default)
        => ProxyPostAsync("/api/v1/fixtures/cancel", cancellationToken);

    [HttpPost("clear-seed-data")]
    public async Task<IActionResult> ClearSeedData(CancellationToken cancellationToken = default)
    {
        // Proxy to Python service to clear its seed data and reset pipeline state
        var result = await ProxyPostAsync("/api/v1/fixtures/clear-seed-data?auto_retrigger=false", cancellationToken);

        // Delete local cached seed data files — the Python service runs in Docker
        // and can't reach the host filesystem, so the BoatSeeder's local cache
        // must be deleted here or it will serve stale data on next seeding.
        var seedDataDir = Path.Combine(_environment.ContentRootPath, "Data", "SeedData");
        foreach (var fileName in new[] { "extracted_listings.json", "raw_extraction_results.json", "extraction_progress.json", "extraction_report.json" })
        {
            var filePath = Path.Combine(seedDataDir, fileName);
            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
                _logger.LogInformation("Deleted local cached seed data: {Path}", filePath);
            }
        }

        return result;
    }

    [HttpDelete("run-history")]
    public Task<IActionResult> ClearRunHistory(CancellationToken cancellationToken = default)
        => ProxyDeleteAsync("/api/v1/fixtures/run-history", cancellationToken);

    // Private proxy helpers

    private async Task<IActionResult> ProxyGetAsync(
        string path,
        CancellationToken cancellationToken,
        bool shortCircuitWhenPythonCold = false,
        TimeSpan? timeout = null)
    {
        // Fast path for poll-style endpoints (status, subprocess-output) while
        // python-scraper is still booting. The background service-discovery
        // poller flips the cached flag within a couple of seconds of readiness,
        // and the next admin-dashboard poll then proxies the real response.
        if (shortCircuitWhenPythonCold && !_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            return Ok(new
            {
                success = true,
                pythonReady = false,
                status = "starting",
                message = "Python scraper is still starting — status unavailable",
            });
        }

        try
        {
            using var client = _pythonClient.CreateClient(timeout ?? TimeSpan.FromSeconds(15));
            var response = await client.GetAsync(_pythonClient.BuildUrl(path), cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
                return Content(content, "application/json");

            return StatusCode((int)response.StatusCode, content);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Python service unavailable for GET {Path}", path);
            return StatusCode(503, new { success = false, error = "Python service unavailable", details = ex.Message });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(504, new { success = false, error = "Request to Python service timed out" });
        }
    }

    private async Task<IActionResult> ProxyDeleteAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(15));
            var response = await client.DeleteAsync(_pythonClient.BuildUrl(path), cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
                return Content(content, "application/json");

            return StatusCode((int)response.StatusCode, content);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Python service unavailable for DELETE {Path}", path);
            return StatusCode(503, new { success = false, error = "Python service unavailable", details = ex.Message });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(504, new { success = false, error = "Request to Python service timed out" });
        }
    }

    private async Task<IActionResult> ProxyPostAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(30));
            var response = await client.PostAsync(
                _pythonClient.BuildUrl(path),
                new StringContent("{}", Encoding.UTF8, "application/json"),
                cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
                return Content(content, "application/json");

            return StatusCode((int)response.StatusCode, content);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Python service unavailable for POST {Path}", path);
            return StatusCode(503, new { success = false, error = "Python service unavailable", details = ex.Message });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(504, new { success = false, error = "Request to Python service timed out" });
        }
    }

}
