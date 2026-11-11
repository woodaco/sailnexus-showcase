// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 2 — Config family).
// Owns the ScrapingBehaviorConfiguration row — page-navigation timeouts,
// rate-limit delays, template generation knobs, image-handling limits.
// Python's ConfigLoader hot-reloads this on every update.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration;

public interface IScrapingBehaviorConfigurationManager
{
    Task<ScrapingBehaviorConfiguration> GetScrapingBehaviorConfigurationAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns null on error — used by the Python endpoint fallback.</summary>
    Task<ScrapingBehaviorConfiguration?> GetScrapingBehaviorConfigurationSafeAsync(CancellationToken cancellationToken = default);

    /// <summary>Partial update — only non-null fields on the request are applied.</summary>
    Task<ScrapingBehaviorConfiguration> UpdateScrapingBehaviorConfigurationAsync(UpdateScrapingBehaviorConfigurationRequest request, CancellationToken cancellationToken = default);

    Task<ScrapingBehaviorConfiguration> ResetScrapingBehaviorConfigurationToDefaultsAsync(CancellationToken cancellationToken = default);
}
