using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SailNexus.Infrastructure.Boot;
using SailNexus.Monitoring;

namespace SailNexus.Controllers.Health;

/// <summary>
/// Anonymous container-healthcheck surface: <c>/api/health</c> (aggregate
/// status), <c>/api/health/live</c> (liveness, migration-gated),
/// <c>/api/health/ready</c> (readiness, migration-gated + service sweep),
/// <c>/api/health/boot</c> (named boot-signal triage). These are the
/// endpoints docker / compose / operators poll without auth; deeper
/// admin-only diagnostics live in <see cref="HealthDiagnosticsController"/>,
/// <see cref="HealthExternalServicesController"/>, and
/// <see cref="HealthLlmController"/>.
/// </summary>
[ApiController]
[Route("api/health")]
[Produces("application/json")]
[AllowAnonymous]
public class HealthController : ApiControllerBase
{
    private readonly IHealthCheckService _healthCheckService;
    private readonly ILogger<HealthController> _logger;

    public HealthController(
        IHealthCheckService healthCheckService,
        ILogger<HealthController> logger)
    {
        _healthCheckService = healthCheckService;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetHealth(CancellationToken cancellationToken = default)
    {
        try
        {
            var systemHealth = await _healthCheckService.GetSystemHealthAsync(cancellationToken);

            if (systemHealth.IsHealthy || systemHealth.OverallStatus == HealthStatus.Degraded)
            {
                return Ok(new
                {
                    status = "healthy",
                    timestamp = systemHealth.CheckTime,
                    version = GetType().Assembly.GetName().Version?.ToString() ?? "unknown",
                    responseTime = systemHealth.ResponseTime.TotalMilliseconds
                });
            }
            else
            {
                return StatusCode(503, new
                {
                    status = "unhealthy",
                    timestamp = systemHealth.CheckTime,
                    error = systemHealth.ErrorMessage,
                    healthPercentage = systemHealth.HealthPercentage
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Health check endpoint failed");
            return StatusCode(500, new
            {
                status = "error",
                timestamp = DateTime.UtcNow,
                error = "Health check system failure"
            });
        }
    }

    /// <summary>
    /// Whether an unhealthy service at this level makes the instance unable
    /// to serve. Unclassified checks are treated as required so a check
    /// that forgot to set its level can never silently stop gating.
    /// </summary>
    internal static bool IsReadinessBlocking(ServiceHealthLevel level)
        => level is ServiceHealthLevel.Critical or ServiceHealthLevel.Unknown;

    [HttpGet("ready")]
    [AllowAnonymous]
    public async Task<IActionResult> GetReadiness(
        [FromServices] Program.IMigrationReadySignal migrations,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Mirror the same migration gate that /health and /api/health/live
            // apply — readiness must be false until the schema is in place,
            // otherwise dependents that wait on /ready see a green light
            // before the DB-backed services can answer real queries.
            if (!migrations.IsReady)
            {
                return StatusCode(503, new
                {
                    status = "not ready",
                    reason = "ef_migrations_not_yet_applied",
                    timestamp = DateTime.UtcNow,
                });
            }

            var systemHealth = await _healthCheckService.GetSystemHealthAsync(cancellationToken);

            // Check all services for readiness
            var allServices = systemHealth.ServiceStatuses.ToList();
            var unhealthy = allServices.Where(s => !s.Value.IsHealthy).ToList();
            // Readiness answers "can this instance serve traffic?", so only
            // services the app cannot function without hold it back. Optional
            // and Important checks (LLM servers, scrapers, ...) mark the
            // instance degraded, which /api/health reports, but an instance
            // without an LLM still serves every non-AI request.
            var blocking = unhealthy.Count(s => IsReadinessBlocking(s.Value.Level));
            var degraded = unhealthy.Count - blocking;

            if (blocking == 0)
            {
                return Ok(new
                {
                    status = degraded == 0 ? "ready" : "ready (degraded)",
                    timestamp = systemHealth.CheckTime,
                    healthyServices = allServices.Count - unhealthy.Count,
                    degradedServices = degraded,
                    totalServices = allServices.Count
                });
            }
            else
            {
                return StatusCode(503, new
                {
                    status = "not ready",
                    timestamp = systemHealth.CheckTime,
                    unhealthyServices = unhealthy.Count,
                    blockingServices = blocking,
                    totalServices = allServices.Count,
                    error = $"{blocking} required service(s) are unhealthy"
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Readiness check failed");
            return StatusCode(500, new
            {
                status = "error",
                timestamp = DateTime.UtcNow,
                error = "Readiness check system failure"
            });
        }
    }

    [HttpGet("live")]
    [AllowAnonymous]
    public IActionResult GetLiveness([FromServices] Program.IMigrationReadySignal migrations)
    {
        try
        {
            // Hard gate: refuse to claim "alive" until EF migrations have applied.
            // Returning 503 here makes the container healthcheck fail, which keeps
            // compose `depends_on: service_healthy` consumers (scraper, tunnel)
            // waiting until the schema is actually in place. Without this gate,
            // a SQL-Server-still-initializing race lets backend stay up against
            // an empty schema and the bootstrap endpoint 500s on missing tables.
            // Matches the gate Program.cs::/health applied in commit 522e9eba.
            if (!migrations.IsReady)
            {
                return StatusCode(503, new
                {
                    status = "starting",
                    reason = "ef_migrations_not_yet_applied",
                    timestamp = DateTime.UtcNow,
                });
            }

            // Simple liveness check - just verify the application is running
            return Ok(new
            {
                status = "alive",
                timestamp = DateTime.UtcNow,
                uptime = DateTime.UtcNow - Process.GetCurrentProcess().StartTime.ToUniversalTime()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Liveness check failed");
            return StatusCode(500, new
            {
                status = "error",
                timestamp = DateTime.UtcNow,
                error = "Liveness check failure"
            });
        }
    }

    /// <summary>
    /// <c>/api/health/boot</c> — at-a-glance read of the host's boot-coordination
    /// state. Returns the aggregate <see cref="BootPhase"/>, every named signal
    /// (signaled vs pending, with first-signal timestamp), and how long the
    /// process has been running. Anonymous because it's a triage endpoint —
    /// docker healthchecks and the operator both poll this before reading
    /// other diagnostics.
    /// </summary>
    [HttpGet("boot")]
    [AllowAnonymous]
    public IActionResult GetBootStatus([FromServices] IBootGate gate)
    {
        var signals = gate.AllSignals
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => new
            {
                name = kv.Key,
                signaled = kv.Value.Signaled,
                signaledAtUtc = kv.Value.SignaledAtUtc,
                ageSeconds = kv.Value.SignaledAtUtc.HasValue
                    ? (DateTime.UtcNow - kv.Value.SignaledAtUtc.Value).TotalSeconds
                    : (double?)null,
            })
            .ToList();

        var pending = signals.Where(s => !s.signaled).Select(s => s.name).ToList();

        return Ok(new
        {
            phase = gate.Phase.ToString(),
            bootStartedAtUtc = gate.BootStartedAtUtc,
            sinceBootSeconds = gate.SinceBoot.TotalSeconds,
            pendingSignals = pending,
            signals,
        });
    }
}
