using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Provides centralized access to database-stored configuration settings.
/// All services should inject this instead of using hardcoded values.
/// </summary>
public interface IDatabaseConfigurationProvider
{
    Task<LlmConfiguration> GetLlmConfigurationAsync();

    Task<ServiceUrlConfiguration> GetServiceUrlConfigurationAsync();

    Task<ScraperServiceConfiguration> GetScraperServiceConfigurationAsync();

    Task<ImageProcessingConfiguration> GetImageProcessingConfigurationAsync();

    Task<QualityThresholdsConfiguration> GetQualityThresholdsConfigurationAsync();

    Task<ResilienceConfiguration> GetResilienceConfigurationAsync();

    Task<JobExecutionConfiguration> GetJobExecutionConfigurationAsync();

    Task<SignalRConfiguration> GetSignalRConfigurationAsync();

    Task<MarketAnalysisConfiguration> GetMarketAnalysisConfigurationAsync();

    /// <summary>
    /// Gets the cache configuration (TTLs for various caches)
    /// </summary>
    Task<CacheConfiguration> GetCacheConfigurationAsync();

    Task<AlertPollingConfiguration> GetAlertPollingConfigurationAsync();

    Task<AuthenticationConfiguration> GetAuthenticationConfigurationAsync();

    Task<ExternalServiceConfiguration> GetExternalServiceConfigurationAsync();

    Task<ScrapingBehaviorConfiguration> GetScrapingBehaviorConfigurationAsync();

    /// <summary>
    /// Invalidates the configuration cache, forcing reload from database on next request.
    /// Call this after updating any configuration.
    /// </summary>
    void InvalidateCache();
}
