using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Configuration;
using SailNexus.Services.Extraction;

namespace SailNexus.Services.Boats;

/// <summary>
/// Shared helpers for building the boat-specs scraping payload that gets sent
/// to the Python scraper service. Extracted from the former BoatScrapingService
/// partial-class base when T-0688 split that god-class into the four narrow
/// services (IBoatSpecsScrapingTrigger, IBoatSpecsSourceScraper,
/// IBoatSpecsScrapingValidator, IBoatScrapingJobController). Internal static —
/// not registered in DI; callers pass the dependencies they already hold.
/// </summary>
internal static class BoatSpecsRequestBuilder
{
    // Known boat specification sources — kept on the helper so URL building
    // stays in one place across the trigger + source-scraper services.
    public static readonly IReadOnlyDictionary<string, string> Sources = new Dictionary<string, string>
    {
        ["sailboatdata.com"] = "https://sailboatdata.com/boat/{make}-{model}",
        ["yachtsurvey.com"] = "https://www.yachtsurvey.com/yacht_review_{make}_{model}.htm",
        ["bluewaterboats.org"] = "https://bluewaterboats.org/{make}-{model}",
        ["sailingmagazine.net"] = "https://www.sailingmagazine.net/boat-reviews/{make}-{model}"
    };

    public static int GenerateRunId() =>
        (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % int.MaxValue);

    public static string GetLLMProvider(LlmConfiguration config) =>
        // NO FALLBACK — value comes from DB configuration row.
        $"local/{config.ModelName}";

    public static string GetLLMModel(LlmConfiguration config) =>
        // NO FALLBACK — value comes from DB configuration row.
        config.ModelName;

    public static string GetBoatSpecsExtractionInstruction() =>
        @"Extract detailed boat specifications from this webpage. Focus on:
- Basic boat information (make, model, year introduced/discontinued)
- Dimensions (length overall, waterline length, beam, draft)
- Weight and ballast (displacement, ballast weight and type)
- Hull details (material, construction, keel type)
- Sail configuration (rig type, sail areas)
- Design information (designer, builder, production details)
- Performance data (comfort ratio, capsize screening, hull speed)
- Accommodations (berths, heads, galley details)
- Engine and systems (engine type, fuel/water capacities)

Return comprehensive, accurate data in the specified JSON schema format.";

    public static string BuildSpecificationUrl(string make, string model, string source)
    {
        if (!Sources.TryGetValue(source, out var template))
        {
            return $"https://{source}";
        }

        return template
            .Replace("{make}", Uri.EscapeDataString(make.ToLowerInvariant()))
            .Replace("{model}", Uri.EscapeDataString(model.ToLowerInvariant().Replace(" ", "-")));
    }

    public static async Task<string> GetLLMBaseUrlAsync(
        IServiceScopeFactory serviceScopeFactory,
        ILogger logger)
    {
        // Get URL from first enabled LlmServer — load-balanced.
        // Exclude servers in maintenance mode.
        using var scope = serviceScopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var server = await context.LlmServers
            .Where(s => s.IsEnabled && s.HealthStatus != LlmServerHealthStatus.Maintenance)
            .OrderBy(s => s.Priority)
            .ThenByDescending(s => s.Weight)
            .FirstOrDefaultAsync();

        if (server == null)
        {
            logger.LogWarning("No LLM servers configured or all servers are in maintenance mode. Using default LM Studio URL.");
            return LlmDefaults.LocalLlmUrl;
        }

        return server.Url.TrimEnd('/');
    }

    public static ExtractionStrategyDto BuildExtractionStrategy(
        LlmConfiguration llmConfig,
        string baseUrl,
        ISchemaGenerationService schemaGenerationService) =>
        new()
        {
            Provider = GetLLMProvider(llmConfig),
            Model = GetLLMModel(llmConfig),
            BaseUrl = baseUrl,
            Temperature = 0.3,
            Instruction = GetBoatSpecsExtractionInstruction(),
            Schema = schemaGenerationService.GenerateBoatSpecsSchema()
        };
}
