using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Configuration;
using SailNexus.Models.Enums;
using SailNexus.Models.Health;
using SailNexus.Monitoring;
using SailNexus.Services;
using SailNexus.Services.Integration;
using System.Diagnostics;

namespace SailNexus.Managers.Concrete;

public class HealthManager : IHealthManager
{
    private const int LlmProbeMaxTokens = 500;
    private const float LlmProbeDefaultTemperature = 0.7f;
    private const float LlmDiagnosticTemperature = 0.1f;
    private const string DefaultAppVersion = "1.0.0";

    private readonly IHealthService _healthService;
    private readonly ILlmHealthService _llmHealthService;
    private readonly ILlmGenerationClient _llmGeneration;
    private readonly ILlmRouterClient _llmRouter;
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<HealthManager> _logger;

    public HealthManager(
        IHealthService healthService,
        ILlmHealthService llmHealthService,
        ILlmGenerationClient llmGeneration,
        ILlmRouterClient llmRouter,
        IConfiguration configuration,
        IServiceProvider serviceProvider,
        ILogger<HealthManager> logger)
    {
        _healthService = healthService;
        _llmHealthService = llmHealthService;
        _llmGeneration = llmGeneration;
        _llmRouter = llmRouter;
        _configuration = configuration;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<ApiHealthStatusDto> GetApiHealthAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Checking API health status");

        try
        {
            return await _healthService.GetApiHealthAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking API health status");

            return new ApiHealthStatusDto
            {
                Status = "unhealthy",
                Timestamp = DateTime.UtcNow,
                Version = _configuration["AppSettings:Version"] ?? DefaultAppVersion
            };
        }
    }

    public async Task<LlmHealthStatus> GetLlmHealthAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Checking LLM health status");

