using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Configuration;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Configuration;
using SailNexus.Services.Extraction;
using SailNexus.Services.Scrapers;

namespace SailNexus.Services.Boats;

/// <summary>
/// Concrete impl of <see cref="IBoatSpecsSourceScraper"/>.
/// </summary>
public sealed class BoatSpecsSourceScraper : IBoatSpecsSourceScraper
{
    private readonly IPythonScraperBoatScrapingService _pythonScraperService;
    private readonly ISchemaGenerationService _schemaGenerationService;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IScraperConfigurationRepository _scraperConfigRepository;
    private readonly ILogger<BoatSpecsSourceScraper> _logger;
    private LlmConfiguration? _cachedLlmConfig;

    public BoatSpecsSourceScraper(
        IPythonScraperBoatScrapingService pythonScraperService,
        ISchemaGenerationService schemaGenerationService,
        IDatabaseConfigurationProvider configProvider,
        IServiceScopeFactory serviceScopeFactory,
        IScraperConfigurationRepository scraperConfigRepository,
        ILogger<BoatSpecsSourceScraper> logger)
    {
        _pythonScraperService = pythonScraperService;
        _schemaGenerationService = schemaGenerationService;
        _configProvider = configProvider;
        _serviceScopeFactory = serviceScopeFactory;
        _scraperConfigRepository = scraperConfigRepository;
        _logger = logger;
    }

    public async Task<BoatSpecsScrapingResult> ScrapeFromSailboatDataAsync(string make, string model)
    {
        _logger.LogInformation("Scraping boat specifications from sailboatdata.com for {Make} {Model}", make, model);
        var url = BoatSpecsRequestBuilder.BuildSpecificationUrl(make, model, "sailboatdata.com");
        return await ScrapeFromUrlAsync(url, "sailboatdata.com");
    }

    public async Task<BoatSpecsScrapingResult> ScrapeFromYachtSurveyAsync(string make, string model)
    {
        _logger.LogInformation("Scraping boat specifications from yachtsurvey.com for {Make} {Model}", make, model);
        var url = BoatSpecsRequestBuilder.BuildSpecificationUrl(make, model, "yachtsurvey.com");
        return await ScrapeFromUrlAsync(url, "yachtsurvey.com");
    }

