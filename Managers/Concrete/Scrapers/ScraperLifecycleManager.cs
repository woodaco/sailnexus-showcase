using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;
using SailNexus.Hubs;
using SailNexus.Infrastructure.Exceptions;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Catalog;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Configuration;
using SailNexus.Utilities;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Run start/stop orchestration: starts an individual run (with optional
/// dry-run), bulk-runs every active scraper, runs the config-level health
/// probe, talks to the Python /api/v1/scrape + /api/v1/analyze endpoints
/// for auto-detect + website exploration. Owns the per-scope status-polling
/// timer that reaps completed entries from
/// <see cref="ScraperActiveRunsTracker"/>. Carved from
/// PythonScraperManager.Lifecycle.cs (T-0688 sub-slice 3).
/// </summary>
public sealed class ScraperLifecycleManager : IScraperLifecycleManager, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly IScraperRunRepository _runRepo;
    private readonly IScraperCrudManager _crudManager;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly IScraperConfigurationBuilder _scraperConfigurationBuilder;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ScraperActiveRunsTracker _activeRuns;
    private readonly DryRunPreviewStore _dryRunPreviews;
    private readonly ILogger<ScraperLifecycleManager> _logger;
    private readonly Timer _statusPollingTimer;

    public ScraperLifecycleManager(
        HttpClient httpClient,
        IScraperConfigurationRepository scraperRepo,
        IScraperRunRepository runRepo,
        IScraperCrudManager crudManager,
        IHubContext<ScraperHub> hubContext,
        IScraperConfigurationBuilder scraperConfigurationBuilder,
        IServiceScopeFactory serviceScopeFactory,
        IDatabaseConfigurationProvider configProvider,
        ScraperActiveRunsTracker activeRuns,
        DryRunPreviewStore dryRunPreviews,
        ILogger<ScraperLifecycleManager> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _scraperRepo = scraperRepo ?? throw new ArgumentNullException(nameof(scraperRepo));
        _runRepo = runRepo ?? throw new ArgumentNullException(nameof(runRepo));
        _crudManager = crudManager ?? throw new ArgumentNullException(nameof(crudManager));
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _scraperConfigurationBuilder = scraperConfigurationBuilder ?? throw new ArgumentNullException(nameof(scraperConfigurationBuilder));
        _serviceScopeFactory = serviceScopeFactory ?? throw new ArgumentNullException(nameof(serviceScopeFactory));
        _configProvider = configProvider ?? throw new ArgumentNullException(nameof(configProvider));
        _activeRuns = activeRuns ?? throw new ArgumentNullException(nameof(activeRuns));
        _dryRunPreviews = dryRunPreviews ?? throw new ArgumentNullException(nameof(dryRunPreviews));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        // Set up status polling timer (matches pre-split behavior — fires every 10s after a 30s warmup)
        _statusPollingTimer = new Timer(PollActiveRuns, null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(10));
    }

    public void Dispose()
    {
        _statusPollingTimer?.Dispose();
    }

    public Task<ScraperRunResult> ExecuteScrapingRunAsync(int scraperId, ScrapingOptions? options = null, CancellationToken cancellationToken = default)
        => ExecuteScrapingRunAsync(scraperId, options, dryRun: false, cancellationToken);

    public async Task<ScraperRunResult> ExecuteScrapingRunAsync(int scraperId, ScrapingOptions? options, bool dryRun, CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var scraper = await _scraperRepo.GetByIdAsync(scraperId);
            if (scraper == null)
            {
                return new ScraperRunResult
                {
                    ScraperConfigurationId = scraperId,
                    Success = false,
                    ErrorMessage = "Scraper configuration not found",
                    Duration = stopwatch.Elapsed
                };
            }

            if (!scraper.IsActive)
            {
                return new ScraperRunResult
                {
                    ScraperConfigurationId = scraperId,
                    ScraperName = scraper.Name,
                    Success = false,
                    ErrorMessage = "Scraper is not active",
                    Duration = stopwatch.Elapsed
                };
            }

            _logger.LogInformation("Starting master scraping system for {ScraperName} (ID: {ScraperConfigurationId})", scraper.Name, scraperId);

            // Create scraper run record
            var scraperRun = new ScraperRun
            {
                ScraperConfigurationId = scraperId,
                StartTime = startTime,
                Status = ScraperRunStatus.Running,
                ItemsFound = 0,
                ItemsAdded = 0,
                ItemsUpdated = 0,
                ItemsErrored = 0,
                Errors = new List<string>(),
                WasDryRun = dryRun
            };

            scraperRun = await _runRepo.AddAsync(scraperRun);

            if (dryRun)
            {
                // Initialize an empty preview bucket so the controller can poll it
                // even before any listings have streamed back from Python.
                _dryRunPreviews.Initialize(scraperRun.Id);
                _logger.LogInformation("T-0324: Run {RunId} flagged as dry-run — listings will be previewed, not persisted.", scraperRun.Id);
            }

            // Update ScraperConfiguration status to Running so it persists in database
            scraper.Status = ScraperStatus.Running;
            scraper.UpdatedAt = DateTime.UtcNow;
            await _scraperRepo.UpdateAsync(scraper);
            _logger.LogInformation("Updated scraper {ScraperName} status to Running", scraper.Name);

            var targetUrl = GetTargetUrl(scraper);

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingStarted, new
            {
                scraperId,
                scraperName = scraper.Name,
                runId = scraperRun.Id,
                targetUrl,
                pythonService = true
            }, cancellationToken);

            try
            {
                var dataType = GetDataType(scraper);

                if (IsListingPage(targetUrl))
                {
                    dataType = "boat_discovery";
                    _logger.LogInformation("Detected listing page, switching to boat_discovery mode for {Url}", targetUrl);
                }

                var pythonRunId = await StartLLMScrapingAsync(scraperId, scraperRun.Id, targetUrl, dataType, scraper, cancellationToken);

                _activeRuns.Track(scraperRun.Id, pythonRunId);

                _logger.LogInformation("Python scraping initiated for {ScraperName} (Run ID: {RunId}). " +
                    "Returning immediately - completion will be handled via callbacks.",
                    scraper.Name, scraperRun.Id);

                return new ScraperRunResult
                {
                    ScraperConfigurationId = scraperId,
                    ScraperName = scraper.Name,
                    Success = true,
                    Duration = stopwatch.Elapsed,
                    ItemsAdded = 0,
                    ItemsUpdated = 0,
                    ItemsErrored = 0,
                    Errors = new List<string>()
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during Python scraping run for {ScraperName}", scraper.Name);

                scraperRun.EndTime = DateTime.UtcNow;
                scraperRun.Status = ScraperRunStatus.Failed;
                scraperRun.ItemsErrored = 1;
                scraperRun.Errors = new List<string> { ex.Message };
                scraperRun.ErrorMessage = ex.Message;

                await _runRepo.UpdateAsync(scraperRun);

                _logger.LogError(
                    "Scraper '{ScraperName}' failed: {ErrorMessage}",
                    scraper.Name, ex.Message);

                if (_activeRuns.TryGetValue(scraperRun.Id, out var pythonRunId))
                {
                    await StopPythonScrapingAsync(pythonRunId);
                    _activeRuns.TryRemove(scraperRun.Id, out _);
                }

                await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingError, new
                {
                    scraperId,
                    scraperName = scraper.Name,
                    runId = scraperRun.Id,
                    error = ex.Message,
                    pythonService = true
                }, cancellationToken);

                return new ScraperRunResult
                {
                    ScraperConfigurationId = scraperId,
                    ScraperName = scraper.Name,
                    Success = false,
                    ErrorMessage = ex.Message,
                    Duration = stopwatch.Elapsed,
                    Errors = new List<string> { ex.Message }
                };
            }
            // NOTE: Do NOT remove from _activeRuns in a finally block — scraping is
            // still running in Python. ScraperStreamConsumerService will call
            // CleanupActiveRun when it consumes a completed/failed status event.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Critical error in ExecuteScrapingRunAsync for scraper {ScraperConfigurationId}", scraperId);
            return new ScraperRunResult
            {
                ScraperConfigurationId = scraperId,
                Success = false,
                ErrorMessage = ex.Message,
                Duration = stopwatch.Elapsed
            };
        }
    }

    public async Task<List<ScraperRunResult>> ExecuteAllScrapersAsync(ScrapingOptions? options = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var activeScrapers = await _scraperRepo.GetActiveScrapersAsync();
            _logger.LogInformation("Starting Python scraping run for {Count} active scrapers", activeScrapers.Count);

            // Execute sequentially — all scraper runs share the same scoped DbContext
            // through _scraperRepo, _runRepo, etc. Concurrent access causes crashes.
            // The actual scraping work happens in the Python service (HTTP), so the
            // DbContext is only used briefly for config lookup and run creation.
            var results = new List<ScraperRunResult>();
            foreach (var scraper in activeScrapers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var result = await ExecuteScrapingRunAsync(scraper.Id, options, cancellationToken);
                    results.Add(result);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error executing scraper {ScraperId}", scraper.Id);
                    results.Add(new ScraperRunResult
                    {
                        ScraperConfigurationId = scraper.Id,
                        Success = false,
                        ErrorMessage = ex.Message
                    });
                }
            }

            var successCount = results.Count(r => r.Success);
            var totalListings = results.Sum(r => r.ItemsAdded + r.ItemsUpdated);

            _logger.LogInformation("Completed Python scraping run for all scrapers: {SuccessCount}/{TotalCount} successful, {TotalListings} total listings processed",
                successCount, results.Count, totalListings);

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing all Python scrapers");
            return new List<ScraperRunResult>();
        }
    }

    public async Task<ScraperHealthStatus> GetScraperHealthAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        var scraper = await _scraperRepo.GetByIdAsync(scraperId);
        if (scraper == null)
        {
            return new ScraperHealthStatus
            {
                ScraperConfigurationId = scraperId,
                Status = "Unknown",
                Issues = new List<string> { "Scraper configuration not found" }
            };
        }

        var recentRuns = await _runRepo.GetByScraperConfigurationIdAsync(scraperId, 10);
        var lastRun = recentRuns.FirstOrDefault();
        var lastSuccessfulRun = recentRuns.FirstOrDefault(r => r.Status == ScraperRunStatus.Completed);

        var consecutiveFailures = recentRuns.TakeWhile(r => r.Status != ScraperRunStatus.Completed).Count();

        var status = consecutiveFailures >= 3 ? "Error" :
            consecutiveFailures >= 1 ? "Warning" :
            !scraper.IsActive ? "Inactive" : "Healthy";

        var issues = new List<string>();
        var recommendations = new List<string>();

        if (consecutiveFailures >= 3)
        {
            issues.Add($"{consecutiveFailures} consecutive failures");
            recommendations.Add("Check scraper configuration and target website");
        }

        // Check Python service health
        try
        {
            var healthResponse = await _httpClient.GetAsync("api/v1/health");
            if (!healthResponse.IsSuccessStatusCode)
            {
                issues.Add("Python scraper service is not responding");
                recommendations.Add("Check Python scraper service status");
            }
        }
        catch
        {
            issues.Add("Cannot connect to Python scraper service");
            recommendations.Add("Ensure Python scraper service is running");
        }

        return new ScraperHealthStatus
        {
            ScraperConfigurationId = scraperId,
            Status = status,
            LastError = lastRun?.Errors?.FirstOrDefault(),
            LastSuccessfulRun = lastSuccessfulRun?.EndTime,
            LastRun = lastRun?.EndTime,
            ConsecutiveFailures = consecutiveFailures,
            Issues = issues,
            Recommendations = recommendations
        };
    }

    public async Task<ScraperConfiguration> AutoDetectScraperAsync(string websiteUrl, CancellationToken cancellationToken = default)
    {
        try
        {
            // Pure LLM auto-detection - just URL and data type
            var testRequest = new
            {
                url = websiteUrl,
                data_type = "sailboat"
            };

            var json = JsonSerializer.Serialize(testRequest, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            // Probe the website to validate accessibility
            await _httpClient.PostAsync("api/v1/analyze", content);

            var baseUri = new Uri(websiteUrl);
            var siteName = baseUri.Host.Replace("www.", "");

            var request = new CreateScraperRequest
            {
                Name = $"Auto-detected: {siteName}",
                TargetUrl = websiteUrl,
                IsActive = false, // Start inactive for manual review
                Config = new CrawlerRunConfig
                {
                    ExtractionStrategy = new LLMExtractionStrategy
                    {
                        Provider = "local",
                        Model = (await _configProvider.GetLlmConfigurationAsync()).ModelName,
                        BaseUrl = string.Empty, // Python router resolves per-request
                        Instruction = "Extract sailboat listing information including title, price, year, make, model, length, location, and description.",
                        Schema = new BoatListingSchema()
                    },
                    PageTimeout = 30000,
                    SimulateUser = true
                }
            };

            var created = await _crudManager.CreateScraperAsync(request, cancellationToken);
            _logger.LogInformation("Auto-detected Python scraper created: {ScraperName}", created.Name);
            return created;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error auto-detecting Python scraper for {WebsiteUrl}", websiteUrl);
            throw;
        }
    }

    public async Task<ExplorationResult> ExploreWebsiteAsync(ExploreWebsiteRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var startTime = DateTime.UtcNow;
            var explorationResult = new ExplorationResult
            {
                WebsiteUrl = request.WebsiteUrl,
                ExploredAt = startTime
            };

            var exploreRequest = new
            {
                url = request.WebsiteUrl,
                max_pages = request.MaxPagesToExplore,
                analyze_structure = request.AnalyzeListingStructure,
                extract_sample = request.ExtractSampleData,
                timeout = request.TimeoutSeconds
            };

            var json = JsonSerializer.Serialize(exploreRequest, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("api/v1/analyze", content);

            if (response.IsSuccessStatusCode)
            {
                var responseJson = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<WebsiteAnalysisResultDto>(responseJson, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (result != null)
                {
                    explorationResult.IsScrapable = result.IsScrapable;
                    explorationResult.DiscoveredPatterns = result.Patterns;
                    explorationResult.ListingUrls = result.ListingUrls;
                    explorationResult.ExtractedFields = result.ExtractedFields;
                    explorationResult.Suggestions = result.Suggestions;
                    explorationResult.Metadata = result.Metadata;
                }
            }
            else
            {
                explorationResult.IsScrapable = false;
                explorationResult.ErrorMessage = $"Python service error: {response.StatusCode}";
            }

            explorationResult.ExplorationTimeMs = (long)(DateTime.UtcNow - startTime).TotalMilliseconds;
            return explorationResult;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exploring website {WebsiteUrl}", request.WebsiteUrl);
            return new ExplorationResult
            {
                WebsiteUrl = request.WebsiteUrl,
                IsScrapable = false,
                ErrorMessage = ex.Message,
                ExploredAt = DateTime.UtcNow,
                ExplorationTimeMs = 0
            };
        }
    }

    public void CleanupActiveRun(int runId)
    {
        if (_activeRuns.ContainsKey(runId))
        {
            _logger.LogDebug("Cleaning up active run tracking for run {RunId}", runId);
            _activeRuns.TryRemove(runId, out _);
        }
    }

    public bool IsRunActive(int runId) => _activeRuns.ContainsKey(runId);

    // ---------------------------------------------------------------------
    // Private helpers (carved from the pre-split god-class)
    // ---------------------------------------------------------------------

    private void PollActiveRuns(object? state)
    {
        // Callback architecture handles status updates, just clean up completed runs
        if (_activeRuns.Any())
        {
            _ = Task.Run(async () =>
            {
                // Create a new scope — the timer fires outside of any request scope,
                // so using the injected _runRepo (scoped DbContext) would crash
                using var scope = _serviceScopeFactory.CreateScope();
                var runRepo = scope.ServiceProvider.GetRequiredService<IScraperRunRepository>();

                foreach (var (runId, _) in _activeRuns.ToList())
                {
                    try
                    {
                        var run = await runRepo.GetByIdAsync(runId);
                        if (run != null && (run.Status == ScraperRunStatus.Completed || run.Status == ScraperRunStatus.Failed))
                        {
                            _activeRuns.TryRemove(runId, out _);
                            _logger.LogDebug("Cleaned up active run tracking for completed run {RunId}", runId);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error cleaning up run tracking for run {RunId}", runId);
                    }
                }
            });
        }
    }

    private static string GetDataType(ScraperConfiguration scraper)
    {
        // Pure LLM - just return sailboat; the LLM figures out the rest
        return "sailboat";
    }

    private static string GetTargetUrl(ScraperConfiguration scraper) => scraper.TargetUrl ?? "";

    private static bool IsListingPage(string url)
    {
        var listingPatterns = new[]
        {
            "/sailboats_for_sale",
            "/boats-for-sale",
            "/listings",
            "/inventory",
            "/search",
            "/browse",
            "/type-sail",
            "/category"
        };

        var lowerUrl = url.ToLower();
        return listingPatterns.Any(pattern => lowerUrl.Contains(pattern));
    }

    private async Task<int> StartLLMScrapingAsync(int jobId, int runId, string targetUrl, string dataType, ScraperConfiguration scraper, CancellationToken cancellationToken)
    {
        var sessionId = $"{runId}_{jobId}";

        // CRITICAL: Use BuildFromScraperConfigAsync to use the per-scraper configuration
        // This ensures that config changes made in the frontend are used by the Python scraper
        var request = await _scraperConfigurationBuilder.BuildFromScraperConfigAsync(scraper, sessionId, runId);

        _logger.LogInformation(
            "Starting scrape with per-scraper config: ScraperId={ScraperId}, Name={Name}, MaxPages={MaxPages}, MaxDepth={MaxDepth}",
            scraper.Id, scraper.Name,
            request.DiscoveryConfig?.MaxPages ?? 0,
            request.DiscoveryConfig?.MaxDepth ?? 0);

        var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        _logger.LogDebug("Starting LLM scrape job {JobId} for URL: {Url}", jobId, targetUrl);

        var response = await _httpClient.PostAsync("api/v1/scrape", content, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new PythonServiceUnavailableException($"Python LLM service returned {response.StatusCode}: {errorContent}");
        }

        var rawResponse = await response.Content.ReadAsStringAsync(cancellationToken);
        _logger.LogInformation("Raw response from python: {RawResponse}", rawResponse);
        var responseData = JsonSerializer.Deserialize<StartScrapingResponseDto>(rawResponse);

        if (responseData != null && !responseData.Success && !string.IsNullOrEmpty(responseData.ErrorMessage))
        {
            throw new PythonServiceUnavailableException($"Python service error: {responseData.ErrorMessage}");
        }

        _logger.LogInformation("Python scraping started successfully for job {JobId}, session: {SessionId}", jobId, responseData?.SessionId);
        return runId;
    }

    private async Task StopPythonScrapingAsync(int pythonRunId)
    {
        try
        {
            var response = await _httpClient.PostAsync($"api/v1/scrape/stop/{pythonRunId}", null);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to stop Python scraper run {RunId}: {StatusCode}", pythonRunId, response.StatusCode);
            }
            else
            {
                _logger.LogInformation("Successfully stopped Python scraper run {RunId}", pythonRunId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping Python scraper run {RunId}", pythonRunId);
        }
    }
}
