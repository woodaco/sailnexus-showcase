using SailNexus.DTOs.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Configuration;
using SailNexus.Services.Extraction;
using SailNexus.Services.Scrapers;

namespace SailNexus.Services.Boats;

/// <summary>
/// Implementation of <see cref="IBoatIntelligentScrapingService"/>.
/// Behaviour is byte-for-byte the same as the former
/// BoatDataScrapingService.IntelligentScraping partial methods this class
/// replaces. Depends on the narrow URL-discovery service for the
/// ScrapeBoatModelAsync fallback path rather than the god-interface.
/// </summary>
public class BoatIntelligentScrapingService : IBoatIntelligentScrapingService
{
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ISchemaGenerationService _schemaGenerationService;
    private readonly IPythonScraperBoatScrapingService _pythonScraperService;
    private readonly IScraperConfigurationRepository _scraperConfigRepository;
    private readonly IBoatUrlDiscoveryService _urlDiscoveryService;
    private readonly ILogger<BoatIntelligentScrapingService> _logger;

    public BoatIntelligentScrapingService(
        IDatabaseConfigurationProvider configProvider,
        ISchemaGenerationService schemaGenerationService,
        IPythonScraperBoatScrapingService pythonScraperService,
        IScraperConfigurationRepository scraperConfigRepository,
        IBoatUrlDiscoveryService urlDiscoveryService,
        ILogger<BoatIntelligentScrapingService> logger)
    {
        _configProvider = configProvider;
        _schemaGenerationService = schemaGenerationService;
        _pythonScraperService = pythonScraperService;
        _scraperConfigRepository = scraperConfigRepository;
        _urlDiscoveryService = urlDiscoveryService;
        _logger = logger;
    }

