using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Configuration;

namespace SailNexus.Managers.Concrete;

public class ScraperConfigurationManager : IScraperConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ScraperConfigurationManager> _logger;
    private readonly IConfiguration _configuration;
    private readonly IDatabaseConfigurationProvider _configProvider;

    public ScraperConfigurationManager(SailboatNexusContext context, ILogger<ScraperConfigurationManager> logger, IConfiguration configuration, IDatabaseConfigurationProvider configProvider)
    {
        _context = context;
        _logger = logger;
        _configuration = configuration;
        _configProvider = configProvider;
    }

    public async Task InitializeDefaultConfigurationsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var defaultConfigs = await GetDefaultConfigurationsAsync();

            foreach (var config in defaultConfigs)
            {
                var existing = await _context.ScraperConfigurations
                    .FirstOrDefaultAsync(s => s.Name == config.Name, cancellationToken);

                if (existing == null)
                {
                    _context.ScraperConfigurations.Add(config);
                    _logger.LogInformation("Added default configuration for {ScraperName}", config.Name);
                }
                else
                {
                    // Update only if configuration is empty
                    if (existing.Config == null)
                    {
                        existing.Config = config.Config;
                        existing.BrowserConfig = config.BrowserConfig;
                        existing.ExtractionConfig = config.ExtractionConfig;
                        existing.DiscoveryConfig = config.DiscoveryConfig;
                        existing.DomainConfig = config.DomainConfig;
                        existing.BoatSpecsSchema = config.BoatSpecsSchema;
                        _logger.LogInformation("Updated configuration for {ScraperName}", config.Name);
                    }
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing scraper configurations");
        }
    }

    public async Task<ScraperConfiguration?> GetConfigurationAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return await _context.ScraperConfigurations.FindAsync(scraperId, cancellationToken);
    }

    public async Task UpdateConfigurationAsync(int scraperId, ScraperSettings settings, CancellationToken cancellationToken = default)
    {
        var config = await _context.ScraperConfigurations.FindAsync(scraperId, cancellationToken)
            ?? throw new KeyNotFoundException($"Scraper configuration with ID {scraperId} not found");

        // Update strongly-typed properties from ScraperSettings
        if (config.Config != null)
        {
            config.Config.PageTimeout = settings.RequestTimeoutSeconds * 1000; // Convert to milliseconds

            if (config.Config.ExtractionStrategy != null)
            {
                // Update what we can from ScraperSettings
                config.Config.ExtractionStrategy.Temperature = 0.3; // Use default from config
            }
        }

        if (config.BrowserConfig != null)
        {
            config.BrowserConfig.UserAgent = settings.UserAgent;
        }

        // Do not modify IsActive here — toggling active state should be done via
        // a dedicated enable/disable endpoint, not as a side effect of settings update.
        config.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<ScraperConfiguration>> GetDefaultConfigurationsAsync()
    {
        // Get LLM configuration from database provider. The Python router
        // owns server URL selection now — any BaseUrl we embed here is
        // overridden downstream, so we leave it empty and let Python
        // resolve it from its own worker registry.
        var llmModel = (await _configProvider.GetLlmConfigurationAsync()).ModelName;
        var llmTemperature = _configuration.GetValue("LLMSettings:Temperature", 0.3);

        // Get default scraper configuration from appsettings
        var extractionInstruction = _configuration["DefaultScraperConfig:ExtractionInstruction"] ??
            "Extract sailboat listing information including all available details.";
        var userAgent = _configuration["DefaultScraperConfig:UserAgent"] ??
            "SailNexus/1.0";
        var pageTimeout = _configuration.GetValue("DefaultScraperConfig:PageTimeout", 45000);
        var maxPages = _configuration.GetValue("DefaultScraperConfig:MaxPages", 50);
        var maxDepth = _configuration.GetValue("DefaultScraperConfig:MaxDepth", 3);
        var maxListings = _configuration.GetValue("DefaultScraperConfig:MaxListingsToProcess", 200);
        var scoreThreshold = _configuration.GetValue("DefaultScraperConfig:ScoreThreshold", 0.3);
        var relevanceThreshold = _configuration.GetValue("DefaultScraperConfig:RelevanceThreshold", 0.4);
        var minPrice = _configuration.GetValue<double>("DefaultScraperConfig:MinPrice", 1000);
        var maxPrice = _configuration.GetValue<double>("DefaultScraperConfig:MaxPrice", 10000000);
        var simulateUser = _configuration.GetValue("DefaultScraperConfig:SimulateUser", true);
        var magic = _configuration.GetValue("DefaultScraperConfig:Magic", true);
        var headless = _configuration.GetValue("DefaultScraperConfig:Headless", true);

        return new List<ScraperConfiguration>
        {
            new ScraperConfiguration
            {
                Name = "YachtWorld Scraper",
                TargetUrl = "https://www.yachtworld.com/boats-for-sale/type-sail/",
                IsActive = true,
                Status = ScraperStatus.Idle,
                Config = new CrawlerRunConfig
                {
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = "local",
                        Model = llmModel,
                        BaseUrl = string.Empty,
                        Instruction = extractionInstruction,
                        Temperature = llmTemperature,
                        Schema = new BoatListingSchema()
                    }
                },
                BrowserConfig = new BrowserConfig
                {
                    Headless = headless,
                    JavaScriptEnabled = true,
                    UserAgent = userAgent
                },
                ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        ["title"] = "h1.heading__title, h1[data-testid='listing-title'], .listing-title, .boat-name-title, h1",
                        ["price"] = ".price__display, span[data-testid='listing-price'], .price-display, .price, .listing-price, .boat-price",
                        ["images"] = "img[data-testid='listing-photo'], .carousel img, .gallery img, .listing-image img, .boat-image img, picture img",
                        ["make"] = ".make-model .make, .boat-make, span.make, [data-field='make']",
                        ["model"] = ".make-model .model, .boat-model, span.model, [data-field='model']",
                        ["year"] = ".boat-year, .year, span.year, [data-field='year']",
                        ["length"] = ".boat-length, .specs-length, .loa, [data-field='length'], .length-overall",
                        ["location"] = ".boat-location, .location, .listing-location, [data-field='location']",
                        ["description"] = ".boat-description, .description, .listing-description, .overview-text",
                        ["specs"] = ".specifications, .boat-specs, .specs-table, .detail-specs"
                    },
                    UrlFields = new List<string> { "detail_url", "url", "link", "href" }
                },
                DiscoveryConfig = new DiscoveryConfig
                {
                    MaxPages = maxPages,
                    MaxDepth = maxDepth,
                    MaxListingsToProcess = maxListings,
                    ScoreThreshold = scoreThreshold,
                    RelevanceThreshold = relevanceThreshold,
                    Strategy = "best_first",
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    BypassCache = true,
                    ValidationConfig = new ValidationConfig
                    {
                        RequiredFields = new List<string> { "title", "price", "make", "model" },
                        MinPrice = minPrice,
                        MaxPrice = maxPrice,
                        MinQualityScore = 2
                    }
                },
                DomainConfig = new DomainConfig
                {
                    Name = "YachtWorld",
                    TargetDataTypes = new List<string> { "boat_listings" },
                    TargetDomains = new List<string> { "yachtworld.com" },
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*" },
                    Keywords = new List<string> { "sailboat", "yacht", "boat" }
                },
                BoatSpecsSchema = new BoatListingSchema(),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new ScraperConfiguration
            {
                Name = "Boats.com Scraper",
                TargetUrl = "https://www.boats.com/boats-for-sale/sailboat/",
                IsActive = true,
                Status = ScraperStatus.Idle,
                Config = new CrawlerRunConfig
                {
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = "local",
                        Model = llmModel,
                        BaseUrl = string.Empty,
                        Instruction = extractionInstruction,
                        Temperature = llmTemperature,
                        Schema = new BoatListingSchema()
                    }
                },
                BrowserConfig = new BrowserConfig
                {
                    Headless = headless,
                    JavaScriptEnabled = true,
                    UserAgent = userAgent
                },
                ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        ["title"] = ".boat-title, .listing-title, h1",
                        ["price"] = ".price, .boat-price, .listing-price",
                        ["images"] = ".boat-image img, .listing-image img"
                    },
                    UrlFields = new List<string> { "detail_url", "url", "link" }
                },
                DiscoveryConfig = new DiscoveryConfig
                {
                    MaxPages = maxPages,
                    MaxDepth = maxDepth,
                    MaxListingsToProcess = maxListings,
                    ScoreThreshold = scoreThreshold,
                    RelevanceThreshold = relevanceThreshold,
                    Strategy = "best_first",
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    BypassCache = true,
                    ValidationConfig = new ValidationConfig
                    {
                        RequiredFields = new List<string> { "title", "price", "make", "model" },
                        MinPrice = minPrice,
                        MaxPrice = maxPrice,
                        MinQualityScore = 2
                    }
                },
                DomainConfig = new DomainConfig
                {
                    Name = "Boats.com",
                    TargetDataTypes = new List<string> { "boat_listings" },
                    TargetDomains = new List<string> { "boats.com" },
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*" },
                    Keywords = new List<string> { "sailboat", "yacht", "boat" }
                },
                BoatSpecsSchema = new BoatListingSchema(),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new ScraperConfiguration
            {
                Name = "BoatListings.com Scraper",
                TargetUrl = "https://www.boatlistings.com/",
                IsActive = true,
                Status = ScraperStatus.Idle,
                Config = new CrawlerRunConfig
                {
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = "local",
                        Model = llmModel,
                        BaseUrl = string.Empty,
                        Instruction = extractionInstruction,
                        Temperature = llmTemperature,
                        Schema = new BoatListingSchema()
                    }
                },
                BrowserConfig = new BrowserConfig
                {
                    Headless = headless,
                    JavaScriptEnabled = true,
                    UserAgent = userAgent
                },
                ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        ["title"] = ".listing-title, .boat-title, h1",
                        ["price"] = ".price, .boat-price, .listing-price",
                        ["images"] = ".boat-image img, .listing-image img"
                    },
                    UrlFields = new List<string> { "detail_url", "url", "link" }
                },
                DiscoveryConfig = new DiscoveryConfig
                {
                    MaxPages = maxPages / 2,  // Slightly reduced for smaller sites
                    MaxDepth = maxDepth,
                    MaxListingsToProcess = maxListings / 2,
                    ScoreThreshold = scoreThreshold,
                    RelevanceThreshold = relevanceThreshold,
                    Strategy = "best_first",
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    BypassCache = true,
                    ValidationConfig = new ValidationConfig
                    {
                        RequiredFields = new List<string> { "title", "price", "make", "model" },
                        MinPrice = minPrice,
                        MaxPrice = maxPrice,
                        MinQualityScore = 2
                    }
                },
                DomainConfig = new DomainConfig
                {
                    Name = "BoatListings.com",
                    TargetDataTypes = new List<string> { "boat_listings" },
                    TargetDomains = new List<string> { "boatlistings.com" },
                    UrlPatterns = new List<string> { "*/boats/*", "*/listing/*" },
                    Keywords = new List<string> { "sailboat", "yacht", "boat" }
                },
                BoatSpecsSchema = new BoatListingSchema(),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new ScraperConfiguration
            {
                Name = "BoatTrader.com Scraper",
                TargetUrl = "https://www.boattrader.com/boats-for-sale/type-sail/",
                IsActive = true,
                Status = ScraperStatus.Idle,
                Config = new CrawlerRunConfig
                {
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = "local",
                        Model = llmModel,
                        BaseUrl = string.Empty,
                        Instruction = extractionInstruction,
                        Temperature = llmTemperature,
                        Schema = new BoatListingSchema()
                    }
                },
                BrowserConfig = new BrowserConfig
                {
                    Headless = headless,
                    JavaScriptEnabled = true,
                    UserAgent = userAgent
                },
                ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        ["title"] = ".boat-title, .listing-title, h1",
                        ["price"] = ".price, .boat-price, .listing-price",
                        ["images"] = ".boat-image img, .listing-image img"
                    },
                    UrlFields = new List<string> { "detail_url", "url", "link" }
                },
                DiscoveryConfig = new DiscoveryConfig
                {
                    MaxPages = maxPages,
                    MaxDepth = maxDepth,
                    MaxListingsToProcess = maxListings,
                    ScoreThreshold = scoreThreshold,
                    RelevanceThreshold = relevanceThreshold,
                    Strategy = "best_first",
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    BypassCache = true,
                    ValidationConfig = new ValidationConfig
                    {
                        RequiredFields = new List<string> { "title", "price", "make", "model" },
                        MinPrice = minPrice,
                        MaxPrice = maxPrice,
                        MinQualityScore = 2
                    }
                },
                DomainConfig = new DomainConfig
                {
                    Name = "BoatTrader.com",
                    TargetDataTypes = new List<string> { "boat_listings" },
                    TargetDomains = new List<string> { "boattrader.com" },
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*" },
                    Keywords = new List<string> { "sailboat", "yacht", "boat" }
                },
                BoatSpecsSchema = new BoatListingSchema(),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new ScraperConfiguration
            {
                Name = "ApolloDuck.com Scraper",
                TargetUrl = "https://www.apolloduck.com/boats-for-sale/sailing-boats",
                IsActive = true,
                Status = ScraperStatus.Idle,
                Config = new CrawlerRunConfig
                {
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = "local",
                        Model = llmModel,
                        BaseUrl = string.Empty,
                        Instruction = extractionInstruction,
                        Temperature = llmTemperature,
                        Schema = new BoatListingSchema()
                    }
                },
                BrowserConfig = new BrowserConfig
                {
                    Headless = headless,
                    JavaScriptEnabled = true,
                    UserAgent = userAgent
                },
                ExtractionConfig = new ExtractionConfig
                {
                    CssSelectors = new Dictionary<string, string>
                    {
                        ["title"] = ".listing-title, .boat-title, h1",
                        ["price"] = ".price, .boat-price, .listing-price",
                        ["images"] = ".boat-image img, .listing-image img"
                    },
                    UrlFields = new List<string> { "detail_url", "url", "link" }
                },
                DiscoveryConfig = new DiscoveryConfig
                {
                    MaxPages = maxPages / 3,  // Reduced for smaller sites
                    MaxDepth = maxDepth,
                    MaxListingsToProcess = maxListings / 3,
                    ScoreThreshold = scoreThreshold,
                    RelevanceThreshold = relevanceThreshold,
                    Strategy = "best_first",
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = magic,
                    BypassCache = true,
                    ValidationConfig = new ValidationConfig
                    {
                        RequiredFields = new List<string> { "title", "price", "make", "model" },
                        MinPrice = minPrice,
                        MaxPrice = maxPrice,
                        MinQualityScore = 2
                    }
                },
                DomainConfig = new DomainConfig
                {
                    Name = "ApolloDuck.com",
                    TargetDataTypes = new List<string> { "boat_listings" },
                    TargetDomains = new List<string> { "apolloduck.com" },
                    UrlPatterns = new List<string> { "*/boats-for-sale/*", "*/boat/*" },
                    Keywords = new List<string> { "sailboat", "yacht", "boat" }
                },
                BoatSpecsSchema = new BoatListingSchema(),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }
        };
    }
}
