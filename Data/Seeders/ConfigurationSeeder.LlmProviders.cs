using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

public static partial class ConfigurationSeeder
{

    public static async Task SeedLlmProvidersAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (_configuration == null)
        {
            logger?.LogDebug("No configuration available, skipping LLM provider seed");
            return;
        }

        // Define cloud providers to seed when their API keys are present
        var cloudProviders = new[]
        {
            new
            {
                ConfigKey = "LlmProviders:OpenAI:ApiKey",
                Name = "OpenAI",
                ProviderType = LlmProviderType.OpenAI,
                BaseUrl = "https://api.openai.com/v1",
                DefaultModelId = "gpt-4o",
                Priority = 1,
                TimeoutSeconds = 120,
                InputCost = 0.0025m,
                OutputCost = 0.01m,
                RateLimitRpm = (int?)500,
                RateLimitTpm = (int?)150000
            },
            new
            {
                ConfigKey = "LlmProviders:Anthropic:ApiKey",
                Name = "Anthropic Claude",
                ProviderType = LlmProviderType.Anthropic,
                BaseUrl = "https://api.anthropic.com",
                DefaultModelId = "claude-sonnet-4-20250514",
                Priority = 2,
                TimeoutSeconds = 120,
                InputCost = 0.003m,
                OutputCost = 0.015m,
                RateLimitRpm = (int?)500,
                RateLimitTpm = (int?)100000
            }
        };

        var seededCount = 0;

        foreach (var providerDef in cloudProviders)
        {
            // Only seed if the API key is configured
            var apiKey = _configuration[providerDef.ConfigKey];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                logger?.LogDebug("No API key found for {Provider} ({ConfigKey}), skipping seed",
                    providerDef.Name, providerDef.ConfigKey);
                continue;
            }

            // Check if a provider of this type already exists
            var existingProvider = await context.LlmProviders
                .FirstOrDefaultAsync(p => p.ProviderType == providerDef.ProviderType);

            if (existingProvider != null)
            {
                logger?.LogInformation("LLM provider '{Name}' (type={Type}) already exists, skipping seed",
                    existingProvider.Name, providerDef.ProviderType);
                continue;
            }

            var provider = new LlmProvider
            {
                Name = providerDef.Name,
                ProviderType = providerDef.ProviderType,
                BaseUrl = providerDef.BaseUrl,
                DefaultModelId = providerDef.DefaultModelId,
                IsEnabled = true,
                IsDefault = false,
                Priority = providerDef.Priority,
                MaxRetries = 3,
                TimeoutSeconds = providerDef.TimeoutSeconds,
                DefaultInputCostPer1k = providerDef.InputCost,
                DefaultOutputCostPer1k = providerDef.OutputCost,
                RateLimitRequestsPerMinute = providerDef.RateLimitRpm,
                RateLimitTokensPerMinute = providerDef.RateLimitTpm,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await context.LlmProviders.AddAsync(provider);
            seededCount++;

            logger?.LogInformation("Seeded LLM provider: {Name} (type={Type}, model={Model})",
                provider.Name, provider.ProviderType, provider.DefaultModelId);
        }

        if (seededCount > 0)
        {
            await context.SaveChangesAsync();

            // If no default provider is set, make the highest-priority cloud provider the default
            var hasDefault = await context.LlmProviders.AnyAsync(p => p.IsDefault);
            if (!hasDefault)
            {
                var bestProvider = await context.LlmProviders
                    .Where(p => p.IsEnabled)
                    .OrderBy(p => p.Priority)
                    .FirstOrDefaultAsync();

                if (bestProvider != null)
                {
                    bestProvider.IsDefault = true;
                    bestProvider.UpdatedAt = DateTime.UtcNow;
                    await context.SaveChangesAsync();

                    logger?.LogInformation("Set '{Name}' as default LLM provider", bestProvider.Name);
                }
            }

            logger?.LogInformation("Seeded {Count} cloud LLM provider(s)", seededCount);
        }
        else
        {
            logger?.LogDebug("No new LLM providers to seed (all already exist or no API keys configured)");
        }
    }

    /// <summary>
    /// Seeds model type routing entries that map each model type to specific servers.
    /// The chain depends on environment:
    /// <list type="bullet">
    /// <item><b>Dev</b> (<c>ManagedLlm:Enabled=true</c>, default): managed
    /// <c>qwen-text</c> / <c>nomic-embed</c> at priority 1, <c>BFG Ollama</c>
    /// at priority 2. Managed instances run on the dev host's GPU via Docker.</item>
    /// <item><b>Prod</b> (<c>ManagedLlm:Enabled=false</c>, BFG): the operator's
    /// <c>Local Llama</c> server at priority 1, <c>BFG Ollama</c> at priority 2.
    /// No managed-runtime routes — see <see cref="PruneStaleManagedRoutesAsync"/>
    /// for the carryover GC step.</item>
    /// </list>
    /// Uses upsert logic: creates missing routes and updates existing ones with
    /// the correct ModelIds, but preserves admin-UI changes to ModelId/Priority
    /// once a route exists.
    /// </summary>
}
