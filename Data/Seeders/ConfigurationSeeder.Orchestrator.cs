using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

public static partial class ConfigurationSeeder
{

    public static async Task SeedAllConfigurationAsync(
        SailboatNexusContext context,
        IConfiguration? configuration = null,
        ILogger? logger = null)
    {
        // Set configuration for environment-aware URL resolution
        if (configuration != null)
        {
            SetConfiguration(configuration);
            logger?.LogInformation("Configuration seeder initialized (container-first topology)");
        }

        logger?.LogInformation("Starting configuration seed...");

        // PRE-PASS — unrecoverable encrypted ciphertext wipe. Runs BEFORE any
        // EF query touches LlmServers/DockerEngines. Uses raw SQL to probe a
        // single encrypted column via EF; if that throws CryptographicException
        // the DataProtection keyring has been rotated/lost and every encrypted
        // column becomes a permanent read failure. We null them here so every
        // downstream EF query succeeds; the managed-LLM self-heal later in
        // SeedManagedLlmDefaultsAsync regenerates fresh keys. Operator-supplied
        // secrets (DockerEngine TLS certs, BYO LlmServer ApiKeys) are blown
        // away and must be re-entered — same price as rotating the keyring.
        await HealUnreadableEncryptedColumnsAsync(context, logger);

        await SeedSystemSettingsAsync(context, logger);
        await SeedLlmConfigurationAsync(context, logger);
        await SeedServiceUrlConfigurationAsync(context, logger);
        await SeedScraperServiceConfigurationAsync(context, logger);
        await SeedImageProcessingConfigurationAsync(context, logger);
        await SeedQualityThresholdsConfigurationAsync(context, logger);
        await SeedResilienceConfigurationAsync(context, logger);
        // Configuration is required by the LLM seeders for ManagedLlm:Enabled
        // + Llm:LocalServer:Url branching. SeedAllConfigurationAsync's caller
        // always passes it (Program.cs:876); the parameter is nullable for
        // legacy reasons. Fall back to an empty config so the seeders see
        // defaults rather than NRE.
        var llmSeedConfig = configuration ?? new ConfigurationBuilder().Build();

        await SeedLlmServersAsync(context, llmSeedConfig, logger);
        await SeedLlmProvidersAsync(context, logger);
        // Managed LLM defaults must seed BEFORE model-type routes so the routes
        // see the auto-created managed LlmServer rows.
        await SeedManagedLlmDefaultsAsync(context, llmSeedConfig, logger);
        await SeedModelTypeRoutesAsync(context, llmSeedConfig, logger);
        await SeedToolCallingConfigurationAsync(context, logger);

        // New configuration tables
        await SeedJobExecutionConfigurationAsync(context, logger);
        await SeedSignalRConfigurationAsync(context, logger);
        await SeedMarketAnalysisConfigurationAsync(context, logger);
        await SeedCacheConfigurationAsync(context, logger);
        await SeedAlertPollingConfigurationAsync(context, logger);
        await SeedAuthenticationConfigurationAsync(context, logger);
        await SeedExternalServiceConfigurationAsync(context, logger);
        await SeedScrapingBehaviorConfigurationAsync(context, logger);
        await SeedAntiBotConfigurationAsync(context, logger);

        // Proxy provider configuration (credentials from .env)
        await SeedProxyProviderConfigurationAsync(context, configuration, logger);

        // URL exclusion rules (replaces hardcoded list in url_discovery_service.py)
        await UrlExclusionRuleSeeder.SeedAsync(context, logger);

        logger?.LogInformation("Configuration seed completed");
    }

    /// <summary>
    /// Seeds default tool calling configuration.
    /// Tool calling enables LLM models to search external sources during generation.
    /// </summary>
}
