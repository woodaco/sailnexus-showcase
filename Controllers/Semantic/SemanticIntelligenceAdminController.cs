using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.DTOs.Semantic;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services;
using SailNexus.Services.Semantic;

namespace SailNexus.Controllers.Semantic;

/// <summary>
/// Admin-side semantic-intelligence surface — health, diagnostics,
/// configuration, validation, and optimization probes. Split out of the
/// pre-T-0687 partial-class scheme. URLs preserved byte-for-byte under
/// <c>/api/semanticintelligence</c>.
///
/// SignalR fan-out happens inside the `scraper:semantic` stream consumer
/// via <see cref="ISemanticBroadcaster"/>. Poll-style health endpoints do
/// not push — clients pull through the GET endpoints in this controller.
/// </summary>
[ApiController]
[Route("api/semanticintelligence")]
[Authorize]
public class SemanticIntelligenceAdminController : ApiControllerBase
{
    private readonly IPythonSemanticHealthManager _health;
    private readonly ISemanticConfigurationManager _config;
    private readonly ISemanticProductionManager _production;
    private readonly ILogger<SemanticIntelligenceAdminController> _logger;

    public SemanticIntelligenceAdminController(
        IPythonSemanticHealthManager health,
        ISemanticConfigurationManager config,
        ISemanticProductionManager production,
        ILogger<SemanticIntelligenceAdminController> logger)
    {
        _health = health;
        _config = config;
        _production = production;
        _logger = logger;
    }

    [HttpGet("health")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<SemanticIntelligenceHealthDto>>> GetSystemHealth(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _health.GetSystemHealthAsync(cancellationToken);
            return Ok(ApiResponse<SemanticIntelligenceHealthDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system health");
            return StatusCode(500, ApiResponse<SemanticIntelligenceHealthDto>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("health/python-service")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<bool>>> TestPythonServiceConnection(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _health.TestPythonServiceConnectionAsync(cancellationToken);
            return Ok(ApiResponse<bool>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing Python service connection");
            return StatusCode(500, ApiResponse<bool>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("health/python-service/details")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<Dictionary<string, object>?>>> GetPythonServiceHealth(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _health.GetPythonServiceHealthAsync(cancellationToken);
            return Ok(ApiResponse<Dictionary<string, object>?>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Python service health");
            return StatusCode(500, ApiResponse<Dictionary<string, object>?>.InternalError("An internal error occurred."));
        }
    }

    [HttpPost("maintenance")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<bool>>> PerformSystemMaintenance(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _health.PerformSystemMaintenanceAsync(cancellationToken);
            return Ok(ApiResponse<bool>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing system maintenance");
            return StatusCode(500, ApiResponse<bool>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("diagnostics")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<Dictionary<string, object>>>> GetSystemDiagnostics(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _health.GetSystemDiagnosticsAsync(cancellationToken);
            return Ok(ApiResponse<Dictionary<string, object>>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system diagnostics");
            return StatusCode(500, ApiResponse<Dictionary<string, object>>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("configuration")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<Dictionary<string, object>>>> GetSemanticIntelligenceConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _config.GetSemanticIntelligenceConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<Dictionary<string, object>>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting semantic intelligence configuration");
            return StatusCode(500, ApiResponse<Dictionary<string, object>>.InternalError("An internal error occurred."));
        }
    }

    [HttpPut("configuration")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<bool>>> UpdateSemanticIntelligenceConfiguration(
        [FromBody] Dictionary<string, object> configuration,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _config.UpdateSemanticIntelligenceConfigurationAsync(configuration, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating semantic intelligence configuration");
            return StatusCode(500, ApiResponse<bool>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("validate-setup")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<bool>>> ValidateSemanticIntelligenceSetup(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _config.ValidateSemanticIntelligenceSetupAsync(cancellationToken);
            return Ok(ApiResponse<bool>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating semantic intelligence setup");
            return StatusCode(500, ApiResponse<bool>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("optimization/status")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<SemanticOptimizationStatusDto?>>> GetProductionOptimizationStatus(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _production.GetProductionOptimizationStatusAsync(cancellationToken);
            return Ok(ApiResponse<SemanticOptimizationStatusDto?>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting production optimization status");
            return StatusCode(500, ApiResponse<SemanticOptimizationStatusDto?>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Predict content quality using semantic intelligence.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("optimization/predict-quality")]
    public async Task<ActionResult<ApiResponse<SemanticQualityPredictionResponseDto?>>> PredictContentQuality(
        [FromBody] QualityPredictionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _production.PredictContentQualityAsync(request, cancellationToken);
            return Ok(ApiResponse<SemanticQualityPredictionResponseDto?>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error predicting content quality");
            return StatusCode(500, ApiResponse<SemanticQualityPredictionResponseDto?>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Detect advanced duplicates using semantic analysis.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("optimization/detect-duplicates")]
    public async Task<ActionResult<ApiResponse<SemanticDuplicateDetectionResponseDto?>>> DetectAdvancedDuplicates(
        [FromBody] DuplicateDetectionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _production.DetectAdvancedDuplicatesAsync(request, cancellationToken);
            return Ok(ApiResponse<SemanticDuplicateDetectionResponseDto?>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting advanced duplicates");
            return StatusCode(500, ApiResponse<SemanticDuplicateDetectionResponseDto?>.InternalError("An internal error occurred."));
        }
    }
}
