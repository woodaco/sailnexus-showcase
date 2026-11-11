using Hangfire;
using SailNexus.Services.AdaptiveLearning.Outcomes;

namespace SailNexus.Jobs;

/// <summary>
/// Resolves pending <c>AdaptiveLearningRecommendationOutcome</c> rows
/// whose measurement window has closed. Schedule: every 30 minutes.
/// Idempotent — only touches rows where <c>AfterMetricValue IS NULL</c>
/// and <c>AcceptedAt + MeasurementWindowDays &lt; now</c>.
/// </summary>
[Queue("learning")]
public sealed class AdaptiveLearningOutcomeMeasurementJob
{
    public const string JobId = "adaptive-learning-outcome-measurement";

    private readonly IRecommendationOutcomeService _outcomeService;
    private readonly ILogger<AdaptiveLearningOutcomeMeasurementJob> _logger;

    public AdaptiveLearningOutcomeMeasurementJob(
        IRecommendationOutcomeService outcomeService,
        ILogger<AdaptiveLearningOutcomeMeasurementJob> logger)
    {
        _outcomeService = outcomeService;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var measured = await _outcomeService.MeasurePendingAsync(DateTime.UtcNow, cancellationToken);
            if (measured > 0)
            {
                _logger.LogInformation(
                    "AdaptiveLearningOutcomeMeasurementJob measured {Count} outcomes", measured);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AdaptiveLearningOutcomeMeasurementJob failed");
        }
    }
}
