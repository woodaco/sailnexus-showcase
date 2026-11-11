using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Provides centralized access to database-stored configuration settings with caching.
/// All services should inject this instead of using hardcoded values.
/// </summary>
public class DatabaseConfigurationProvider : IDatabaseConfigurationProvider
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IMemoryCache _cache;
    private readonly ILogger<DatabaseConfigurationProvider> _logger;
    private readonly TimeSpan _cacheExpiration = TimeSpan.FromMinutes(5);

    private const string LlmConfigCacheKey = ConfigurationKeys.ConfigLlm;
    private const string ServiceUrlConfigCacheKey = ConfigurationKeys.ConfigServiceUrl;
    private const string ScraperServiceConfigCacheKey = ConfigurationKeys.ConfigScraperService;
    private const string ImageProcessingConfigCacheKey = ConfigurationKeys.ConfigImageProcessing;
    private const string QualityThresholdsConfigCacheKey = ConfigurationKeys.ConfigQualityThresholds;
    private const string ResilienceConfigCacheKey = ConfigurationKeys.ConfigResilience;
    private const string JobExecutionConfigCacheKey = ConfigurationKeys.ConfigJobExecution;
    private const string SignalRConfigCacheKey = ConfigurationKeys.ConfigSignalR;
    private const string MarketAnalysisConfigCacheKey = ConfigurationKeys.ConfigMarketAnalysis;
    private const string CacheConfigCacheKey = ConfigurationKeys.ConfigCache;
    private const string AlertPollingConfigCacheKey = ConfigurationKeys.ConfigAlertPolling;
    private const string AuthenticationConfigCacheKey = ConfigurationKeys.ConfigAuthentication;
    private const string ExternalServiceConfigCacheKey = ConfigurationKeys.ConfigExternalService;
    private const string ScrapingBehaviorConfigCacheKey = ConfigurationKeys.ConfigScrapingBehavior;

    public DatabaseConfigurationProvider(
        IServiceProvider serviceProvider,
        IMemoryCache cache,
        ILogger<DatabaseConfigurationProvider> logger)
    {
        _serviceProvider = serviceProvider;
        _cache = cache;
        _logger = logger;
    }

    public async Task<LlmConfiguration> GetLlmConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(LlmConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.LlmConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();

                if (config != null)
                {
                    _logger.LogDebug("Loaded LLM configuration from database: Model={Model}", config.ModelName);
                    return config;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load LLM configuration from database, using defaults");
            }

            return new LlmConfiguration();
        }) ?? new LlmConfiguration();
    }

    public async Task<ServiceUrlConfiguration> GetServiceUrlConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(ServiceUrlConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.ServiceUrlConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();

                if (config != null)
                {
                    _logger.LogDebug("Loaded service URL configuration from database");
                    return config;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load service URL configuration from database, using defaults");
            }

            return new ServiceUrlConfiguration();
        }) ?? new ServiceUrlConfiguration();
    }

    public async Task<ScraperServiceConfiguration> GetScraperServiceConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(ScraperServiceConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.ScraperServiceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();

                if (config != null)
                {
                    _logger.LogDebug("Loaded scraper service configuration from database: MaxDepth={MaxDepth}, Headless={Headless}",
                        config.MaxDepth, config.Headless);
                    return config;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load scraper service configuration from database, using defaults");
            }

            return new ScraperServiceConfiguration();
        }) ?? new ScraperServiceConfiguration();
    }

    public async Task<ImageProcessingConfiguration> GetImageProcessingConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(ImageProcessingConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.ImageProcessingConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();

                if (config != null)
                {
                    _logger.LogDebug("Loaded image processing configuration from database: Quality={Quality}, Format={Format}",
                        config.ImageQuality, config.OutputFormat);
                    return config;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load image processing configuration from database, using defaults");
            }

            return ImageProcessingConfiguration.CreateDefault();
        }) ?? ImageProcessingConfiguration.CreateDefault();
    }

    public async Task<QualityThresholdsConfiguration> GetQualityThresholdsConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(QualityThresholdsConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.QualityThresholdsConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();

                if (config != null)
                {
                    _logger.LogDebug("Loaded quality thresholds configuration from database");
                    return config;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load quality thresholds configuration from database, using defaults");
            }

            return new QualityThresholdsConfiguration();
        }) ?? new QualityThresholdsConfiguration();
    }

    public async Task<ResilienceConfiguration> GetResilienceConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(ResilienceConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.ResilienceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();

                if (config != null)
                {
                    _logger.LogDebug("Loaded resilience configuration from database: MaxRetries={MaxRetries}, CBEnabled={CBEnabled}",
                        config.MaxRetries, config.EnableCircuitBreaker);
                    return config;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load resilience configuration from database, using defaults");
            }

            return new ResilienceConfiguration();
        }) ?? new ResilienceConfiguration();
    }

    public async Task<JobExecutionConfiguration> GetJobExecutionConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(JobExecutionConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.JobExecutionConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
                if (config != null) return config;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load job execution configuration, using defaults");
            }
            return new JobExecutionConfiguration();
        }) ?? new JobExecutionConfiguration();
    }

    public async Task<SignalRConfiguration> GetSignalRConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(SignalRConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.SignalRConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
                if (config != null) return config;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load SignalR configuration, using defaults");
            }
            return new SignalRConfiguration();
        }) ?? new SignalRConfiguration();
    }

    public async Task<MarketAnalysisConfiguration> GetMarketAnalysisConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(MarketAnalysisConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.MarketAnalysisConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
                if (config != null) return config;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load market analysis configuration, using defaults");
            }
            return new MarketAnalysisConfiguration();
        }) ?? new MarketAnalysisConfiguration();
    }

    public async Task<CacheConfiguration> GetCacheConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(CacheConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.CacheConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
                if (config != null) return config;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load cache configuration, using defaults");
            }
            return new CacheConfiguration();
        }) ?? new CacheConfiguration();
    }

    public async Task<AlertPollingConfiguration> GetAlertPollingConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(AlertPollingConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.AlertPollingConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
                if (config != null) return config;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load alert polling configuration, using defaults");
            }
            return new AlertPollingConfiguration();
        }) ?? new AlertPollingConfiguration();
    }

    public async Task<AuthenticationConfiguration> GetAuthenticationConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(AuthenticationConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.AuthenticationConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
                if (config != null) return config;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load authentication configuration, using defaults");
            }
            return new AuthenticationConfiguration();
        }) ?? new AuthenticationConfiguration();
    }

    public async Task<ExternalServiceConfiguration> GetExternalServiceConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(ExternalServiceConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.ExternalServiceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
                if (config != null) return config;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load external service configuration, using defaults");
            }
            return new ExternalServiceConfiguration();
        }) ?? new ExternalServiceConfiguration();
    }

    public async Task<ScrapingBehaviorConfiguration> GetScrapingBehaviorConfigurationAsync()
    {
        return await _cache.GetOrCreateAsync(ScrapingBehaviorConfigCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheExpiration;
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var config = await context.ScrapingBehaviorConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
                if (config != null) return config;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load scraping behavior configuration, using defaults");
            }
            return new ScrapingBehaviorConfiguration();
        }) ?? new ScrapingBehaviorConfiguration();
    }

    public void InvalidateCache()
    {
        _logger.LogInformation("Invalidating all configuration caches");
        _cache.Remove(LlmConfigCacheKey);
        _cache.Remove(ServiceUrlConfigCacheKey);
        _cache.Remove(ScraperServiceConfigCacheKey);
        _cache.Remove(ImageProcessingConfigCacheKey);
        _cache.Remove(QualityThresholdsConfigCacheKey);
        _cache.Remove(ResilienceConfigCacheKey);
        _cache.Remove(JobExecutionConfigCacheKey);
        _cache.Remove(SignalRConfigCacheKey);
        _cache.Remove(MarketAnalysisConfigCacheKey);
        _cache.Remove(CacheConfigCacheKey);
        _cache.Remove(AlertPollingConfigCacheKey);
        _cache.Remove(AuthenticationConfigCacheKey);
        _cache.Remove(ExternalServiceConfigCacheKey);
        _cache.Remove(ScrapingBehaviorConfigCacheKey);
    }
}
