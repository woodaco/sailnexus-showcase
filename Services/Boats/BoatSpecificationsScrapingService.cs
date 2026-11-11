using SailNexus.DTOs.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Configuration;
using SailNexus.Services.Extraction;
using SailNexus.Services.Scrapers;

namespace SailNexus.Services.Boats;

/// <summary>
/// Implementation of <see cref="IBoatSpecificationsScrapingService"/>.
/// Behaviour is byte-for-byte the same as the former
/// BoatDataScrapingService.Specifications partial methods this class
/// replaces. Depends on the narrow URL-discovery service rather than the
/// god-interface for fallback URL search.
/// </summary>
public class BoatSpecificationsScrapingService : IBoatSpecificationsScrapingService
{
    private readonly IConfiguration _configuration;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IPythonScraperBoatScrapingService _pythonScraperService;
    private readonly IScraperConfigurationRepository _scraperConfigRepository;
    private readonly IBoatUrlDiscoveryService _urlDiscoveryService;
    private readonly ISchemaGenerationService _schemaGenerationService;
    private readonly ILogger<BoatSpecificationsScrapingService> _logger;

    public BoatSpecificationsScrapingService(
        IConfiguration configuration,
        IDatabaseConfigurationProvider configProvider,
        IPythonScraperBoatScrapingService pythonScraperService,
        IScraperConfigurationRepository scraperConfigRepository,
        IBoatUrlDiscoveryService urlDiscoveryService,
        ISchemaGenerationService schemaGenerationService,
        ILogger<BoatSpecificationsScrapingService> logger)
    {
        _configuration = configuration;
        _configProvider = configProvider;
        _pythonScraperService = pythonScraperService;
        _scraperConfigRepository = scraperConfigRepository;
        _urlDiscoveryService = urlDiscoveryService;
        _schemaGenerationService = schemaGenerationService;
        _logger = logger;
    }

