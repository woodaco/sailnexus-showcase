using SailNexus.Models.Extractions;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Integration;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Extraction;

public class ExtractionFeedbackLearningService : IExtractionFeedbackLearningService
{
    private readonly IExtractionFeedbackRepository _feedbackRepository;
    private readonly IExtractionRuleRepository _ruleRepository;
    private readonly IExtractionReviewRepository _reviewRepository;
    private readonly IDomReplayCaptureRepository _domReplayCaptureRepository;
    private readonly IScraperConfigurationRepository _scraperConfigRepository;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ILogger<ExtractionFeedbackLearningService> _logger;

    // Minimum number of similar patterns before generating a rule
    private const int MinPatternsForRule = 3;
    // Minimum confidence for a rule to be created
    private const double MinRuleConfidence = 0.6;

    public ExtractionFeedbackLearningService(
        IExtractionFeedbackRepository feedbackRepository,
        IExtractionRuleRepository ruleRepository,
        IExtractionReviewRepository reviewRepository,
        IDomReplayCaptureRepository domReplayCaptureRepository,
        IScraperConfigurationRepository scraperConfigRepository,
        IPythonScraperHttpClient pythonClient,
        ILogger<ExtractionFeedbackLearningService> logger)
    {
        _feedbackRepository = feedbackRepository;
        _ruleRepository = ruleRepository;
        _reviewRepository = reviewRepository;
        _domReplayCaptureRepository = domReplayCaptureRepository;
        _scraperConfigRepository = scraperConfigRepository;
        _pythonClient = pythonClient;
        _logger = logger;
    }

