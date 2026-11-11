using System.Text;
using System.Text.Json;
using SailNexus.DTOs.Semantic;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services;
using SailNexus.Services.Integration;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class PythonSemanticHealthManager : IPythonSemanticHealthManager
{
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ICacheService _cache;
    private readonly ISemanticIntelligenceSystemService _system;
    private readonly ISemanticDataOpsManager _dataOps;
    private readonly ISemanticLearningRulesManager _learningRulesEval;
    private readonly IAdaptiveLearningRuleService _learningRulesSvc;
    private readonly IAnalysisResultService _analysisResults;
    private readonly ILogger<PythonSemanticHealthManager> _logger;

    public PythonSemanticHealthManager(
        IPythonScraperHttpClient pythonClient,
        ICacheService cache,
        ISemanticIntelligenceSystemService system,
        ISemanticDataOpsManager dataOps,
        ISemanticLearningRulesManager learningRulesEval,
        IAdaptiveLearningRuleService learningRulesSvc,
        IAnalysisResultService analysisResults,
        ILogger<PythonSemanticHealthManager> logger)
    {
        _pythonClient = pythonClient;
        _cache = cache;
        _system = system;
        _dataOps = dataOps;
        _learningRulesEval = learningRulesEval;
        _learningRulesSvc = learningRulesSvc;
        _analysisResults = analysisResults;
        _logger = logger;
    }

    public async Task<bool> TestPythonServiceConnectionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();
            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/semantic/health"), cancellationToken);

            var isHealthy = response.IsSuccessStatusCode;
            _logger.LogInformation("Python service connection test: {Status}", isHealthy ? "SUCCESS" : "FAILED");

            return isHealthy;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing Python service connection");
            return false;
        }
    }

    public async Task<Dictionary<string, object>?> GetPythonServiceHealthAsync(CancellationToken cancellationToken = default)
    {
        const string cacheKey = "python_service_health";
        const string cacheNullSentinel = "python_service_health:null_sentinel";

        var cached = await _cache.GetAsync<Dictionary<string, object>>(cacheKey);
        if (cached != null)
        {
            return cached;
        }

        var nullSentinel = await _cache.GetAsync<bool?>(cacheNullSentinel);
        if (nullSentinel.HasValue)
        {
            return null;
        }

        try
        {
            using var httpClient = _pythonClient.CreateClient();

            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/semantic/system-status"), cts.Token);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cts.Token);
                var result = JsonSerializer.Deserialize<Dictionary<string, object>>(content);
                if (result != null)
                {
                    await _cache.SetAsync(cacheKey, result, TimeSpan.FromSeconds(30));
                }
                else
                {
                    await _cache.SetAsync(cacheNullSentinel, (bool?)true, TimeSpan.FromSeconds(30));
                }
                return result;
            }

            await _cache.SetAsync(cacheNullSentinel, (bool?)true, TimeSpan.FromSeconds(30));
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            _logger.LogWarning("Python service health check failed: {Message}", ex.Message);
            await _cache.SetAsync(cacheNullSentinel, (bool?)true, TimeSpan.FromSeconds(30));
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Python service health");
            await _cache.SetAsync(cacheNullSentinel, (bool?)true, TimeSpan.FromSeconds(30));
            return null;
        }
    }

    public async Task<bool> SendPythonServiceCommandAsync(string command, Dictionary<string, object> parameters, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new { command, parameters };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/command"), jsonContent, cancellationToken);

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending Python service command: {Command}", command);
            return false;
        }
    }

    public async Task<SemanticIntelligenceHealthDto> GetSystemHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var health = await _system.GetSystemHealthAsync();

            var pythonHealth = await GetPythonServiceHealthAsync(cancellationToken);
            if (pythonHealth != null)
            {
                var systemHealthValue = pythonHealth.GetValueOrDefault("system_health", "unknown")?.ToString();
                var isPythonHealthy = Enum.TryParse<HealthStatus>(systemHealthValue, ignoreCase: true, out var pythonStatus)
                    && pythonStatus == HealthStatus.Healthy;

                var pythonComponentHealth = new ComponentHealthDto
                {
                    ComponentName = "PythonSemanticService",
                    IsHealthy = isPythonHealthy,
                    Status = systemHealthValue ?? HealthStatus.Unknown.ToString().ToLowerInvariant(),
                    HealthScore = isPythonHealthy ? 100m : 0m,
                    IsOperational = isPythonHealthy,
                    ErrorMessage = !isPythonHealthy
                                  ? $"Python service status: {systemHealthValue ?? "unknown"}"
                                  : null,
                    LastChecked = DateTime.UtcNow,
                    LastSuccessfulOperation = isPythonHealthy
                                             ? DateTime.UtcNow : null
                };

                health.ComponentHealth.Add(pythonComponentHealth);
            }

            return health;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system health");
            return new SemanticIntelligenceHealthDto
            {
                IsHealthy = false,
                OverallStatus = "error",
                Errors = new List<string> { ex.Message },
                LastHealthCheck = DateTime.UtcNow
            };
        }
    }

    public async Task<bool> PerformSystemMaintenanceAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting semantic intelligence system maintenance");

            await _dataOps.CleanupOldSemanticDataAsync(90, cancellationToken);

            await OptimizeLearningRulesAsync(cancellationToken);

            _logger.LogInformation("Semantic intelligence system maintenance completed");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during system maintenance");
            return false;
        }
    }

    public async Task<Dictionary<string, object>> GetSystemDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        var diagnostics = new Dictionary<string, object>();

        try
        {
            diagnostics["timestamp"] = DateTime.UtcNow;
            diagnostics["python_service_connection"] = await TestPythonServiceConnectionAsync(cancellationToken);
            diagnostics["database_connection"] = await TestDatabaseConnectionAsync();

            var systemHealth = await GetSystemHealthAsync(cancellationToken);
            diagnostics["overall_health"] = systemHealth.IsHealthy;
            diagnostics["component_count"] = systemHealth.ComponentHealth.Count;
            diagnostics["healthy_components"] = systemHealth.ComponentHealth.Count(c => c.IsHealthy);

            return diagnostics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system diagnostics");
            diagnostics["error"] = ex.Message;
            return diagnostics;
        }
    }

    public async Task<EmbeddingGenerationResult> TriggerEmbeddingGenerationAsync(List<EmbeddingBoatData> listings, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!listings.Any())
            {
                return new EmbeddingGenerationResult
                {
                    Success = true,
                    Total = 0,
                    SuccessCount = 0,
                    FailCount = 0
                };
            }

            _logger.LogInformation("Triggering embedding generation for {Count} listings", listings.Count);

            using var httpClient = _pythonClient.CreateClient();

            var pythonListings = listings.Select(l => new Dictionary<string, object?>
            {
                ["id"] = l.Id,
                ["make"] = l.Make,
                ["model"] = l.Model,
                ["year"] = l.Year,
                ["price"] = l.Price,
                ["boat_type"] = l.BoatType,
                ["location"] = l.Location,
                ["description"] = l.Description,
                ["length_overall"] = l.LengthOverall,
                ["beam"] = l.Beam,
                ["draft"] = l.Draft,
                ["displacement"] = l.Displacement,
                ["hull_material"] = l.HullMaterial,
                ["rig_type"] = l.RigType,
                ["engine_type"] = l.EngineType,
                ["condition"] = l.Condition,
                ["source_url"] = l.SourceUrl
            }).ToList();

            var payload = new
            {
                listings = pythonListings,
                chunk_size = 10
            };

            var jsonContent = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");

            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
            var response = await httpClient.PostAsync(
                _pythonClient.BuildUrl($"/api/v1/semantic/embed-listings"),
                jsonContent,
                cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cts.Token);
                _logger.LogWarning("Embedding generation failed: {StatusCode} - {Error}",
                    response.StatusCode, errorContent);

                return new EmbeddingGenerationResult
                {
                    Success = false,
                    Total = listings.Count,
                    ErrorMessage = $"Service returned {response.StatusCode}: {errorContent}"
                };
            }

            var responseContent = await response.Content.ReadAsStringAsync(cts.Token);
            using var doc = JsonDocument.Parse(responseContent);
            var data = doc.RootElement.GetProperty("data");

            var result = new EmbeddingGenerationResult
            {
                Success = true,
                Total = data.TryGetProperty("total", out var t) ? t.GetInt32() : listings.Count,
                SuccessCount = data.TryGetProperty("success_count", out var s) ? s.GetInt32() : 0,
                FailCount = data.TryGetProperty("fail_count", out var f) ? f.GetInt32() : 0
            };

            _logger.LogInformation(
                "Embedding generation complete: {Success}/{Total} succeeded",
                result.SuccessCount, result.Total);

            return result;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Embedding generation timed out for {Count} listings", listings.Count);
            return new EmbeddingGenerationResult
            {
                Success = false,
                Total = listings.Count,
                ErrorMessage = "Request timed out"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering embedding generation for {Count} listings", listings.Count);
            return new EmbeddingGenerationResult
            {
                Success = false,
                Total = listings.Count,
                ErrorMessage = ex.Message
            };
        }
    }

    // ── Private helpers ────────────────────────────────────────────────

    private async Task<bool> TestDatabaseConnectionAsync()
    {
        try
        {
            await _analysisResults.GetSemanticAnalysisResultsAsync(1, 1);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database connection test failed");
            return false;
        }
    }

    private async Task OptimizeLearningRulesAsync(CancellationToken cancellationToken)
    {
        try
        {
            var rules = await _learningRulesSvc.GetActiveLearningRulesAsync();

            foreach (var rule in rules)
            {
                var evaluation = await _learningRulesEval.EvaluateLearningRulePerformanceAsync(rule.Id, cancellationToken);

                if (evaluation.SuccessRate < 0.3 && rule.ApplicationCount > 10)
                {
                    rule.IsActive = false;
                    await _learningRulesSvc.UpdateLearningRuleAsync(new UpdateLearningRuleRequest
                    {
                        RuleId = rule.Id,
                        IsActive = false,
                        UpdateReason = "Poor performance - automatic deactivation"
                    });
                    _logger.LogInformation("Disabled poorly performing learning rule {RuleName} (success rate: {SuccessRate:P})",
                        rule.RuleName, evaluation.SuccessRate);
                }

                if (evaluation.SuccessRate > 0)
                {
                    rule.SuccessCount = (int)(rule.ApplicationCount * evaluation.SuccessRate);

                    var ruleModel = new AdaptiveLearningRule
                    {
                        Id = rule.Id,
                        RuleId = rule.RuleId,
                        RuleName = rule.RuleName,
                        RuleDescription = rule.RuleDescription,
                        RuleType = rule.RuleType,
                        RuleCategory = rule.RuleCategory,
                        Priority = rule.Priority,
                        ConfidenceScore = rule.ConfidenceScore,
                        ImpactScore = rule.ImpactScore,
                        ApplicationCount = rule.ApplicationCount,
                        SuccessCount = rule.SuccessCount,
                        IsActive = rule.IsActive,
                        CreatedAt = rule.CreatedAt,
                        LastAppliedAt = rule.LastAppliedAt,
                        ExpiresAt = rule.ExpiresAt
                    };

                    await _learningRulesSvc.UpdateAdaptiveLearningRuleAsync(ruleModel);
                }
            }

            _logger.LogInformation("Learning rule optimization completed for {RuleCount} rules", rules.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error optimizing learning rules");
        }
    }
}