        try
        {
            return await _healthService.GetLlmHealthAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking LLM health status");

            return new LlmHealthStatus
            {
                IsHealthy = false,
                Status = "Error",
                ErrorMessage = "Failed to check LLM health status: " + ex.Message
            };
        }
    }

    public async Task<SystemHealthDto> GetSystemHealthAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Performing comprehensive system health check");

        var systemHealth = new SystemHealthDto
        {
            Timestamp = DateTime.UtcNow,
            Components = new List<HealthComponentDto>()
        };

        try
        {
            // Run health checks sequentially — underlying HealthService shares
            // a single DbContext that is not thread-safe for concurrent access
            var apiHealth = await GetApiHealthAsync(cancellationToken);
            var databaseHealth = await GetDatabaseHealthAsync(cancellationToken);
            var scraperHealth = await GetScraperHealthAsync(cancellationToken);
            var llmStatus = await GetLlmHealthAsync(cancellationToken);

            systemHealth.Components.Add(new HealthComponentDto
            {
                Name = "API",
                Status = apiHealth.Status,
                Message = "API service status"
            });

            systemHealth.Components.Add(databaseHealth);
            systemHealth.Components.Add(scraperHealth);
            systemHealth.Components.Add(new HealthComponentDto
            {
                Name = "LLM Service",
                Status = llmStatus.IsHealthy ? HealthStatus.Healthy.ToString() : HealthStatus.Unhealthy.ToString(),
                Message = llmStatus.ErrorMessage ?? llmStatus.Status ?? "Unknown status"
            });

            systemHealth.OverallStatus = systemHealth.Components.All(c => c.Status == HealthStatus.Healthy.ToString())
                ? HealthStatus.Healthy.ToString()
                : systemHealth.Components.Any(c => c.Status == HealthStatus.Unhealthy.ToString())
                    ? HealthStatus.Unhealthy.ToString()
                    : HealthStatus.Warning.ToString();

            _logger.LogInformation("System health check completed: {OverallStatus}", systemHealth.OverallStatus);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing system health check");

            systemHealth.OverallStatus = "Error";
            systemHealth.Components.Add(new HealthComponentDto
            {
                Name = "System",
                Status = "Error",
                Message = $"Failed to complete health check: {ex.Message}"
            });
        }

        return systemHealth;
    }

    public async Task<HealthComponentDto> GetDatabaseHealthAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Checking database health");

        try
        {
            return await _healthService.GetDatabaseHealthAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking database health");

            return new HealthComponentDto
            {
                Name = "Database",
                Status = "Error",
                Message = $"Failed to check database health: {ex.Message}"
            };
        }
    }

    public async Task<HealthComponentDto> GetScraperHealthAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Checking scraper health");

        try
        {
            return await _healthService.GetScraperHealthAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking scraper health");

            return new HealthComponentDto
            {
                Name = "Scrapers",
                Status = "Error",
                Message = $"Failed to check scraper health: {ex.Message}"
            };
        }
    }

    public async Task<LlmTestResponse> TestLlmConnectionAsync(string query, float temperature = LlmProbeDefaultTemperature, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Testing LLM connection with query: {Query}", query);

        var stopwatch = Stopwatch.StartNew();

        try
        {
            // First check if the LLM service is available
            var llmHealth = await GetLlmHealthAsync(cancellationToken);

            if (!llmHealth.IsHealthy)
            {
                var unavailableMetrics = await TryGetMetricsAsync();
                return new LlmTestResponse
                {
                    Response = "LLM service is not available. Error: " + (llmHealth.ErrorMessage ?? "Service unreachable"),
                    IsHealthy = false,
                    Timestamp = DateTime.UtcNow,
                    ResponseTimeMs = stopwatch.ElapsedMilliseconds,
                    InferenceTimeMs = null,
                    MemoryPercent = unavailableMetrics?.MemoryPercent,
                    QueueDepth = unavailableMetrics?.QueueDepth,
                    SuccessRate = unavailableMetrics?.SuccessRate,
                    ActiveWorkers = unavailableMetrics?.ActiveWorkers,
                    TotalWorkers = unavailableMetrics?.TotalWorkers,
                    AsOfUtc = unavailableMetrics?.AsOfUtc,
                };
            }

            // Create a standard test prompt
            var testPrompt = $@"You are an AI assistant for a sailboat marketplace application.
Respond helpfully to the following query about boats or the system:

Query: {query}

Provide a clear, helpful response.";

            var probeWatch = Stopwatch.StartNew();
            var result = await _llmGeneration.GenerateTextAsync(testPrompt, LlmProbeMaxTokens, temperature, cancellationToken);
            probeWatch.Stop();

            stopwatch.Stop();

            var hasValidResponse = result.Success && !string.IsNullOrWhiteSpace(result.Text);

            if (!hasValidResponse)
            {
                _logger.LogWarning("LLM returned empty response - service may be starting up or unavailable. Error: {Error}", result.Error);
            }

            // Real metrics from the Python router. Null when the router is
            // unreachable — never fabricated. The probe itself proves the
            // router answered text, so router/metrics should also succeed
            // here unless something disconnected mid-test.
            var metrics = await TryGetMetricsAsync();

            return new LlmTestResponse
            {
                Response = hasValidResponse ? result.Text : "LLM service returned an empty response. The service may still be starting up or the LLM provider may not be responding.",
                IsHealthy = hasValidResponse,
                Timestamp = DateTime.UtcNow,
                ResponseTimeMs = stopwatch.ElapsedMilliseconds,
                InferenceTimeMs = (int)probeWatch.ElapsedMilliseconds,
                MemoryPercent = metrics?.MemoryPercent,
                QueueDepth = metrics?.QueueDepth,
                SuccessRate = metrics?.SuccessRate,
                ActiveWorkers = metrics?.ActiveWorkers,
                TotalWorkers = metrics?.TotalWorkers,
                AsOfUtc = metrics?.AsOfUtc ?? DateTime.UtcNow,
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "LLM connection test failed");

            return new LlmTestResponse
            {
                Response = $"LLM connection test failed: {ex.Message}",
                IsHealthy = false,
                Timestamp = DateTime.UtcNow,
                ResponseTimeMs = stopwatch.ElapsedMilliseconds
            };
        }
    }

    private async Task<LlmLoadBalancerMetricsDto?> TryGetMetricsAsync()
    {
        try
        {
            return await _llmRouter.GetLoadBalancerMetricsAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch LLM router metrics — leaving fields null");
            return null;
        }
    }

    public async Task<LlmDiagnosticResult> RunLlmDiagnosticAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Running LLM diagnostic check");

        var stopwatch = Stopwatch.StartNew();

        try
        {
            // Test basic LLM responsiveness
            var testQuery = "System diagnostic: Report your operational status.";
            var testResult = await TestLlmConnectionAsync(testQuery, LlmDiagnosticTemperature, cancellationToken);

            stopwatch.Stop();

            return new LlmDiagnosticResult
            {
                IsHealthy = testResult.IsHealthy && !string.IsNullOrEmpty(testResult.Response),
                ResponseTimeMs = stopwatch.ElapsedMilliseconds,
                LastSuccessfulQuery = testResult.IsHealthy ? DateTime.UtcNow : null,
                ErrorMessage = testResult.IsHealthy ? null : "LLM service not responding"
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "LLM diagnostic failed");

            return new LlmDiagnosticResult
            {
                IsHealthy = false,
                ResponseTimeMs = stopwatch.ElapsedMilliseconds,
                LastSuccessfulQuery = null,
                ErrorMessage = $"Diagnostic failure: {ex.Message}"
            };
        }
    }

    public async Task<ServiceUrlConfiguration?> GetServiceUrlConfigurationAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            return await context.ServiceUrlConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get service URL configuration");
            return null;
        }
    }
}
