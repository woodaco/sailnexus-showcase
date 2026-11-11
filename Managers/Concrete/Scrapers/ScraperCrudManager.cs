using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// CRUD operations on <see cref="ScraperConfiguration"/> rows + the
/// Toggle helper. Pure repo delegation. Carved from
/// PythonScraperManager.Crud.cs (T-0688 sub-slice 3).
/// </summary>
public sealed class ScraperCrudManager : IScraperCrudManager
{
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly ILogger<ScraperCrudManager> _logger;

    public ScraperCrudManager(
        IScraperConfigurationRepository scraperRepo,
        ILogger<ScraperCrudManager> logger)
    {
        _scraperRepo = scraperRepo ?? throw new ArgumentNullException(nameof(scraperRepo));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ScraperConfiguration> CreateScraperAsync(CreateScraperRequest request, CancellationToken cancellationToken = default) =>
        await _scraperRepo.AddAsync(new ScraperConfiguration
        {
            Name = request.Name,
            TargetUrl = request.TargetUrl,
            IsActive = request.IsActive,
            ScheduleCron = request.ScheduleCron,
            IntervalMinutes = request.IntervalMinutes,
            // Strongly-typed Crawl4AI configuration
            BrowserConfig = request.BrowserConfig,
            Config = request.Config,
            DiscoveryConfig = request.DiscoveryConfig,
            DomainConfig = request.DomainConfig,
            ExtractionConfig = request.ExtractionConfig,
            IntelligentScrapingEnabled = request.IntelligentScrapingEnabled,
            DataType = request.DataType,
            AutoCreateBoatModels = request.AutoCreateBoatModels,
            BoatSpecsEnabled = request.BoatSpecsEnabled,
            SpecsTargetSites = request.SpecsTargetSites,
            BoatSpecsSchema = request.BoatSpecsSchema,
            BoatSpecsDataType = request.BoatSpecsDataType,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });

    public async Task<ScraperConfiguration> UpdateScraperAsync(int scraperId, UpdateScraperRequest request, CancellationToken cancellationToken = default)
    {
        var scraper = await _scraperRepo.GetByIdAsync(scraperId)
                      ?? throw new ArgumentException($"Scraper with ID {scraperId} not found");

        if (!string.IsNullOrEmpty(request.Name)) scraper.Name = request.Name;
        if (!string.IsNullOrEmpty(request.Description)) scraper.Description = request.Description;
        if (!string.IsNullOrEmpty(request.TargetUrl))
        {
            scraper.TargetUrl = request.TargetUrl;
        }
        if (request.IsActive.HasValue) scraper.IsActive = request.IsActive.Value;
        if (!string.IsNullOrEmpty(request.ScheduleCron)) scraper.ScheduleCron = request.ScheduleCron;
        if (request.IntervalMinutes.HasValue) scraper.IntervalMinutes = request.IntervalMinutes.Value;

        // Update strongly-typed Crawl4AI configuration
        if (request.BrowserConfig != null) scraper.BrowserConfig = request.BrowserConfig;
        if (request.Config != null) scraper.Config = request.Config;
        if (request.DiscoveryConfig != null) scraper.DiscoveryConfig = request.DiscoveryConfig;
        if (request.DomainConfig != null) scraper.DomainConfig = request.DomainConfig;
        if (request.ExtractionConfig != null) scraper.ExtractionConfig = request.ExtractionConfig;
        if (request.BoatSpecsSchema != null) scraper.BoatSpecsSchema = request.BoatSpecsSchema;

        scraper.IntelligentScrapingEnabled = request.IntelligentScrapingEnabled;
        scraper.DataType = request.DataType;
        scraper.AutoCreateBoatModels = request.AutoCreateBoatModels;
        scraper.BoatSpecsEnabled = request.BoatSpecsEnabled;
        if (!string.IsNullOrEmpty(request.SpecsTargetSites)) scraper.SpecsTargetSites = request.SpecsTargetSites;
        if (!string.IsNullOrEmpty(request.BoatSpecsDataType)) scraper.BoatSpecsDataType = request.BoatSpecsDataType;

        scraper.UpdatedAt = DateTime.UtcNow;

        return await _scraperRepo.UpdateAsync(scraper);
    }

    public async Task DeleteScraperAsync(int scraperId, CancellationToken cancellationToken = default) => await _scraperRepo.DeleteByIdAsync(scraperId);

    public async Task<ScraperConfiguration> CloneScraperAsync(int scraperId, string? newName = null, CancellationToken cancellationToken = default)
    {
        var original = await _scraperRepo.GetByIdAsync(scraperId)
            ?? throw new ArgumentException($"Scraper with ID {scraperId} not found");

        var clonedName = newName ?? $"Copy of {original.Name}";

        _logger.LogInformation("Cloning scraper {OriginalName} (ID: {OriginalId}) to {ClonedName}",
            original.Name, scraperId, clonedName);

        // Use JSON serialization for deep cloning the config objects
        var jsonOptions = new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        var clonedScraper = new ScraperConfiguration
        {
            Name = clonedName,
            Description = original.Description,
            TargetUrl = original.TargetUrl,
            IsActive = false, // Cloned scrapers start inactive to allow configuration review
            ScheduleCron = original.ScheduleCron,
            IntervalMinutes = original.IntervalMinutes,
            BatchSize = original.BatchSize,
            PageDelay = original.PageDelay,
            TimeoutSeconds = original.TimeoutSeconds,
            Status = ScraperStatus.Idle,
            // Deep clone config objects via JSON serialization
            BrowserConfig = original.BrowserConfig != null
                ? System.Text.Json.JsonSerializer.Deserialize<BrowserConfig>(
                    System.Text.Json.JsonSerializer.Serialize(original.BrowserConfig, jsonOptions), jsonOptions)
                : null,
            Config = original.Config != null
                ? System.Text.Json.JsonSerializer.Deserialize<CrawlerRunConfig>(
                    System.Text.Json.JsonSerializer.Serialize(original.Config, jsonOptions), jsonOptions)
                : null,
            DiscoveryConfig = original.DiscoveryConfig != null
                ? System.Text.Json.JsonSerializer.Deserialize<DiscoveryConfig>(
                    System.Text.Json.JsonSerializer.Serialize(original.DiscoveryConfig, jsonOptions), jsonOptions)
                : null,
            DomainConfig = original.DomainConfig != null
                ? System.Text.Json.JsonSerializer.Deserialize<DomainConfig>(
                    System.Text.Json.JsonSerializer.Serialize(original.DomainConfig, jsonOptions), jsonOptions)
                : null,
            ExtractionConfig = original.ExtractionConfig != null
                ? System.Text.Json.JsonSerializer.Deserialize<ExtractionConfig>(
                    System.Text.Json.JsonSerializer.Serialize(original.ExtractionConfig, jsonOptions), jsonOptions)
                : null,
            BoatSpecsSchema = original.BoatSpecsSchema != null
                ? System.Text.Json.JsonSerializer.Deserialize<BoatListingSchema>(
                    System.Text.Json.JsonSerializer.Serialize(original.BoatSpecsSchema, jsonOptions), jsonOptions)
                : null,
            IntelligentScrapingEnabled = original.IntelligentScrapingEnabled,
            DataType = original.DataType,
            AutoCreateBoatModels = original.AutoCreateBoatModels,
            BoatSpecsEnabled = original.BoatSpecsEnabled,
            SpecsTargetSites = original.SpecsTargetSites,
            BoatSpecsDataType = original.BoatSpecsDataType,
            TimeZone = original.TimeZone,
            // Auto-approval settings
            AutoApproveEnabled = original.AutoApproveEnabled,
            AutoApproveMinQuality = original.AutoApproveMinQuality,
            AutoApproveMinConfidence = original.AutoApproveMinConfidence,
            RequireHumanReviewAlways = original.RequireHumanReviewAlways,
            // Do NOT copy learned rules - clone should learn fresh
            LearnedRulesJson = null,
            LearnedRulesAppliedAt = null,
            FeedbacksProcessed = 0,
            LearnedRulesCount = 0,
            // Reset statistics for the clone
            SuccessfulRuns = 0,
            FailedRuns = 0,
            TotalItemsScraped = 0,
            LastRun = null,
            NextRun = null,
            LastError = null,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        var savedScraper = await _scraperRepo.AddAsync(clonedScraper);

        _logger.LogInformation("Successfully cloned scraper {OriginalName} to {ClonedName} with new ID: {NewId}",
            original.Name, clonedName, savedScraper.Id);

        return savedScraper;
    }

    public async Task<ScraperConfiguration?> GetScraperAsync(int scraperId, CancellationToken cancellationToken = default) => await _scraperRepo.GetByIdAsync(scraperId);
    public async Task<List<ScraperConfiguration>> GetAllScrapersAsync(CancellationToken cancellationToken = default) => await _scraperRepo.GetAllAsync();
    public async Task<List<ScraperConfiguration>> GetActiveScrapersAsync(CancellationToken cancellationToken = default) => await _scraperRepo.GetActiveScrapersAsync();

    public async Task<ScraperConfiguration> ToggleScraperAsync(int scraperId, bool isActive, CancellationToken cancellationToken = default)
    {
        var scraper = await _scraperRepo.GetByIdAsync(scraperId)
                      ?? throw new ArgumentException($"Scraper with ID {scraperId} not found");

        scraper.IsActive = isActive;
        scraper.UpdatedAt = DateTime.UtcNow;

        return await _scraperRepo.UpdateAsync(scraper);
    }
}
