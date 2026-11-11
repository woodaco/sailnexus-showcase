using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Configuration;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Managers.Abstract.Semantic;

// T-0688: SemanticIntelligenceManager god-class (5919 LOC, ~70 methods,
// 14 partials) split into 14 narrow interfaces. ≤ 8 methods each.
// Shared helpers (SemanticPayloadHelpers, SemanticJsonHelpers,
// ISemanticResultPersistence, ISemanticPoller) are internal — not
// exposed on the narrow interfaces.

/// <summary>Triggering + orchestration of semantic analyses.</summary>
public interface ISemanticAnalysisOrchestrator
{
    Task<TriggerSemanticAnalysisResponse> TriggerSemanticAnalysisAsync(TriggerSemanticAnalysisRequest request, CancellationToken cancellationToken = default);
    Task<SemanticAnalysisResultDto?> RunComprehensiveSemanticAnalysisAsync(int scraperRunId, int scraperId, List<Dictionary<string, object>> contentItems, Dictionary<string, object>? configuration = null, CancellationToken cancellationToken = default);
    Task<SemanticClusterDto?> RunSemanticClusteringAsync(int scraperRunId, int scraperId, List<Dictionary<string, object>> contentItems, Dictionary<string, object>? configuration = null, CancellationToken cancellationToken = default);
    Task<bool> TriggerBoatClusteringAsync(int scraperRunId, int scraperId, List<Dictionary<string, object>> boatListings, CancellationToken cancellationToken = default);
    Task<MarketIntelligenceResultDto?> RunMarketIntelligenceAnalysisAsync(int scraperRunId, int scraperId, List<Dictionary<string, object>> marketData, string analysisScope = "comprehensive", CancellationToken cancellationToken = default);
    Task<SemanticRecommendationResultDto?> GenerateSemanticRecommendationsAsync(int scraperRunId, int scraperId, Dictionary<string, object> userPreferences, string recommendationType = "personalized", string context = "buyer", int maxRecommendations = 10, CancellationToken cancellationToken = default);
}

