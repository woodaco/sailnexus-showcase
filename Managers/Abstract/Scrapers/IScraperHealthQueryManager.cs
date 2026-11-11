using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// System-monitoring snapshot of the Python scraper subsystem. Carved from
/// the Health partial of the pre-split PythonScraperManager (T-0688
/// sub-slice 3).
/// </summary>
public interface IScraperHealthQueryManager
{
    Task<SystemMonitoringDto> GetPythonScraperHealthAsync(CancellationToken cancellationToken = default);
}
