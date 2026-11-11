using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Health;

namespace SailNexus.Controllers.Health;

/// <summary>
/// Admin-only LLM-runtime probes under <c>/api/health</c>: passive status
/// (<c>/llm</c>), live test query (<c>/llm/test</c>), and full diagnostic
/// sweep (<c>/llm/diagnostic</c>). Separated from the broader system
/// diagnostics in <see cref="HealthDiagnosticsController"/> because the
/// managed-LLM lifecycle has distinct timeout semantics (5s hard cap on
/// the passive probe) and a narrower dependency surface
/// (<see cref="IHealthManager"/> only).
/// </summary>
[ApiController]
[Route("api/health")]
[Produces("application/json")]
[Authorize]
public class HealthLlmController : ApiControllerBase
{
    private readonly IHealthManager _healthManager;
    private readonly ILogger<HealthLlmController> _logger;

    public HealthLlmController(
        IHealthManager healthManager,
        ILogger<HealthLlmController> logger)
    {
        _healthManager = healthManager;
        _logger = logger;
    }

    [HttpGet("llm")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<LlmHealthStatus>> GetLlmHealth(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("LLM health check endpoint called");

        try
        {
            // Enforce a hard timeout so one offline server can't stall the UI.
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));
            var healthTask = _healthManager.GetLlmHealthAsync(timeoutCts.Token);
            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);

            var completed = await Task.WhenAny(healthTask, timeoutTask);
            if (completed != healthTask)
            {
                _logger.LogWarning("LLM health check timed out after 5 seconds");
                return Ok(new LlmHealthStatus
                {
                    IsHealthy = false,
                    ErrorMessage = "Health check timed out",
                    LastChecked = DateTime.UtcNow
                });
            }

            return Ok(await healthTask);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("LLM health check timed out after 5 seconds");
            return Ok(new LlmHealthStatus
            {
                IsHealthy = false,
                ErrorMessage = "Health check timed out",
                LastChecked = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LLM health check failed");
            return Ok(new LlmHealthStatus
            {
                IsHealthy = false,
                ErrorMessage = $"Health check failed: {ex.Message}",
                LastChecked = DateTime.UtcNow
            });
        }
    }

    [HttpPost("llm/test")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<IActionResult> TestLlmConnection([FromBody] LlmTestRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("LLM test requested by {User}", User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Unknown");

        try
        {
            var response = await _healthManager.TestLlmConnectionAsync(request.Query, request.Temperature ?? 0.7f, cancellationToken);

            return Ok(new
            {
                success = true,
                response = response.Response,
                timestamp = response.Timestamp,
                responseTime = response.ResponseTimeMs,
                inferenceTimeMs = response.InferenceTimeMs,
                queueDepth = response.QueueDepth,
                successRate = response.SuccessRate,
                memoryPercent = response.MemoryPercent,
                activeWorkers = response.ActiveWorkers,
                totalWorkers = response.TotalWorkers,
                asOfUtc = response.AsOfUtc,
                status = new
                {
                    state = response.IsHealthy ? "Online" : "Error",
                    message = response.IsHealthy ? "LLM service responding normally" : "LLM service unavailable"
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LLM test failed");

            return Ok(new
            {
                success = false,
                error = ex.Message,
                timestamp = DateTime.UtcNow,
                status = new
                {
                    state = "Offline",
                    message = "LLM service is not responding"
                }
            });
        }
    }

    [HttpPost("llm/diagnostic")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<IActionResult> RunLlmDiagnostic(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("LLM diagnostic requested by {User}", User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Unknown");

        try
        {
            var diagnostic = await _healthManager.RunLlmDiagnosticAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                diagnostic = new
                {
                    overallHealth = diagnostic.IsHealthy ? "Healthy" : "Unhealthy",
                    responseTime = diagnostic.ResponseTimeMs,
                    lastSuccessfulQuery = diagnostic.LastSuccessfulQuery,
                    status = new
                    {
                        state = diagnostic.IsHealthy ? "Online" : "Error",
                        healthPercentage = diagnostic.IsHealthy ? 100 : 0,
                        message = diagnostic.IsHealthy
                            ? "LLM service is operating normally"
                            : diagnostic.ErrorMessage ?? "LLM service is not responding"
                    }
                },
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LLM diagnostic failed");

            return Ok(new
            {
                success = false,
                error = ex.Message,
                diagnostic = new
                {
                    overallHealth = "Critical",
                    status = new
                    {
                        state = "Offline",
                        healthPercentage = 0,
                        message = "Diagnostic failed - LLM service unreachable"
                    }
                },
                timestamp = DateTime.UtcNow
            });
        }
    }
}
