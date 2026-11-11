using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Monitoring;
using SailNexus.Services.Configuration;

namespace SailNexus.Controllers.Health;

/// <summary>
/// Admin-only system-level diagnostics surface under <c>/api/health</c>:
/// per-service health (<c>/scrapers</c>, <c>/service/{name}</c>),
/// detailed system health (<c>/detailed</c>, <c>/system</c>), database
/// status + seed (<c>/database/*</c>), and service health history. Sits
/// next to the LLM-specific diagnostics in
/// <see cref="HealthLlmController"/> and the external-service probes in
/// <see cref="HealthExternalServicesController"/>; routes are unchanged
/// from the original partial scheme.
/// </summary>
[ApiController]
[Route("api/health")]
[Produces("application/json")]
[Authorize]
public class HealthDiagnosticsController : ApiControllerBase
{
    private readonly IHealthManager _healthManager;
    private readonly IHealthCheckService _healthCheckService;
    private readonly IDatabaseSeedService _databaseSeedService;
    private readonly ILogger<HealthDiagnosticsController> _logger;

    public HealthDiagnosticsController(
        IHealthManager healthManager,
        IHealthCheckService healthCheckService,
        IDatabaseSeedService databaseSeedService,
        ILogger<HealthDiagnosticsController> logger)
    {
        _healthManager = healthManager;
        _healthCheckService = healthCheckService;
        _databaseSeedService = databaseSeedService;
        _logger = logger;
    }

    [HttpGet("scrapers")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<HealthComponentDto>> GetScraperHealth(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Scraper health check endpoint called");
        var status = await _healthManager.GetScraperHealthAsync(cancellationToken);
        return Ok(status);
    }

    [HttpGet("detailed")]
    [Authorize(Policy = PolicyNames.AdminAccess)]
    public async Task<IActionResult> GetDetailedHealth(CancellationToken cancellationToken = default)
    {
        try
        {
            var systemHealth = await _healthCheckService.GetSystemHealthAsync(cancellationToken);
            return Ok(systemHealth);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Detailed health check failed");
            return StatusCode(500, new
            {
                status = "error",
                timestamp = DateTime.UtcNow,
                error = ex.Message
            });
        }
    }

    [HttpGet("service/{serviceName}")]
    [Authorize(Policy = PolicyNames.AdminAccess)]
    public async Task<IActionResult> GetServiceHealth(string serviceName, CancellationToken cancellationToken = default)
    {
        try
        {
            var serviceHealth = await _healthCheckService.GetServiceHealthAsync(serviceName, cancellationToken);

            if (serviceHealth.IsHealthy)
            {
                return Ok(serviceHealth);
            }
            else
            {
                return StatusCode(503, serviceHealth);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Service health check failed for {ServiceName}", serviceName);
            return StatusCode(500, new
            {
                serviceName,
                status = "error",
                timestamp = DateTime.UtcNow,
                error = ex.Message
            });
        }
    }

    [HttpGet("service/{serviceName}/history")]
    [Authorize(Policy = PolicyNames.AdminAccess)]
    public async Task<IActionResult> GetServiceHealthHistory(string serviceName, [FromQuery] int hours = 24, CancellationToken cancellationToken = default)
    {
        try
        {
            var period = TimeSpan.FromHours(Math.Min(hours, 168)); // Max 1 week
            var history = await _healthCheckService.GetHealthHistoryAsync(serviceName, period, cancellationToken);

            return Ok(new
            {
                serviceName,
                period = $"{period.TotalHours} hours",
                history
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Service health history failed for {ServiceName}", serviceName);
            return StatusCode(500, new
            {
                serviceName,
                error = ex.Message
            });
        }
    }

    [HttpGet("system")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<SystemHealthDto>> GetSystemHealth(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("System health check endpoint called");
        var status = await _healthManager.GetSystemHealthAsync(cancellationToken);
        return Ok(status);
    }

    [HttpGet("database")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<HealthComponentDto>> GetDatabaseHealth(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Database health check endpoint called");
        var status = await _healthManager.GetDatabaseHealthAsync(cancellationToken);
        return Ok(status);
    }

    [HttpGet("database/diagnostics")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<IActionResult> GetDatabaseDiagnostics(CancellationToken cancellationToken = default)
    {
        try
        {
            var health = await _healthManager.GetDatabaseHealthAsync(cancellationToken);

            return Ok(new
            {
                status = "Database diagnostics completed",
                health = health,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database diagnostics failed");
            return StatusCode(500, new
            {
                status = "error",
                error = "An internal error occurred during database diagnostics.",
                timestamp = DateTime.UtcNow
            });
        }
    }

    [HttpPost("database/seed")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<IActionResult> SeedDatabase(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Database seed requested");

            // Ensure database is created
            var dbCreated = await _databaseSeedService.EnsureDatabaseCreatedAsync(cancellationToken);

            // Seed test data
            var dataSeed = await _databaseSeedService.SeedTestDataAsync(cancellationToken);

            // Get counts
            var boatCount = await _databaseSeedService.GetBoatCountAsync(cancellationToken);
            var favoriteCount = await _databaseSeedService.GetFavoriteCountAsync(cancellationToken);

            return Ok(new
            {
                status = "success",
                message = "Database seeded successfully",
                databaseCreated = dbCreated,
                dataSeeded = dataSeed,
                counts = new
                {
                    boats = boatCount,
                    favorites = favoriteCount
                },
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database seeding failed");
            return StatusCode(500, new
            {
                status = "error",
                error = "An internal error occurred during database seeding.",
                timestamp = DateTime.UtcNow
            });
        }
    }
}
