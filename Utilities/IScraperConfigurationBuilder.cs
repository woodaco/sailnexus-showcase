using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;

namespace SailNexus.Utilities
{
    public interface IScraperConfigurationBuilder
    {
        /// <summary>
        /// Build scraper request using the actual per-scraper configuration from database.
        /// This ensures frontend config changes are used by the Python scraper.
        /// </summary>
        /// <param name="scraperConfig">The scraper configuration from database (edited via frontend)</param>
        /// <param name="sessionId">Unique session identifier</param>
        /// <param name="runId">The scraper run ID</param>
        /// <returns>Crawl4AiRequest ready to send to Python service</returns>
        Task<Crawl4AiRequest> BuildFromScraperConfigAsync(ScraperConfiguration scraperConfig, string sessionId, int runId);
    }
}
