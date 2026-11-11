using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scrapers;
using System.Text.Json;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Manager for scraping profile operations.
/// Implements IDesign methodology - all repository/database operations encapsulated here.
/// The IScrapingProfileService handles pure profile-building logic.
/// </summary>
public class ScrapingProfileManager : IScrapingProfileManager
{
    private readonly IScraperRunRepository _runRepository;
    private readonly IScraperConfigurationRepository _configRepository;
    private readonly IScrapingProfileService _profileService;
    private readonly ILogger<ScrapingProfileManager> _logger;

    public ScrapingProfileManager(
        IScraperRunRepository runRepository,
        IScraperConfigurationRepository configRepository,
        IScrapingProfileService profileService,
        ILogger<ScrapingProfileManager> logger)
    {
        _runRepository = runRepository ?? throw new ArgumentNullException(nameof(runRepository));
        _configRepository = configRepository ?? throw new ArgumentNullException(nameof(configRepository));
        _profileService = profileService ?? throw new ArgumentNullException(nameof(profileService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ScrapingProfile> BuildProfileAsync(int scraperId)
    {
        _logger.LogInformation("Building scraping profile for scraper {ScraperId}", scraperId);

        // Get scraper configuration
        var scraper = await _configRepository.GetByIdAsync(scraperId);
        if (scraper == null)
        {
            _logger.LogWarning("Scraper {ScraperId} not found", scraperId);
            return CreateDefaultProfile(scraperId);
        }

        // Get historical data for optimization
        var historicalRuns = await GetRecentRunsAsync(scraperId, 20);

        // Let the service build the profile based on the configuration and history
        var profile = _profileService.BuildProfile(scraper, historicalRuns);

        _logger.LogDebug("Built profile for scraper {ScraperId}: {Profile}",
            scraperId, JsonSerializer.Serialize(profile));

        return profile;
    }

    public async Task<ScrapingProfile> GetOptimizedProfileAsync(int scraperId)
    {
        // Build base profile
        var profile = await BuildProfileAsync(scraperId);

        // Get analysis for further optimization
        var analysis = await AnalyzePerformanceAsync(scraperId);

        // Let the service optimize the profile based on analysis
        var optimizedProfile = _profileService.OptimizeProfile(profile, analysis);

        return optimizedProfile;
    }

    public async Task UpdateScraperFromProfileAsync(int scraperId, ScrapingProfile profile)
    {
        _logger.LogInformation("Updating scraper {ScraperId} from profile", scraperId);

        var scraper = await _configRepository.GetByIdAsync(scraperId);
        if (scraper == null)
        {
            _logger.LogWarning("Scraper {ScraperId} not found, cannot update from profile", scraperId);
            return;
        }

        // Update scraper configuration based on profile
        if (profile.BatchSize > 0)
        {
            scraper.BatchSize = profile.BatchSize;
        }

        if (profile.PageDelay > TimeSpan.Zero)
        {
            scraper.PageDelay = (int)profile.PageDelay.TotalMilliseconds;
        }

        if (profile.RequestTimeout > TimeSpan.Zero)
        {
            scraper.TimeoutSeconds = (int)profile.RequestTimeout.TotalSeconds;
        }

        scraper.UpdatedAt = DateTime.UtcNow;

        await _configRepository.UpdateAsync(scraper);

        _logger.LogInformation("Updated scraper {ScraperId} with optimized profile settings", scraperId);
    }

    public async Task<ScrapingProfileAnalysis> AnalyzePerformanceAsync(int scraperId)
    {
        _logger.LogDebug("Analyzing performance for scraper {ScraperId}", scraperId);

        var historicalRuns = await GetRecentRunsAsync(scraperId, 50);

        // Let the service perform the analysis
        var analysis = _profileService.AnalyzeRunHistory(scraperId, historicalRuns);

        _logger.LogDebug("Performance analysis for scraper {ScraperId}: SuccessRate={SuccessRate:P2}, AvgTime={AvgTime}ms",
            scraperId, analysis.AverageSuccessRate, analysis.AverageResponseTime);

        return analysis;
    }

    public async Task<List<ScrapingProfile>> GetAllActiveProfilesAsync()
    {
        _logger.LogDebug("Getting profiles for all active scrapers");

        var activeScrapers = await _configRepository.GetAllAsync();
        var profiles = new List<ScrapingProfile>();

        foreach (var scraper in activeScrapers.Where(s => s.IsActive))
        {
            try
            {
                var profile = await BuildProfileAsync(scraper.Id);
                profiles.Add(profile);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to build profile for scraper {ScraperId}", scraper.Id);
                profiles.Add(CreateDefaultProfile(scraper.Id));
            }
        }

        return profiles;
    }

    // Private Helper Methods

    private async Task<List<ScraperRun>> GetRecentRunsAsync(int scraperId, int count)
    {
        return await _runRepository.GetRecentByScraperAsync(scraperId, count);
    }

    private static ScrapingProfile CreateDefaultProfile(int scraperId)
    {
        return new ScrapingProfile
        {
            ScraperConfigurationId = scraperId,
            BatchSize = 10,
            ConcurrentPages = 3,
            PageDelay = TimeSpan.FromMilliseconds(1000),
            RequestTimeout = TimeSpan.FromSeconds(30),
            RetryCount = 3,
            UseHeadlessBrowser = true,
            RespectRobotsTxt = true,
            JavaScriptEnabled = true,
            UserAgentRotation = true
        };
    }
}
