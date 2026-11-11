using SailNexus.Models.LlmTemplates;

namespace SailNexus.Services.LlmTemplates;

public interface ILlmTemplateMetricsService
{
    // Basic tracking methods
    Task TrackGeneratedTemplateAsync(LlmGeneratedTemplate template);
    Task TrackValidationResultAsync(LlmTemplateValidationResult result);
    Task TrackRefinementAsync(LlmTemplateRefinement refinement);

    // Performance monitoring methods
    Task<Dictionary<string, object>> GetPerformanceStatsAsync(string domain, DateTime? startDate = null, DateTime? endDate = null);
    Task<Dictionary<string, decimal>> GetSuccessRatesByDomainAsync(DateTime? startDate = null, DateTime? endDate = null);
    Task<List<object>> GetTopPerformingTemplatesAsync(int limit = 10);
    Task<List<object>> GetUnderperformingTemplatesAsync(decimal maxSuccessRate = 0.7m, int limit = 10);

    // Advanced analytics
    Task<Dictionary<string, object>> GetTrendAnalysisAsync(string domain, int daysPeriod = 30);
    Task<object> GetRealTimeMetricsAsync();
    Task<List<object>> GetFailureAnalysisAsync(string? domain = null, int limit = 50);

    // Alerting thresholds
    Task CheckPerformanceAlertsAsync();
    Task<bool> IsTemplateUnderperformingAsync(int templateId, decimal threshold = 0.6m);
}
