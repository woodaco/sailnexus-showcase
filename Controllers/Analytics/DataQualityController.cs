using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Analytics.DataQuality;
using SailNexus.DTOs.Common;
using SailNexus.Filters;
using SailNexus.Managers.Abstract;
using SailNexus.Models.DataQuality;
using DtoDataQualityIssue = SailNexus.DTOs.Analytics.DataQualityIssue;

namespace SailNexus.Controllers.Analytics;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[AnalyticsMetrics]
public class DataQualityController : ControllerBase
{
    private readonly IDataQualityManager _dataQualityManager;
    private readonly ILogger<DataQualityController> _logger;

    public DataQualityController(
        IDataQualityManager dataQualityManager,
        ILogger<DataQualityController> logger)
    {
        _dataQualityManager = dataQualityManager;
        _logger = logger;
    }

    [HttpGet("listings/{listingId}/assessment")]
    [ProducesResponseType(typeof(DataQualityMetric), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<DataQualityMetric>>> AssessListingQuality(int listingId)
    {
        var assessment = await _dataQualityManager.AssessListingQualityAsync(listingId);
        return Ok(ApiResponse<DataQualityMetric>.Ok(assessment));
    }

    [HttpGet("listings/{listingId}/score-breakdown")]
    [ProducesResponseType(typeof(QualityScoreBreakdown), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<QualityScoreBreakdown>>> GetQualityScoreBreakdown(int listingId)
    {
        var breakdown = await _dataQualityManager.GetQualityScoreBreakdownAsync(listingId);
        return Ok(ApiResponse<QualityScoreBreakdown>.Ok(breakdown));
    }

    [HttpGet("listings/{listingId}/validation")]
    [ProducesResponseType(typeof(ValidationSummary), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ValidationSummary>>> ValidateListingIntegrity(int listingId)
    {
        var validation = await _dataQualityManager.ValidateListingIntegrityAsync(listingId);
        return Ok(ApiResponse<ValidationSummary>.Ok(validation));
    }

    [HttpGet("listings/{listingId}/issues")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DtoDataQualityIssue>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<PagedResult<DtoDataQualityIssue>>>> GetQualityIssues(
        int listingId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        // W7-9: Skip/Take pushed to SQL inside the manager instead of paging an
        // in-memory list returned from the engine.
        var paged = await _dataQualityManager.GetQualityIssuesPagedAsync(
            listingId, page, pageSize, cancellationToken);
        return Ok(ApiResponse<PagedResult<DtoDataQualityIssue>>.Ok(paged));
    }

    [HttpGet("listings/{listingId}/suggestions")]
    [ProducesResponseType(typeof(QualityImprovementSuggestions), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<QualityImprovementSuggestions>>> GetImprovementSuggestions(int listingId)
    {
        var suggestions = await _dataQualityManager.GetImprovementSuggestionsAsync(listingId);
        return Ok(ApiResponse<QualityImprovementSuggestions>.Ok(suggestions));
    }

    [HttpGet("listings/{listingId}/compliance")]
    [ProducesResponseType(typeof(ComplianceResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ComplianceResult>>> CheckCompliance(int listingId)
    {
        var compliance = await _dataQualityManager.CheckComplianceAsync(listingId);
        return Ok(ApiResponse<ComplianceResult>.Ok(compliance));
    }

    [HttpGet("listings/{listingId}/similar")]
    [ProducesResponseType(typeof(SimilarListingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<SimilarListingsResponse>>> FindSimilarListings(
        int listingId,
        [FromQuery] double threshold = 0.85,
        [FromQuery] int maxResults = 10)
    {
        if (threshold < 0.0 || threshold > 1.0)
        {
            return BadRequest(ApiResponse<SimilarListingsResponse>.ValidationError("Threshold must be between 0.0 and 1.0"));
        }

        if (maxResults < 1 || maxResults > 100)
        {
            return BadRequest(ApiResponse<SimilarListingsResponse>.ValidationError("MaxResults must be between 1 and 100"));
        }

        var response = await _dataQualityManager.FindSimilarListingsAsync(listingId, threshold, maxResults);
        return Ok(ApiResponse<SimilarListingsResponse>.Ok(response));
    }

    [HttpPost("listings/batch-assessment")]
    [ProducesResponseType(typeof(BatchQualityAssessmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<BatchQualityAssessmentResponse>>> AssessListingsBatch(
        [FromBody] BatchQualityAssessmentRequest request)
    {
        if (request.ListingIds == null || !request.ListingIds.Any())
        {
            return BadRequest(ApiResponse<BatchQualityAssessmentResponse>.ValidationError("ListingIds cannot be empty"));
        }

        if (request.ListingIds.Count > 100)
        {
            return BadRequest(ApiResponse<BatchQualityAssessmentResponse>.ValidationError("Maximum 100 listings can be assessed in a single batch"));
        }

        var response = await _dataQualityManager.AssessBatchAsync(request.ListingIds);
        return Ok(ApiResponse<BatchQualityAssessmentResponse>.Ok(response));
    }

    [HttpGet("reports/quality-metrics")]
    [ProducesResponseType(typeof(DataQualityMetricsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<DataQualityMetricsDto>>> GenerateQualityReport(
        [FromQuery] DateTime startDate,
        [FromQuery] DateTime endDate,
        [FromQuery] string? sourceFilter = null)
    {
        if (startDate >= endDate)
        {
            return BadRequest(ApiResponse<DataQualityMetricsDto>.ValidationError("Start date must be before end date"));
        }

        if ((endDate - startDate).TotalDays > 365)
        {
            return BadRequest(ApiResponse<DataQualityMetricsDto>.ValidationError("Date range cannot exceed 365 days"));
        }

        var report = await _dataQualityManager.GenerateQualityReportAsync(startDate, endDate, sourceFilter);
        return Ok(ApiResponse<DataQualityMetricsDto>.Ok(report));
    }

    [HttpGet("reports/quality-trends")]
    [ProducesResponseType(typeof(QualityBenchmarkResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<QualityBenchmarkResult>>> AnalyzeQualityTrends(
        [FromQuery] int daysPeriod = 30)
    {
        if (daysPeriod < 1 || daysPeriod > 365)
        {
            return BadRequest(ApiResponse<QualityBenchmarkResult>.ValidationError("Days period must be between 1 and 365"));
        }

        var trends = await _dataQualityManager.AnalyzeTrendsAsync(daysPeriod);
        return Ok(ApiResponse<QualityBenchmarkResult>.Ok(trends));
    }

    [HttpGet("statistics/basic")]
    [ProducesResponseType(typeof(BasicQualityStatistics), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<BasicQualityStatistics>>> GetBasicQualityStatistics()
    {
        var statistics = await _dataQualityManager.GetBasicStatisticsAsync();
        return Ok(ApiResponse<BasicQualityStatistics>.Ok(statistics));
    }

    [HttpPost("config/validate")]
    [ProducesResponseType(typeof(ConfigValidationResult), StatusCodes.Status200OK)]
    public ActionResult<ApiResponse<ConfigValidationResult>> ValidateConfiguration(
        [FromBody] QualityAssessmentConfig config)
    {
        var result = new ConfigValidationResult
        {
            IsValid = true,
            ValidationMessages = new List<string>(),
            ConfigType = "QualityAssessment"
        };

        // Validate configuration parameters
        if (config.QualityThresholds == null || !config.QualityThresholds.Any())
        {
            result.IsValid = false;
            result.ValidationMessages.Add("Quality thresholds are required");
        }

        if (config.FieldWeights == null || !config.FieldWeights.Any())
        {
            result.IsValid = false;
            result.ValidationMessages.Add("Field weights are required");
        }

        // Validate threshold values
        if (config.QualityThresholds != null)
        {
            foreach (var threshold in config.QualityThresholds)
            {
                if (threshold.Value < 0 || threshold.Value > 100)
                {
                    result.IsValid = false;
                    result.ValidationMessages.Add($"Threshold '{threshold.Key}' must be between 0 and 100");
                }
            }
        }

        // Validate field weights sum
        if (config.FieldWeights != null && config.FieldWeights.Any())
        {
            var totalWeight = config.FieldWeights.Sum(w => w.Value);
            if (Math.Abs(totalWeight - 100) > 0.1) // Allow small floating point differences
            {
                result.ValidationMessages.Add($"Field weights should sum to 100, but sum to {totalWeight:F1}");
            }
        }

        if (result.IsValid)
        {
            result.ValidationMessages.Add("Configuration is valid");
        }

        return Ok(ApiResponse<ConfigValidationResult>.Ok(result));
    }
}
