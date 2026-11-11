using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Configuration;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Configuration;

namespace SailNexus.Data;

public class ScraperDataSeeder
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ScraperDataSeeder> _logger;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private LlmConfiguration? _cachedLlmConfig;

    public ScraperDataSeeder(
        SailboatNexusContext context,
        ILogger<ScraperDataSeeder> logger,
        IDatabaseConfigurationProvider configProvider)
    {
        _context = context;
        _logger = logger;
        _configProvider = configProvider;
    }

    private async Task<LlmConfiguration> GetLlmConfigAsync()
    {
        if (_cachedLlmConfig == null)
        {
            _cachedLlmConfig = await _configProvider.GetLlmConfigurationAsync();
            _logger.LogInformation("Loaded LLM configuration from database: Model={Model}",
                _cachedLlmConfig.ModelName);
        }
        return _cachedLlmConfig;
    }

    private string GetLlmModel(LlmConfiguration config)
    {
        // Get model from database configuration - NO FALLBACK
        return $"local/{config.ModelName}";
    }

    private async Task<string> GetLlmUrlAsync()
    {
        // Get URL from first enabled LlmServer - load balanced servers
        var server = await _context.LlmServers
            .Where(s => s.IsEnabled)
            .OrderBy(s => s.Priority)
            .FirstOrDefaultAsync();

        if (server == null)
        {
            _logger.LogWarning("No LLM servers configured. Using default LM Studio URL.");
            return LlmDefaults.LocalLlmUrl;
        }

        return server.Url.TrimEnd('/');
    }

    public async Task SeedAsync()
    {
        try
        {
            await SeedScraperConfigurationsAsync();
            await _context.SaveChangesAsync();
            _logger.LogInformation("Scraper data seeding completed successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error seeding scraper data");
            throw;
        }
    }

    private async Task SeedScraperConfigurationsAsync()
    {
        // Only seed if no scrapers exist
        var existingScrapers = await _context.ScraperConfigurations.ToListAsync();
        if (existingScrapers.Any())
        {
            _logger.LogInformation("Found {Count} existing scrapers, skipping seeding to preserve data", existingScrapers.Count);
            return;
        }

        // Get LLM configuration from database
        var llmConfig = await GetLlmConfigAsync();
        var scrapers = await GetCoreSailboatScrapersAsync(llmConfig);

        await _context.ScraperConfigurations.AddRangeAsync(scrapers);
        _logger.LogInformation("Added {Count} core scraper configurations", scrapers.Count);
    }

    public async Task UpdateExistingScrapersWithFullConfigAsync()
    {
        var scrapers = await _context.ScraperConfigurations.ToListAsync();

        // Get LLM configuration from database
        var llmConfig = await GetLlmConfigAsync();
        var llmUrl = await GetLlmUrlAsync();

        foreach (var scraper in scrapers)
        {
            // Set default BrowserConfig if not already set
            if (scraper.BrowserConfig == null)
            {
                scraper.BrowserConfig = new BrowserConfig
                {
                    Headless = true,
                    JavaScriptEnabled = true,
                    UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"
                };
            }

            // Set default Crawl4AI configuration if not already set
            if (scraper.Config == null)
            {
                scraper.Config = new CrawlerRunConfig
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 45000,
                    SimulateUser = true,
                    Magic = true,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExcludedTags = new List<string> { "nav", "footer", "aside", "script", "style" },
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = GetLlmModel(llmConfig),
                        Model = GetLlmModel(llmConfig),
                        BaseUrl = llmUrl,
                        Instruction = "Extract sailboat listing information including title, price, year, make, model, length, location, and description.",
                        Temperature = 0.1,
                        Schema = new BoatListingSchema()
                    }
                };
            }

            // Set default ExtractionConfig if not already set
            if (scraper.ExtractionConfig == null)
            {
                scraper.ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        ["listing_container"] = ".search-results-card, .boat-item, article.listing",
                        ["title"] = "h2.boat-title, .listing-title, h1.title",
                        ["price"] = ".price, .boat-price, span[class*='price']",
                        ["make_model"] = ".boat-info, .specs, .boat-details",
                        ["location"] = ".location, .boat-location, .city-state",
                        ["broker"] = ".broker-info, .dealer-name, .seller",
                        ["image"] = "img.boat-image, .gallery img, .photo img",
                        ["description"] = ".description, .boat-description, .details-text"
                    },
                    ContentAreas = new List<string> { "main", ".content", ".search-results", ".listings" },
                    ExcludeAreas = new List<string> { "nav", "header", "footer", ".advertisement", ".ad", "aside", "script", "style" },
                    DataTypeMappings = new Dictionary<string, string>
                    {
                        ["price"] = "number",
                        ["year"] = "integer",
                        ["length_overall"] = "number",
                        ["beam"] = "number",
                        ["draft"] = "number"
                    },
                    UrlFields = new List<string> { "detail_url", "url", "link", "href", "source_url" }
                };
            }

            // Set default DiscoveryConfig if not already set
            if (scraper.DiscoveryConfig == null)
            {
                scraper.DiscoveryConfig = new DiscoveryConfig
                {
                    MaxDepth = 2,
                    MaxPages = 50,
                    MaxListingsToProcess = 10,
                    ScoreThreshold = 0.3,
                    RelevanceThreshold = 0.4,
                    Strategy = "best_first",
                    PageTimeout = 30000,
                    SimulateUser = true,
                    Magic = true,
                    Verbose = true
                };
            }

            // Set default DomainConfig if not already set
            if (scraper.DomainConfig == null)
            {
                var domain = new Uri(scraper.TargetUrl).Host;
                scraper.DomainConfig = new DomainConfig
                {
                    Name = scraper.Name,
                    TargetDataTypes = new List<string> { "boat_listings" },
                    TargetDomains = new List<string> { domain },
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*" },
                    Keywords = new List<string> { "sailboat", "sail", "boat", "yacht" }
                };
            }

            scraper.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
        _logger.LogInformation("Updated {Count} existing scrapers with complete configuration", scrapers.Count);
    }

    private async Task<List<ScraperConfiguration>> GetCoreSailboatScrapersAsync(LlmConfiguration llmConfig)
    {
        var llmUrl = await GetLlmUrlAsync();
        return new List<ScraperConfiguration>
        {
            // Core scraper #1: YachtWorld - Crawl4AI optimized
            new ScraperConfiguration
            {
                Name = "YachtWorld",
                Description = "World's largest yacht marketplace - Crawl4AI powered",
                TargetUrl = "https://www.yachtworld.com/boats-for-sale/type-sail/",
                IsActive = true,
                IntervalMinutes = 180,
                BrowserConfig = new BrowserConfig
                {
                    Headless = true,
                    JavaScriptEnabled = true,
                    UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"
                },
                Config = new CrawlerRunConfig
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 45000,
                    SimulateUser = true,
                    Magic = true,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExcludedTags = new List<string> { "nav", "footer", "aside", "script", "style" },
                    // LLM extraction - the ONLY supported method
                    ExtractionMode = ExtractionMode.Llm,
                    TemplateDomain = "yachtworld.com",
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = GetLlmModel(llmConfig),
                        Model = GetLlmModel(llmConfig),
                        BaseUrl = llmUrl,
                        Instruction = "Extract sailboat listing data from YachtWorld including title, price, year, make, model, length, location, description, and broker details.",
                        Temperature = 0.1,
                        Schema = new BoatListingSchema()
                    }
                },
                ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        ["listing_container"] = ".search-results-card, .boat-item, article.listing",
                        ["title"] = "h2.boat-title, .listing-title, h1.title",
                        ["price"] = ".price, .boat-price, span[class*='price']",
                        ["make_model"] = ".boat-info, .specs, .boat-details",
                        ["location"] = ".location, .boat-location, .city-state",
                        ["broker"] = ".broker-info, .dealer-name, .seller",
                        ["image"] = "img.boat-image, .gallery img, .photo img",
                        ["description"] = ".description, .boat-description, .details-text"
                    },
                    ContentAreas = new List<string> { "main", ".content", ".search-results", ".listings", "#main-content" },
                    ExcludeAreas = new List<string> { "nav", "header", "footer", ".advertisement", ".ad", ".sidebar", "aside", ".cookie-banner", ".modal", "script", "style" },
                    DataTypeMappings = new Dictionary<string, string>
                    {
                        ["price"] = "number",
                        ["year"] = "integer",
                        ["length_overall"] = "number",
                        ["beam"] = "number",
                        ["draft"] = "number",
                        ["latitude"] = "number",
                        ["longitude"] = "number"
                    },
                    UrlFields = new List<string> { "detail_url", "url", "link", "href", "source_url", "listing_url", "main_image_url" }
                },
                DiscoveryConfig = new DiscoveryConfig
                {
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*", "*/sailboats/*" },
                    ExcludePatterns = new List<string>(),
                    Keywords = new List<string> { "sailboat", "yacht", "sail", "boat", "for sale", "listing" },
                    ContentQuery = "",
                    MaxDepth = 2,
                    MaxPages = 50,
                    MaxListingsToProcess = 10,
                    ScoreThreshold = 0.3,
                    RelevanceThreshold = 0.4,
                    FallbackPatterns = new List<string>(),
                    Strategy = "best_first",
                    IncludeExternal = false,
                    ScorerWeight = 0.8,
                    PageTimeout = 30000,
                    SimulateUser = true,
                    Magic = true,
                    WordCountThreshold = 50,
                    BypassCache = true,
                    UseSitemapFallback = true,
                    UseAdaptiveFallback = false,
                    MinResultsThreshold = 3,
                    AdaptiveQuery = "",
                    AdaptiveConfidence = 0.6,
                    AdaptiveStrategy = "statistical",
                    AdaptiveMaxPages = 20,
                    AdaptiveTopK = 10,
                    Verbose = true
                },
                DomainConfig = new DomainConfig
                {
                    Name = "YachtWorld",
                    TargetDataTypes = new List<string> { "boat_listings" },
                    TargetDomains = new List<string> { "yachtworld.com" },
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*" },
                    Keywords = new List<string> { "sailboat", "yacht", "sail", "boat", "listing" }
                },
                CreatedBy = "System",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },

            // Core scraper #2: BoatListings.com - Crawl4AI optimized
            new ScraperConfiguration
            {
                Name = "BoatListings",
                Description = "Specialized sailboat marketplace - Crawl4AI powered",
                TargetUrl = "https://www.sailboatlistings.com/sailboats_for_sale/",
                IsActive = true,
                IntervalMinutes = 240,
                BrowserConfig = new BrowserConfig
                {
                    Headless = true,
                    JavaScriptEnabled = true,
                    UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"
                },
                Config = new CrawlerRunConfig
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 45000,
                    SimulateUser = true,
                    Magic = true,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExcludedTags = new List<string> { "nav", "footer", "aside", "script", "style" },
                    // LLM extraction - the ONLY supported method
                    ExtractionMode = ExtractionMode.Llm,
                    TemplateDomain = "sailboatlistings.com",
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = GetLlmModel(llmConfig),
                        Model = GetLlmModel(llmConfig),
                        BaseUrl = llmUrl,
                        Instruction = "Extract sailboat listing data from BoatListings.com including title, price, year, make, model, length, location, description, and contact information.",
                        Temperature = 0.1,
                        Schema = new BoatListingSchema()
                    }
                },
                ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        ["listing_container"] = ".listing-card, .boat-listing, .result-item",
                        ["title"] = "h2.title, .listing-title, h3.boat-name",
                        ["price"] = ".price, .asking-price, span.cost",
                        ["make_model"] = ".boat-specs, .specifications, .details",
                        ["location"] = ".location, .geo-location, .where",
                        ["broker"] = ".broker, .seller-info, .dealer",
                        ["image"] = "img.listing-photo, .photo img, .gallery img",
                        ["description"] = ".description, .full-description, .listing-text"
                    },
                    ContentAreas = new List<string> { "main", ".main-content", ".listings-container", ".results", "#content" },
                    ExcludeAreas = new List<string> { "nav", "header", "footer", ".ad-container", ".advertisement", ".sidebar-ads", "aside", ".cookie-notice", ".popup", "script", "style" },
                    DataTypeMappings = new Dictionary<string, string>
                    {
                        ["price"] = "number",
                        ["year"] = "integer",
                        ["length_overall"] = "number",
                        ["beam"] = "number",
                        ["draft"] = "number",
                        ["displacement"] = "number",
                        ["latitude"] = "number",
                        ["longitude"] = "number"
                    },
                    UrlFields = new List<string> { "detail_url", "url", "link", "href", "source_url", "listing_url", "main_image_url", "photo_url" }
                },
                DiscoveryConfig = new DiscoveryConfig
                {
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*", "*/sailboats/*" },
                    ExcludePatterns = new List<string>(),
                    Keywords = new List<string> { "sailboat", "yacht", "sail", "boat", "for sale", "listing" },
                    ContentQuery = "",
                    MaxDepth = 2,
                    MaxPages = 50,
                    MaxListingsToProcess = 10,
                    ScoreThreshold = 0.3,
                    RelevanceThreshold = 0.4,
                    FallbackPatterns = new List<string>(),
                    Strategy = "best_first",
                    IncludeExternal = false,
                    ScorerWeight = 0.8,
                    PageTimeout = 30000,
                    SimulateUser = true,
                    Magic = true,
                    WordCountThreshold = 50,
                    BypassCache = true,
                    UseSitemapFallback = true,
                    UseAdaptiveFallback = false,
                    MinResultsThreshold = 3,
                    AdaptiveQuery = "",
                    AdaptiveConfidence = 0.6,
                    AdaptiveStrategy = "statistical",
                    AdaptiveMaxPages = 20,
                    AdaptiveTopK = 10,
                    Verbose = true
                },
                DomainConfig = new DomainConfig
                {
                    Name = "SailboatListings",
                    TargetDataTypes = new List<string> { "boat_listings" },
                    TargetDomains = new List<string> { "sailboatlistings.com" },
                    UrlPatterns = new List<string> { "*/sailboats_for_sale/*", "*/view/*" },
                    Keywords = new List<string> { "sailboat", "sail", "yacht", "boat", "for sale" }
                },
                CreatedBy = "System",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },

            // Core scraper #3: BoatTrader - Crawl4AI optimized
            new ScraperConfiguration
            {
                Name = "BoatTrader",
                Description = "Major boat marketplace sailboat section - Crawl4AI powered",
                TargetUrl = "https://www.boattrader.com/boats-for-sale/type-sail/",
                IsActive = true,
                IntervalMinutes = 200,
                BrowserConfig = new BrowserConfig
                {
                    Headless = true,
                    JavaScriptEnabled = true,
                    UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"
                },
                Config = new CrawlerRunConfig
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 45000,
                    SimulateUser = true,
                    Magic = true,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExcludedTags = new List<string> { "nav", "footer", "aside", "script", "style" },
                    // LLM extraction - the ONLY supported method
                    ExtractionMode = ExtractionMode.Llm,
                    TemplateDomain = "boattrader.com",
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = GetLlmModel(llmConfig),
                        Model = GetLlmModel(llmConfig),
                        BaseUrl = llmUrl,
                        Instruction = "Extract sailboat listing data from BoatTrader including title, price, year, make, model, length, location, description, and dealer information.",
                        Temperature = 0.1,
                        Schema = new BoatListingSchema()
                    }
                },
                ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        ["listing_container"] = ".boat-card, .listing-result, article.boat",
                        ["title"] = "h2.boat-title, .title, h1.listing-title",
                        ["price"] = ".price-display, .price, span.amount",
                        ["make_model"] = ".boat-info, .specs-summary, .details",
                        ["location"] = ".location-info, .city-state, .geo",
                        ["broker"] = ".broker-details, .seller, .dealer-info",
                        ["image"] = "img.boat-image, .photo img, .image-gallery img",
                        ["description"] = ".description, .boat-desc, .full-details"
                    },
                    ContentAreas = new List<string> { "main", ".page-content", ".search-results-container", ".boat-listings", "#main" },
                    ExcludeAreas = new List<string> { "nav", "header", "footer", ".ad", ".advertisement", ".promo", "aside", ".cookie-policy", ".overlay", "script", "style" },
                    DataTypeMappings = new Dictionary<string, string>
                    {
                        ["price"] = "number",
                        ["year"] = "integer",
                        ["length_overall"] = "number",
                        ["beam"] = "number",
                        ["draft"] = "number",
                        ["displacement"] = "number",
                        ["engine_horsepower"] = "integer",
                        ["latitude"] = "number",
                        ["longitude"] = "number"
                    },
                    UrlFields = new List<string> { "detail_url", "url", "link", "href", "source_url", "listing_url", "main_image_url", "image_url" }
                },
                DiscoveryConfig = new DiscoveryConfig
                {
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*", "*/sailboats/*" },
                    ExcludePatterns = new List<string>(),
                    Keywords = new List<string> { "sailboat", "yacht", "sail", "boat", "for sale", "listing" },
                    ContentQuery = "",
                    MaxDepth = 2,
                    MaxPages = 50,
                    MaxListingsToProcess = 10,
                    ScoreThreshold = 0.3,
                    RelevanceThreshold = 0.4,
                    FallbackPatterns = new List<string>(),
                    Strategy = "best_first",
                    IncludeExternal = false,
                    ScorerWeight = 0.8,
                    PageTimeout = 30000,
                    SimulateUser = true,
                    Magic = true,
                    WordCountThreshold = 50,
                    BypassCache = true,
                    UseSitemapFallback = true,
                    UseAdaptiveFallback = false,
                    MinResultsThreshold = 3,
                    AdaptiveQuery = "",
                    AdaptiveConfidence = 0.6,
                    AdaptiveStrategy = "statistical",
                    AdaptiveMaxPages = 20,
                    AdaptiveTopK = 10,
                    Verbose = true
                },
                DomainConfig = new DomainConfig
                {
                    Name = "BoatTrader",
                    TargetDataTypes = new List<string> { "boat_listings" },
                    TargetDomains = new List<string> { "boattrader.com" },
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*" },
                    Keywords = new List<string> { "sailboat", "sail", "boat", "yacht", "for sale" }
                },
                CreatedBy = "System",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },

            // Core scraper #4: SailboatData.com - Boat MODEL specifications database
            // This is NOT a listing site - it contains specs for boat MODELS (Catalina 30, Hunter 34, etc.)
            // Used to build our specifications database for enriching listings
            new ScraperConfiguration
            {
                Name = "SailboatData",
                Description = "Boat model specifications database - TRADITIONAL extraction (CSS selectors)",
                TargetUrl = "https://sailboatdata.com/sailboat",
                IsActive = true,
                IntervalMinutes = 1440, // Once per day - specs don't change often
                BrowserConfig = new BrowserConfig
                {
                    Headless = true,
                    JavaScriptEnabled = false, // Static HTML site
                    UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"
                },
                Config = new CrawlerRunConfig
                {
                    WaitUntil = "domcontentloaded",
                    PageTimeout = 30000,
                    SimulateUser = true,
                    Magic = true,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExcludedTags = new List<string> { "nav", "footer", "aside", "script", "style" },
                    // LLM extraction - the ONLY supported method
                    ExtractionMode = ExtractionMode.Llm,
                    TemplateDomain = "sailboatdata.com",
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = GetLlmModel(llmConfig),
                        Model = GetLlmModel(llmConfig),
                        BaseUrl = llmUrl,
                        Instruction = "Extract sailboat specification data from SailboatData.com including boat name, LOA, LWL, beam, draft, displacement, ballast, sail area, engine info, and all technical specifications.",
                        Temperature = 0.1,
                        Schema = new BoatListingSchema()
                    }
                },
                ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        // SailboatData uses tables for specs
                        ["specs_table"] = "table",
                        ["specs_row"] = "tr",
                        ["specs_label"] = "th, td:first-child",
                        ["specs_value"] = "td:last-child, td:nth-child(2)",
                        ["boat_name"] = "h1",
                        ["boat_image"] = "img.boat-image, .photo img"
                    },
                    ContentAreas = new List<string> { "main", ".content", "body" },
                    ExcludeAreas = new List<string> { "nav", "header", "footer", ".similar", ".related", ".advertisement", "aside", "script", "style" },
                    DataTypeMappings = new Dictionary<string, string>
                    {
                        ["loa"] = "number",
                        ["lwl"] = "number",
                        ["beam"] = "number",
                        ["draft"] = "number",
                        ["displacement"] = "number",
                        ["ballast"] = "number",
                        ["sail_area"] = "number",
                        ["year_introduced"] = "integer",
                        ["year_discontinued"] = "integer",
                        ["units_built"] = "integer"
                    },
                    UrlFields = new List<string> { "source_url", "image_url" }
                },
                DiscoveryConfig = new DiscoveryConfig
                {
                    UrlPatterns = new List<string> { "*/sailboat/*" },
                    ExcludePatterns = new List<string> { "*/search*", "*/compare*" },
                    Keywords = new List<string> { "sailboat", "specifications", "specs", "design" },
                    ContentQuery = "",
                    MaxDepth = 2,
                    MaxPages = 100,
                    MaxListingsToProcess = 50,
                    ScoreThreshold = 0.3,
                    RelevanceThreshold = 0.4,
                    FallbackPatterns = new List<string>(),
                    Strategy = "best_first",
                    IncludeExternal = false,
                    ScorerWeight = 0.8,
                    PageTimeout = 30000,
                    SimulateUser = true,
                    Magic = true,
                    WordCountThreshold = 50,
                    BypassCache = true,
                    UseSitemapFallback = false,
                    UseAdaptiveFallback = false,
                    MinResultsThreshold = 3,
                    AdaptiveQuery = "",
                    AdaptiveConfidence = 0.6,
                    AdaptiveStrategy = "statistical",
                    AdaptiveMaxPages = 20,
                    AdaptiveTopK = 10,
                    Verbose = true
                },
                DomainConfig = new DomainConfig
                {
                    Name = "SailboatData",
                    TargetDataTypes = new List<string> { "boat_specifications" }, // NOT listings!
                    TargetDomains = new List<string> { "sailboatdata.com" },
                    UrlPatterns = new List<string> { "*/sailboat/*" },
                    Keywords = new List<string> { "sailboat", "specifications", "design", "hull", "rig" }
                },
                CreatedBy = "System",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }
        };
    }
}

public static class ScraperDataSeederExtensions
{
    public static async Task SeedScraperDataAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var seeder = scope.ServiceProvider.GetRequiredService<ScraperDataSeeder>();
        await seeder.SeedAsync();
    }
}
