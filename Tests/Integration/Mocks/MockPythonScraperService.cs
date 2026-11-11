using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Enums;
using SailNexus.Services.Scrapers;
using System.Collections.Concurrent;

namespace SailNexus.Tests.Integration.Mocks;

/// <summary>
/// Mock implementation of the six narrow Python-scraper client interfaces
/// (T-0688 Wave D). One class implements all six so the integration test
/// fixture can register a single singleton and have every dep resolve
/// to the same mock instance. Simulates successful scraping responses
/// without requiring the actual Python service.
/// </summary>
public class MockPythonScraperService :
    IPythonScraperHealthService,
    IPythonScraperOpsService,
    IPythonScraperWorkerService,
    IPythonScraperWorkerAdminService,
    IPythonScraperCrawl4AiSessionService,
    IPythonScraperBoatScrapingService
{
    private readonly ConcurrentDictionary<int, MockScraperRunStatus> _runStatuses = new();
    private readonly ConcurrentDictionary<int, List<ExtractedListingDto>> _scrapedData = new();

    /// <summary>
    /// Records of scraping requests made (for test verification)
    /// </summary>
    public List<ScrapingRequestDto> ScrapingRequests { get; } = new();

    /// <summary>
    /// Controls whether scraping should simulate success or failure
    /// </summary>
    public bool SimulateFailure { get; set; } = false;

    /// <summary>
    /// Custom response data to return from scraping
    /// </summary>
    public List<ExtractedListingDto>? CustomScrapedData { get; set; }

    /// <summary>
    /// Delay in milliseconds to simulate scraping time
    /// </summary>
    public int SimulatedDelayMs { get; set; } = 100;

    // Health and Status
    public Task<Dictionary<string, object>> GetServiceHealthAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new Dictionary<string, object>
        {
            ["status"] = SimulateFailure ? "unhealthy" : "healthy",
            ["version"] = "1.0.0-test",
            ["uptime"] = "24:00:00"
        });
    }

    public Task<ScraperHealthCheckResult?> HealthCheckScraperAsync(
        int scraperId,
        string targetUrl,
        string? userAgent = null,
        int timeoutMs = 10_000,
        CancellationToken cancellationToken = default)
    {
        var healthy = !SimulateFailure;
        return Task.FromResult<ScraperHealthCheckResult?>(new ScraperHealthCheckResult
        {
            ScraperId = scraperId,
            Healthy = healthy,
            StatusCode = healthy ? 200 : 503,
            ResponseTimeMs = 42.0,
            AccessMethod = "direct",
            Error = healthy ? null : "Simulated failure"
        });
    }

    public Task<List<Dictionary<string, object>>> GetActiveScrapingRunsAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new List<Dictionary<string, object>>());
    }

    // Testing and Validation
    public Task<Dictionary<string, object>> ValidateExtractionSchemaAsync(Dictionary<string, object> schema, string? schemaType = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new Dictionary<string, object>
        {
            ["valid"] = true,
            ["errors"] = new List<string>()
        });
    }

    public Task<Dictionary<string, object>> TestScrapingAsync(Dictionary<string, object> testRequest, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new Dictionary<string, object>
        {
            ["success"] = !SimulateFailure,
            ["data"] = new List<object>()
        });
    }

    // Data Extraction
    public Task<Dictionary<string, object>> ExtractDataAsync(string htmlContent, Dictionary<string, object> extractionSchema, string? parserType = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new Dictionary<string, object>
        {
            ["success"] = !SimulateFailure,
            ["data"] = new List<object>()
        });
    }

    // Logging
    public Task<List<object>> GetServiceLogsAsync(string? level, string? logger, string? runId, string? workerId, string? timeRange, string? search, int maxEntries, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new List<object>());
    }

    public Task<byte[]> ExportServiceLogsAsync(string? level, string? logger, string? runId, string? workerId, string? timeRange, string? search, ExportFormat format, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Array.Empty<byte>());
    }

    // Worker Management
    public Task<List<Dictionary<string, object>>> GetPythonWorkersAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new List<Dictionary<string, object>>());
    }

    public Task<bool> StartPythonWorkerAsync(int scraperId, List<string> targetUrls, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> StopPythonWorkerAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<Dictionary<string, object>?> GetPythonWorkerStatusAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<Dictionary<string, object>?>(new Dictionary<string, object>
        {
            ["scraper_id"] = scraperId,
            ["status"] = "idle"
        });
    }

    // Crawl4AI Session Management
    public Task<List<Dictionary<string, object>>> GetActiveCrawl4AiSessionsAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new List<Dictionary<string, object>>());
    }

    public Task<bool> CreateCrawl4AiSessionAsync(string sessionId, object scraperConfig, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> StartCrawl4AiScrapingAsync(string sessionId, List<string> targetUrls, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> StartCrawl4AiJobAsync(int scraperId, object scraperConfig, List<string> targetUrls, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> StopCrawl4AiSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> DestroyCrawl4AiSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<Dictionary<string, object>?> GetCrawl4AiSessionStatusAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<Dictionary<string, object>?>(new Dictionary<string, object>
        {
            ["session_id"] = sessionId,
            ["status"] = "idle"
        });
    }

    public Task<bool> PausePythonWorkerAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> ResumePythonWorkerAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> UpdatePythonWorkerConfigAsync(int scraperId, object request, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<Dictionary<string, object>?> GetPythonWorkerConfigAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<Dictionary<string, object>?>(new Dictionary<string, object>());
    }

    public Task<Dictionary<string, object>> BulkPythonWorkerActionAsync(object request, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new Dictionary<string, object>
        {
            ["success"] = !SimulateFailure,
            ["affected"] = 0
        });
    }

    public Task<Dictionary<string, object>> GetPythonWorkerPerformanceMetricsAsync(int? scraperId, int hours, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new Dictionary<string, object>());
    }

    public Task<Dictionary<string, object>> GetPythonWorkersSummaryAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new Dictionary<string, object>
        {
            ["total_workers"] = 0,
            ["active_workers"] = 0
        });
    }

    public Task<bool> PauseAllPythonWorkersAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> ResumeAllPythonWorkersAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> StopAllPythonWorkersAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(!SimulateFailure);
    }

    // Website Exploration
    public Task<Dictionary<string, object>> ExploreWebsiteAsync(string url, int maxPages, bool analyzeStructure, bool extractSample, int timeout, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new Dictionary<string, object>
        {
            ["success"] = !SimulateFailure,
            ["url"] = url,
            ["pages_found"] = 1
        });
    }

    // Strongly-typed boat scraping methods
    public Task<bool> ScrapeBoatDiscoveryAsync(ScrapingRequestDto request, CancellationToken cancellationToken = default)
    {
        ScrapingRequests.Add(request);
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> ScrapeBoatListingsAsync(ScrapingRequestDto request, CancellationToken cancellationToken = default)
    {
        ScrapingRequests.Add(request);
        return Task.FromResult(!SimulateFailure);
    }

    public Task<bool> ScrapeBoatSpecificationsAsync(ScrapingRequestDto request, CancellationToken cancellationToken = default)
    {
        ScrapingRequests.Add(request);
        return Task.FromResult(!SimulateFailure);
    }

    private static List<ExtractedListingDto> GenerateTestListings(string? url)
    {
        return new List<ExtractedListingDto>
        {
            new()
            {
                Url = $"{url}/boat/1",
                ExtractedContent = new Dictionary<string, object>
                {
                    ["title"] = "Test Sailboat 1 - Catalina 34",
                    ["make"] = "Catalina",
                    ["model"] = "34",
                    ["year"] = 2005,
                    ["price"] = 75000.00m,
                    ["length"] = 34.0m,
                    ["location"] = "San Diego, CA",
                    ["description"] = "Beautiful sailboat in excellent condition - test data",
                    ["source"] = "Test Source"
                }
            },
            new()
            {
                Url = $"{url}/boat/2",
                ExtractedContent = new Dictionary<string, object>
                {
                    ["title"] = "Test Sailboat 2 - Hunter 376",
                    ["make"] = "Hunter",
                    ["model"] = "376",
                    ["year"] = 2008,
                    ["price"] = 89000.00m,
                    ["length"] = 37.5m,
                    ["location"] = "Newport Beach, CA",
                    ["description"] = "Well-maintained cruiser - test data",
                    ["source"] = "Test Source"
                }
            }
        };
    }

    public void Reset()
    {
        ScrapingRequests.Clear();
        _runStatuses.Clear();
        _scrapedData.Clear();
        SimulateFailure = false;
        CustomScrapedData = null;
        SimulatedDelayMs = 100;
    }
}

/// <summary>
/// Internal status enum for mock service
/// </summary>
internal enum MockScraperRunStatus
{
    Unknown = 0,
    Pending = 1,
    Running = 2,
    Completed = 3,
    Failed = 4,
    Cancelled = 5
}
