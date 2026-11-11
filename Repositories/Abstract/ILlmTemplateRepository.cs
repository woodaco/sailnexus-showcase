
using SailNexus.Models.LlmTemplates;
using System.Linq.Expressions;

namespace SailNexus.Repositories.Abstract
{
    /// <summary>
    /// Repository interface for LLM template persistence and retrieval operations
    /// </summary>
    public interface ILlmTemplateRepository : IGenericRepository<LlmGeneratedTemplate>
    {
        // LlmGeneratedTemplate specialized operations
        Task<LlmGeneratedTemplate?> GetTemplateByDomainAsync(string domain, bool includeInactive = false, CancellationToken cancellationToken = default);
        Task<IEnumerable<LlmGeneratedTemplate>> GetTemplatesByStatusAsync(LlmTemplateStatus status, CancellationToken cancellationToken = default);
        Task<IEnumerable<LlmGeneratedTemplate>> GetActiveTemplatesAsync(CancellationToken cancellationToken = default);
        Task<IEnumerable<LlmGeneratedTemplate>> GetTemplatesRequiringValidationAsync(int limit = 10, CancellationToken cancellationToken = default);
        Task<IEnumerable<LlmGeneratedTemplate>> GetTemplatesForRefinementAsync(decimal minSuccessRate = 0.7m, CancellationToken cancellationToken = default);
        Task<bool> ArchiveTemplateAsync(int id, CancellationToken cancellationToken = default);

        // WebsiteAnalysis operations
        Task<WebsiteAnalysis?> GetWebsiteAnalysisByDomainAsync(string domain, CancellationToken cancellationToken = default);
        Task<WebsiteAnalysis?> GetLatestWebsiteAnalysisAsync(string targetUrl, CancellationToken cancellationToken = default);
        Task<IEnumerable<WebsiteAnalysis>> GetWebsiteAnalysesRequiringReanalysisAsync(CancellationToken cancellationToken = default);
        Task<WebsiteAnalysis> CreateWebsiteAnalysisAsync(WebsiteAnalysis analysis, CancellationToken cancellationToken = default);
        Task<WebsiteAnalysis> UpdateWebsiteAnalysisAsync(WebsiteAnalysis analysis, CancellationToken cancellationToken = default);

        // Validation operations
        Task<LlmTemplateValidationResult> AddValidationResultAsync(LlmTemplateValidationResult result, CancellationToken cancellationToken = default);
        Task<IEnumerable<LlmTemplateValidationResult>> GetValidationHistoryAsync(int templateId, int limit = 10, CancellationToken cancellationToken = default);
        Task<LlmTemplateValidationResult?> GetLatestValidationAsync(int templateId, CancellationToken cancellationToken = default);

        // Refinement operations
        Task<LlmTemplateRefinement> AddRefinementAsync(LlmTemplateRefinement refinement, CancellationToken cancellationToken = default);
        Task<IEnumerable<LlmTemplateRefinement>> GetRefinementHistoryAsync(int templateId, CancellationToken cancellationToken = default);
        Task<IEnumerable<LlmTemplateRefinement>> GetRefinementsAsync(int templateId, CancellationToken cancellationToken = default);
        Task<int> GetNextRefinementIterationAsync(int templateId, CancellationToken cancellationToken = default);

        // Field mapping operations
        Task<IEnumerable<WebsiteFieldMapping>> GetFieldMappingsAsync(int websiteAnalysisId, CancellationToken cancellationToken = default);
        Task<WebsiteFieldMapping> CreateFieldMappingAsync(WebsiteFieldMapping mapping, CancellationToken cancellationToken = default);
        Task<bool> UpdateFieldMappingsAsync(IEnumerable<WebsiteFieldMapping> mappings, CancellationToken cancellationToken = default);

        // Metrics and analytics
        Task<LlmTemplateMetrics> RecordMetricsAsync(LlmTemplateMetrics metrics, CancellationToken cancellationToken = default);
        Task<IEnumerable<LlmTemplateMetrics>> GetMetricsByDomainAsync(string domain, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
        Task<IEnumerable<LlmTemplateMetrics>> GetMetricsByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
        Task<Dictionary<string, decimal>> GetDomainSuccessRatesAsync(CancellationToken cancellationToken = default);
        Task<Dictionary<LlmTemplateStatus, int>> GetTemplateStatusCountsAsync(CancellationToken cancellationToken = default);

        // Batch operations
        Task<int> PromoteTemplateToProductionAsync(int templateId, CancellationToken cancellationToken = default);
        Task<int> BulkUpdateTemplateStatusAsync(Expression<Func<LlmGeneratedTemplate, bool>> predicate, LlmTemplateStatus newStatus, CancellationToken cancellationToken = default);
        Task<int> CleanupOldTemplatesAsync(DateTime cutoffDate, CancellationToken cancellationToken = default);

        // Search and filtering
        Task<IEnumerable<LlmGeneratedTemplate>> SearchTemplatesAsync(
            string? searchTerm = null,
            string? domain = null,
            LlmTemplateStatus? status = null,
            decimal? minConfidenceScore = null,
            bool? requiresReview = null,
            int skip = 0,
            int take = 20,
            string orderBy = "GeneratedAt",
            bool descending = true, CancellationToken cancellationToken = default);

        // Performance queries
        Task<Dictionary<string, object>> GetTemplatePerformanceStatsAsync(int templateId);
        Task<IEnumerable<dynamic>> GetTopPerformingTemplatesAsync(int limit = 10, CancellationToken cancellationToken = default);
        Task<IEnumerable<dynamic>> GetFailingTemplatesAsync(decimal maxSuccessRate = 0.5m, int limit = 10, CancellationToken cancellationToken = default);

        // Utility methods
        Task<bool> TemplateExistsAsync(string domain, CancellationToken cancellationToken = default);
        Task<int> GetTemplateCountAsync(CancellationToken cancellationToken = default);
        Task<DateTime?> GetLastGenerationTimeAsync(string domain, CancellationToken cancellationToken = default);
    }
}
