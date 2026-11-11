using Microsoft.EntityFrameworkCore;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data;

public static class DbSeeder
{
    public static async Task SeedScraperTemplatesAsync(SailboatNexusContext context)
    {
        // Check if templates already exist
        if (await context.ScraperTemplates.AnyAsync(t => t.IsBuiltIn))
            return;

        var templates = new List<ScraperTemplate>
        {
            new ScraperTemplate
            {
                Name = "YachtWorld Basic",
                Description = "Basic YachtWorld scraper for sailboats under $100K",

                ConfigurationJson = @"{""baseUrl"": ""https://www.yachtworld.com/boats-for-sale/type-sail/"", ""selectors"": {""listing"": "".search-result"", ""title"": "".boat-title"", ""price"": "".price""}}",
                IsBuiltIn = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new ScraperTemplate
            {
                Name = "Boats.com Sailboats",
                Description = "Boats.com scraper for sailboat listings",

                ConfigurationJson = @"{""baseUrl"": ""https://www.boats.com/boats-for-sale/sailboat/"", ""selectors"": {""listing"": "".listing-item"", ""title"": "".boat-name"", ""price"": "".price-display""}}",
                IsBuiltIn = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new ScraperTemplate
            {
                Name = "BoatListings Basic",
                Description = "BoatListings.com basic scraper",

                ConfigurationJson = @"{""baseUrl"": ""https://www.boatlistings.com/view/"", ""selectors"": {""listing"": "".listing-row"", ""title"": "".boat-title"", ""price"": "".asking-price""}}",
                IsBuiltIn = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }
        };

        await context.ScraperTemplates.AddRangeAsync(templates);
        await context.SaveChangesAsync();
    }
    public static async Task SeedLlmTemplatesAsync(SailboatNexusContext context)
    {
        await LlmTemplateSeeder.SeedAsync(context);
    }

    /// <summary>
    /// Seeds initial configuration values required for the Python scraper service.
    /// This MUST be called during startup to ensure the Python service can function.
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="configuration">Application configuration for environment-aware URL resolution</param>
    /// <param name="logger">Optional logger</param>
    public static async Task SeedConfigurationAsync(
        SailboatNexusContext context,
        IConfiguration? configuration = null,
        ILogger? logger = null)
    {
        await ConfigurationSeeder.SeedAllConfigurationAsync(context, configuration, logger);
    }

    /// <summary>
    /// Seeds the day-1 extraction templates, prompts, field schemas, enum
    /// mappings, cleaning rules, and site profiles. Verbatim copies of the
    /// hardcoded values from the deleted Python extraction modules.
    /// Must run after <see cref="SeedConfigurationAsync"/>.
    /// </summary>
    public static async Task SeedExtractionTemplatesAsync(
        SailboatNexusContext context,
        ILogger logger)
    {
        await ExtractionTemplatesSeeder.SeedAsync(context, logger);
    }
}