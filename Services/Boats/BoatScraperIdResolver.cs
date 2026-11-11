using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.Boats;

/// <summary>
/// Shared helpers for resolving scraper configuration IDs by type name or URL
/// domain. Extracted from the former BoatDataScrapingService partial-class
/// base when T-0688 split that god-class into IBoatUrlDiscoveryService,
/// IBoatSpecificationsScrapingService, and IBoatIntelligentScrapingService.
/// Internal static — not registered in DI; callers pass the repository and
/// logger they already hold.
/// </summary>
internal static class BoatScraperIdResolver
{
    public static async Task<int> GetScraperIdAsync(
        IScraperConfigurationRepository scraperConfigRepository,
        ILogger logger,
        string scraperType)
    {
        var config = await scraperConfigRepository.GetByTypeAsync(scraperType);
        if (config == null)
        {
            logger.LogWarning("Scraper configuration '{ScraperType}' not found. Using default ID 1.", scraperType);
            return 1; // Fallback to avoid breaking the system
        }

        if (!config.IsActive)
        {
            logger.LogWarning("Scraper configuration '{ScraperType}' (ID: {Id}) is inactive.", scraperType, config.Id);
        }

        return config.Id;
    }

    public static async Task<int> GetScraperIdByDomainAsync(
        IScraperConfigurationRepository scraperConfigRepository,
        ILogger logger,
        string url)
    {
        try
        {
            var uri = new Uri(url);
            var domain = uri.Host.ToLowerInvariant();

            var scraperName = domain switch
            {
                var d when d.Contains("yachtworld") => "YachtWorld",
                var d when d.Contains("sailboatlistings") => "BoatListings",
                var d when d.Contains("boattrader") => "BoatTrader",
                var d when d.Contains("sailboatdata") => "SailboatData",
                _ => null
            };

            if (scraperName != null)
            {
                return await GetScraperIdAsync(scraperConfigRepository, logger, scraperName);
            }

            // For unknown domains, try to find a matching scraper by domain
            var scrapers = await scraperConfigRepository.GetScrapersByDomainAsync(domain);
            if (scrapers.Any())
            {
                return scrapers.First().Id;
            }
        }
        catch (UriFormatException ex)
        {
            logger.LogWarning(ex, "Invalid URL format: {Url}", url);
        }

        logger.LogWarning("No scraper configuration found for URL domain: {Url}. Using default ID 1.", url);
        return 1;
    }
}