/// <summary>Lifecycle queries against in-flight analyses.</summary>
public interface ISemanticAnalysisLifecycle
{
    Task<List<SemanticAnalysisResultDto>> GetRunningAnalysesAsync(CancellationToken cancellationToken = default);
    Task<bool> CancelAnalysisAsync(string analysisId, CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>?> GetAnalysisProgressAsync(string analysisId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Worker → master callback ingestion. Owns the three analysis-completion
/// events the stream consumer fan-out depends on.
/// </summary>
public interface ISemanticCallbacksManager
{
    Task<bool> ProcessSemanticAnalysisCallbackAsync(SemanticAnalysisCallbackRequest request, CancellationToken cancellationToken = default);
    Task<bool> ProcessMarketIntelligenceCallbackAsync(MarketIntelligenceCallbackRequest request, CancellationToken cancellationToken = default);
    Task<bool> ProcessRecommendationsCallbackAsync(RecommendationsCallbackRequest request, CancellationToken cancellationToken = default);
    Task<bool> ProcessLearningFeedbackCallbackAsync(LearningFeedbackCallbackRequest request, CancellationToken cancellationToken = default);

    event EventHandler<SemanticAnalysisCompletedEventArgs> AnalysisCompleted;
    event EventHandler<SemanticAnalysisFailedEventArgs> AnalysisFailed;
    event EventHandler<SemanticLearningEventArgs> LearningEventOccurred;
}

/// <summary>Get / update / validate semantic-intelligence configuration.</summary>
public interface ISemanticConfigurationManager
{
    Task<Dictionary<string, object>> GetSemanticIntelligenceConfigurationAsync(CancellationToken cancellationToken = default);
    Task<bool> UpdateSemanticIntelligenceConfigurationAsync(Dictionary<string, object> configuration, CancellationToken cancellationToken = default);
    Task<bool> ValidateSemanticIntelligenceSetupAsync(CancellationToken cancellationToken = default);
}

/// <summary>Bootstrap counters consumed by the readiness probe.</summary>
public interface ISemanticReadinessManager
{
    Task<int> GetBoatListingCountAsync(CancellationToken cancellationToken = default);
    Task<DateTime?> GetLastSemanticAnalysisTimeAsync(CancellationToken cancellationToken = default);
    Task<int> GetClusterCountAsync(CancellationToken cancellationToken = default);
}

/// <summary>Adaptive-learning configuration CRUD.</summary>
public interface IAdaptiveLearningConfigurationManager
{
    Task<AdaptiveLearningConfigurationDto> GetAdaptiveLearningConfigurationAsync(CancellationToken cancellationToken = default);
    Task<AdaptiveLearningConfigurationDto> UpdateAdaptiveLearningConfigurationAsync(AdaptiveLearningConfigurationDto dto, string? userId, CancellationToken cancellationToken = default);
    Task<AdaptiveLearningConfigurationDto> ResetAdaptiveLearningConfigurationAsync(string? userId, CancellationToken cancellationToken = default);
}

/// <summary>Export, backup, restore, batch, cleanup, archive.</summary>
public interface ISemanticDataOpsManager
{
    Task<string> ExportSemanticIntelligenceDataAsync(DateTime fromDate, DateTime toDate, List<string>? analysisTypes = null, string format = "json", CancellationToken cancellationToken = default);
    Task<bool> BackupSemanticIntelligenceDataAsync(string backupLocation, CancellationToken cancellationToken = default);
    Task<bool> RestoreSemanticIntelligenceDataAsync(string backupLocation, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> RunBatchSemanticAnalysisAsync(List<int> scraperRunIds, List<string> analysisTypes, Dictionary<string, object>? configuration = null, CancellationToken cancellationToken = default);
    Task<bool> CleanupOldSemanticDataAsync(int retentionDays = 90, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> ArchiveSemanticDataAsync(DateTime beforeDate, CancellationToken cancellationToken = default);
}

/// <summary>Insights, trends, performance, top-clusters/segments stats.</summary>
public interface ISemanticInsightsManager
{
    Task<SemanticInsightsReport> GenerateSemanticInsightsReportAsync(DateTime fromDate, DateTime toDate, List<int>? scraperIds = null, CancellationToken cancellationToken = default);
    Task<List<SemanticTrendAnalysisDto>> GetSemanticTrendsAnalysisAsync(DateTime fromDate, DateTime toDate, string trendType = "all", CancellationToken cancellationToken = default);
    Task<SemanticPerformanceMetricsDto> GetSemanticPerformanceMetricsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<List<SemanticAnalysisResultDto>> GetRecentAnalysesAsync(int limit = 20, CancellationToken cancellationToken = default);
    Task<List<SemanticClusterDto>> GetTopClustersAsync(int limit = 10, CancellationToken cancellationToken = default);
    Task<List<MarketSegmentDto>> GetAllMarketSegmentsAsync(string? segmentType = null, int limit = 50, CancellationToken cancellationToken = default);
    Task<RecommendationStatisticsDto> GetRecommendationStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
}

/// <summary>Active rules + per-rule evaluation reports.</summary>
public interface ISemanticLearningRulesManager
{
    Task<List<AdaptiveLearningRuleDto>> GetActiveLearningRulesForScraperAsync(int scraperId, CancellationToken cancellationToken = default);
    Task<LearningRuleEvaluation> EvaluateLearningRulePerformanceAsync(int ruleId, CancellationToken cancellationToken = default);
}

/// <summary>Rule-performance aggregates, event log, per-scraper profiles.</summary>
public interface ISemanticLearningPerformanceManager
{
    Task<List<RulePerformanceDto>> GetAllLearningRulesPerformanceAsync(int? scraperId = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<RulePerformanceDto?> GetLearningRulePerformanceAsync(int ruleId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<List<LearningEventDto>> GetLearningEventsAsync(int? scraperId = null, string? eventType = null, DateTime? fromDate = null, DateTime? toDate = null, int limit = 100, CancellationToken cancellationToken = default);
    Task<List<ScraperLearningProfileDto>> GetScraperLearningProfilesAsync(int? scraperId = null, CancellationToken cancellationToken = default);
}

/// <summary>Market insights, segments, forecasts, sentiment, alerts.</summary>
public interface IMarketIntelligenceManager
{
    Task<MarketInsightsDto> GetMarketInsightsAsync(CancellationToken cancellationToken = default);
    Task<MarketInsightsSummaryDto> GetMarketInsightsSummaryAsync(CancellationToken cancellationToken = default);
    Task<LearningSystemStatisticsDto> GetLearningSystemStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<List<AlertDto>> GetSystemAlertsAsync(CancellationToken cancellationToken = default);
    Task<MarketSegmentDto?> GetMarketSegmentInsightsAsync(string segmentName, string segmentType, CancellationToken cancellationToken = default);
    Task<List<MarketForecastDto>> GetMarketForecastAsync(string marketCategory, int forecastDays = 30, CancellationToken cancellationToken = default);
    Task<CompetitiveAnalysisDto> GetCompetitiveAnalysisAsync(List<string> competitorIds, CancellationToken cancellationToken = default);
    Task<MarketSentimentDto> GetMarketSentimentAsync(int days = 30, string? category = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// Python-service health + system maintenance + embedding trigger
/// (the manager-side surface; the actual transport is
/// <c>IPythonScraperHttpClient</c>).
/// </summary>
public interface IPythonSemanticHealthManager
{
    Task<bool> TestPythonServiceConnectionAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>?> GetPythonServiceHealthAsync(CancellationToken cancellationToken = default);
    Task<bool> SendPythonServiceCommandAsync(string command, Dictionary<string, object> parameters, CancellationToken cancellationToken = default);
    Task<SemanticIntelligenceHealthDto> GetSystemHealthAsync(CancellationToken cancellationToken = default);
    Task<bool> PerformSystemMaintenanceAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>> GetSystemDiagnosticsAsync(CancellationToken cancellationToken = default);
    Task<EmbeddingGenerationResult> TriggerEmbeddingGenerationAsync(List<EmbeddingBoatData> listings, CancellationToken cancellationToken = default);
}

/// <summary>User-facing recommendation surface.</summary>
public interface ISemanticRecommendationsManager
{
    Task<List<SemanticRecommendationItemDto>> GetPersonalizedRecommendationsAsync(string userId, RecommendationPreferencesDto preferences, int maxRecommendations = 10, CancellationToken cancellationToken = default);
    Task<bool> TrackRecommendationInteractionAsync(int recommendationItemId, string interactionType, Dictionary<string, object>? metadata = null, CancellationToken cancellationToken = default);
    Task<RecommendationStatisticsDto> GetUserRecommendationStatsAsync(string userId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
}

/// <summary>Production optimization + quality + duplicate + validation.</summary>
public interface ISemanticProductionManager
{
    Task<SemanticOptimizationStatusDto?> GetProductionOptimizationStatusAsync(CancellationToken cancellationToken = default);
    Task<SemanticQualityPredictionResponseDto?> PredictContentQualityAsync(QualityPredictionRequestDto request, CancellationToken cancellationToken = default);
    Task<SemanticDuplicateDetectionResponseDto?> DetectAdvancedDuplicatesAsync(DuplicateDetectionRequestDto request, CancellationToken cancellationToken = default);
    Task<SemanticTestingResultsResponseDto?> GetComprehensiveTestingResultsAsync(string? testType = null, CancellationToken cancellationToken = default);
    Task<SemanticTriggerValidationResponseDto?> TriggerSystemValidationAsync(SemanticTriggerValidationRequestDto request, CancellationToken cancellationToken = default);
    Task<SemanticValidationProgressResponseDto?> GetValidationProgressAsync(string validationId, CancellationToken cancellationToken = default);
    Task<SemanticPredictorMetricsResponseDto?> GetPredictorMetricsAsync(CancellationToken cancellationToken = default);
    Task<SemanticLearningFromResultResponseDto?> ReportPredictionResultAsync(SemanticLearningFromResultRequestDto request, CancellationToken cancellationToken = default);
}

// ─── Event args + data DTOs ─────────────────────────────────────────────
// (Moved here verbatim from the deleted ISemanticIntelligenceManager.cs.)

public class SemanticAnalysisCompletedEventArgs : EventArgs
{
    public int AnalysisResultId { get; set; }
    public string AnalysisType { get; set; } = "";
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public decimal ConfidenceScore { get; set; }
    public long ProcessingTimeMs { get; set; }
    public DateTime CompletedAt { get; set; }
}

public class SemanticAnalysisFailedEventArgs : EventArgs
{
    public string AnalysisId { get; set; } = "";
    public string AnalysisType { get; set; } = "";
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public string ErrorMessage { get; set; } = "";
    public DateTime FailedAt { get; set; }
}

public class SemanticLearningEventArgs : EventArgs
{
    public int LearningResultId { get; set; }
    public string LearningEventId { get; set; } = "";
    public decimal LearningValue { get; set; }
    public int NewRulesCreated { get; set; }
    public int AdaptationsApplied { get; set; }
    public decimal PerformanceImprovement { get; set; }
    public DateTime OccurredAt { get; set; }
}

public class EmbeddingBoatData
{
    public int Id { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal Price { get; set; }
    public string? BoatType { get; set; }
    public string? Location { get; set; }
    public string? Description { get; set; }
    public decimal? LengthOverall { get; set; }
    public decimal? Beam { get; set; }
    public decimal? Draft { get; set; }
    public decimal? Displacement { get; set; }
    public string? HullMaterial { get; set; }
    public string? RigType { get; set; }
    public string? EngineType { get; set; }
    public string? Condition { get; set; }
    public string? SourceUrl { get; set; }
}

public class EmbeddingGenerationResult
{
    public bool Success { get; set; }
    public int Total { get; set; }
    public int SuccessCount { get; set; }
    public int FailCount { get; set; }
    public string? ErrorMessage { get; set; }
}
