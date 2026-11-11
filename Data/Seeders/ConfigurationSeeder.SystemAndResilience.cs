using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

public static partial class ConfigurationSeeder
{

    public static async Task SeedSystemSettingsAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.SystemSettings.AnyAsync())
        {
            logger?.LogInformation("System settings already exist, skipping seed");
            return;
        }

        var systemSettings = new SystemSettings
        {
            ApplicationName = "SailNexus",
            Environment = "Development",
            Timezone = "UTC",
            MaxConcurrentScrapers = 3,
            DefaultTimeout = 300,
            RetryAttempts = 5,
            EnableLogging = true,
            LogLevel = "Information",
            LoadBalancingStrategy = Models.Scheduling.LoadBalancingStrategy.RoundRobin,
            MinDelayBetweenScrapersSeconds = 30,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.SystemSettings.AddAsync(systemSettings);
        await context.SaveChangesAsync();

        logger?.LogInformation("Seeded system settings: MaxConcurrentScrapers={MaxConcurrentScrapers}",
            systemSettings.MaxConcurrentScrapers);
    }

    /// <summary>
    /// Seeds initial resilience configuration if none exists.
    /// </summary>
    public static async Task SeedResilienceConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.ResilienceConfigurations.AnyAsync())
        {
            logger?.LogInformation("Resilience configuration already exists, skipping seed");
            return;
        }

        var resilienceConfig = new ResilienceConfiguration
        {
            MaxRetries = 3,
            BaseDelaySeconds = 1,
            MaxDelaySeconds = 30,
            TimeoutSeconds = 30,
            CircuitBreakerFailureThreshold = 5,
            CircuitBreakerDurationSeconds = 60,
            EnableCircuitBreaker = true,
            BulkheadMaxParallelization = 3,
            BulkheadMaxQueuingActions = 5,
            PythonScraperMaxRetries = 3,
            PythonScraperBaseDelay = 2,
            PythonScraperMaxDelay = 30,
            PythonScraperTimeout = 120,
            PythonScraperCBDuration = 60,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.ResilienceConfigurations.AddAsync(resilienceConfig);
        await context.SaveChangesAsync();

        logger?.LogInformation("Seeded initial resilience configuration: MaxRetries={MaxRetries}, CircuitBreakerEnabled={CircuitBreakerEnabled}",
            resilienceConfig.MaxRetries, resilienceConfig.EnableCircuitBreaker);
    }

    /// <summary>
    /// Seeds cloud LLM providers (OpenAI, Anthropic) when their API keys are detected in configuration.
    /// Only creates providers that don't already exist. Sets the first cloud provider as default
    /// if no default is currently set.
    /// </summary>
}
