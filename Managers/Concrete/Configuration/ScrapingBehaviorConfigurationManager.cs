using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Owns the ScrapingBehaviorConfiguration row — behavior-preserving lift
/// from <c>ConfigurationManager.AntiBot.cs</c> as part of T-0688
/// (Wave F sub-slice 2 — Config family).
/// </summary>
public sealed class ScrapingBehaviorConfigurationManager : IScrapingBehaviorConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<ScrapingBehaviorConfigurationManager> _logger;

    public ScrapingBehaviorConfigurationManager(
        SailboatNexusContext context,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<ScrapingBehaviorConfigurationManager> logger)
    {
        _context = context;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<ScrapingBehaviorConfiguration> GetScrapingBehaviorConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.ScrapingBehaviorConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new ScrapingBehaviorConfiguration
            {
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _context.ScrapingBehaviorConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }

    public async Task<ScrapingBehaviorConfiguration?> GetScrapingBehaviorConfigurationSafeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.ScrapingBehaviorConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Scraping behavior config DB query failed - returning null for Python startup");
            return null;
        }
    }

    public async Task<ScrapingBehaviorConfiguration> UpdateScrapingBehaviorConfigurationAsync(UpdateScrapingBehaviorConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        var config = await GetScrapingBehaviorConfigurationAsync(cancellationToken);

        // Page Timeouts
        if (request.DefaultPageTimeoutMs.HasValue) config.DefaultPageTimeoutMs = request.DefaultPageTimeoutMs.Value;
        if (request.BoatDataPageTimeoutMs.HasValue) config.BoatDataPageTimeoutMs = request.BoatDataPageTimeoutMs.Value;
        if (request.DiscoveryPageTimeoutMs.HasValue) config.DiscoveryPageTimeoutMs = request.DiscoveryPageTimeoutMs.Value;
        if (request.ListingPageTimeoutMs.HasValue) config.ListingPageTimeoutMs = request.ListingPageTimeoutMs.Value;
        if (request.ShortPageTimeoutMs.HasValue) config.ShortPageTimeoutMs = request.ShortPageTimeoutMs.Value;

        // Request Delays
        if (request.MinRequestDelayMs.HasValue) config.MinRequestDelayMs = request.MinRequestDelayMs.Value;
        if (request.MaxRequestDelayMs.HasValue) config.MaxRequestDelayMs = request.MaxRequestDelayMs.Value;
        if (request.PageNavigationDelayMs.HasValue) config.PageNavigationDelayMs = request.PageNavigationDelayMs.Value;
        if (request.ShortDelayMs.HasValue) config.ShortDelayMs = request.ShortDelayMs.Value;
        if (request.DiscoveryDelayMs.HasValue) config.DiscoveryDelayMs = request.DiscoveryDelayMs.Value;

        // Template Generation
        if (request.TemplateMaxPages.HasValue) config.TemplateMaxPages = request.TemplateMaxPages.Value;
        if (request.TemplateMinDelayMs.HasValue) config.TemplateMinDelayMs = request.TemplateMinDelayMs.Value;
        if (request.TemplateMaxDelayMs.HasValue) config.TemplateMaxDelayMs = request.TemplateMaxDelayMs.Value;
        if (request.SessionRotationInterval.HasValue) config.SessionRotationInterval = request.SessionRotationInterval.Value;

        // Performance Defaults
        if (request.DefaultRequestsPerMinute.HasValue) config.DefaultRequestsPerMinute = request.DefaultRequestsPerMinute.Value;
        if (request.DefaultItemsPerMinute.HasValue) config.DefaultItemsPerMinute = request.DefaultItemsPerMinute.Value;
        if (request.DefaultScrapeTimeSeconds.HasValue) config.DefaultScrapeTimeSeconds = request.DefaultScrapeTimeSeconds.Value;

        // Data Validation
        if (request.MinValidYear.HasValue) config.MinValidYear = request.MinValidYear.Value;
        if (request.MaxValidLength.HasValue) config.MaxValidLength = request.MaxValidLength.Value;
        if (request.QualityFlagMissingFieldCount.HasValue) config.QualityFlagMissingFieldCount = request.QualityFlagMissingFieldCount.Value;
        if (request.QualityFlagMinScore.HasValue) config.QualityFlagMinScore = request.QualityFlagMinScore.Value;

        // Image Handling
        if (request.MaxConcurrentImageDownloads.HasValue) config.MaxConcurrentImageDownloads = request.MaxConcurrentImageDownloads.Value;
        if (request.MaxImageSizeBytes.HasValue) config.MaxImageSizeBytes = request.MaxImageSizeBytes.Value;

        config.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        // Notify Python service so its ConfigLoader hot-reloads the snapshot —
        // these knobs feed PageNavigator timeouts and the rate-limiter, both
        // of which the Python side reads from its cached config.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<ScrapingBehaviorConfiguration> ResetScrapingBehaviorConfigurationToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _context.ScrapingBehaviorConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        if (existing != null)
        {
            _context.ScrapingBehaviorConfigurations.Remove(existing);
            await _context.SaveChangesAsync(cancellationToken);
        }
        var config = await GetScrapingBehaviorConfigurationAsync(cancellationToken);

        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();
        return config;
    }
}
