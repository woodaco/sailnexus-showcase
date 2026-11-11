using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Services.Scrapers;

namespace SailNexus.Controllers.Health;

[ApiController]
[Route("api/health")]
[Produces("application/json")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class PythonHealthController : ControllerBase
{
    private readonly IPythonScraperHealthService _pythonHealth;
    private readonly IPythonScraperCrawl4AiSessionService _pythonSessions;
    private readonly IPythonScraperWorkerService _pythonWorkers;
    private readonly ILogger<PythonHealthController> _logger;

    public PythonHealthController(
        IPythonScraperHealthService pythonHealth,
        IPythonScraperCrawl4AiSessionService pythonSessions,
        IPythonScraperWorkerService pythonWorkers,
        ILogger<PythonHealthController> logger)
    {
        _pythonHealth = pythonHealth;
        _pythonSessions = pythonSessions;
        _pythonWorkers = pythonWorkers;
        _logger = logger;
    }

    [HttpGet("python")]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(typeof(object), 503)]
    public async Task<IActionResult> GetPythonServiceHealth(CancellationToken cancellationToken = default)
    {
        try
        {
            var pythonHealth = await _pythonHealth.GetServiceHealthAsync(cancellationToken);

            return Ok(new
            {
                status = "healthy",
                timestamp = DateTime.UtcNow.ToString("O"),
                python_service = pythonHealth,
                message = "Python scraper service is accessible"
            });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("temporarily unavailable"))
        {
            _logger.LogWarning("Python service circuit breaker is open: {Error}", ex.Message);

            return StatusCode(503, new
            {
                status = "degraded",
                timestamp = DateTime.UtcNow.ToString("O"),
                error = "Python service circuit breaker is open",
                message = "Python scraper service is temporarily unavailable due to repeated failures"
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("Python service HTTP request failed: {Error}", ex.Message);

            return StatusCode(503, new
            {
                status = "down",
                timestamp = DateTime.UtcNow.ToString("O"),
                error = ex.Message,
                message = "Python scraper service is not responding"
            });
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning("Python service timeout: {Error}", ex.Message);

            return StatusCode(503, new
            {
                status = "degraded",
                timestamp = DateTime.UtcNow.ToString("O"),
                error = ex.Message,
                message = "Python scraper service is responding slowly"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Python service health check failed with unexpected error");

            return StatusCode(503, new
            {
                status = "down",
                timestamp = DateTime.UtcNow.ToString("O"),
                error = ex.Message,
                message = "Python scraper service health check failed"
            });
        }
    }

    [HttpGet("python/detailed")]
    [ProducesResponseType(typeof(object), 200)]
    public async Task<IActionResult> GetDetailedPythonStatus(CancellationToken cancellationToken = default)
    {
        try
        {
            var health = await _pythonHealth.GetServiceHealthAsync(cancellationToken);
            var activeSessions = await _pythonSessions.GetActiveCrawl4AiSessionsAsync(cancellationToken);
            var workers = await _pythonWorkers.GetPythonWorkersAsync(cancellationToken);

            return Ok(new
            {
                status = "healthy",
                timestamp = DateTime.UtcNow.ToString("O"),
                service_health = health,
                active_sessions = activeSessions,
                workers_count = workers.Count,
                message = "Python service detailed status retrieved successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get detailed Python service status");

            return StatusCode(503, new
            {
                status = "down",
                timestamp = DateTime.UtcNow.ToString("O"),
                error = ex.Message,
                message = "Could not retrieve detailed status from Python service"
            });
        }
    }
}
