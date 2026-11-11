using SailNexus.Managers.Abstract;
using SailNexus.Models.Scrapers;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Service for building and optimizing scraping profiles.
/// Following IDesign methodology - pure business logic without database access.
/// All data is passed in by the ScrapingProfileManager.
/// </summary>
public interface IScrapingProfileService
{
    ScrapingProfile BuildProfile(ScraperConfiguration configuration, List<ScraperRun> historicalRuns);

    /// <summary>
    /// Optimize a profile based on performance analysis
    /// </summary>
    ScrapingProfile OptimizeProfile(ScrapingProfile baseProfile, ScrapingProfileAnalysis analysis);

    /// <summary>
    /// Analyze historical run data to generate insights
    /// </summary>
    ScrapingProfileAnalysis AnalyzeRunHistory(int scraperId, List<ScraperRun> runs);

    /// <summary>
    /// Calculate optimal batch size based on historical performance
    /// </summary>
    int CalculateOptimalBatchSize(List<ScraperRun> runs);

    TimeSpan CalculateOptimalPageDelay(List<ScraperRun> runs);

    TimeSpan CalculateOptimalTimeout(List<ScraperRun> runs);

    // Website Profile Methods (pure logic - data passed in)

    WebsiteProfile BuildWebsiteProfile(string domain, List<ScraperRun> historicalRuns);

    /// <summary>
    /// Select optimal scraping strategy based on profile
    /// </summary>
    ScrapingStrategy SelectOptimalStrategy(WebsiteProfile profile, Dictionary<string, object>? requirements = null);

    /// <summary>
    /// Record scraping result to update profile (in-memory)
    /// </summary>
    void RecordScrapingResult(WebsiteProfile profile, ScrapingResult result);

    /// <summary>
    /// Generate scraping insights from provided runs
    /// </summary>
    ScrapingInsights GenerateInsights(string domain, List<ScraperRun> runs, TimeSpan period);

    WebsiteProfile? GetCachedProfile(string domain);

    void UpdateCachedProfile(WebsiteProfile profile);
}

public class ScrapingProfile
{
    public int ScraperConfigurationId { get; set; }
    public int BatchSize { get; set; } = 10;
    public int ConcurrentPages { get; set; } = 3;
    public TimeSpan PageDelay { get; set; } = TimeSpan.FromMilliseconds(1000);
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);
    public int RetryCount { get; set; } = 3;
    public bool UseHeadlessBrowser { get; set; } = true;
    public bool RespectRobotsTxt { get; set; } = true;
    public bool JavaScriptEnabled { get; set; } = true;
    public bool UserAgentRotation { get; set; } = true;
    public string? ProxyConfiguration { get; set; }
    public string? CustomUserAgent { get; set; }
    public Dictionary<string, string> CustomHeaders { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// Supporting classes for website profiles

public class WebsiteProfile
{
    public string Domain { get; set; } = "";
    public bool CloudflareDetected { get; set; }
    public int BotDetectionLevel { get; set; } // 0-5 scale
    public List<string> CaptchaSystems { get; set; } = new();
    public int RateLimitSeverity { get; set; } // 0-5 scale
    public bool JavaScriptHeavy { get; set; }
    public bool DynamicSelectors { get; set; }
    public bool FingerprintingActive { get; set; }
    public DateTime LastAnalyzed { get; set; }
    public double SuccessRate { get; set; }
    public List<string> FailurePatterns { get; set; } = new();
    public Dictionary<string, object> OptimalConfig { get; set; } = new();
    public string SecurityLevel { get; set; } = "low"; // low, medium, high
    public string ProfileId { get; set; } = "";
    public string Status { get; set; } = "active";
    public Dictionary<string, object> OptimalStrategy { get; set; } = new();
    public Dictionary<string, object> Parameters { get; set; } = new();
    public double ComplianceScore { get; set; }
    public DateTime LastUpdated { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
    public double AverageResponseTime { get; set; }
    public int TotalAttempts { get; set; }
    public bool RequiresAuth { get; set; } = false;
}

public class ScrapingStrategy
{
    public string Domain { get; set; } = "";
    public string RecommendedEngine { get; set; } = "";
    public Dictionary<string, object> ConfigurationParameters { get; set; } = new();
    public int AntiDetectionLevel { get; set; }
    public double ExpectedSuccessRate { get; set; }
    public string EstimatedComplexity { get; set; } = "";
    public OptimalDelays RecommendedDelays { get; set; } = new();
    public bool RequiresSpecialHandling { get; set; }
    public List<string> StrategyNotes { get; set; } = new();
}

public class OptimalDelays
{
    public int PageLoadDelay { get; set; } // milliseconds
    public int RequestDelay { get; set; } // milliseconds
}

public class ScrapingResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public int? ResponseTimeMs { get; set; }
    public Dictionary<string, object>? ConfigurationUsed { get; set; }
    public int ItemsExtracted { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class ScrapingInsights
{
    public string Domain { get; set; } = "";
    public TimeSpan AnalysisPeriod { get; set; }
    public int TotalAttempts { get; set; }
    public int SuccessfulAttempts { get; set; }
    public int FailedAttempts { get; set; }
    public double AverageResponseTime { get; set; }
    public List<string> MostCommonErrors { get; set; } = new();
    public string PerformanceTrend { get; set; } = "";
    public List<string> RecommendedImprovements { get; set; } = new();
    public List<TimeWindow> OptimalTimeWindows { get; set; } = new();
}

public class TimeWindow
{
    public int StartHour { get; set; }
    public int EndHour { get; set; }
    public double SuccessRate { get; set; }
    public string Description { get; set; } = "";
}
