using SailNexus.Managers.Abstract;
using SailNexus.Models.Scrapers;
using System.Collections.Concurrent;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Service for building and optimizing scraping profiles.
/// Following IDesign methodology - pure business logic without database access.
/// All data is passed in by the ScrapingProfileManager.
/// </summary>
public class ScrapingProfileService : IScrapingProfileService
{
    private readonly ILogger<ScrapingProfileService> _logger;

    // Website profile cache (in-memory)
    private readonly ConcurrentDictionary<string, WebsiteProfile> _profileCache = new();

    public ScrapingProfileService(ILogger<ScrapingProfileService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    // Scraping Profile Methods

    public ScrapingProfile BuildProfile(ScraperConfiguration configuration, List<ScraperRun> historicalRuns)
    {
        var profile = new ScrapingProfile
        {
            ScraperConfigurationId = configuration.Id,
            BatchSize = configuration.BatchSize > 0 ? configuration.BatchSize : 10,
            PageDelay = TimeSpan.FromMilliseconds(configuration.PageDelay > 0 ? configuration.PageDelay : 1000),
            RequestTimeout = TimeSpan.FromSeconds(configuration.TimeoutSeconds > 0 ? configuration.TimeoutSeconds : 30),
            RetryCount = 3,
            UseHeadlessBrowser = true,
            RespectRobotsTxt = true,
            JavaScriptEnabled = true,
            UserAgentRotation = true
        };

        // Optimize based on historical runs
        if (historicalRuns.Any())
        {
            profile.BatchSize = CalculateOptimalBatchSize(historicalRuns);
            profile.PageDelay = CalculateOptimalPageDelay(historicalRuns);
            profile.RequestTimeout = CalculateOptimalTimeout(historicalRuns);
        }

        return profile;
    }

    public ScrapingProfile OptimizeProfile(ScrapingProfile baseProfile, ScrapingProfileAnalysis analysis)
    {
        var optimized = new ScrapingProfile
        {
            ScraperConfigurationId = baseProfile.ScraperConfigurationId,
            BatchSize = baseProfile.BatchSize,
            ConcurrentPages = baseProfile.ConcurrentPages,
            PageDelay = baseProfile.PageDelay,
            RequestTimeout = baseProfile.RequestTimeout,
            RetryCount = baseProfile.RetryCount,
            UseHeadlessBrowser = baseProfile.UseHeadlessBrowser,
            RespectRobotsTxt = baseProfile.RespectRobotsTxt,
            JavaScriptEnabled = baseProfile.JavaScriptEnabled,
            UserAgentRotation = baseProfile.UserAgentRotation
        };

        if (analysis.AverageSuccessRate < 0.5)
        {
            // Increase delays if success rate is low
            optimized.PageDelay = TimeSpan.FromMilliseconds(Math.Min(optimized.PageDelay.TotalMilliseconds * 1.5, 5000));
            optimized.RetryCount = Math.Min(optimized.RetryCount + 1, 5);
        }

        if (analysis.AverageResponseTime > 10000)
        {
            // Increase timeout for slow responses
            optimized.RequestTimeout = TimeSpan.FromSeconds(Math.Max(optimized.RequestTimeout.TotalSeconds, analysis.AverageResponseTime / 1000 * 1.5));
        }

        if (int.TryParse(analysis.RecommendedBatchSize, out var recommendedBatch))
        {
            optimized.BatchSize = recommendedBatch;
        }

        return optimized;
    }

    public ScrapingProfileAnalysis AnalyzeRunHistory(int scraperId, List<ScraperRun> runs)
    {
        var analysis = new ScrapingProfileAnalysis
        {
            ScraperId = scraperId,
            TotalRunsAnalyzed = runs.Count,
            AnalyzedAt = DateTime.UtcNow
        };

        if (!runs.Any())
        {
            return analysis;
        }

        var completedRuns = runs.Where(r => r.Status == ScraperRunStatus.Completed || r.Status == ScraperRunStatus.Success).ToList();
        analysis.AverageSuccessRate = runs.Count > 0 ? (double)completedRuns.Count / runs.Count : 0;

        var runsWithDuration = runs.Where(r => r.Duration.HasValue).ToList();
        if (runsWithDuration.Any())
        {
            analysis.AverageResponseTime = runsWithDuration.Average(r => r.Duration!.Value.TotalMilliseconds);
        }

        // Generate recommendations
        if (analysis.AverageSuccessRate < 0.5)
        {
            analysis.Recommendations.Add("Consider increasing page delays to reduce bot detection");
            analysis.Recommendations.Add("Enable stealth mode if available");
        }

        if (analysis.AverageResponseTime > 15000)
        {
            analysis.Recommendations.Add("Increase timeout values for more reliable execution");
            analysis.RecommendedTimeout = TimeSpan.FromSeconds(Math.Max(30, analysis.AverageResponseTime / 1000 * 1.5));
        }

        // Determine optimal batch size
        var itemsPerRun = completedRuns.Where(r => r.ItemsProcessed > 0).Select(r => r.ItemsProcessed).ToList();
        if (itemsPerRun.Any())
        {
            var avgItems = itemsPerRun.Average();
            analysis.RecommendedBatchSize = avgItems > 50 ? "20" : avgItems > 20 ? "10" : "5";
        }

        return analysis;
    }

    public int CalculateOptimalBatchSize(List<ScraperRun> runs)
    {
        if (!runs.Any()) return 10;

        var completedRuns = runs.Where(r => r.Status == ScraperRunStatus.Completed || r.Status == ScraperRunStatus.Success).ToList();
        if (!completedRuns.Any()) return 10;

        var avgItems = completedRuns.Where(r => r.ItemsProcessed > 0).DefaultIfEmpty().Average(r => r?.ItemsProcessed ?? 0);
        var successRate = (double)completedRuns.Count / runs.Count;

        // Lower batch size for lower success rates
        if (successRate < 0.3) return 5;
        if (successRate < 0.5) return 8;
        if (avgItems > 100) return 20;
        if (avgItems > 50) return 15;
        return 10;
    }

    public TimeSpan CalculateOptimalPageDelay(List<ScraperRun> runs)
    {
        if (!runs.Any()) return TimeSpan.FromMilliseconds(1000);

        var failedRuns = runs.Count(r => r.Status == ScraperRunStatus.Failed);
        var failureRate = (double)failedRuns / runs.Count;

        var rateLimitErrors = runs.Count(r =>
            r.ErrorMessage?.Contains("rate limit", StringComparison.OrdinalIgnoreCase) == true ||
            r.ErrorMessage?.Contains("429") == true);

        if (rateLimitErrors > 0)
        {
            return TimeSpan.FromMilliseconds(3000 + (rateLimitErrors * 500));
        }

        if (failureRate > 0.5) return TimeSpan.FromMilliseconds(3000);
        if (failureRate > 0.3) return TimeSpan.FromMilliseconds(2000);
        if (failureRate > 0.1) return TimeSpan.FromMilliseconds(1500);
        return TimeSpan.FromMilliseconds(1000);
    }

    public TimeSpan CalculateOptimalTimeout(List<ScraperRun> runs)
    {
        if (!runs.Any()) return TimeSpan.FromSeconds(30);

        var completedRuns = runs.Where(r => r.Duration.HasValue).ToList();
        if (!completedRuns.Any()) return TimeSpan.FromSeconds(30);

        var maxDuration = completedRuns.Max(r => r.Duration!.Value.TotalSeconds);
        var avgDuration = completedRuns.Average(r => r.Duration!.Value.TotalSeconds);

        // Timeout should be 1.5x the max duration, but at least 30 seconds
        var recommendedTimeout = Math.Max(30, Math.Max(maxDuration * 1.5, avgDuration * 2));
        return TimeSpan.FromSeconds(Math.Min(recommendedTimeout, 300)); // Cap at 5 minutes
    }

    // Website Profile Methods

    public WebsiteProfile BuildWebsiteProfile(string domain, List<ScraperRun> historicalRuns)
    {
        var normalizedDomain = NormalizeDomain(domain);
        var profile = new WebsiteProfile
        {
            Domain = normalizedDomain,
            LastUpdated = DateTime.UtcNow,
            LastAnalyzed = DateTime.UtcNow
        };

        if (historicalRuns.Any())
        {
            profile.TotalAttempts = historicalRuns.Count;
            profile.SuccessRate = (double)historicalRuns.Count(r => r.Status == ScraperRunStatus.Completed) / historicalRuns.Count;

            var completedRuns = historicalRuns.Where(r => r.Status == ScraperRunStatus.Completed && r.Duration.HasValue);
            if (completedRuns.Any())
            {
                profile.AverageResponseTime = completedRuns.Average(r => r.Duration!.Value.TotalMilliseconds);
            }

            // Analyze failure patterns
            var failures = historicalRuns.Where(r => r.Status == ScraperRunStatus.Failed && !string.IsNullOrEmpty(r.ErrorMessage));
            profile.FailurePatterns = failures.Select(r => r.ErrorMessage!).Distinct().ToList();

            // Detect website characteristics from error patterns
            DetectWebsiteCharacteristics(profile);
        }
        else
        {
            // No historical data, use domain-based heuristics
            ApplyDomainHeuristics(profile);
        }

        _profileCache[normalizedDomain] = profile;

        return profile;
    }

    public ScrapingStrategy SelectOptimalStrategy(WebsiteProfile profile, Dictionary<string, object>? requirements = null)
    {
        requirements ??= new Dictionary<string, object>();

        _logger.LogInformation("Selecting optimal strategy for {Domain} with profile: CF={CloudflareDetected}, BotLevel={BotDetectionLevel}",
            profile.Domain, profile.CloudflareDetected, profile.BotDetectionLevel);

        var strategy = new ScrapingStrategy
        {
            Domain = profile.Domain,
            RecommendedEngine = DetermineOptimalEngine(profile, requirements),
            ConfigurationParameters = GenerateOptimalConfiguration(profile, requirements),
            AntiDetectionLevel = CalculateAntiDetectionLevel(profile),
            ExpectedSuccessRate = CalculateExpectedSuccessRate(profile),
            EstimatedComplexity = AssessScrapingComplexity(profile),
            RecommendedDelays = CalculateOptimalDelays(profile),
            RequiresSpecialHandling = RequiresSpecialHandling(profile),
            StrategyNotes = GenerateStrategyNotes(profile)
        };

        _logger.LogInformation("Selected strategy for {Domain}: Engine={Engine}, Success={Success}%, Complexity={Complexity}",
            profile.Domain, strategy.RecommendedEngine, (int)(strategy.ExpectedSuccessRate * 100), strategy.EstimatedComplexity);

        return strategy;
    }

    public void RecordScrapingResult(WebsiteProfile profile, ScrapingResult result)
    {
        var alpha = 0.1; // Learning rate
        var newSuccessValue = result.Success ? 1.0 : 0.0;
        profile.SuccessRate = profile.SuccessRate + alpha * (newSuccessValue - profile.SuccessRate);

        if (result.ResponseTimeMs.HasValue)
        {
            profile.AverageResponseTime = profile.AverageResponseTime == 0
                ? result.ResponseTimeMs.Value
                : (profile.AverageResponseTime + result.ResponseTimeMs.Value) / 2;
        }

        // Record failure patterns
        if (!result.Success && !string.IsNullOrEmpty(result.ErrorMessage))
        {
            profile.FailurePatterns ??= new List<string>();
            if (!profile.FailurePatterns.Contains(result.ErrorMessage))
            {
                profile.FailurePatterns.Add(result.ErrorMessage);
                if (profile.FailurePatterns.Count > 20) // Keep only recent failures
                {
                    profile.FailurePatterns.RemoveAt(0);
                }
            }
        }

        profile.LastUpdated = DateTime.UtcNow;
        profile.TotalAttempts++;

        var normalizedDomain = NormalizeDomain(profile.Domain);
        _profileCache[normalizedDomain] = profile;

        _logger.LogDebug("Updated profile for {Domain}: Success={SuccessRate:F2}, Attempts={Attempts}",
            normalizedDomain, profile.SuccessRate, profile.TotalAttempts);
    }

    public ScrapingInsights GenerateInsights(string domain, List<ScraperRun> runs, TimeSpan period)
    {
        var normalizedDomain = NormalizeDomain(domain);

        var insights = new ScrapingInsights
        {
            Domain = normalizedDomain,
            AnalysisPeriod = period,
            TotalAttempts = runs.Count,
            SuccessfulAttempts = runs.Count(r => r.Status == ScraperRunStatus.Completed),
            FailedAttempts = runs.Count(r => r.Status == ScraperRunStatus.Failed)
        };

        if (runs.Any(r => r.Duration.HasValue))
        {
            insights.AverageResponseTime = runs.Where(r => r.Duration.HasValue).Average(r => r.Duration!.Value.TotalMilliseconds);
        }

        insights.MostCommonErrors = GetMostCommonErrors(runs);
        insights.PerformanceTrend = CalculatePerformanceTrend(runs);
        insights.RecommendedImprovements = GenerateRecommendedImprovements(runs);
        insights.OptimalTimeWindows = IdentifyOptimalTimeWindows(runs);

        return insights;
    }

    public WebsiteProfile? GetCachedProfile(string domain)
    {
        var normalizedDomain = NormalizeDomain(domain);
        return _profileCache.TryGetValue(normalizedDomain, out var profile) ? profile : null;
    }

    public void UpdateCachedProfile(WebsiteProfile profile)
    {
        var normalizedDomain = NormalizeDomain(profile.Domain);
        _profileCache[normalizedDomain] = profile;
    }

    // Private Helper Methods

    private void DetectWebsiteCharacteristics(WebsiteProfile profile)
    {
        var failurePatterns = profile.FailurePatterns ?? new List<string>();

        // Detect Cloudflare
        profile.CloudflareDetected = failurePatterns.Any(p =>
            p.Contains("cloudflare", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("cf-ray", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("checking your browser", StringComparison.OrdinalIgnoreCase));

        // Detect bot detection level
        var botIndicators = failurePatterns.Count(p =>
            p.Contains("blocked", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("forbidden", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("rate limit", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("suspicious", StringComparison.OrdinalIgnoreCase));

        profile.BotDetectionLevel = Math.Min(botIndicators, 5);

        // Detect JavaScript dependency
        profile.JavaScriptHeavy = failurePatterns.Any(p =>
            p.Contains("javascript", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("js required", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("dynamic content", StringComparison.OrdinalIgnoreCase));

        // Detect rate limiting
        profile.RateLimitSeverity = failurePatterns.Count(p =>
            p.Contains("rate limit", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("too many requests", StringComparison.OrdinalIgnoreCase) ||
            p.Contains("429", StringComparison.OrdinalIgnoreCase));

        // Detect CAPTCHA systems
        profile.CaptchaSystems = failurePatterns
            .Where(p => p.Contains("captcha", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.Contains("recaptcha", StringComparison.OrdinalIgnoreCase) ? "recaptcha" : "generic")
            .Distinct()
            .ToList();
    }

    private void ApplyDomainHeuristics(WebsiteProfile profile)
    {
        var domain = profile.Domain.ToLower();

        // Known Cloudflare domains
        var cloudflareDomains = new[] { "yachtworld.com", "boats.com", "boattrader.com", "rightboat.com" };
        profile.CloudflareDetected = cloudflareDomains.Any(cf => domain.Contains(cf));

        // High-security domains
        var highSecurityDomains = new[] { "yachtworld", "boattrader", "boats.com" };
        profile.BotDetectionLevel = highSecurityDomains.Any(hs => domain.Contains(hs)) ? 4 : 2;

        // JavaScript-heavy domains
        var jsDomains = new[] { "rightboat", "boatshop24", "boat24" };
        profile.JavaScriptHeavy = jsDomains.Any(js => domain.Contains(js));

        // Default values
        profile.SuccessRate = 0.5; // Start with neutral assumption
        profile.AverageResponseTime = 5000; // 5 second default
        profile.RateLimitSeverity = profile.CloudflareDetected ? 3 : 1;
    }

    private string DetermineOptimalEngine(WebsiteProfile profile, Dictionary<string, object> requirements)
    {
        if (profile.CloudflareDetected) return "FlareSolverr";
        if (profile.BotDetectionLevel >= 4) return "Stealth";
        if (profile.JavaScriptHeavy) return profile.BotDetectionLevel >= 3 ? "NoDriver" : "Playwright";
        if (requirements.TryGetValue("stealth_required", out var stealthObj) && Convert.ToBoolean(stealthObj)) return "NoDriver";
        return "Playwright";
    }

    private Dictionary<string, object> GenerateOptimalConfiguration(WebsiteProfile profile, Dictionary<string, object> requirements)
    {
        var config = new Dictionary<string, object>
        {
            ["anti_detection_level"] = CalculateAntiDetectionLevel(profile)
        };

        var delays = CalculateOptimalDelays(profile);
        config["page_load_delay"] = delays.PageLoadDelay;
        config["request_delay"] = delays.RequestDelay;
        config["enable_javascript"] = profile.JavaScriptHeavy;
        config["stealth_mode"] = profile.BotDetectionLevel >= 3;

        if (profile.CloudflareDetected)
        {
            config["use_flaresolverr"] = true;
            config["flaresolverr_timeout"] = 60000;
        }

        if (profile.RateLimitSeverity >= 2)
        {
            config["respect_robots_txt"] = true;
            config["concurrent_requests"] = 1;
            config["backoff_factor"] = 2.0;
        }

        var baseTimeout = 30000;
        if (profile.AverageResponseTime > 10000)
        {
            baseTimeout = (int)(profile.AverageResponseTime * 1.5);
        }
        config["timeout"] = Math.Min(baseTimeout, 120000);

        return config;
    }

    private int CalculateAntiDetectionLevel(WebsiteProfile profile)
    {
        var level = 1;
        if (profile.CloudflareDetected) level += 2;
        if (profile.BotDetectionLevel >= 3) level += 1;
        if (profile.RateLimitSeverity >= 3) level += 1;
        if (profile.SuccessRate < 0.5) level += 1;
        return Math.Min(level, 5);
    }

    private double CalculateExpectedSuccessRate(WebsiteProfile profile)
    {
        var baseRate = profile.SuccessRate;
        if (profile.TotalAttempts < 5) baseRate = 0.5;
        if (profile.CloudflareDetected) baseRate *= 0.8;
        if (profile.BotDetectionLevel >= 4) baseRate *= 0.7;
        if (profile.JavaScriptHeavy) baseRate *= 0.9;
        return Math.Max(baseRate, 0.1);
    }

    private string AssessScrapingComplexity(WebsiteProfile profile)
    {
        var complexityScore = 0;
        if (profile.CloudflareDetected) complexityScore += 3;
        if (profile.BotDetectionLevel >= 3) complexityScore += 2;
        if (profile.JavaScriptHeavy) complexityScore += 1;
        if (profile.RateLimitSeverity >= 3) complexityScore += 2;
        if (profile.CaptchaSystems?.Any() == true) complexityScore += 3;

        return complexityScore switch
        {
            >= 7 => "Very High",
            >= 5 => "High",
            >= 3 => "Medium",
            >= 1 => "Low",
            _ => "Very Low"
        };
    }

    private OptimalDelays CalculateOptimalDelays(WebsiteProfile profile)
    {
        var delays = new OptimalDelays { PageLoadDelay = 2000, RequestDelay = 1000 };

        if (profile.CloudflareDetected) { delays.PageLoadDelay += 3000; delays.RequestDelay += 2000; }
        if (profile.BotDetectionLevel >= 3) { delays.PageLoadDelay += 2000; delays.RequestDelay += 1000; }
        if (profile.JavaScriptHeavy) { delays.PageLoadDelay += 3000; }
        if (profile.RateLimitSeverity >= 3) { delays.RequestDelay += 3000; }
        if (profile.AverageResponseTime > 5000)
        {
            delays.PageLoadDelay = Math.Max(delays.PageLoadDelay, (int)(profile.AverageResponseTime * 0.5));
        }

        return delays;
    }

    private bool RequiresSpecialHandling(WebsiteProfile profile)
    {
        return profile.CloudflareDetected ||
               profile.BotDetectionLevel >= 4 ||
               profile.CaptchaSystems?.Any() == true ||
               profile.RateLimitSeverity >= 4;
    }

    private List<string> GenerateStrategyNotes(WebsiteProfile profile)
    {
        var notes = new List<string>();
        if (profile.CloudflareDetected) notes.Add("Cloudflare protection detected - requires FlareSolverr");
        if (profile.BotDetectionLevel >= 4) notes.Add("High bot detection - use maximum stealth measures");
        if (profile.JavaScriptHeavy) notes.Add("JavaScript-dependent content - enable full browser rendering");
        if (profile.RateLimitSeverity >= 3) notes.Add("Aggressive rate limiting - use conservative request timing");
        if (profile.SuccessRate < 0.3) notes.Add("Low historical success rate - consider manual review");
        if (profile.CaptchaSystems?.Any() == true) notes.Add($"CAPTCHA systems detected: {string.Join(", ", profile.CaptchaSystems)}");
        return notes;
    }

    private static string NormalizeDomain(string domain)
    {
        if (string.IsNullOrEmpty(domain)) return domain;
        domain = domain.ToLower();
        if (domain.StartsWith("www.")) domain = domain[4..];
        if (domain.StartsWith("http://")) domain = domain[7..];
        if (domain.StartsWith("https://")) domain = domain[8..];
        var slashIndex = domain.IndexOf('/');
        if (slashIndex > 0) domain = domain[..slashIndex];
        return domain;
    }

    private static List<string> GetMostCommonErrors(IEnumerable<ScraperRun> runs)
    {
        return runs
            .Where(r => !string.IsNullOrEmpty(r.ErrorMessage))
            .GroupBy(r => r.ErrorMessage)
            .OrderByDescending(g => g.Count())
            .Take(5)
            .Select(g => g.Key!)
            .ToList();
    }

    private static string CalculatePerformanceTrend(IEnumerable<ScraperRun> runs)
    {
        var runsList = runs.OrderBy(r => r.StartTime).ToList();
        if (runsList.Count < 2) return "Insufficient data";

        var recentRuns = runsList.TakeLast(10).Count(r => r.Status == ScraperRunStatus.Completed);
        var olderRuns = runsList.Take(Math.Max(1, runsList.Count - 10)).Count(r => r.Status == ScraperRunStatus.Completed);

        var recentRate = (double)recentRuns / Math.Min(10, runsList.Count);
        var olderRate = (double)olderRuns / Math.Max(1, runsList.Count - 10);

        if (recentRate > olderRate * 1.2) return "Improving";
        if (recentRate < olderRate * 0.8) return "Declining";
        return "Stable";
    }

    private static List<string> GenerateRecommendedImprovements(IEnumerable<ScraperRun> runs)
    {
        var improvements = new List<string>();
        var runsList = runs.ToList();

        var successRate = (double)runsList.Count(r => r.Status == ScraperRunStatus.Completed) / Math.Max(1, runsList.Count);
        if (successRate < 0.5)
        {
            improvements.Add("Consider increasing anti-detection measures");
        }

        var avgDuration = runsList.Where(r => r.Duration.HasValue).DefaultIfEmpty()
            .Average(r => r?.Duration?.TotalSeconds ?? 0);
        if (avgDuration > 30)
        {
            improvements.Add("Optimize for faster execution times");
        }

        var commonErrors = GetMostCommonErrors(runsList);
        if (commonErrors.Any(e => e.Contains("timeout", StringComparison.OrdinalIgnoreCase)))
        {
            improvements.Add("Increase timeout values for better reliability");
        }

        if (commonErrors.Any(e => e.Contains("blocked", StringComparison.OrdinalIgnoreCase)))
        {
            improvements.Add("Implement more sophisticated bot detection evasion");
        }

        return improvements;
    }

    private static List<TimeWindow> IdentifyOptimalTimeWindows(IEnumerable<ScraperRun> runs)
    {
        var hourlySuccess = runs
            .GroupBy(r => r.StartTime.Hour)
            .Select(g => new
            {
                Hour = g.Key,
                SuccessRate = (double)g.Count(r => r.Status == ScraperRunStatus.Completed) / g.Count()
            })
            .Where(x => x.SuccessRate > 0.7)
            .OrderByDescending(x => x.SuccessRate)
            .Take(3)
            .Select(x => new TimeWindow
            {
                StartHour = x.Hour,
                EndHour = (x.Hour + 1) % 24,
                SuccessRate = x.SuccessRate,
                Description = $"{x.Hour:D2}:00-{(x.Hour + 1) % 24:D2}:00 UTC"
            })
            .ToList();

        return hourlySuccess;
    }
}
