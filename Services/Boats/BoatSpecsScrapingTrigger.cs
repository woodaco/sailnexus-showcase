using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Configuration;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Configuration;
using SailNexus.Services.Extraction;
using SailNexus.Services.Scrapers;

namespace SailNexus.Services.Boats;

/// <summary>
/// Concrete impl of <see cref="IBoatSpecsScrapingTrigger"/>. Wraps the existing
/// PythonScraperService boat-specs scraping endpoint.
/// </summary>
public sealed class BoatSpecsScrapingTrigger : IBoatSpecsScrapingTrigger
{
    private readonly IPythonScraperBoatScrapingService _pythonScraperService;
    private readonly ISchemaGenerationService _schemaGenerationService;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IBoatRepository _boatRepository;
    private readonly IScraperConfigurationRepository _scraperConfigRepository;
    private readonly ILogger<BoatSpecsScrapingTrigger> _logger;
    private LlmConfiguration? _cachedLlmConfig;

    public BoatSpecsScrapingTrigger(
        IPythonScraperBoatScrapingService pythonScraperService,
        ISchemaGenerationService schemaGenerationService,
        IDatabaseConfigurationProvider configProvider,
        IServiceScopeFactory serviceScopeFactory,
        IBoatRepository boatRepository,
        IScraperConfigurationRepository scraperConfigRepository,
        ILogger<BoatSpecsScrapingTrigger> logger)
    {
        _pythonScraperService = pythonScraperService;
        _schemaGenerationService = schemaGenerationService;
        _configProvider = configProvider;
        _serviceScopeFactory = serviceScopeFactory;
        _boatRepository = boatRepository;
        _scraperConfigRepository = scraperConfigRepository;
        _logger = logger;
    }

    public async Task<ScrapingTriggerResponse> TriggerBoatSpecsScrapingAsync(Boat boat, BoatSpecsScrapingRequest request)
    {
        _logger.LogInformation("Triggering boat specifications scraping for {Make} {Model}", boat.Make, boat.Model);

        try
        {
            var llmConfig = await GetLlmConfigAsync();
            var scraperId = await BoatScraperIdResolver.GetScraperIdAsync(_scraperConfigRepository, _logger, "SailboatData");
            var baseUrl = await BoatSpecsRequestBuilder.GetLLMBaseUrlAsync(_serviceScopeFactory, _logger);

            var scrapingRequest = new ScrapingRequestDto
            {
                Url = request.TargetUrls?.FirstOrDefault() ?? BoatSpecsRequestBuilder.BuildSpecificationUrl(boat.Make, boat.Model, "sailboatdata.com"),
                RunId = BoatSpecsRequestBuilder.GenerateRunId(),
                ScraperId = scraperId,
                DataType = "boat_specifications",
                Config = new CrawlerRunConfigDto
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 60000,
                    SimulateUser = true,
                    Magic = true,
                    Screenshot = false,
                    ExcludeExternalLinks = true,
                    ExtractionStrategy = BoatSpecsRequestBuilder.BuildExtractionStrategy(llmConfig, baseUrl, _schemaGenerationService)
                },
                BrowserConfig = new BrowserConfigDto
                {
                    Headless = true,
                    JavaScriptEnabled = true,
                    UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36"
                },
                UseIntelligentDiscovery = request.UseIntelligentDiscovery
            };

            var success = await _pythonScraperService.ScrapeBoatSpecificationsAsync(scrapingRequest);

            return new ScrapingTriggerResponse
            {
                Success = success,
                Message = success ? "Boat specifications scraping initiated successfully" : "Failed to initiate scraping",
                JobId = scrapingRequest.RunId,
                SourceUrl = scrapingRequest.Url
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering boat specifications scraping for {Make} {Model}", boat.Make, boat.Model);
            return new ScrapingTriggerResponse
            {
                Success = false,
                Message = $"Error: {ex.Message}",
                JobId = 0
            };
        }
    }

    public async Task<BulkScrapingResponse> BulkTriggerBoatSpecsScrapingAsync(BulkBoatSpecsScrapingRequest request)
    {
        _logger.LogInformation("Triggering bulk boat specifications scraping for {Count} boats",
            request.BoatIds?.Count ?? 0);

        var response = new BulkScrapingResponse
        {
            Success = true,
            Message = "Bulk scraping initiated",
            TriggeredJobs = 0,
            ProcessedBoatIds = new List<int>(),
            Errors = new List<string>()
        };

        try
        {
            if (request.BoatIds == null || !request.BoatIds.Any())
            {
                response.Success = false;
                response.Message = "No boat IDs provided";
                return response;
            }

            // Process sequentially — _boatRepository shares a scoped DbContext
            // that is not thread-safe for concurrent access
            foreach (var boatId in request.BoatIds.Take(request.MaxBoats))
            {
                await ProcessBoatScrapingAsync(boatId, request, response);
            }

            response.Success = response.Errors.Count == 0;
            response.Message = response.Success
                ? $"Successfully initiated scraping for {response.TriggeredJobs} boats"
                : $"Initiated scraping for {response.TriggeredJobs} boats with {response.Errors.Count} errors";

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in bulk boat specifications scraping");
            response.Success = false;
            response.Message = $"Bulk scraping failed: {ex.Message}";
            response.Errors.Add(ex.Message);
            return response;
        }
    }

    private async Task ProcessBoatScrapingAsync(int boatId, BulkBoatSpecsScrapingRequest request, BulkScrapingResponse response)
    {
        try
        {
            var boat = await _boatRepository.GetByIdAsync(boatId);
            if (boat == null)
            {
                response.Errors.Add($"Boat {boatId} not found in database");
                return;
            }

            var scrapingRequest = new BoatSpecsScrapingRequest
            {
                UseIntelligentDiscovery = request.UseIntelligentDiscovery
            };

            var result = await TriggerBoatSpecsScrapingAsync(boat, scrapingRequest);

            if (result.Success)
            {
                response.TriggeredJobs++;
                response.ProcessedBoatIds.Add(boatId);
            }
            else
            {
                response.Errors.Add($"Failed to trigger scraping for boat {boatId}: {result.Message}");
            }
        }
        catch (Exception ex)
        {
            response.Errors.Add($"Error processing boat {boatId}: {ex.Message}");
        }
    }

    private async Task<LlmConfiguration> GetLlmConfigAsync()
    {
        if (_cachedLlmConfig == null)
        {
            _cachedLlmConfig = await _configProvider.GetLlmConfigurationAsync();
            _logger.LogDebug("Loaded LLM configuration from database: Model={Model}", _cachedLlmConfig.ModelName);
        }
        return _cachedLlmConfig;
    }
}
