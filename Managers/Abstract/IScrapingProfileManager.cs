using SailNexus.DTOs.Scrapers;
using SailNexus.Services.Scrapers;

namespace SailNexus.Managers.Abstract;

public interface IScrapingProfileManager
{
    Task<ScrapingProfile> BuildProfileAsync(int scraperId);

    /// <summary>Returns a profile tuned from historical run data for the given scraper.</summary>
    Task<ScrapingProfile> GetOptimizedProfileAsync(int scraperId);

    Task UpdateScraperFromProfileAsync(int scraperId, ScrapingProfile profile);

    Task<ScrapingProfileAnalysis> AnalyzePerformanceAsync(int scraperId);

    Task<List<ScrapingProfile>> GetAllActiveProfilesAsync();
}

public class ScrapingProfileAnalysis
{
    public int ScraperId { get; set; }
    public double AverageSuccessRate { get; set; }
    public double AverageResponseTime { get; set; }
    public int TotalRunsAnalyzed { get; set; }
    public string RecommendedBatchSize { get; set; } = "10";
    public TimeSpan RecommendedTimeout { get; set; } = TimeSpan.FromMinutes(5);
    public List<string> Recommendations { get; set; } = new();
    public DateTime AnalyzedAt { get; set; } = DateTime.UtcNow;
}
