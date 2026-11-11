using SailNexus.Repositories.Abstract;
using SailNexus.Services.Configuration;
using SailNexus.Utilities;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Concrete impl of <see cref="IPythonScraperCrawl4AiSessionService"/>.
/// Owns Crawl4AI session-management HTTP calls + the JSON+payload assembly
/// for <c>StartCrawl4AiJobAsync</c> (which still drives the only
/// LLM-extraction code path).
/// </summary>
public sealed class PythonScraperCrawl4AiSessionService : IPythonScraperCrawl4AiSessionService
{
    private readonly PythonScraperServiceHttp _http;
    private readonly IConfiguration _configuration;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IScraperConfigurationBuilder _scraperConfigurationBuilder;
    private readonly IScraperConfigurationRepository _scraperConfigRepo;
    private readonly ILogger<PythonScraperCrawl4AiSessionService> _logger;

    public PythonScraperCrawl4AiSessionService(
        PythonScraperServiceHttp http,
        IConfiguration configuration,
        IDatabaseConfigurationProvider configProvider,
        IScraperConfigurationBuilder scraperConfigurationBuilder,
        IScraperConfigurationRepository scraperConfigRepo,
        ILogger<PythonScraperCrawl4AiSessionService> logger)
    {
        _http = http;
        _configuration = configuration;
        _configProvider = configProvider;
        _scraperConfigurationBuilder = scraperConfigurationBuilder;
        _scraperConfigRepo = scraperConfigRepo;
        _logger = logger;
    }