    public async Task<BoatSpecsScrapingResult> ScrapeFromMultipleSourcesAsync(string make, string model, List<string>? sources = null)
    {
        _logger.LogInformation("Scraping boat specifications from multiple sources for {Make} {Model}", make, model);

        sources ??= BoatSpecsRequestBuilder.Sources.Keys.ToList();
        var results = new List<BoatSpecsScrapingResult>();

        foreach (var source in sources)
        {
            try
            {
                var result = source switch
                {
                    "sailboatdata.com" => await ScrapeFromSailboatDataAsync(make, model),
                    "yachtsurvey.com" => await ScrapeFromYachtSurveyAsync(make, model),
                    _ => await ScrapeFromGenericSourceAsync(make, model, source)
                };

                if (result.Success)
                {
                    results.Add(result);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to scrape from {Source} for {Make} {Model}", source, make, model);
            }
        }

        return MergeScrapingResults(results, make, model);
    }

    public async Task<BoatSpecsScrapingResult> IntelligentDiscoveryAsync(string make, string model, List<string>? additionalSearchTerms = null)
    {
        _logger.LogInformation("Starting intelligent discovery for {Make} {Model}", make, model);

        try
        {
            var llmConfig = await GetLlmConfigAsync();

            var searchTerms = new List<string> { make, model, "specifications", "sailboat" };
            if (additionalSearchTerms != null)
            {
                searchTerms.AddRange(additionalSearchTerms);
            }

            var scraperId = await BoatScraperIdResolver.GetScraperIdAsync(_scraperConfigRepository, _logger, "SailboatData");
            var baseUrl = await BoatSpecsRequestBuilder.GetLLMBaseUrlAsync(_serviceScopeFactory, _logger);

            var scrapingRequest = new ScrapingRequestDto
            {
                Url = "https://sailboatdata.com", // Starting point for discovery
                RunId = BoatSpecsRequestBuilder.GenerateRunId(),
                ScraperId = scraperId,
                DataType = "boat_specifications",
                Config = new CrawlerRunConfigDto
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 60000,
                    SimulateUser = true,
                    Magic = true,
                    ExtractionStrategy = BoatSpecsRequestBuilder.BuildExtractionStrategy(llmConfig, baseUrl, _schemaGenerationService)
                },
                UseIntelligentDiscovery = true,
                DiscoveryConfig = new DiscoveryConfigDto
                {
                    Keywords = searchTerms.ToArray(),
                    MaxDepth = 2,
                    MaxPages = 10,
                    ScoreThreshold = 0.5
                }
            };

            var success = await _pythonScraperService.ScrapeBoatSpecificationsAsync(scrapingRequest);

            return new BoatSpecsScrapingResult
            {
                Success = success,
                Message = success ? "Intelligent discovery initiated" : "Failed to start discovery",
                Source = "intelligent_discovery",
                SourceUrl = "multiple",
                ScrapedAt = DateTime.UtcNow,
                Metadata = new Dictionary<string, object>
                {
                    ["search_terms"] = searchTerms,
                    ["discovery_enabled"] = true
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in intelligent discovery for {Make} {Model}", make, model);
            return new BoatSpecsScrapingResult
            {
                Success = false,
                Message = $"Discovery error: {ex.Message}",
                Source = "intelligent_discovery",
                ScrapedAt = DateTime.UtcNow
            };
        }
    }

    private async Task<BoatSpecsScrapingResult> ScrapeFromUrlAsync(string url, string source)
    {
        try
        {
            var llmConfig = await GetLlmConfigAsync();
            var scraperId = await BoatScraperIdResolver.GetScraperIdAsync(_scraperConfigRepository, _logger, "SailboatData");
            var baseUrl = await BoatSpecsRequestBuilder.GetLLMBaseUrlAsync(_serviceScopeFactory, _logger);

            var scrapingRequest = new ScrapingRequestDto
            {
                Url = url,
                RunId = BoatSpecsRequestBuilder.GenerateRunId(),
                ScraperId = scraperId,
                DataType = "boat_specifications",
                Config = new CrawlerRunConfigDto
                {
                    WaitUntil = "networkidle",
                    PageTimeout = 60000,
                    SimulateUser = true,
                    Magic = true,
                    ExtractionStrategy = BoatSpecsRequestBuilder.BuildExtractionStrategy(llmConfig, baseUrl, _schemaGenerationService)
                }
            };

            var success = await _pythonScraperService.ScrapeBoatSpecificationsAsync(scrapingRequest);

            return new BoatSpecsScrapingResult
            {
                Success = success,
                Message = success ? "Scraping initiated successfully" : "Failed to initiate scraping",
                Source = source,
                SourceUrl = url,
                ScrapedAt = DateTime.UtcNow,
                Warnings = success ? new List<string>() : new List<string> { "Scraping failed" }
            };
        }
        catch (Exception ex)
        {
            return new BoatSpecsScrapingResult
            {
                Success = false,
                Message = ex.Message,
                Source = source,
                SourceUrl = url,
                ScrapedAt = DateTime.UtcNow,
                Warnings = new List<string> { ex.Message }
            };
        }
    }

    private async Task<BoatSpecsScrapingResult> ScrapeFromGenericSourceAsync(string make, string model, string source)
    {
        var url = $"https://{source}/search?q={make}+{model}+specifications";
        return await ScrapeFromUrlAsync(url, source);
    }

    private static BoatSpecsScrapingResult MergeScrapingResults(List<BoatSpecsScrapingResult> results, string make, string model)
    {
        if (!results.Any())
        {
            return new BoatSpecsScrapingResult
            {
                Success = false,
                Message = "No successful scraping results to merge",
                Source = "multiple_sources",
                ScrapedAt = DateTime.UtcNow
            };
        }

        var mergedResult = new BoatSpecsScrapingResult
        {
            Success = true,
            Message = $"Merged data from {results.Count} sources",
            Source = "multiple_sources",
            SourceUrl = string.Join(", ", results.Select(r => r.SourceUrl)),
            ScrapedAt = DateTime.UtcNow,
            Data = new BoatSpecsData { Make = make, Model = model },
            Warnings = new List<string>(),
            Metadata = new Dictionary<string, object>
            {
                ["source_count"] = results.Count,
                ["sources"] = results.Select(r => r.Source).ToList()
            }
        };

        // Merge data from all successful results — simplified merge, more
        // sophisticated conflict resolution lives in the validator layer.
        foreach (var result in results.Where(r => r.Success && r.Data != null))
        {
            MergeBoatSpecsData(mergedResult.Data!, result.Data!);
            mergedResult.Warnings.AddRange(result.Warnings);
        }

        return mergedResult;
    }

    private static void MergeBoatSpecsData(BoatSpecsData target, BoatSpecsData source)
    {
        // Merge non-null values, preferring more complete data.
        if (target.LengthOverall == null && source.LengthOverall.HasValue)
            target.LengthOverall = source.LengthOverall;
        if (target.Beam == null && source.Beam.HasValue)
            target.Beam = source.Beam;
        if (target.Draft == null && source.Draft.HasValue)
            target.Draft = source.Draft;
        if (target.Displacement == null && source.Displacement.HasValue)
            target.Displacement = source.Displacement;
        if (string.IsNullOrEmpty(target.Designer) && !string.IsNullOrEmpty(source.Designer))
            target.Designer = source.Designer;
        if (string.IsNullOrEmpty(target.Builder) && !string.IsNullOrEmpty(source.Builder))
            target.Builder = source.Builder;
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
