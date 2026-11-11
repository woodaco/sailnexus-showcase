using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Abstract;

public interface IScraperTemplateManager
{
    Task<ScraperTemplateDto> GetTemplateAsync(int id, CancellationToken cancellationToken = default);
    Task<TemplateSearchResultDto> SearchTemplatesAsync(TemplateSearchRequest request, CancellationToken cancellationToken = default);
    Task<ScraperTemplateDto> CreateTemplateAsync(CreateScraperTemplateRequest request, string userId, CancellationToken cancellationToken = default);
    Task<ScraperTemplateDto> UpdateTemplateAsync(int id, UpdateScraperTemplateRequest request, string userId, CancellationToken cancellationToken = default);
    Task<bool> DeleteTemplateAsync(int id, CancellationToken cancellationToken = default);
    Task<ScraperConfiguration> CreateScraperFromTemplateAsync(CreateScraperFromTemplateRequest request, string userId, CancellationToken cancellationToken = default);
    Task<TemplateValidationResultDto> ValidateTemplateAsync(int templateId, Dictionary<string, object> parameterValues, CancellationToken cancellationToken = default);
    Task<TemplateUsageStatsDto> GetTemplateUsageStatsAsync(int templateId, CancellationToken cancellationToken = default);
    Task<List<ScraperTemplateDto>> GetBuiltInTemplatesAsync(CancellationToken cancellationToken = default);
    Task<TemplateComparisonDto> CompareTemplatesAsync(List<int> templateIds, CancellationToken cancellationToken = default);
    Task<string> GenerateConfigurationFromTemplateAsync(int templateId, Dictionary<string, object> parameterValues, CancellationToken cancellationToken = default);
    Task SeedBuiltInTemplatesAsync(CancellationToken cancellationToken = default);
}