    public async Task<bool> ScrapeBoatSpecificationsAsync(
        string make,
        string model,
        int runId,
        string? sourceUrl = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Scraping boat specifications for {Make} {Model}", make, model);

        try
        {
            // If no source URL provided, try to find one
            if (string.IsNullOrEmpty(sourceUrl))
            {
                var urls = await _urlDiscoveryService.FindSpecificationUrlsAsync(make, model, cancellationToken);
                sourceUrl = urls.FirstOrDefault();

                if (string.IsNullOrEmpty(sourceUrl))
                {
                    _logger.LogWarning("No specification URL found for {Make} {Model}", make, model);
                    return false;
                }
            }

            return await InitiateScrapingAsync(sourceUrl, runId, "boat_specifications", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scraping specifications for {Make} {Model}", make, model);
            return false;
        }
    }

    public async Task<bool> ScrapeFromUrlAsync(
        string url,
        int runId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Initiating boat specifications scraping from specific URL: {Url}", url);
        return await InitiateScrapingAsync(url, runId, "boat_specifications", cancellationToken);
    }

    public async Task<bool> ScrapeFromUrlAsync(
        string url,
        int runId,
        string dataType,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Initiating {DataType} scraping from specific URL: {Url}", dataType, url);
        return await InitiateScrapingAsync(url, runId, dataType, cancellationToken);
    }

    private async Task<bool> InitiateScrapingAsync(
        string url,
        int runId,
        string dataType,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Initiating {DataType} scraping from URL: {Url}", dataType, url);

        try
        {
            // Get configuration values. BaseUrl is resolved by the Python
            // router per-request — we pass an empty string here.
            var llmBaseUrl = string.Empty;
            var llmModel = (await _configProvider.GetLlmConfigurationAsync()).ModelName;
            var pageTimeout = _configuration.GetValue<int>("ScrapingSettings:RequestTimeout", 45000);
            var userAgent = _configuration["ScrapingSettings:UserAgent"] ?? "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

            // Determine scraper ID based on data type and URL
            var scraperId = dataType switch
            {
                "boat_discovery" or "boat_specifications" => await BoatScraperIdResolver.GetScraperIdAsync(_scraperConfigRepository, _logger, "SailboatData"),
                "boat_listing" => await BoatScraperIdResolver.GetScraperIdByDomainAsync(_scraperConfigRepository, _logger, url),
                _ => await BoatScraperIdResolver.GetScraperIdAsync(_scraperConfigRepository, _logger, "SailboatData")
            };

            // Create properly structured request using strongly-typed DTOs
            var scrapingRequest = new ScrapingRequestDto
            {
                Url = url,
                RunId = runId,
                ScraperId = scraperId,
                DataType = dataType,
                UseIntelligentDiscovery = dataType == "boat_discovery", // Enable for discovery tasks
                DiscoveryConfig = dataType == "boat_discovery" ? new DiscoveryConfigDto
                {
                    UrlPatterns = new[] { "/view/", "/boat/", "/sailboat/", "/model/", "/specifications/", "/specs/", "/details/" },
                    ExcludePatterns = new[] { "/search/", "/login", "/contact", "/about", "/privacy", "/forum/", "/blog/" },
                    Keywords = new[] { "sailboat", "boat", "model", "specifications" },
                    ContentQuery = "sailboat boat models specifications",
                    MaxDepth = 2,
                    MaxPages = 50,
                    ScoreThreshold = 0.4
                } : null,
                Config = new CrawlerRunConfigDto
                {
                    WaitUntil = "networkidle",
                    PageTimeout = pageTimeout,
                    SimulateUser = true,
                    Magic = true,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExcludedTags = new[] { "nav", "footer", "aside", "script", "style" },
                    ExtractionStrategy = new ExtractionStrategyDto
                    {
                        Provider = "local",
                        Model = llmModel,
                        BaseUrl = llmBaseUrl,
                        Temperature = _configuration.GetValue<double>("LLMSettings:Temperature", 0.3),
                        Instruction = GetInstructionForDataType(dataType),
                        Schema = GetSchemaForDataType(dataType)
                    }
                },
                BrowserConfig = new BrowserConfigDto
                {
                    Headless = true,
                    JavaScriptEnabled = true,
                    UserAgent = userAgent
                }
            };

            // Use the strongly-typed PythonScraperService for specifications scraping
            _logger.LogDebug("Sending boat specifications scraping request via PythonScraperService");

            bool success = dataType switch
            {
                "boat_specifications" => await _pythonScraperService.ScrapeBoatSpecificationsAsync(scrapingRequest),
                "boat_discovery" => await _pythonScraperService.ScrapeBoatDiscoveryAsync(scrapingRequest),
                "boat_listing" => await _pythonScraperService.ScrapeBoatListingsAsync(scrapingRequest),
                _ => await _pythonScraperService.ScrapeBoatSpecificationsAsync(scrapingRequest) // Default to specifications
            };

            if (success)
            {
                _logger.LogInformation("Successfully initiated {DataType} scraping for URL: {Url} with RunId: {RunId}", dataType, url, runId);
                // The Python service will process asynchronously and send results via callback
                return true;
            }
            else
            {
                _logger.LogError("Failed to initiate {DataType} scraping for URL: {Url}", dataType, url);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initiating boat specifications scraping from {Url}", url);
            return false;
        }
    }

    private string GetInstructionForDataType(string dataType)
    {
        return dataType switch
        {
            "boat_discovery" => @"Extract boat model information from this sailboat listing page. Look for:

1. Boat manufacturer/brand names
2. Boat model names
3. Links to detailed specification pages
4. Boat categories (sailboat, motor yacht, catamaran, etc.)
5. Basic specifications like length, year if visible
6. Whether models are discontinued
7. Any thumbnail images
8. Brief descriptions

Return all distinct boat models found on this page in the specified JSON schema format.",

            "boat_specifications" => @"Extract comprehensive boat specifications from this sailboatdata.com page. Focus on:

IDENTIFICATION:
- Exact make and model name
- Year introduced and discontinued
- Total units built

DIMENSIONS (convert all to feet):
- Length Overall (LOA)
- Length at Waterline (LWL)
- Beam width
- Draft depth
- Displacement (convert to pounds)
- Ballast weight (convert to pounds)

HULL & CONSTRUCTION:
- Hull configuration and type
- Construction materials
- Ballast material (Iron, Lead, etc.)

RIGGING & SAILS:
- Rigging type (Fractional Sloop, etc.)
- Reported sail area in square feet

PERFORMANCE RATIOS:
- Sail Area/Displacement ratio
- Ballast/Displacement ratio
- Displacement/Length ratio
- Comfort ratio
- Capsize screening value
- Hull speed in knots
- Pounds per inch immersion

DESIGN INFO:
- Designer name
- Builder information and history
- Production notes

Return data as a single JSON object matching the boat specifications schema.",

            _ => "Extract boat-related data from this page in the specified schema format."
        };
    }

    private object GetSchemaForDataType(string dataType)
    {
        return dataType switch
        {
            "boat_specifications" => _schemaGenerationService.GenerateBoatSpecsSchema(),
            _ => _schemaGenerationService.GenerateBoatSpecsSchema()
        };
    }
}
