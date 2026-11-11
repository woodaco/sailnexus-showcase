using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing scraper templates
/// </summary>
public interface IScraperTemplateRepository : IGenericRepository<ScraperTemplate>
{
    /// <summary>
    /// Search for templates with optional filters
    /// </summary>
    Task<List<ScraperTemplate>> SearchTemplatesAsync(string? scraperType, bool? isBuiltIn, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get all built-in templates
    /// </summary>
    Task<List<ScraperTemplate>> GetBuiltInTemplatesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the count of scraper configurations using this template
    /// </summary>
    Task<int> GetTemplateUsageCountAsync(int templateId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Seed the database with built-in templates
    /// </summary>
    Task SeedBuiltInTemplatesAsync(CancellationToken cancellationToken = default);
}
