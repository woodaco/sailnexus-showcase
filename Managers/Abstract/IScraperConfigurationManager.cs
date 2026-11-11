using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Abstract;

public interface IScraperConfigurationManager
{
    Task InitializeDefaultConfigurationsAsync(CancellationToken cancellationToken = default);
    Task<ScraperConfiguration?> GetConfigurationAsync(int scraperId, CancellationToken cancellationToken = default);
    Task UpdateConfigurationAsync(int scraperId, ScraperSettings settings, CancellationToken cancellationToken = default);
}
