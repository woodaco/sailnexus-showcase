using Hangfire;
using SailNexus.Services.Extraction;

namespace SailNexus.Jobs;

/// <summary>
/// Background job that processes extraction rejection feedback and sends it to the
/// adaptive learning system to improve future extractions.
///
/// This job is enqueued whenever an extraction is rejected by a moderator.
/// It delegates to ExtractionFeedbackLearningService which:
/// - Persists feedback to the database with pattern hashing
/// - Identifies patterns across rejections using similarity analysis
/// - Generates extraction rules (selectors to avoid, validation rules, etc.)
/// - Updates scraper configurations with learned rules
/// - Sends feedback to Python adaptive learning system for ML processing
/// </summary>
public class ExtractionFeedbackLearningJob
{
    private readonly IExtractionFeedbackLearningService _feedbackService;
    private readonly ILogger<ExtractionFeedbackLearningJob> _logger;

    public ExtractionFeedbackLearningJob(
        IExtractionFeedbackLearningService feedbackService,
        ILogger<ExtractionFeedbackLearningJob> logger)
    {
        _feedbackService = feedbackService;
        _logger = logger;
    }

    /// <summary>
    /// Process a single rejection and create extraction feedback record.
    /// This triggers pattern analysis and potentially rule generation.
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 60, 300, 900 })]
    [Queue("learning")]
    public async Task ProcessRejectionFeedbackAsync(int reviewId)
    {
        _logger.LogInformation("Processing rejection feedback for review {ReviewId}", reviewId);

        try
        {
            var feedback = await _feedbackService.ProcessRejectionFeedbackAsync(reviewId);
            _logger.LogInformation(
                "Successfully processed rejection feedback {FeedbackId} for review {ReviewId}. " +
                "Domain: {Domain}, Category: {Category}, SimilarPatterns: {PatternCount}",
                feedback.Id, reviewId, feedback.Domain, feedback.RejectionCategory, feedback.SimilarPatternCount);
        }
        catch (KeyNotFoundException)
        {
            _logger.LogWarning("Review {ReviewId} not found, skipping feedback processing", reviewId);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning("Review {ReviewId} cannot be processed: {Message}", reviewId, ex.Message);
        }
    }

    /// <summary>
    /// Process a batch of unprocessed rejection feedbacks.
    /// This is a recurring job to catch any missed rejections.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 300, 600 })]
    [Queue("learning")]
    public async Task ProcessPendingRejectionFeedbacksAsync()
    {
        _logger.LogInformation("Processing pending rejection feedbacks batch...");

        var feedbacks = await _feedbackService.ProcessPendingFeedbackBatchAsync(50);

        if (feedbacks.Count > 0)
        {
            _logger.LogInformation("Processed {Count} pending rejection feedbacks", feedbacks.Count);
        }
        else
        {
            _logger.LogDebug("No pending rejection feedbacks to process");
        }
    }

    /// <summary>
    /// Analyze patterns for a domain and generate extraction rules.
    /// Called when pattern threshold is reached.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("learning")]
    public async Task AnalyzePatternsForDomainAsync(string domain)
    {
        _logger.LogInformation("Analyzing rejection patterns for domain {Domain}", domain);

        var rules = await _feedbackService.AnalyzePatternsAndGenerateRulesAsync(domain);

        _logger.LogInformation(
            "Generated {RuleCount} extraction rules for domain {Domain}",
            rules.Count, domain);
    }

    /// <summary>
    /// Apply learned rules to a scraper configuration.
    /// Called after rules are generated to update the scraper.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("learning")]
    public async Task ApplyLearnedRulesToScraperAsync(int scraperConfigId)
    {
        _logger.LogInformation("Applying learned rules to scraper configuration {ConfigId}", scraperConfigId);

        var success = await _feedbackService.ApplyRulesToScraperConfigurationAsync(scraperConfigId);

        if (success)
        {
            _logger.LogInformation("Successfully applied learned rules to scraper {ConfigId}", scraperConfigId);
        }
        else
        {
            _logger.LogWarning("Failed to apply learned rules to scraper {ConfigId} - configuration may not exist", scraperConfigId);
        }
    }
}
