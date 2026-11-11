using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for scraper configuration operations
/// </summary>
public interface IScraperRepository : IGenericRepository<ScraperConfiguration>
{
    Task<List<ScraperConfiguration>> GetActiveScrapersAsync(CancellationToken cancellationToken = default);
    Task<ScraperConfiguration?> GetScraperByNameAsync(string name, CancellationToken cancellationToken = default);
    Task<ScraperRun> CreateRunAsync(ScraperRun run, CancellationToken cancellationToken = default);
    Task<ScraperRun> UpdateRunAsync(ScraperRun run, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetRunsByScraperConfigurationIdAsync(int scraperId, CancellationToken cancellationToken = default);
    Task<ScraperStatistics> GetScraperStatsAsync(int scraperId, CancellationToken cancellationToken = default);
}
