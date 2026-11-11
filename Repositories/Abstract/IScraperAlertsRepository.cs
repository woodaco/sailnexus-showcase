using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

public interface IScraperAlertsRepository : IGenericRepository<ScraperAlert>
{
    Task<List<ScraperAlert>> GetActiveScraperAlertsAsync(CancellationToken cancellationToken = default);
    Task<List<ScraperAlert>> GetScraperAlertsByConfigurationAsync(int configurationId, CancellationToken cancellationToken = default);
}
