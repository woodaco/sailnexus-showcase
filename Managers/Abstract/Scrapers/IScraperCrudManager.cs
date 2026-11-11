using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// CRUD on scraper configurations: Create / Update / Delete / Clone / Get /
/// GetAll / GetActive / Toggle. Pure repo delegation carved from the Crud
/// partial of the pre-split PythonScraperManager (T-0688 sub-slice 3).
/// </summary>
public interface IScraperCrudManager
{
    Task<ScraperConfiguration> CreateScraperAsync(CreateScraperRequest request, CancellationToken cancellationToken = default);

    Task<ScraperConfiguration> UpdateScraperAsync(int scraperId, UpdateScraperRequest request, CancellationToken cancellationToken = default);

    Task DeleteScraperAsync(int scraperId, CancellationToken cancellationToken = default);

    /// <param name="newName">Defaults to "Copy of [original name]" if null.</param>
    Task<ScraperConfiguration> CloneScraperAsync(int scraperId, string? newName = null, CancellationToken cancellationToken = default);

    Task<ScraperConfiguration?> GetScraperAsync(int scraperId, CancellationToken cancellationToken = default);

    Task<List<ScraperConfiguration>> GetAllScrapersAsync(CancellationToken cancellationToken = default);

    Task<List<ScraperConfiguration>> GetActiveScrapersAsync(CancellationToken cancellationToken = default);

    Task<ScraperConfiguration> ToggleScraperAsync(int scraperId, bool isActive, CancellationToken cancellationToken = default);
}
