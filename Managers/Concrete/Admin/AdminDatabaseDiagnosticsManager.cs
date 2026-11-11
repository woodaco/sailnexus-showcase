using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Admin;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Services.Integration;

namespace SailNexus.Managers.Concrete.Admin;

/// <summary>
/// Read-only diagnostics manager: environment info, data-store connectivity,
/// database statistics, post-reset verification. No destructive operations.
/// </summary>
public class AdminDatabaseDiagnosticsManager : IAdminDatabaseDiagnosticsManager
{
    private readonly SailboatNexusContext _context;
    private readonly IdentityContext _identityContext;
    private readonly ICacheService _cacheService;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IConfiguration _configuration;
    private readonly IHealthManager _healthManager;
    private readonly IWebHostEnvironment _environment;
    private readonly IServiceDiscoveryService _serviceDiscovery;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AdminDatabaseDiagnosticsManager> _logger;

    public AdminDatabaseDiagnosticsManager(
        SailboatNexusContext context,
        IdentityContext identityContext,
        ICacheService cacheService,
        IPythonScraperHttpClient pythonClient,
        IConfiguration configuration,
        IHealthManager healthManager,
        IWebHostEnvironment environment,
        IServiceDiscoveryService serviceDiscovery,
        IHttpClientFactory httpClientFactory,
        ILogger<AdminDatabaseDiagnosticsManager> logger)
    {
        _context = context;
        _identityContext = identityContext;
        _cacheService = cacheService;
        _pythonClient = pythonClient;
        _configuration = configuration;
        _healthManager = healthManager;
        _environment = environment;
        _serviceDiscovery = serviceDiscovery;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsDestructiveOperationsAllowed()
    {
        var allowDestructive = _configuration.GetValue<bool>("DatabaseAdmin:AllowDestructiveOperations", false);
        return _environment.IsDevelopment() || allowDestructive;
    }

    /// <inheritdoc />
    public async Task<EnvironmentInfoDto> GetEnvironmentInfoAsync(CancellationToken ct = default)
    {
        var dataStoreStatus = await GetDataStoreStatusAsync(ct);

        return new EnvironmentInfoDto
        {
            Environment = _environment.EnvironmentName,
            IsDevelopment = _environment.IsDevelopment(),
            IsProduction = _environment.IsProduction(),
            DestructiveOperationsAllowed = IsDestructiveOperationsAllowed(),
            DataStores = dataStoreStatus,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public async Task<DataStoreStatusDto> GetDataStoreStatusAsync(CancellationToken ct = default)
    {
        var result = new DataStoreStatusDto();
        result.Redis = await GetRedisStatusAsync();
        result.Qdrant = await GetQdrantStatusAsync();
        await CheckPythonServiceStatusAsync(result);
        return result;
    }

    private async Task<RedisStatusDto> GetRedisStatusAsync()
    {
        try
        {
            var health = await _cacheService.GetHealthAsync();
            if (health.IsHealthy)
            {
                long keysCount = 0;
                long memoryBytes = 0;
                try
                {
                    var stats = await _cacheService.GetStatisticsAsync();
                    keysCount = stats.TotalKeys;
                    memoryBytes = stats.MemoryUsageBytes;
                }
                catch (Exception statsEx)
                {
                    _logger.LogDebug(statsEx, "Could not get Redis statistics (protected mode?) - basic health check passed");
                }

                return new RedisStatusDto
                {
                    Connected = true,
                    KeysCount = keysCount,
                    UsedMemory = AdminDatabaseHelpers.FormatBytes(memoryBytes),
                    Version = "unknown"
                };
            }

            return new RedisStatusDto
            {
                Connected = false,
                Error = health.ErrorMessage ?? "Redis health check failed"
            };
        }
        catch (Exception ex)
        {
            return new RedisStatusDto { Connected = false, Error = ex.Message };
        }
    }

    private async Task<QdrantStatusDto> GetQdrantStatusAsync()
    {
        try
        {
            var serviceUrlConfig = await _healthManager.GetServiceUrlConfigurationAsync();
            if (serviceUrlConfig == null || !serviceUrlConfig.QdrantEnabled)
            {
                return new QdrantStatusDto { Connected = false, Error = "Qdrant is disabled in configuration" };
            }

            var effectiveUrl = serviceUrlConfig.GetEffectiveQdrantUrl();
            if (string.IsNullOrWhiteSpace(effectiveUrl))
            {
                return new QdrantStatusDto { Connected = false, Error = "Qdrant URL is not configured" };
            }

            var httpClient = _httpClientFactory.CreateClient("qdrant-status");
            httpClient.Timeout = TimeSpan.FromSeconds(5);
            var collectionsResponse = await httpClient.GetAsync($"{effectiveUrl.TrimEnd('/')}/collections");

            if (!collectionsResponse.IsSuccessStatusCode)
            {
                return new QdrantStatusDto
                {
                    Connected = false,
                    Error = $"Qdrant returned status {collectionsResponse.StatusCode}"
                };
            }

            var collectionsJson = await collectionsResponse.Content.ReadAsStringAsync();
            var collectionsData = JsonSerializer.Deserialize<JsonElement>(collectionsJson);

            var collections = new Dictionary<string, QdrantCollectionStatusDto>();
            long totalPoints = 0;

            if (collectionsData.TryGetProperty("result", out var result) &&
                result.TryGetProperty("collections", out var collectionsList))
            {
                foreach (var collection in collectionsList.EnumerateArray())
                {
                    if (collection.TryGetProperty("name", out var nameElement))
                    {
                        var collectionName = nameElement.GetString() ?? "unknown";
                        var collectionStatus = await GetQdrantCollectionInfoAsync(httpClient, effectiveUrl, collectionName);
                        collections[collectionName] = collectionStatus;
                        totalPoints += collectionStatus.PointsCount;
                    }
                }
            }

            return new QdrantStatusDto
            {
                Connected = true,
                Collections = collections,
                TotalPoints = totalPoints
            };
        }
        catch (HttpRequestException ex)
        {
            return new QdrantStatusDto { Connected = false, Error = $"Connection failed: {ex.Message}" };
        }
        catch (TaskCanceledException)
        {
            return new QdrantStatusDto { Connected = false, Error = "Connection timed out" };
        }
        catch (Exception ex)
        {
            return new QdrantStatusDto { Connected = false, Error = ex.Message };
        }
    }

    private async Task<QdrantCollectionStatusDto> GetQdrantCollectionInfoAsync(HttpClient httpClient, string effectiveUrl, string collectionName)
    {
        try
        {
            var collectionInfoResponse = await httpClient.GetAsync($"{effectiveUrl.TrimEnd('/')}/collections/{collectionName}");
            if (collectionInfoResponse.IsSuccessStatusCode)
            {
                var collectionInfoJson = await collectionInfoResponse.Content.ReadAsStringAsync();
                var collectionInfo = JsonSerializer.Deserialize<JsonElement>(collectionInfoJson);

                long pointsCount = 0;
                string status = "unknown";

                if (collectionInfo.TryGetProperty("result", out var collResult))
                {
                    if (collResult.TryGetProperty("points_count", out var points))
                        pointsCount = points.GetInt64();
                    if (collResult.TryGetProperty("status", out var statusEl))
                        status = statusEl.GetString() ?? "unknown";
                }

                return new QdrantCollectionStatusDto { PointsCount = pointsCount, Status = status };
            }
        }
        catch
        {
            // Swallow exception and return error status
        }

        return new QdrantCollectionStatusDto { PointsCount = 0, Status = "error" };
    }

    private async Task CheckPythonServiceStatusAsync(DataStoreStatusDto result)
    {
        // Addendum 8 L3: when ServiceDiscoveryService has already determined
        // python-scraper isn't ready, don't eat a 5s timeout here.
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            result.PythonServiceConnected = false;
            result.PythonServiceError = "Python service initializing";
            result.PythonServiceHealthStatus = "initializing";
            return;
        }

        try
        {
            var healthUrl = _pythonClient.BuildUrl("/api/v1/health");
            _logger.LogDebug("Checking Python service at: {Url}", healthUrl);

            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(2));
            var response = await client.GetAsync(healthUrl);

            result.PythonServiceConnected = true;

            if (!response.IsSuccessStatusCode)
            {
                result.PythonServiceHealthStatus = $"degraded (HTTP {(int)response.StatusCode})";
                _logger.LogInformation("Python service connected but health check returned {StatusCode}", response.StatusCode);
            }
            else
            {
                result.PythonServiceHealthStatus = "healthy";
            }
        }
        catch (HttpRequestException ex)
        {
            result.PythonServiceConnected = false;
            result.PythonServiceError = $"Connection failed: {ex.Message}";
            _logger.LogWarning(ex, "Could not connect to Python service (HttpRequestException)");
        }
        catch (TaskCanceledException)
        {
            result.PythonServiceConnected = false;
            result.PythonServiceError = "Connection timed out";
            _logger.LogWarning("Python service connection timed out");
        }
        catch (Exception ex)
        {
            result.PythonServiceConnected = false;
            result.PythonServiceError = ex.Message;
            _logger.LogWarning(ex, "Could not connect to Python service");
        }
    }

    /// <inheritdoc />
    public async Task<DatabaseStatusDto> GetDatabaseStatusAsync(CancellationToken ct = default)
    {
        var mainDbExists = await _context.Database.CanConnectAsync(ct);
        var identityDbExists = await _identityContext.Database.CanConnectAsync(ct);

        var todayStart = DateTime.UtcNow.Date;
        var last24Hours = DateTime.UtcNow.AddHours(-24);

        var totalListings = mainDbExists ? await _context.BoatListings.CountAsync(ct) : 0;
        var activeListings = mainDbExists ? await _context.BoatListings.CountAsync(b => b.IsActive, ct) : 0;
        var listingsToday = mainDbExists
            ? await _context.BoatListings.CountAsync(b => b.FirstSeenDate >= todayStart, ct)
            : 0;

        var avgPrice = mainDbExists
            ? await _context.BoatListings
                .Where(b => b.IsActive && b.Price > 0)
                .AverageAsync(b => (decimal?)b.Price, ct) ?? 0
            : 0;

        NewestListingDto? newestListing = null;
        if (mainDbExists)
        {
            var newest = await _context.BoatListings
                .Where(b => b.IsActive)
                .OrderByDescending(b => b.FirstSeenDate)
                .Select(b => new { title = $"{b.Year} {b.Make} {b.Model}".Trim(), price = b.Price, createdAt = b.FirstSeenDate })
                .FirstOrDefaultAsync(ct);

            if (newest != null)
            {
                newestListing = new NewestListingDto
                {
                    Title = newest.title,
                    Price = newest.price,
                    CreatedAt = newest.createdAt
                };
            }
        }

        var favoritesCount = mainDbExists ? await _context.UserFavorites.CountAsync(ct) : 0;
        var scrapersCount = mainDbExists ? await _context.ScraperConfigurations.CountAsync(ct) : 0;
        var imagesCount = mainDbExists ? await _context.ListingImages.CountAsync(ct) : 0;
        var priceHistoryCount = mainDbExists ? await _context.PriceHistories.CountAsync(ct) : 0;

        var semanticAnalysisCount = mainDbExists ? await _context.SemanticAnalysisResults.CountAsync(ct) : 0;
        var semanticClustersCount = mainDbExists ? await _context.SemanticClusters.CountAsync(ct) : 0;

        var activePriceAlertsCount = mainDbExists
            ? await _context.AlertSubscriptions.CountAsync(s => s.IsActive, ct)
            : 0;

        var scraperRunsLast24h = mainDbExists
            ? await _context.ScraperRuns.CountAsync(r => r.StartTime >= last24Hours, ct)
            : 0;

        var pendingEnrichmentCount = mainDbExists
            ? await _context.BoatEnrichmentJobs.CountAsync(e => e.Scope == SailNexus.Models.Enrichment.EnrichmentScope.Listing && e.Status == SailNexus.Models.Enrichment.EnrichmentStatus.Pending, ct)
            : 0;
        var completedEnrichmentCount = mainDbExists
            ? await _context.BoatEnrichmentJobs.CountAsync(e => e.Scope == SailNexus.Models.Enrichment.EnrichmentScope.Listing && e.Status == SailNexus.Models.Enrichment.EnrichmentStatus.Completed, ct)
            : 0;

        var dataQualityIssuesCount = mainDbExists ? await _context.DataQualityIssues.CountAsync(ct) : 0;

        var apiUsageLogsCount = mainDbExists ? await _context.ApiUsageLogs.CountAsync(ct) : 0;
        var searchActivitiesCount = mainDbExists ? await _context.SearchActivities.CountAsync(ct) : 0;
        var scraperActivityLogsCount = mainDbExists ? await _context.ScraperActivityLogs.CountAsync(ct) : 0;

        return new DatabaseStatusDto
        {
            TotalListings = totalListings,
            ActiveListings = activeListings,
            ListingsToday = listingsToday,
            AvgPrice = avgPrice,
            NewestListing = newestListing,
            MainDatabase = new MainDatabaseStatusDto
            {
                Exists = mainDbExists,
                Boats = totalListings,
                Favorites = favoritesCount,
                Scrapers = scrapersCount,
                Images = imagesCount,
                PriceHistory = priceHistoryCount
            },
            IdentityDatabase = new IdentityDatabaseStatusDto
            {
                Exists = identityDbExists,
                Users = identityDbExists ? await _identityContext.Users.CountAsync(ct) : 0
            },
            SemanticIntelligence = new SemanticIntelligenceStatusDto
            {
                AnalysisResults = semanticAnalysisCount,
                Clusters = semanticClustersCount
            },
            Alerts = new AlertsStatusDto
            {
                ActivePriceAlerts = activePriceAlertsCount
            },
            ScraperActivity = new ScraperActivityStatusDto
            {
                RunsLast24h = scraperRunsLast24h,
                ActivityLogs = scraperActivityLogsCount
            },
            Enrichment = new EnrichmentStatusDto
            {
                Pending = pendingEnrichmentCount,
                Completed = completedEnrichmentCount
            },
            DataQuality = new DataQualityStatusDto
            {
                Issues = dataQualityIssuesCount
            },
            Analytics = new AnalyticsStatusDto
            {
                ApiUsageLogs = apiUsageLogsCount,
                SearchActivities = searchActivitiesCount
            },
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public async Task<VerifyCleanResultDto> VerifyCleanAsync(CancellationToken ct = default)
    {
        var result = new VerifyCleanResultDto();

        try
        {
            result.SqlBoats = await _context.BoatListings.CountAsync(ct);
            result.SqlScrapers = await _context.ScraperConfigurations.CountAsync(ct);
            result.SqlFavorites = await _context.UserFavorites.CountAsync(ct);
            result.SqlUsers = await _context.Users.CountAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "VerifyCleanAsync: SQL count query failed");
            result.NonEmptyReasons.Add($"SQL query failed: {ex.Message}");
        }

        try
        {
            result.RedisKeyCount = await _cacheService.GetDatabaseSizeAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "VerifyCleanAsync: Redis size query failed");
            result.NonEmptyReasons.Add($"Redis query failed: {ex.Message}");
        }

        try
        {
            var qdrant = await GetQdrantStatusAsync();
            result.QdrantCollectionCount = qdrant.Collections?.Count ?? 0;
            result.QdrantTotalPoints = qdrant.TotalPoints;
            if (!qdrant.Connected && !string.IsNullOrEmpty(qdrant.Error))
            {
                result.NonEmptyReasons.Add($"Qdrant unreachable: {qdrant.Error}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "VerifyCleanAsync: Qdrant query failed");
            result.NonEmptyReasons.Add($"Qdrant query failed: {ex.Message}");
        }

        if (result.SqlBoats > 0) result.NonEmptyReasons.Add($"{result.SqlBoats} boats remain in SQL");
        if (result.SqlScrapers > 0) result.NonEmptyReasons.Add($"{result.SqlScrapers} scraper configs remain in SQL");
        if (result.SqlFavorites > 0) result.NonEmptyReasons.Add($"{result.SqlFavorites} favorites remain in SQL");
        if (result.SqlUsers > 0) result.NonEmptyReasons.Add($"{result.SqlUsers} users remain in SQL");
        if (result.RedisKeyCount > 0) result.NonEmptyReasons.Add($"{result.RedisKeyCount} keys remain in Redis");
        if (result.QdrantTotalPoints > 0) result.NonEmptyReasons.Add($"{result.QdrantTotalPoints} points remain across {result.QdrantCollectionCount} Qdrant collections");

        result.IsClean = result.NonEmptyReasons.Count == 0;
        return result;
    }
}