    public async Task<List<Dictionary<string, object>>> GetActiveCrawl4AiSessionsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.GetAsync("api/v1/sessions"),
                "get-crawl4ai-sessions"
            );

            if (result == null)
            {
                _logger.LogWarning("Crawl4AI sessions request returned null, likely due to authentication failure. Returning empty list.");
                return new List<Dictionary<string, object>>();
            }

            if (result.TryGetValue("sessions", out var sessionsObj) && sessionsObj is JsonElement sessionsElement)
            {
                var sessions = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(sessionsElement.GetRawText());
                return sessions ?? new List<Dictionary<string, object>>();
            }

            _logger.LogWarning("Crawl4AI sessions response does not contain expected 'sessions' field. Raw response: {Response}", JsonSerializer.Serialize(result));
            return new List<Dictionary<string, object>>();
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("temporarily unavailable"))
        {
            _logger.LogWarning("Python scraper service at {BaseUrl} is temporarily unavailable, returning empty sessions list", _http.PythonClient.BuildUrl(""));
            return new List<Dictionary<string, object>>();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "HTTP request to {BaseUrl}/api/v1/sessions failed when getting Crawl4AI sessions, " +
                "likely authentication issue (status: {StatusCode})", _http.PythonClient.BuildUrl(""), ex.StatusCode);
            return new List<Dictionary<string, object>>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Crawl4AI sessions from {BaseUrl}. " +
                "Session monitoring will be unavailable until resolved", _http.PythonClient.BuildUrl(""));
            return new List<Dictionary<string, object>>();
        }
    }

    public async Task<bool> StartCrawl4AiJobAsync(int scraperId, object scraperConfig, List<string> targetUrls, CancellationToken cancellationToken = default)
    {
        try
        {
            // Use strongly-typed scraper configuration properties
            Dictionary<string, object>? crawl4aiConfig = null;
            Models.Scrapers.ScraperConfiguration? typedConfig = null;

            if (scraperConfig is Models.Scrapers.ScraperConfiguration config)
            {
                typedConfig = config;

                crawl4aiConfig = new Dictionary<string, object>();

                if (config.BrowserConfig != null)
                {
                    crawl4aiConfig["browser_config"] = config.BrowserConfig;
                }

                if (config.Config != null)
                {
                    crawl4aiConfig["config"] = config.Config;
                }

                if (config.ExtractionConfig != null)
                {
                    crawl4aiConfig["extraction_config"] = config.ExtractionConfig;
                }

                _logger.LogDebug("Built Crawl4AI configuration from strongly-typed properties for scraper {ScraperConfigurationId}", scraperId);
            }

            // Extract Crawl4AI configuration with fallbacks
            var extractionType = crawl4aiConfig?.GetValueOrDefault("extraction_type")?.ToString() ?? "llm";
            var llmConfig = crawl4aiConfig?.GetValueOrDefault("llm_config") as JsonElement? ?? new JsonElement();
            var llmInstruction = crawl4aiConfig?.GetValueOrDefault("llm_instruction")?.ToString();
            var cssSchema = crawl4aiConfig?.GetValueOrDefault("css_schema");
            var xpathSchema = crawl4aiConfig?.GetValueOrDefault("xpath_schema")?.ToString();
            var crawlBoolConfig = DTOs.Scrapers.Crawl4AiTypedConfig.FromDictionary(crawl4aiConfig);
            var simulateUser = crawlBoolConfig.SimulateUser;
            var useFlareSolver = crawlBoolConfig.UseFlareSolver;
            var pageTimeout = crawlBoolConfig.PageTimeout;
            var captureScreenshot = crawlBoolConfig.CaptureScreenshot;
            var capturePdf = crawlBoolConfig.CapturePdf;
            var scanFullPage = crawlBoolConfig.ScanFullPage;
            var antiDetection = crawlBoolConfig.AntiDetection;
            var cacheMode = crawl4aiConfig?.GetValueOrDefault("cache_mode")?.ToString() ?? "enabled";
            var contentFilter = crawl4aiConfig?.GetValueOrDefault("content_filter")?.ToString();
            var maxConcurrent = int.TryParse(crawl4aiConfig?.GetValueOrDefault("max_concurrent")?.ToString(), out var concurrent) ? concurrent : 5;

            // Parse LLM configuration from database provider. The Python
            // router owns per-request server selection; we leave BaseUrl
            // empty and let the router resolve it from its worker registry.
            var llmConfigDb = await _configProvider.GetLlmConfigurationAsync();
            var defaultModel = llmConfigDb.ModelName;
            string llmProvider = $"local/{defaultModel}";
            string llmBaseUrl = string.Empty;
            string llmModel = defaultModel;

            if (llmConfig.ValueKind != JsonValueKind.Undefined && llmConfig.ValueKind != JsonValueKind.Null)
            {
                if (llmConfig.TryGetProperty("provider", out var providerElement))
                    llmProvider = providerElement.GetString() ?? llmProvider;
                if (llmConfig.TryGetProperty("model", out var modelElement))
                    llmModel = modelElement.GetString() ?? llmModel;
            }

            var runId = (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % int.MaxValue);

            // Build CrawlerRunConfigDto from seeded config if available, otherwise create default
            DTOs.Scrapers.CrawlerRunConfigDto crawlerConfig;
            if (typedConfig?.Config != null)
            {
                crawlerConfig = DTOs.Scrapers.CrawlerRunConfigDto.FromConfig(typedConfig.Config);
                _logger.LogInformation("Using seeded config with ExtractionMode: {ExtractionMode}, TemplateDomain: {TemplateDomain}",
                    crawlerConfig.ExtractionMode, crawlerConfig.TemplateDomain ?? "none");

                if (pageTimeout > 0) crawlerConfig.PageTimeout = pageTimeout;
                crawlerConfig.SimulateUser = simulateUser;
                crawlerConfig.Magic = antiDetection;
                crawlerConfig.Screenshot = captureScreenshot;

                if (crawlerConfig.ExtractionStrategy == null)
                {
                    crawlerConfig.ExtractionStrategy = new DTOs.Scrapers.ExtractionStrategyDto
                    {
                        Provider = llmProvider,
                        Model = llmModel,
                        BaseUrl = llmBaseUrl,
                        Instruction = llmInstruction ?? GetDefaultExtractionInstruction(),
                        Temperature = (float)_configuration.GetValue<double>("LLMSettings:Temperature", 0.3),
                        Schema = null
                    };
                }
            }
            else
            {
                _logger.LogWarning("No seeded config found for scraper {ScraperId}, using default config", scraperId);
                crawlerConfig = new DTOs.Scrapers.CrawlerRunConfigDto
                {
                    WaitUntil = "networkidle",
                    PageTimeout = pageTimeout,
                    SimulateUser = simulateUser,
                    Magic = antiDetection,
                    OverrideNavigator = true,
                    Screenshot = captureScreenshot,
                    ExcludeExternalLinks = true,
                    ExcludedTags = new[] { "nav", "footer", "aside", "script", "style" },
                    ExtractionStrategy = new DTOs.Scrapers.ExtractionStrategyDto
                    {
                        Provider = llmProvider,
                        Model = llmModel,
                        BaseUrl = llmBaseUrl,
                        Instruction = llmInstruction ?? GetDefaultExtractionInstruction(),
                        Temperature = (float)_configuration.GetValue<double>("LLMSettings:Temperature", 0.3),
                        Schema = null
                    }
                };
            }

            var request = new DTOs.Scrapers.ScrapingRequestDto
            {
                Url = targetUrls.FirstOrDefault() ?? "",
                RunId = runId,
                ScraperId = scraperId,
                DataType = typedConfig?.DataType ?? "generic",
                Config = crawlerConfig,
                BrowserConfig = typedConfig?.BrowserConfig != null ? new DTOs.Scrapers.BrowserConfigDto
                {
                    Headless = typedConfig.BrowserConfig.Headless,
                    JavaScriptEnabled = typedConfig.BrowserConfig.JavaScriptEnabled,
                    UserAgent = typedConfig.BrowserConfig.UserAgent
                } : new DTOs.Scrapers.BrowserConfigDto
                {
                    Headless = true,
                    JavaScriptEnabled = true,
                    UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36"
                },
                UseIntelligentDiscovery = typedConfig?.DiscoveryConfig != null,
                DiscoveryConfig = typedConfig?.DiscoveryConfig != null ? new DTOs.Scrapers.DiscoveryConfigDto
                {
                    UrlPatterns = typedConfig.DiscoveryConfig.UrlPatterns?.ToArray() ?? new[] { "*" },
                    ExcludePatterns = typedConfig.DiscoveryConfig.ExcludePatterns?.ToArray() ?? Array.Empty<string>(),
                    Keywords = typedConfig.DiscoveryConfig.Keywords?.ToArray() ?? Array.Empty<string>(),
                    ContentQuery = typedConfig.DiscoveryConfig.ContentQuery ?? "",
                    MaxDepth = typedConfig.DiscoveryConfig.MaxDepth,
                    MaxPages = typedConfig.DiscoveryConfig.MaxPages,
                    MaxListingsToProcess = typedConfig.DiscoveryConfig.MaxListingsToProcess,
                    ScoreThreshold = typedConfig.DiscoveryConfig.ScoreThreshold,
                    RelevanceThreshold = typedConfig.DiscoveryConfig.RelevanceThreshold,
                    FallbackPatterns = typedConfig.DiscoveryConfig.FallbackPatterns?.ToArray() ?? Array.Empty<string>(),
                    Strategy = typedConfig.DiscoveryConfig.Strategy ?? "best_first",
                    IncludeExternal = typedConfig.DiscoveryConfig.IncludeExternal,
                    ScorerWeight = typedConfig.DiscoveryConfig.ScorerWeight,
                    PageTimeout = typedConfig.DiscoveryConfig.PageTimeout,
                    SimulateUser = typedConfig.DiscoveryConfig.SimulateUser,
                    Magic = typedConfig.DiscoveryConfig.Magic,
                    WordCountThreshold = typedConfig.DiscoveryConfig.WordCountThreshold,
                    BypassCache = typedConfig.DiscoveryConfig.BypassCache,
                    UseSitemapFallback = typedConfig.DiscoveryConfig.UseSitemapFallback,
                    UseAdaptiveFallback = typedConfig.DiscoveryConfig.UseAdaptiveFallback,
                    MinResultsThreshold = typedConfig.DiscoveryConfig.MinResultsThreshold,
                    AdaptiveQuery = typedConfig.DiscoveryConfig.AdaptiveQuery ?? "",
                    AdaptiveConfidence = typedConfig.DiscoveryConfig.AdaptiveConfidence,
                    AdaptiveStrategy = typedConfig.DiscoveryConfig.AdaptiveStrategy ?? "statistical",
                    AdaptiveMaxPages = typedConfig.DiscoveryConfig.AdaptiveMaxPages,
                    AdaptiveTopK = typedConfig.DiscoveryConfig.AdaptiveTopK,
                    Verbose = typedConfig.DiscoveryConfig.Verbose
                } : null
            };

            _logger.LogDebug("Configuring LLM extraction (the only supported mode)");

            if (request.Config.ExtractionStrategy == null)
            {
                request.Config.ExtractionStrategy = new DTOs.Scrapers.ExtractionStrategyDto
                {
                    Provider = llmProvider,
                    Model = llmModel,
                    BaseUrl = llmBaseUrl,
                    Temperature = (float)_configuration.GetValue<double>("LLMSettings:Temperature", 0.3)
                };
            }

            if (string.IsNullOrEmpty(llmInstruction))
            {
                request.Config.ExtractionStrategy.Instruction = GetDefaultExtractionInstruction();
            }
            else
            {
                request.Config.ExtractionStrategy.Instruction = llmInstruction;
            }

            if (crawl4aiConfig?.GetValueOrDefault("llm_schema") == null)
            {
                request.Config.ExtractionStrategy.Schema = GetDefaultBoatExtractionSchema();
            }
            else
            {
                request.Config.ExtractionStrategy.Schema = JsonSerializer.Deserialize<Dictionary<string, object>>(
                    crawl4aiConfig.GetValueOrDefault("llm_schema")?.ToString() ?? "{}");
            }

            request.AntiBotStrategy = useFlareSolver ? "force_flaresolverr" : "direct_only";
            if (!string.IsNullOrEmpty(contentFilter))
            {
                request.ContentFilter = contentFilter;
            }

            _logger.LogInformation("Starting Crawl4AI job for scraper {ScraperConfigurationId} with ExtractionMode: LLM, TemplateDomain: {TemplateDomain}, LLM: {LlmProvider}, FlareSolverr: {UseFlareSolver}",
                scraperId, request.Config.TemplateDomain ?? "auto", llmProvider, useFlareSolver);

            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var content = new StringContent(json, Encoding.UTF8, MediaTypeHeaderValue.Parse("application/json"));

            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.PostAsync("api/v1/scrape", content),
                "start-crawl4ai-job",
                gateTag: $"crawl4ai-job:scraper-{scraperId}"
            );

            return result?.ContainsKey("success") == true && PythonScraperJsonHelpers.GetBoolFromObject(result["success"]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting Crawl4AI job for scraper {ScraperConfigurationId}", scraperId);
            return false;
        }
    }

    public async Task<bool> StopCrawl4AiSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.PostAsync($"api/v1/session/{sessionId}/stop", null),
                "stop-crawl4ai-session"
            );

            if (result != null && result.ContainsKey("success"))
            {
                var successValue = result["success"];
                if (successValue is JsonElement jsonElement)
                {
                    return jsonElement.GetBoolean();
                }
                else if (successValue is bool boolValue)
                {
                    return boolValue;
                }
            }
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping Crawl4AI session {SessionId}", sessionId);
            return false;
        }
    }

    public async Task<Dictionary<string, object>?> GetCrawl4AiSessionStatusAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.GetAsync($"api/v1/session/{sessionId}"),
                "get-crawl4ai-session-status"
            );

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Crawl4AI session status {SessionId}", sessionId);
            return null;
        }
    }

    public async Task<bool> CreateCrawl4AiSessionAsync(string sessionId, object scraperConfig, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new Dictionary<string, object>
            {
                ["session_id"] = sessionId,
                ["config"] = scraperConfig
            };

            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var content = new StringContent(json, Encoding.UTF8, MediaTypeHeaderValue.Parse("application/json"));

            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.PostAsync("api/v1/session", content),
                "create-crawl4ai-session"
            );

            if (result != null && result.ContainsKey("success"))
            {
                var successValue = result["success"];
                if (successValue is JsonElement jsonElement)
                {
                    return jsonElement.GetBoolean();
                }
                else if (successValue is bool boolValue)
                {
                    return boolValue;
                }
            }
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating Crawl4AI session {SessionId}", sessionId);
            return false;
        }
    }

    public async Task<bool> StartCrawl4AiScrapingAsync(string sessionId, List<string> targetUrls, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!targetUrls.Any())
            {
                _logger.LogWarning("No target URLs provided for Crawl4AI session {SessionId}", sessionId);
                return false;
            }

            // Parse run_id and job_id from sessionId format: "scraper_scraperId_timestamp"
            var parts = sessionId.Split('_');
            var runId = parts.Length > 2 && int.TryParse(parts[2], out var parsedRunId) ? parsedRunId :
                        (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % int.MaxValue);
            var scraperId = parts.Length > 1 && int.TryParse(parts[1], out var parsedScraperId) ? parsedScraperId : 0;
            if (scraperId <= 0)
            {
                _logger.LogError("Unable to parse scraperId from sessionId {SessionId}", sessionId);
                return false;
            }

            var scraperConfig = await _scraperConfigRepo.GetByIdAsync(scraperId);
            if (scraperConfig is null)
            {
                _logger.LogError("Scraper configuration {ScraperId} not found for session {SessionId}", scraperId, sessionId);
                return false;
            }

            var request = await _scraperConfigurationBuilder.BuildFromScraperConfigAsync(scraperConfig, sessionId, runId);

            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var content = new StringContent(json, Encoding.UTF8, MediaTypeHeaderValue.Parse("application/json"));

            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.PostAsync("api/v1/scrape", content),
                "start-crawl4ai-scraping",
                gateTag: $"crawl4ai-scraping:{sessionId}"
            );

            if (result != null && result.ContainsKey("success"))
            {
                var successValue = result["success"];
                if (successValue is JsonElement jsonElement)
                {
                    return jsonElement.GetBoolean();
                }
                else if (successValue is bool boolValue)
                {
                    return boolValue;
                }
            }
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting Crawl4AI scraping for session {SessionId}", sessionId);
            return false;
        }
    }

    public async Task<bool> DestroyCrawl4AiSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _http.ExecuteWithResilienceAsync<Dictionary<string, object>>(
                () => _http.HttpClient.DeleteAsync($"api/v1/session/{sessionId}"),
                "destroy-crawl4ai-session"
            );

            if (result != null && result.ContainsKey("success"))
            {
                var successValue = result["success"];
                if (successValue is JsonElement jsonElement)
                {
                    return jsonElement.GetBoolean();
                }
                else if (successValue is bool boolValue)
                {
                    return boolValue;
                }
            }
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error destroying Crawl4AI session {SessionId}", sessionId);
            return false;
        }
    }

    private static string GetDefaultExtractionInstruction()
    {
        return @"
Extract boat data from the webpage content. Return a JSON object with the following fields:
{
  ""make"": ""boat manufacturer or brand"",
  ""model"": ""boat model name"",
  ""year"": ""year as integer or null"",
  ""price"": ""price as string with currency symbols"",
  ""length"": ""boat length in feet as decimal or null"",
  ""beam"": ""boat beam/width in feet as decimal or null"",
  ""draft"": ""boat draft in feet as decimal or null"",
  ""displacement"": ""boat displacement in pounds as decimal or null"",
  ""designer"": ""naval architect or designer name"",
  ""builder"": ""boat builder/manufacturer"",
  ""hull_material"": ""hull construction material"",
  ""rig_type"": ""sailboat rig configuration"",
  ""keel_type"": ""keel configuration"",
  ""engine"": ""engine specifications"",
  ""fuel_capacity"": ""fuel tank capacity"",
  ""water_capacity"": ""fresh water tank capacity"",
  ""location"": ""boat location or marina"",
  ""description"": ""full listing description"",
  ""contact_info"": ""seller contact information"",
  ""listing_url"": ""original listing URL"",
  ""images"": ""array of image URLs"",
  ""condition"": ""boat condition (new, used, etc.)"",
  ""sail_inventory"": ""sail specifications and inventory"",
  ""electronics"": ""electronics and navigation equipment"",
  ""additional_equipment"": ""other equipment and features""
}

Extract all available information. If a field is not found, set it to null. Be thorough and extract as much detail as possible.";
    }

    /// <summary>
    /// Get default boat extraction schema - will be replaced by SchemaGenerationService in calling code.
    /// CRITICAL: Must return ARRAY schema for Crawl4AI LLM extraction (not object schema).
    /// </summary>
    private static Dictionary<string, object> GetDefaultBoatExtractionSchema()
    {
        return new Dictionary<string, object>
        {
            ["type"] = "array",
            ["items"] = new Dictionary<string, object>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object>
                {
                    ["title"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Boat name/title (e.g., '40' Bristol 40')" },
                    ["make"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Boat manufacturer or brand (e.g., Catalina, Beneteau)" },
                    ["model"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Boat model name (e.g., 380, Oceanis 41)" },
                    ["year"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "Manufacturing year" },
                    ["price"] = new Dictionary<string, object> { ["type"] = "number", ["description"] = "Asking price (numeric value only, remove $, commas)" },
                    ["length_overall"] = new Dictionary<string, object> { ["type"] = "number", ["description"] = "Length overall in feet (numeric, remove 'ft')" },
                    ["city"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "City location" },
                    ["state"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "State/province" },
                    ["country"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Country" },
                    ["beam"] = new Dictionary<string, object> { ["type"] = "number", ["description"] = "Beam width in feet (numeric)" },
                    ["draft"] = new Dictionary<string, object> { ["type"] = "number", ["description"] = "Draft in feet (numeric)" },
                    ["displacement"] = new Dictionary<string, object> { ["type"] = "number", ["description"] = "Displacement in pounds (numeric)" },
                    ["hull_material"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Hull construction material (Fiberglass, Steel, Wood, etc.)" },
                    ["hull_configuration"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Hull type (Monohull, Catamaran, Trimaran)" },
                    ["keel_type"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Keel type and configuration (Full keel, Fin keel, Wing keel)" },
                    ["rig_type"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Sailboat rig configuration (Sloop, Cutter, Ketch, etc.)" },
                    ["engine_type"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Engine fuel type (Diesel, Gas, Electric, Outboard)" },
                    ["engine_horsepower"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "Engine horsepower (numeric)" },
                    ["engine_hours"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "Engine hours (numeric)" },
                    ["berths"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "Number of sleeping berths" },
                    ["heads"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "Number of heads/bathrooms" },
                    ["cabins"] = new Dictionary<string, object> { ["type"] = "integer", ["description"] = "Number of cabins" },
                    ["fuel_capacity"] = new Dictionary<string, object> { ["type"] = "number", ["description"] = "Fuel tank capacity in gallons" },
                    ["water_capacity"] = new Dictionary<string, object> { ["type"] = "number", ["description"] = "Fresh water capacity in gallons" },
                    ["condition"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Overall condition (New, Used, Excellent, Good, Fair, Poor)" },
                    ["description"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Full detailed description" },
                    ["equipment"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Equipment and features description" },
                    ["electronics"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Electronics and navigation equipment" },
                    ["broker_name"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Broker or seller name" },
                    ["broker_phone"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Contact phone number" },
                    ["broker_email"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Contact email address" },
                    ["source_url"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "URL to the full listing details page" },
                    ["main_image"] = new Dictionary<string, object> { ["type"] = "string", ["description"] = "Primary listing image URL (main photo)" },
                    ["images"] = new Dictionary<string, object>
                    {
                        ["type"] = "array",
                        ["items"] = new Dictionary<string, object> { ["type"] = "string" },
                        ["description"] = "Array of all image URLs for this listing"
                    }
                },
                ["required"] = new List<string> { "title" }
            }
        };
    }
}