    public async Task<ExtractionFeedback> ProcessRejectionFeedbackAsync(int reviewId)
    {
        _logger.LogInformation("Processing rejection feedback for review {ReviewId}", reviewId);

        // Load the review with all related data (includes ExtractionCapture)
        var review = await _reviewRepository.GetByIdAsync(reviewId);

        if (review == null)
            throw new KeyNotFoundException($"Review {reviewId} not found");

        if (review.Status != ReviewStatus.Rejected)
        {
            _logger.LogWarning("Review {ReviewId} is not rejected (status: {Status})", reviewId, review.Status);
            throw new InvalidOperationException($"Review {reviewId} is not rejected");
        }

        var existingFeedback = await _feedbackRepository.GetByReviewIdAsync(reviewId);

        if (existingFeedback != null)
        {
            _logger.LogInformation("Feedback already exists for review {ReviewId}", reviewId);
            return existingFeedback;
        }

        // Load DOM replay capture for element details
        var domReplayCapture = await _domReplayCaptureRepository.GetByExtractionCaptureIdWithElementsAsync(review.ExtractionCaptureId);

        // Build failed elements JSON from affected fields
        var affectedFields = !string.IsNullOrEmpty(review.AffectedFieldsJson)
            ? JsonSerializer.Deserialize<List<string>>(review.AffectedFieldsJson)
            : new List<string>();

        var failedElements = new List<object>();
        if (domReplayCapture?.ExtractedElements != null && affectedFields != null)
        {
            foreach (var element in domReplayCapture.ExtractedElements.Where(e => affectedFields.Contains(e.FieldName)))
            {
                failedElements.Add(new
                {
                    fieldName = element.FieldName,
                    xpath = element.XPath,
                    cssSelector = element.CssSelector,
                    extractedValue = element.ExtractedValue,
                    confidence = element.Confidence,
                    extractionStage = element.ExtractedAtStage
                });
            }
        }

        var patternHash = GeneratePatternHash(
            review.ExtractionCapture?.Domain ?? "",
            review.RejectionCategory ?? "unspecified",
            affectedFields ?? new List<string>()
        );

        var similarPatternCount = await _feedbackRepository.CountByPatternHashAsync(patternHash);

        var feedback = new ExtractionFeedback
        {
            ExtractionReviewId = reviewId,
            ExtractionCaptureId = review.ExtractionCaptureId,
            ScraperConfigurationId = review.ExtractionCapture?.ScraperConfigurationId,
            Domain = review.ExtractionCapture?.Domain ?? string.Empty,
            SourceUrl = review.ExtractionCapture?.SourceUrl,
            RejectionCategory = review.RejectionCategory ?? "unspecified",
            FeedbackNotes = review.ReviewNotes,
            AffectedFieldsJson = review.AffectedFieldsJson,
            FailedElementsJson = failedElements.Count > 0 ? JsonSerializer.Serialize(failedElements) : null,
            QualityScore = review.QualityScore,
            QualityLevel = review.QualityLevel,
            PatternHash = patternHash,
            SimilarPatternCount = similarPatternCount + 1,
            PatternConfidence = CalculatePatternConfidence(similarPatternCount + 1),
            RejectedAt = review.ReviewedAt ?? DateTime.UtcNow,
            ReviewedByUserId = review.ReviewedByUserId,
            CreatedAt = DateTime.UtcNow
        };

        // Add feedback and mark review as processed in a single SaveChanges call
        // Both repositories share the same scoped DbContext, so this is atomic
        _feedbackRepository.Add(feedback);
        review.FeedbackProcessed = true;
        review.FeedbackProcessedAt = DateTime.UtcNow;
        await _feedbackRepository.SaveChangesAsync();

        _logger.LogInformation(
            "Created feedback {FeedbackId} for review {ReviewId}. Domain: {Domain}, Category: {Category}, PatternCount: {PatternCount}",
            feedback.Id, reviewId, feedback.Domain, feedback.RejectionCategory, feedback.SimilarPatternCount);

        var totalCount = await _feedbackRepository.CountByPatternHashAsync(patternHash);
        var confidence = CalculatePatternConfidence(totalCount);
        await _feedbackRepository.UpdateSimilarPatternCountsAsync(patternHash, totalCount, confidence);

        if (feedback.SimilarPatternCount >= MinPatternsForRule)
        {
            _logger.LogInformation(
                "Pattern threshold reached for {Domain}/{Category}. Triggering rule generation.",
                feedback.Domain, feedback.RejectionCategory);

            await AnalyzePatternsAndGenerateRulesAsync(feedback.Domain);
        }

        // Send to Python learning system (external call - non-critical)
        try
        {
            await SendFeedbackToPythonLearningSystemAsync(feedback);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send feedback to Python learning system - continuing");
        }

        return feedback;
    }
    public async Task<List<ExtractionFeedback>> ProcessPendingFeedbackBatchAsync(int batchSize = 50)
    {
        var unprocessedReviewIds = await _reviewRepository.GetUnprocessedRejectedReviewIdsAsync(batchSize);

        var processedFeedbacks = new List<ExtractionFeedback>();

        foreach (var reviewId in unprocessedReviewIds)
        {
            try
            {
                var feedback = await ProcessRejectionFeedbackAsync(reviewId);
                processedFeedbacks.Add(feedback);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing feedback for review {ReviewId}", reviewId);
            }
        }

        return processedFeedbacks;
    }

    /// <summary>
    /// Analyze patterns for a domain and generate extraction rules
    /// </summary>
    public async Task<List<ExtractionRule>> AnalyzePatternsAndGenerateRulesAsync(string domain)
    {
        _logger.LogInformation("Analyzing patterns for domain {Domain}", domain);

        var feedbackGroups = await _feedbackRepository.GetUnprocessedPatternGroupsAsync(domain, MinPatternsForRule);

        var generatedRules = new List<ExtractionRule>();

        foreach (var group in feedbackGroups)
        {
            var rules = await GenerateRulesFromPatternGroupAsync(domain, group.Category, group.Feedbacks);
            generatedRules.AddRange(rules);

            // Mark feedback as rule-updated
            foreach (var feedback in group.Feedbacks)
            {
                feedback.RulesUpdated = true;
                feedback.RulesUpdatedAt = DateTime.UtcNow;
            }
        }

        await _feedbackRepository.SaveChangesAsync();

        _logger.LogInformation(
            "Generated {RuleCount} rules from {PatternCount} pattern groups for domain {Domain}",
            generatedRules.Count, feedbackGroups.Count, domain);

        return generatedRules;
    }

