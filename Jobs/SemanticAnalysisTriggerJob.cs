using Hangfire;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Hubs;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Jobs;

/// <summary>
/// Background job that triggers semantic analysis after a scraper run completes.
/// This job orchestrates the full semantic intelligence pipeline:
/// - Clustering analysis
/// - Market intelligence generation
/// - Recommendation updates
/// - Adaptive learning feedback
/// </summary>
public class SemanticAnalysisTriggerJob
{
    private readonly ISemanticAnalysisOrchestrator _orchestrator;
    private readonly IPythonSemanticHealthManager _health;
    private readonly IScraperRunRepository _runRepo;
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly SailboatNexusContext _dbContext;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<SemanticAnalysisTriggerJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public SemanticAnalysisTriggerJob(
        ISemanticAnalysisOrchestrator orchestrator,
        IPythonSemanticHealthManager health,
        IScraperRunRepository runRepo,
        IScraperConfigurationRepository scraperRepo,
        SailboatNexusContext dbContext,
        IHubContext<ScraperHub> hubContext,
        ILogger<SemanticAnalysisTriggerJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _orchestrator = orchestrator;
        _health = health;
        _runRepo = runRepo;
        _scraperRepo = scraperRepo;
        _dbContext = dbContext;
        _hubContext = hubContext;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    /// <summary>
    /// Triggers full semantic analysis pipeline for a completed scraper run.
    /// This is automatically enqueued when a scraper run completes successfully.
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 30, 120, 300 })]
    [Queue("semantic")]
    public async Task TriggerPostScraperAnalysisAsync(int runId, int scraperId)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(TriggerPostScraperAnalysisAsync));
            return;
        }

        _logger.LogInformation("Starting semantic analysis pipeline for scraper {ScraperId}, run {RunId}",
            scraperId, runId);

        try
        {
            // Validate the run exists and completed successfully
            var run = await _runRepo.GetByIdAsync(runId);
            if (run == null)
            {
                _logger.LogWarning("Scraper run {RunId} not found, skipping semantic analysis", runId);
                return;
            }

            if (run.Status != Models.Scrapers.ScraperRunStatus.Completed)
            {
                _logger.LogWarning("Scraper run {RunId} has status {Status}, expected Completed. Skipping semantic analysis",
                    runId, run.Status);
                return;
            }

            // Get the scraper configuration to determine the source
            var scraperConfig = await _scraperRepo.GetByIdAsync(scraperId);
            if (scraperConfig == null)
            {
                _logger.LogWarning("Scraper configuration {ScraperId} not found, skipping semantic analysis", scraperId);
                return;
            }

            // Fetch actual boat listings from the database for this scraper
            // Match by source name which corresponds to the scraper
            // Note: Use LastUpdatedDate (the mapped column) instead of UpdatedAt (unmapped alias)
            var rawListings = await _dbContext.BoatListings
                .Where(l => l.Source == scraperConfig.Name || l.Source == scraperConfig.TargetUrl)
                .OrderByDescending(l => l.LastUpdatedDate)
                .Take(500) // Limit to most recent listings to avoid overwhelming the analysis
                .ToListAsync();

            // Transform to ContentItemData in memory (EF can't use dictionary initializers in expression trees)
            var listings = rawListings.Select(l => new ContentItemData
            {
                Id = l.Id.ToString(),
                Title = l.Title ?? $"{l.Make} {l.Model}",
                Content = l.Description ?? "",
                Url = l.SourceUrl ?? "",
                CreatedAt = l.FirstSeenDate,
                Metadata = new Dictionary<string, string>
                {
                    ["make"] = l.Make ?? "",
                    ["model"] = l.Model ?? "",
                    ["year"] = l.Year?.ToString() ?? "",
                    ["price"] = l.Price.ToString(),
                    ["length"] = l.LengthOverall?.ToString() ?? "",
                    ["location"] = l.Location ?? "",
                    ["state"] = l.State ?? "",
                    ["hull_material"] = l.HullMaterial ?? "",
                    ["boat_type"] = l.BoatType ?? "",
                    ["condition"] = l.Condition ?? "",
                    ["scraper_id"] = scraperId.ToString(),
                    ["run_id"] = runId.ToString()
                }
            }).ToList();

            if (!listings.Any())
            {
                _logger.LogWarning("No boat listings found for scraper {ScraperId}, skipping semantic analysis", scraperId);
                return;
            }

            _logger.LogInformation("Found {Count} boat listings for semantic analysis (scraper {ScraperId})",
                listings.Count, scraperId);

            // Notify that semantic analysis is starting
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticAnalysisStarted, new
            {
                scraperId,
                runId,
                itemsToAnalyze = listings.Count
            });

            // Create the semantic analysis request with REAL boat data
            // Analysis types must match GetAnalysisEndpoint mapping in SemanticIntelligenceManager
            var analysisRequest = new TriggerSemanticAnalysisRequest
            {
                ScraperId = scraperId,
                ScraperRunId = runId,
                AnalysisTypes = new List<string>
                {
                    "clustering",           // Maps to /api/v1/semantic/cluster-content
                    "market-analysis",      // Maps to /api/v1/semantic/analyze-market
                    "recommendations",      // Maps to /api/v1/semantic/generate-recommendations
                    "adaptive-learning"     // Maps to /api/v1/semantic/adaptive-learning
                },
                Parameters = new TriggerSemanticAnalysisParameters
                {
                    ContentItems = listings,
                    ClusteringConfig = new ClusteringConfiguration
                    {
                        MinClusterSize = 3,
                        MaxClusters = 20,
                        SimilarityThreshold = 0.7m,
                        Algorithm = "hybrid",
                        IncludeInsights = true
                    },
                    MarketConfig = new TriggerMarketAnalysisConfiguration
                    {
                        AnalysisScope = "comprehensive",
                        IncludePredictions = true,
                        IncludeRiskAssessment = true,
                        ForecastDays = 30
                    },
                    RecommendationConfig = new RecommendationConfiguration
                    {
                        MaxRecommendations = 50,
                        IncludeMarketAnalysis = true,
                        RecommendationType = "personalized"
                    },
                    ContextData = new AnalysisContextData
                    {
                        RequestTimestamp = DateTime.UtcNow,
                        Environment = new Dictionary<string, string>
                        {
                            ["auto_triggered"] = "true",
                            ["items_processed"] = run.ItemsProcessed.ToString(),
                            ["items_updated"] = run.ItemsUpdated.ToString(),
                            ["listings_analyzed"] = listings.Count.ToString()
                        }
                    }
                }
            };

            // Trigger embedding generation for the scraped listings (populates vector DB)
            try
            {
                var embeddingData = rawListings.Select(l => new EmbeddingBoatData
                {
                    Id = l.Id,
                    Make = l.Make,
                    Model = l.Model,
                    Year = l.Year,
                    Price = l.Price,
                    BoatType = l.BoatType,
                    Location = l.Location,
                    Description = l.Description,
                    LengthOverall = l.LengthOverall,
                    Beam = l.Beam,
                    Draft = l.Draft,
                    Displacement = l.Displacement,
                    HullMaterial = l.HullMaterial,
                    RigType = l.RigType,
                    EngineType = l.EngineType,
                    Condition = l.Condition,
                    SourceUrl = l.SourceUrl
                }).ToList();

                var embeddingResult = await _health.TriggerEmbeddingGenerationAsync(embeddingData);
                if (embeddingResult.Success)
                {
                    _logger.LogInformation(
                        "Embedding generation for run {RunId}: {Success}/{Total} succeeded",
                        runId, embeddingResult.SuccessCount, embeddingResult.Total);
                }
                else
                {
                    _logger.LogWarning(
                        "Embedding generation failed for run {RunId}: {Error}",
                        runId, embeddingResult.ErrorMessage);
                }
            }
            catch (Exception embEx)
            {
                _logger.LogWarning(embEx, "Embedding generation failed for run {RunId}, continuing with semantic analysis", runId);
            }

            // Trigger the semantic analysis via the manager
            var response = await _orchestrator.TriggerSemanticAnalysisAsync(analysisRequest);

            if (response.Success)
            {
                _logger.LogInformation(
                    "Successfully triggered semantic analysis for run {RunId}. Triggered: [{Triggered}], Failed: [{Failed}]",
                    runId,
                    string.Join(", ", response.TriggeredAnalyses),
                    string.Join(", ", response.FailedAnalyses));

                await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticAnalysisTriggered, new
                {
                    scraperId,
                    runId,
                    triggeredAnalyses = response.TriggeredAnalyses,
                    failedAnalyses = response.FailedAnalyses,
                    message = response.Message
                });
            }
            else
            {
                _logger.LogWarning(
                    "Failed to trigger semantic analysis for run {RunId}: {Message}",
                    runId, response.Message);

                await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticAnalysisFailed, new
                {
                    scraperId,
                    runId,
                    error = response.Message
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering semantic analysis for run {RunId}", runId);

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticAnalysisFailed, new
            {
                scraperId,
                runId,
                error = ex.Message
            });

            throw; // Re-throw to trigger Hangfire retry
        }
    }

    /// <summary>
    /// Analyzes ALL boat listings in the database (up to maxListings).
    /// This bootstraps the semantic intelligence system without requiring a scraper run.
    /// Triggered manually via the admin UI.
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 30, 120, 300 })]
    [Queue("semantic")]
    public async Task AnalyzeAllListingsAsync(int maxListings = 1000, string[]? analysisTypes = null)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(AnalyzeAllListingsAsync));
            return;
        }

        var effectiveAnalysisTypes = analysisTypes ?? new[] { "clustering", "market-analysis", "recommendations" };

        _logger.LogInformation("Starting manual semantic analysis for all listings (max: {MaxListings}, types: {Types})",
            maxListings, string.Join(", ", effectiveAnalysisTypes));

        try
        {
            // Notify that analysis is starting
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticProgress, new
            {
                phase = "loading",
                progress = 0,
                message = "Loading boat listings from database..."
            });

            var rawListings = await _dbContext.BoatListings
                .OrderByDescending(l => l.LastUpdatedDate)
                .Take(maxListings)
                .ToListAsync();

            if (!rawListings.Any())
            {
                _logger.LogWarning("No boat listings found in database to analyze");

                await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticProgress, new
                {
                    phase = "error",
                    progress = 0,
                    message = "No boat listings found in database. Run a scraper first."
                });
                return;
            }

            _logger.LogInformation("Found {Count} boat listings to analyze", rawListings.Count);

            // Progress update after loading
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticProgress, new
            {
                phase = "transforming",
                progress = 10,
                message = $"Transforming {rawListings.Count} boat listings for analysis..."
            });

            // Transform to ContentItemData
            var listings = rawListings.Select(l => new ContentItemData
            {
                Id = l.Id.ToString(),
                Title = l.Title ?? $"{l.Make} {l.Model}",
                Content = l.Description ?? "",
                Url = l.SourceUrl ?? "",
                CreatedAt = l.FirstSeenDate,
                Metadata = new Dictionary<string, string>
                {
                    ["make"] = l.Make ?? "",
                    ["model"] = l.Model ?? "",
                    ["year"] = l.Year?.ToString() ?? "",
                    ["price"] = l.Price.ToString(),
                    ["length"] = l.LengthOverall?.ToString() ?? "",
                    ["location"] = l.Location ?? "",
                    ["state"] = l.State ?? "",
                    ["hull_material"] = l.HullMaterial ?? "",
                    ["boat_type"] = l.BoatType ?? "",
                    ["condition"] = l.Condition ?? "",
                    ["source"] = l.Source ?? "",
                    ["manual_trigger"] = "true"
                }
            }).ToList();

            // Progress update before analysis
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticProgress, new
            {
                phase = "analyzing",
                progress = 20,
                message = $"Starting semantic analysis on {listings.Count} listings..."
            });

            // Create the semantic analysis request
            var analysisRequest = new TriggerSemanticAnalysisRequest
            {
                ScraperId = 0, // Manual trigger - no specific scraper
                ScraperRunId = 0, // Manual trigger - no specific run
                AnalysisTypes = effectiveAnalysisTypes.ToList(),
                Parameters = new TriggerSemanticAnalysisParameters
                {
                    ContentItems = listings,
                    ClusteringConfig = new ClusteringConfiguration
                    {
                        MinClusterSize = 3,
                        MaxClusters = Math.Min(50, listings.Count / 5), // Dynamic based on data size
                        SimilarityThreshold = 0.65m,
                        Algorithm = "hybrid",
                        IncludeInsights = true
                    },
                    MarketConfig = new TriggerMarketAnalysisConfiguration
                    {
                        AnalysisScope = "comprehensive",
                        IncludePredictions = true,
                        IncludeRiskAssessment = true,
                        ForecastDays = 30
                    },
                    RecommendationConfig = new RecommendationConfiguration
                    {
                        MaxRecommendations = 100,
                        IncludeMarketAnalysis = true,
                        RecommendationType = "personalized"
                    },
                    ContextData = new AnalysisContextData
                    {
                        RequestTimestamp = DateTime.UtcNow,
                        Environment = new Dictionary<string, string>
                        {
                            ["manual_trigger"] = "true",
                            ["total_listings"] = listings.Count.ToString(),
                            ["analysis_types"] = string.Join(",", effectiveAnalysisTypes)
                        }
                    }
                }
            };

            // Trigger the semantic analysis via the manager
            var response = await _orchestrator.TriggerSemanticAnalysisAsync(analysisRequest);

            if (response.Success)
            {
                _logger.LogInformation(
                    "Successfully triggered semantic analysis for {Count} listings. Triggered: [{Triggered}], Failed: [{Failed}]",
                    listings.Count,
                    string.Join(", ", response.TriggeredAnalyses),
                    string.Join(", ", response.FailedAnalyses));

                await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticProgress, new
                {
                    phase = "completed",
                    progress = 100,
                    message = $"Analysis completed for {listings.Count} listings. Triggered: {string.Join(", ", response.TriggeredAnalyses)}"
                });

                await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.AnalyzeAllListingsCompleted, new
                {
                    listingsAnalyzed = listings.Count,
                    triggeredAnalyses = response.TriggeredAnalyses,
                    failedAnalyses = response.FailedAnalyses,
                    completedAt = DateTime.UtcNow
                });
            }
            else
            {
                _logger.LogWarning(
                    "Failed to trigger semantic analysis: {Message}",
                    response.Message);

                await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticProgress, new
                {
                    phase = "error",
                    progress = 0,
                    message = $"Analysis failed: {response.Message}"
                });

                await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.AnalyzeAllListingsFailed, new
                {
                    error = response.Message,
                    failedAt = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in manual semantic analysis job");

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.SemanticProgress, new
            {
                phase = "error",
                progress = 0,
                message = $"Analysis error: {ex.Message}"
            });

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.AnalyzeAllListingsFailed, new
            {
                error = ex.Message,
                failedAt = DateTime.UtcNow
            });

            throw; // Re-throw to trigger Hangfire retry
        }
    }

    /// <summary>
    /// Triggers market analysis across all listings.
    /// Can be scheduled to run periodically for global market insights.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("semantic")]
    public async Task TriggerGlobalMarketAnalysisAsync()
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(TriggerGlobalMarketAnalysisAsync));
            return;
        }

        _logger.LogInformation("Starting global market analysis job");

        try
        {
            // Get all active scrapers to analyze their combined data
            var scrapers = await _scraperRepo.GetActiveScrapersAsync();

            foreach (var scraper in scrapers.Take(10)) // Limit to prevent overload
            {
                // Get the most recent completed run
                var recentRuns = await _runRepo.GetByScraperConfigurationIdAsync(scraper.Id, 1);
                var latestRun = recentRuns.FirstOrDefault();

                if (latestRun == null || latestRun.Status != Models.Scrapers.ScraperRunStatus.Completed)
                    continue;

                // Trigger market intelligence analysis only
                var analysisRequest = new TriggerSemanticAnalysisRequest
                {
                    ScraperId = scraper.Id,
                    ScraperRunId = latestRun.Id,
                    AnalysisTypes = new List<string> { "market-analysis" },
                    Parameters = new TriggerSemanticAnalysisParameters
                    {
                        MarketConfig = new TriggerMarketAnalysisConfiguration
                        {
                            AnalysisScope = "global",
                            IncludePredictions = true
                        },
                        ContextData = new AnalysisContextData
                        {
                            RequestTimestamp = DateTime.UtcNow,
                            Environment = new Dictionary<string, string>
                            {
                                ["scheduled_job"] = "true",
                                ["analysis_scope"] = "global"
                            }
                        }
                    }
                };

                await _orchestrator.TriggerSemanticAnalysisAsync(analysisRequest);

                // Small delay between scrapers to not overwhelm the system
                await Task.Delay(1000);
            }

            _logger.LogInformation("Completed global market analysis job");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in global market analysis job");
            throw;
        }
    }

    /// <summary>
    /// Triggers recommendation generation for all users.
    /// Should be scheduled to run periodically to keep recommendations fresh.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("semantic")]
    public async Task TriggerRecommendationRefreshAsync()
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(TriggerRecommendationRefreshAsync));
            return;
        }

        _logger.LogInformation("Starting recommendation refresh job");

        try
        {
            // This would typically iterate through active users
            // For now, trigger a general recommendation update
            var scrapers = await _scraperRepo.GetActiveScrapersAsync();
            var firstScraper = scrapers.FirstOrDefault();

            if (firstScraper != null)
            {
                var recentRuns = await _runRepo.GetByScraperConfigurationIdAsync(firstScraper.Id, 1);
                var latestRun = recentRuns.FirstOrDefault();

                if (latestRun != null)
                {
                    var analysisRequest = new TriggerSemanticAnalysisRequest
                    {
                        ScraperId = firstScraper.Id,
                        ScraperRunId = latestRun.Id,
                        AnalysisTypes = new List<string> { "recommendations" },
                        Parameters = new TriggerSemanticAnalysisParameters
                        {
                            RecommendationConfig = new RecommendationConfiguration
                            {
                                MaxRecommendations = 100,
                                IncludeMarketAnalysis = true,
                                RecommendationType = "personalized"
                            },
                            ContextData = new AnalysisContextData
                            {
                                RequestTimestamp = DateTime.UtcNow,
                                Environment = new Dictionary<string, string>
                                {
                                    ["scheduled_job"] = "true",
                                    ["refresh_all_users"] = "true"
                                }
                            }
                        }
                    };

                    await _orchestrator.TriggerSemanticAnalysisAsync(analysisRequest);
                }
            }

            _logger.LogInformation("Completed recommendation refresh job");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in recommendation refresh job");
            throw;
        }
    }

    /// <summary>
    /// Market Map recluster: takes the admin-supplied algorithm + weights end-to-end
    /// to Python via the snake_case-keyed config dict accepted by
    /// <see cref="ISemanticAnalysisOrchestrator.RunSemanticClusteringAsync"/>. This is
    /// the job invoked from <c>MarketMapManager.TriggerReclusterAsync</c> — it is the
    /// fix for audit defect D1 (the algorithm selector / weight sliders being silently
    /// dropped before reaching Python). All keys here are snake_case to match the
    /// Pydantic config consumer in <c>scraper_service/api/semantic/clustering_api.py</c>.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 30, 120 })]
    [Queue("semantic")]
    public async Task TriggerMarketMapReclusterAsync(
        string algorithm,
        int minClusterSize,
        int maxClusters,
        double similarityThreshold,
        double semanticWeight,
        double marketWeight,
        bool enableOutlierDetection,
        int randomSeed,
        int maxListings)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(TriggerMarketMapReclusterAsync));
            return;
        }

        _logger.LogInformation(
            "Starting Market Map recluster: algorithm={Algorithm} min={Min} max={Max} threshold={Threshold:F2} sem={Sem:F2} mkt={Mkt:F2} seed={Seed} maxListings={MaxListings}",
            algorithm, minClusterSize, maxClusters, similarityThreshold, semanticWeight, marketWeight, randomSeed, maxListings);

        var listingCap = maxListings > 0 ? maxListings : 5000;
        var rawListings = await _dbContext.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted)
            .OrderByDescending(l => l.LastUpdatedDate)
            .Take(listingCap)
            .ToListAsync();

        if (!rawListings.Any())
        {
            _logger.LogWarning("Market Map recluster: no boat listings to analyze");
            return;
        }

        // Python's clustering API consumes a List<Dict<string, object>> of content
        // items keyed by the boat fields the embedding extractor reads.
        var contentItems = rawListings.Select(l => new Dictionary<string, object>
        {
            ["id"] = l.Id.ToString(),
            ["title"] = l.Title ?? $"{l.Make} {l.Model}",
            ["make"] = l.Make ?? string.Empty,
            ["model"] = l.Model ?? string.Empty,
            ["year"] = l.Year ?? 0,
            ["price"] = l.Price,
            ["asking_price"] = l.Price,
            ["length"] = l.LengthOverall ?? 0,
            ["loa"] = l.LengthOverall ?? 0,
            ["boat_type"] = l.BoatType ?? "sailboat",
            ["hull_material"] = l.HullMaterial ?? string.Empty,
            ["location"] = l.Location ?? string.Empty,
            ["city"] = l.City ?? string.Empty,
            ["state"] = l.State ?? string.Empty,
            ["condition"] = l.Condition ?? string.Empty,
            ["description"] = l.Description ?? string.Empty,
            ["url"] = l.SourceUrl ?? string.Empty,
        }).ToList();

        // The config dict's keys are snake_case to round-trip cleanly into the
        // Python pydantic consumer. Default System.Text.Json uses the dict's
        // exact key strings so PascalCase corruption isn't introduced.
        var configuration = new Dictionary<string, object>
        {
            ["algorithm"] = algorithm,
            ["min_cluster_size"] = minClusterSize,
            ["max_clusters"] = maxClusters,
            ["similarity_threshold"] = similarityThreshold,
            ["semantic_weight"] = semanticWeight,
            ["market_weight"] = marketWeight,
            ["enable_outlier_detection"] = enableOutlierDetection,
            ["random_seed"] = randomSeed,
        };

        await _orchestrator.RunSemanticClusteringAsync(
            scraperRunId: 0,
            scraperId: 0,
            contentItems: contentItems,
            configuration: configuration);

        _logger.LogInformation("Market Map recluster dispatched to Python ({Count} listings)", contentItems.Count);
    }
}
