using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

public interface IScraperConfigurationRepository : IGenericRepository<ScraperConfiguration>
{
    Task<ScraperConfiguration?> GetByTypeAsync(string scraperType, CancellationToken cancellationToken = default);
    Task<List<ScraperConfiguration>> GetActiveScrapersAsync(CancellationToken cancellationToken = default);
    Task<List<ScraperConfiguration>> GetScrapersByDomainAsync(string domain, CancellationToken cancellationToken = default);
}