    /// <summary>
    /// Generate rules from a group of similar feedback patterns
    /// </summary>
    private async Task<List<ExtractionRule>> GenerateRulesFromPatternGroupAsync(
        string domain,
        string category,
        List<ExtractionFeedback> feedbacks)
    {
        var rules = new List<ExtractionRule>();

        // Analyze which fields are consistently problematic
        var fieldCounts = new Dictionary<string, int>();
        var selectorCounts = new Dictionary<string, Dictionary<string, int>>(); // field -> selector -> count

        foreach (var feedback in feedbacks)
        {
            if (string.IsNullOrEmpty(feedback.AffectedFieldsJson))
                continue;

            var affectedFields = JsonSerializer.Deserialize<List<string>>(feedback.AffectedFieldsJson);
            if (affectedFields == null) continue;

            foreach (var field in affectedFields)
            {
                fieldCounts[field] = fieldCounts.GetValueOrDefault(field) + 1;
            }

            // Analyze failed elements for selector patterns
            if (!string.IsNullOrEmpty(feedback.FailedElementsJson))
            {
                try
                {
                    var elements = JsonSerializer.Deserialize<List<JsonElement>>(feedback.FailedElementsJson);
                    if (elements != null)
                    {
                        foreach (var element in elements)
                        {
                            var fieldName = element.TryGetProperty("fieldName", out var fn) ? fn.GetString() : null;
                            var xpath = element.TryGetProperty("xpath", out var xp) ? xp.GetString() : null;
                            var cssSelector = element.TryGetProperty("cssSelector", out var cs) ? cs.GetString() : null;

                            if (fieldName != null)
                            {
                                if (!selectorCounts.ContainsKey(fieldName))
                                    selectorCounts[fieldName] = new Dictionary<string, int>();

                                var selector = xpath ?? cssSelector ?? "";
                                if (!string.IsNullOrEmpty(selector))
                                {
                                    selectorCounts[fieldName][selector] =
                                        selectorCounts[fieldName].GetValueOrDefault(selector) + 1;
                                }
                            }
                        }
                    }
                }
                catch (JsonException)
                {
                // Ignore parsing errors
                }
            }
        }

        // Generate rules for consistently problematic fields
        var totalFeedbacks = feedbacks.Count;
        foreach (var (fieldName, count) in fieldCounts)
        {
            var proportion = (double)count / totalFeedbacks;
            if (proportion < 0.5) continue; // Skip if field not in >50% of feedbacks

            string? badSelector = null;
            if (selectorCounts.TryGetValue(fieldName, out var selectors))
            {
                var mostCommonSelector = selectors.MaxBy(kv => kv.Value);
                if (mostCommonSelector.Value >= MinPatternsForRule)
                {
                    badSelector = mostCommonSelector.Key;
                }
            }

            var rule = await CreateRuleForCategoryAsync(domain, fieldName, category, badSelector, proportion, totalFeedbacks);
            if (rule != null)
            {
                var existingRule = await _ruleRepository.FindMatchingRuleAsync(rule.Domain, rule.FieldName, rule.RuleType, rule.Selector);

                if (existingRule != null)
                {
                    existingRule.SupportCount += totalFeedbacks;
                    existingRule.Confidence = Math.Min(1.0, existingRule.Confidence + 0.1);
                    existingRule.UpdatedAt = DateTime.UtcNow;
                    _logger.LogInformation("Updated existing rule {RuleId} for {Domain}/{Field}", existingRule.Id, domain, fieldName);
                }
                else
                {
                    _ruleRepository.Add(rule);
                    rules.Add(rule);
                    _logger.LogInformation("Created new rule for {Domain}/{Field}: {RuleType}", domain, fieldName, rule.RuleType);
                }
            }
        }

        return rules;
    }
    private Task<ExtractionRule?> CreateRuleForCategoryAsync(
        string domain,
        string fieldName,
        string category,
        string? badSelector,
        double confidence,
        int supportCount)
    {
        ExtractionRule? rule = category switch
        {
            "wrong_element" when !string.IsNullOrEmpty(badSelector) => new ExtractionRule
            {
                Domain = domain,
                FieldName = fieldName,
                RuleType = "AVOID_SELECTOR",
                Selector = badSelector,
                Reason = $"This selector consistently extracts wrong data for {fieldName}",
                Confidence = confidence,
                SupportCount = supportCount,
                Priority = 10
            },

            "wrong_field_value" => new ExtractionRule
            {
                Domain = domain,
                FieldName = fieldName,
                RuleType = "VALIDATION_REQUIRED",
                RuleConfigJson = JsonSerializer.Serialize(new { requiresHumanValidation = true }),
                Reason = $"Values for {fieldName} frequently incorrect, requires additional validation",
                Confidence = confidence,
                SupportCount = supportCount,
                Priority = 5
            },

            "parsing_error" => new ExtractionRule
            {
                Domain = domain,
                FieldName = fieldName,
                RuleType = "PARSING_ADJUSTMENT",
                RuleConfigJson = JsonSerializer.Serialize(new { needsCustomParser = true, fieldType = fieldName }),
                Reason = $"Parsing errors for {fieldName}, may need custom parser",
                Confidence = confidence,
                SupportCount = supportCount,
                Priority = 8
            },

            "wrong_currency" => new ExtractionRule
            {
                Domain = domain,
                FieldName = fieldName,
                RuleType = "CURRENCY_CHECK",
                RuleConfigJson = JsonSerializer.Serialize(new { detectCurrency = true, defaultCurrency = "USD" }),
                Reason = $"Currency detection issues for {fieldName}",
                Confidence = confidence,
                SupportCount = supportCount,
                Priority = 7
            },

            "missing_data" => new ExtractionRule
            {
                Domain = domain,
                FieldName = fieldName,
                RuleType = "FALLBACK_REQUIRED",
                RuleConfigJson = JsonSerializer.Serialize(new { needsFallbackSelector = true }),
                Reason = $"Field {fieldName} frequently missing, needs fallback extraction strategy",
                Confidence = confidence,
                SupportCount = supportCount,
                Priority = 6
            },

            _ => null
        };

        return Task.FromResult(rule);
    }
    public async Task<bool> ApplyRulesToScraperConfigurationAsync(int scraperConfigId)
    {
        var scraperConfig = await _scraperConfigRepository.GetByIdAsync(scraperConfigId);

        if (scraperConfig == null)
            return false;

        string domain = "";
        if (Uri.TryCreate(scraperConfig.TargetUrl, UriKind.Absolute, out var uri))
        {
            domain = uri.Host;
        }

        var rules = await GetActiveRulesForDomainAsync(domain);

        if (!rules.Any())
        {
            _logger.LogInformation("No active rules for domain {Domain}", domain);
            return true;
        }

        var ruleConfig = new
        {
            avoidSelectors = rules
                .Where(r => r.RuleType == "AVOID_SELECTOR")
                .Select(r => new { r.FieldName, r.Selector, r.Reason })
                .ToList(),
            validationRules = rules
                .Where(r => r.RuleType == "VALIDATION_REQUIRED")
                .Select(r => new { r.FieldName, r.RuleConfigJson })
                .ToList(),
            parsingRules = rules
                .Where(r => r.RuleType == "PARSING_ADJUSTMENT" || r.RuleType == "CURRENCY_CHECK")
                .Select(r => new { r.FieldName, r.RuleType, r.RuleConfigJson })
                .ToList(),
            fallbackRules = rules
                .Where(r => r.RuleType == "FALLBACK_REQUIRED")
                .Select(r => new { r.FieldName, r.RuleConfigJson })
                .ToList()
        };

        scraperConfig.LearnedRulesJson = JsonSerializer.Serialize(ruleConfig);
        scraperConfig.LearnedRulesAppliedAt = DateTime.UtcNow;
        scraperConfig.UpdatedAt = DateTime.UtcNow;

        foreach (var rule in rules)
        {
            rule.ApplicationCount++;
            rule.LastAppliedAt = DateTime.UtcNow;
        }

        await _ruleRepository.SaveChangesAsync();

        _logger.LogInformation(
            "Applied {RuleCount} learned rules to scraper configuration {ConfigId}",
            rules.Count, scraperConfigId);

        return true;
    }
    public async Task<List<ExtractionRule>> GetActiveRulesForDomainAsync(string domain)
    {
        return await _ruleRepository.GetActiveRulesForDomainAsync(domain);
    }
    public async Task<ExtractionFeedbackStatistics> GetFeedbackStatisticsAsync(DateTime? since = null)
    {
        var stats = await _feedbackRepository.GetStatisticsAsync(since);

        stats.ActiveRulesCount = await _feedbackRepository.GetActiveRulesCountAsync();

        return stats;
    }
    public async Task SendFeedbackToPythonLearningSystemAsync(ExtractionFeedback feedback)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient(TimeSpan.FromSeconds(30));

