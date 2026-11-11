using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Owns the ScraperServiceConfiguration row — behavior-preserving lift
/// from <c>ConfigurationManager.AntiBot.cs</c> as part of T-0688
/// (Wave F sub-slice 2 — Config family).
/// </summary>
public sealed class ScraperServiceConfigurationManager : IScraperServiceConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<ScraperServiceConfigurationManager> _logger;

    public ScraperServiceConfigurationManager(
        SailboatNexusContext context,
        IDatabaseConfigurationProvider configProvider,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<ScraperServiceConfigurationManager> logger)
    {
        _context = context;
        _configProvider = configProvider;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<ScraperServiceConfiguration> GetScraperServiceConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.ScraperServiceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = CreateDefaultScraperServiceConfiguration();
            _context.ScraperServiceConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }

    public async Task<ScraperServiceConfiguration> UpdateScraperServiceConfigurationAsync(UpdateScraperServiceConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        var config = await _context.ScraperServiceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new ScraperServiceConfiguration { CreatedAt = DateTime.UtcNow };
            _context.ScraperServiceConfigurations.Add(config);
        }

        // Update only provided fields - Service Connection Settings
        if (request.PythonServiceUrl != null) config.PythonServiceUrl = request.PythonServiceUrl;
        if (request.PythonServicePort.HasValue) config.PythonServicePort = request.PythonServicePort.Value;

        // Request Handling Settings
        if (request.DelayBetweenRequests.HasValue) config.DelayBetweenRequests = request.DelayBetweenRequests.Value;
        if (request.RequestTimeout.HasValue) config.RequestTimeout = request.RequestTimeout.Value;
        if (request.RetryAttempts.HasValue) config.RetryAttempts = request.RetryAttempts.Value;

        // Scraping Limits
        if (request.MaxPagesPerScraper.HasValue) config.MaxPagesPerScraper = request.MaxPagesPerScraper.Value;
        if (request.MaxDepth.HasValue) config.MaxDepth = request.MaxDepth.Value;
        if (request.MaxListingsToProcess.HasValue) config.MaxListingsToProcess = request.MaxListingsToProcess.Value;

        // Content Filtering Thresholds
        if (request.ScoreThreshold.HasValue) config.ScoreThreshold = request.ScoreThreshold.Value;
        if (request.RelevanceThreshold.HasValue) config.RelevanceThreshold = request.RelevanceThreshold.Value;

        // Browser Behavior Settings
        if (request.SimulateUser.HasValue) config.SimulateUser = request.SimulateUser.Value;
        if (request.Headless.HasValue) config.Headless = request.Headless.Value;
        if (request.RespectRobotsTxt.HasValue) config.RespectRobotsTxt = request.RespectRobotsTxt.Value;
        if (request.EnableSessionPersistence.HasValue) config.EnableSessionPersistence = request.EnableSessionPersistence.Value;
        if (request.UserAgent != null) config.UserAgent = request.UserAgent;

        // Proxy Configuration
        if (request.EnableProxies.HasValue) config.EnableProxies = request.EnableProxies.Value;
        if (request.ProxyProvider != null) config.ProxyProvider = request.ProxyProvider;
        if (request.ProxyEndpoint != null) config.ProxyEndpoint = request.ProxyEndpoint;

        // Stream Publishing
        if (request.StreamCompressionThresholdBytes.HasValue)
            config.StreamCompressionThresholdBytes = request.StreamCompressionThresholdBytes.Value;

        config.UpdatedAt = DateTime.UtcNow;

        await ConfigurationSaveHelpers.SaveWithFallbackAsync(_context, _logger, config, "ScraperServiceConfigurations", cancellationToken);
        _configProvider.InvalidateCache();

        _logger.LogInformation("Scraper service configuration updated: URL={Url}", config.PythonServiceUrl);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<ScraperServiceConfiguration> ResetScraperServiceToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _context.ScraperServiceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        if (existing != null)
        {
            _context.ScraperServiceConfigurations.Remove(existing);
        }

        var config = CreateDefaultScraperServiceConfiguration();
        _context.ScraperServiceConfigurations.Add(config);
        await _context.SaveChangesAsync(cancellationToken);

        _configProvider.InvalidateCache();
        _logger.LogInformation("Scraper service configuration reset to defaults");

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    private static ScraperServiceConfiguration CreateDefaultScraperServiceConfiguration()
    {
        return new ScraperServiceConfiguration
        {
            PythonServiceUrl = "http://127.0.0.1:8001",
            PythonServicePort = 8001,
            DelayBetweenRequests = 2000,
            RequestTimeout = 30000,
            RetryAttempts = 3,
            MaxPagesPerScraper = 25,
            MaxDepth = 3,
            MaxListingsToProcess = 100,
            ScoreThreshold = 0.3f,
            RelevanceThreshold = 0.4f,
            SimulateUser = true,
            Headless = true,
            RespectRobotsTxt = false,
            EnableSessionPersistence = true,
            UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36",
            EnableProxies = false,
            ProxyProvider = "iproyal",
            ProxyEndpoint = "rotating-residential.iproyal.com:32101",
            StreamCompressionThresholdBytes = 32_768,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }
}
