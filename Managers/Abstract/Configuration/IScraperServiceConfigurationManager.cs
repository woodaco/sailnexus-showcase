// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Owns the ScraperServiceConfiguration row — Python service URL/port,
// per-scraper page caps, request timeouts, retry attempts, default UA.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface IScraperServiceConfigurationManager
{
    Task<ScraperServiceConfiguration> GetScraperServiceConfigurationAsync(CancellationToken cancellationToken = default);

    Task<ScraperServiceConfiguration> UpdateScraperServiceConfigurationAsync(UpdateScraperServiceConfigurationRequest request, CancellationToken cancellationToken = default);

    Task<ScraperServiceConfiguration> ResetScraperServiceToDefaultsAsync(CancellationToken cancellationToken = default);
}