            var affectedFields = !string.IsNullOrEmpty(feedback.AffectedFieldsJson)
                ? JsonSerializer.Deserialize<List<string>>(feedback.AffectedFieldsJson)
                : new List<string>();

            var payload = new
            {
                reviewId = feedback.ExtractionReviewId,
                extractionCaptureId = feedback.ExtractionCaptureId,
                domain = feedback.Domain,
                sourceUrl = feedback.SourceUrl,
                rejectionCategory = feedback.RejectionCategory,
                reviewNotes = feedback.FeedbackNotes,
                affectedFields = affectedFields,
                qualityScore = feedback.QualityScore,
                qualityLevel = feedback.QualityLevel,
                rejectedAt = feedback.RejectedAt,
                reviewedByUserId = feedback.ReviewedByUserId,
                patternHash = feedback.PatternHash,
                similarPatternCount = feedback.SimilarPatternCount
            };

            var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl("/api/v1/adaptive-learning/rejection-feedback"), content);

            if (response.IsSuccessStatusCode)
            {
                feedback.LearningProcessed = true;
                feedback.LearningProcessedAt = DateTime.UtcNow;
                await _feedbackRepository.SaveChangesAsync();
                _logger.LogDebug("Sent feedback {FeedbackId} to Python learning system", feedback.Id);
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Python service rejected feedback: {StatusCode} - {Error}",
                    response.StatusCode, error);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending feedback to Python service");
            throw;
        }
    }
    private static string GeneratePatternHash(string domain, string category, List<string> affectedFields)
    {
        var sortedFields = affectedFields.OrderBy(f => f).ToList();
        var input = $"{domain}:{category}:{string.Join(",", sortedFields)}";
        return SailNexus.Infrastructure.CryptoUtility.ComputeSha256(input).ToUpperInvariant()[..16];
    }
    private static double CalculatePatternConfidence(int count)
    {
        // Logarithmic confidence increase
        return Math.Min(1.0, 0.3 + (Math.Log(count + 1) * 0.2));
    }
}

/// <summary>
/// Statistics about extraction feedback
/// </summary>
public class ExtractionFeedbackStatistics
{
    public int TotalFeedbacks { get; set; }
    public int ProcessedFeedbacks { get; set; }
    public int RulesGeneratedFeedbacks { get; set; }
    public double AverageQualityScore { get; set; }
    public int UniqueDomainsAffected { get; set; }
    public int ActiveRulesCount { get; set; }
    public Dictionary<string, int> ByCategory { get; set; } = new();
    public Dictionary<string, int> ByDomain { get; set; } = new();
}
