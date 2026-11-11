using SailNexus.Models.Extractions;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Service responsible for processing extraction rejection feedback and generating
/// learned rules that improve future extraction accuracy.
///
/// This service:
/// 1. Persists rejection feedback to the database
/// 2. Identifies patterns across multiple rejections
/// 3. Generates extraction rules (selectors to avoid, validation rules, etc.)
/// 4. Updates scraper configurations based on learned patterns
/// 5. Sends feedback to Python adaptive learning system for ML processing
/// 6. Tracks rule effectiveness over time
/// </summary>
public interface IExtractionFeedbackLearningService
{
    Task<ExtractionFeedback> ProcessRejectionFeedbackAsync(int reviewId);
    Task<List<ExtractionFeedback>> ProcessPendingFeedbackBatchAsync(int batchSize = 50);
    Task<List<ExtractionRule>> AnalyzePatternsAndGenerateRulesAsync(string domain);
    Task<bool> ApplyRulesToScraperConfigurationAsync(int scraperConfigId);
    Task<List<ExtractionRule>> GetActiveRulesForDomainAsync(string domain);
    Task<ExtractionFeedbackStatistics> GetFeedbackStatisticsAsync(DateTime? since = null);
    Task SendFeedbackToPythonLearningSystemAsync(ExtractionFeedback feedback);
}