    public async Task<bool> ScrapeIntelligentAsync(string url, int runId, string expectedDataType = "intelligent_dual", CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting intelligent scraping for URL: {Url}, RunId: {RunId}, DataType: {DataType}", url, runId, expectedDataType);

        try
        {
            // Determine scraper ID based on data type and URL
            var scraperId = expectedDataType?.Contains("listing") == true
                ? await BoatScraperIdResolver.GetScraperIdByDomainAsync(_scraperConfigRepository, _logger, url)
                : await BoatScraperIdResolver.GetScraperIdAsync(_scraperConfigRepository, _logger, "SailboatData");

            var scrapingRequest = new ScrapingRequestDto
            {
                Url = url,
                RunId = runId,
                ScraperId = scraperId,
                DataType = expectedDataType,
                Config = new CrawlerRunConfigDto
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 60000,
                    SimulateUser = true,
                    Magic = true,
                    ExtractionStrategy = new ExtractionStrategyDto
                    {
                        Provider = GetLLMProvider(),
                        Model = await GetLLMModelAsync(),
                        BaseUrl = await GetLLMBaseUrlAsync(),
                        Temperature = 0.3,
                        Instruction = GetExtractionInstruction(expectedDataType),
                        Schema = expectedDataType?.Contains("listing") == true
                            ? _schemaGenerationService.GenerateBoatListingSchema()
                            : _schemaGenerationService.GenerateBoatSpecsSchema()
                    }
                },
                UseIntelligentDiscovery = true
            };

            return await _pythonScraperService.ScrapeBoatSpecificationsAsync(scrapingRequest);
        }
        catch (InvalidOperationException)
        {
            // Re-throw configuration errors - these should not be silently swallowed
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in intelligent scraping for URL: {Url}", url);
            return false;
        }
    }

    public async Task<bool> ScrapeBoatModelAsync(string make, string model, int runId, string? sourceUrl = null, int? enrichmentJobId = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting boat model enrichment for {Make} {Model} - prioritizing sailboatdata.com (RunId: {RunId}, JobId: {JobId})",
            make, model, runId, enrichmentJobId);

        try
        {
            // Enrichment now flows through BoatEnrichmentPipeline (Redis transport).
            // This fallback remains for generic URL scraping when a caller supplies a sourceUrl
            // or needs a direct spec fetch outside the enrichment pipeline.
            var url = sourceUrl ?? await FindBestSpecificationUrl(make, model);
            if (string.IsNullOrEmpty(url))
            {
                _logger.LogWarning("No specification URL found for {Make} {Model} - both enrichment and URL discovery failed", make, model);
                return false;
            }

            _logger.LogInformation("Falling back to generic scraping from URL: {Url}", url);

            // Get SailboatData scraper ID for boat model specifications
            var scraperId = await BoatScraperIdResolver.GetScraperIdAsync(_scraperConfigRepository, _logger, "SailboatData");

            var scrapingRequest = new ScrapingRequestDto
            {
                Url = url,
                RunId = runId,
                ScraperId = scraperId,
                DataType = "boat_model",
                Make = make,
                Model = model,
                EnrichmentJobId = enrichmentJobId,
                Config = new CrawlerRunConfigDto
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 60000,
                    SimulateUser = true,
                    Magic = true,
                    ExtractionStrategy = new ExtractionStrategyDto
                    {
                        Provider = GetLLMProvider(),
                        Model = await GetLLMModelAsync(),
                        BaseUrl = await GetLLMBaseUrlAsync(),
                        Temperature = 0.3,
                        Instruction = GetBoatModelExtractionInstruction(),
                        Schema = _schemaGenerationService.GenerateBoatSpecsSchema()
                    }
                }
            };

            return await _pythonScraperService.ScrapeBoatSpecificationsAsync(scrapingRequest);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in boat model enrichment for {Make} {Model}", make, model);
            return false;
        }
    }

    public async Task<bool> ScrapeBoatListingsAsync(string url, int runId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting boat listings scraping for URL: {Url}, RunId: {RunId}", url, runId);

        try
        {
            // Get scraper ID based on URL domain
            var scraperId = await BoatScraperIdResolver.GetScraperIdByDomainAsync(_scraperConfigRepository, _logger, url);

            var scrapingRequest = new ScrapingRequestDto
            {
                Url = url,
                RunId = runId,
                ScraperId = scraperId,
                DataType = "boat_listings",
                Config = new CrawlerRunConfigDto
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 90000, // Longer timeout for marketplace pages
                    SimulateUser = true,
                    Magic = true,
                    ExtractionStrategy = new ExtractionStrategyDto
                    {
                        Provider = GetLLMProvider(),
                        Model = await GetLLMModelAsync(),
                        BaseUrl = await GetLLMBaseUrlAsync(),
                        Temperature = 0.3,
                        Instruction = GetBoatListingsExtractionInstruction(),
                        Schema = _schemaGenerationService.GenerateBoatListingSchema()
                    }
                }
            };

            return await _pythonScraperService.ScrapeBoatListingsAsync(scrapingRequest);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scraping boat listings from URL: {Url}", url);
            return false;
        }
    }

    public async Task<bool> ScrapeBoatAsync(
        string make,
        string model,
        string? url,
        int runId,
        int? enrichmentJobId = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("ScrapeBoatAsync called for {Make} {Model}, URL: {Url}, RunId: {RunId}, JobId: {JobId}",
            make, model, url ?? "none", runId, enrichmentJobId);

        return await ScrapeBoatModelAsync(make, model, runId, url, enrichmentJobId, cancellationToken);
    }

    private async Task<string?> FindBestSpecificationUrl(string make, string model)
    {
        var urls = await _urlDiscoveryService.FindSpecificationUrlsAsync(make, model);
        return urls.FirstOrDefault();
    }

    private static string GetExtractionInstruction(string dataType)
    {
        return dataType switch
        {
            "boat_model" => GetBoatModelExtractionInstruction(),
            "boat_listing" => GetBoatListingsExtractionInstruction(),
            _ => @"Analyze this webpage and intelligently extract boat data.
                   Determine if this page contains:
                   1. Boat model specifications (technical details, dimensions, performance data)
                   2. Boat listings for sale (individual boats with prices, locations, brokers)
                   3. Both types of data

                   Extract all relevant information according to the appropriate schema."
        };
    }

    private static string GetBoatModelExtractionInstruction()
    {
        return @"Extract detailed boat model specifications from this webpage. Focus on:
                - Basic model information (make, model, year introduced/discontinued)
                - Dimensions (length overall, waterline length, beam, draft)
                - Weight and ballast (displacement, ballast weight and type)
                - Hull details (material, construction, keel type)
                - Sail configuration (rig type, sail areas)
                - Design information (designer, builder, production details)
                - Performance data (comfort ratio, capsize screening, hull speed)
                - Accommodations (berths, heads, galley details)
                - Engine and systems (engine type, fuel/water capacities)";
    }

    private static string GetBoatListingsExtractionInstruction()
    {
        return @"Extract boat listings for sale from this webpage. For each listing extract:
                - Basic information (title, make, model, year)
                - Pricing (asking price, currency, price history if available)
                - Location (city, state, country, marina)
                - Condition and description
                - Broker/seller information
                - Contact details
                - Images and links
                - Key specifications if mentioned (length, engine, etc.)";
    }

    private static string GetLLMProvider()
    {
        return "local"; // Always local for now
    }

    private async Task<string> GetLLMModelAsync()
    {
        return (await _configProvider.GetLlmConfigurationAsync()).ModelName;
    }

    private static Task<string> GetLLMBaseUrlAsync()
    {
        // Python router resolves the LLM URL per-request from its worker
        // registry. Callers pass the empty string through as a signal that
        // no BaseUrl override should be applied downstream.
        return Task.FromResult(string.Empty);
    }
}
