
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Configuration;

namespace SailNexus.Utilities
{
    public class ScraperConfigurationBuilder : IScraperConfigurationBuilder
    {
        private readonly IConfiguration _configuration;
        private readonly IDatabaseConfigurationProvider _configProvider;
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly ILogger<ScraperConfigurationBuilder> _logger;

        public ScraperConfigurationBuilder(
            IConfiguration configuration,
            IDatabaseConfigurationProvider configProvider,
            IServiceScopeFactory serviceScopeFactory,
            ILogger<ScraperConfigurationBuilder> logger)
        {
            _configuration = configuration;
            _configProvider = configProvider;
            _serviceScopeFactory = serviceScopeFactory;
            _logger = logger;
        }

        private Task<string> GetLlmServerUrlAsync()
        {
            // Python router selects the server URL per-request from its
            // worker registry; we pass empty to avoid overriding its choice.
            return Task.FromResult(string.Empty);
        }

        private bool IsListingPage(string url)
        {
            // Common patterns for listing/search pages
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

        /// <summary>
        /// Build request using the actual per-scraper configuration from database.
        /// This is the PREFERRED method - ensures frontend config changes are used by Python.
        /// </summary>
        public async Task<Crawl4AiRequest> BuildFromScraperConfigAsync(ScraperConfiguration scraperConfig, string sessionId, int runId)
        {
            if (scraperConfig == null)
                throw new ArgumentNullException(nameof(scraperConfig));

            _logger.LogInformation(
                "Building Crawl4AiRequest from per-scraper config: ScraperId={ScraperId}, Name={Name}",
                scraperConfig.Id, scraperConfig.Name);

            // Get global service config for fallback values
            var globalServiceConfig = await _configProvider.GetScraperServiceConfigurationAsync();
            var llmConfig = await _configProvider.GetLlmConfigurationAsync();

            // LLM settings
            var llmProvider = _configuration["Llm:Provider"] ?? "local";
            var llmModel = !string.IsNullOrEmpty(llmConfig.ModelName) ? llmConfig.ModelName : (_configuration["Llm:Model"] ?? "granite3.3:8b");
            var llmBaseUrl = await GetLlmServerUrlAsync();

            var targetUrl = scraperConfig.TargetUrl;
            var isListingPage = IsListingPage(targetUrl);

            // Determine data type from scraper config
            var dataType = scraperConfig.DataType?.ToLower() switch
            {
                "boat_discovery" => Models.Enums.ScraperDataType.BoatDiscovery,
                "boat_listings" => Models.Enums.ScraperDataType.BoatListing,
                "boat_specifications" => Models.Enums.ScraperDataType.BoatSpecifications,
                "intelligent_dual" => isListingPage ? Models.Enums.ScraperDataType.BoatDiscovery : Models.Enums.ScraperDataType.BoatListing,
                _ => Models.Enums.ScraperDataType.Generic
            };

            // Use per-scraper DiscoveryConfig if available, otherwise build from global config
            var discoveryConfig = BuildDiscoveryConfig(scraperConfig, globalServiceConfig);

            // Use per-scraper CrawlerRunConfig if available, otherwise build default
            var crawlerConfig = BuildCrawlerRunConfig(scraperConfig, llmProvider, llmModel, llmBaseUrl, llmConfig.Temperature, globalServiceConfig);

            // Use per-scraper BrowserConfig if available
            var browserConfig = BuildBrowserConfig(scraperConfig, globalServiceConfig);

            var request = new Crawl4AiRequest
            {
                Url = targetUrl,
                RunId = runId,
                ScraperId = scraperConfig.Id,
                DataType = dataType,
                UseIntelligentDiscovery = scraperConfig.IntelligentScrapingEnabled || isListingPage,
                DiscoveryConfig = discoveryConfig,
                Config = crawlerConfig,
                BrowserConfig = browserConfig,
                ForceRescrape = false
            };

            _logger.LogDebug(
                "Built Crawl4AiRequest: Url={Url}, DataType={DataType}, IntelligentDiscovery={UseIntelligentDiscovery}, MaxPages={MaxPages}, MaxDepth={MaxDepth}",
                request.Url, request.DataType, request.UseIntelligentDiscovery,
                request.DiscoveryConfig?.MaxPages, request.DiscoveryConfig?.MaxDepth);

            return request;
        }

        /// <summary>
        /// Build DiscoveryConfig from per-scraper config with fallback to global service config
        /// </summary>
        private DiscoveryConfig BuildDiscoveryConfig(ScraperConfiguration scraperConfig, Models.Configuration.ScraperServiceConfiguration globalConfig)
        {
            var perScraperDiscovery = scraperConfig.DiscoveryConfig;

            // Use per-scraper values if set, otherwise fall back to global config
            return new DiscoveryConfig
            {
                // URL patterns from per-scraper config or defaults
                UrlPatterns = perScraperDiscovery?.UrlPatterns?.Count > 0
                    ? perScraperDiscovery.UrlPatterns
                    : new List<string> { "*" },

                ExcludePatterns = perScraperDiscovery?.ExcludePatterns?.Count > 0
                    ? perScraperDiscovery.ExcludePatterns
                    : GetDefaultExcludePatterns(),

                Keywords = perScraperDiscovery?.Keywords?.Count > 0
                    ? perScraperDiscovery.Keywords
                    : GetDefaultKeywords(),

                ContentQuery = !string.IsNullOrEmpty(perScraperDiscovery?.ContentQuery)
                    ? perScraperDiscovery.ContentQuery
                    : "sailboat yacht boat listing for sale price specifications",

                // Numeric values: per-scraper > global > defaults
                MaxDepth = perScraperDiscovery?.MaxDepth > 0 ? perScraperDiscovery.MaxDepth : globalConfig.MaxDepth,
                MaxPages = perScraperDiscovery?.MaxPages > 0 ? perScraperDiscovery.MaxPages : globalConfig.MaxPagesPerScraper,
                MaxListingsToProcess = perScraperDiscovery?.MaxListingsToProcess > 0
                    ? perScraperDiscovery.MaxListingsToProcess
                    : globalConfig.MaxListingsToProcess,

                // Thresholds: per-scraper > global
                ScoreThreshold = perScraperDiscovery?.ScoreThreshold > 0
                    ? perScraperDiscovery.ScoreThreshold
                    : globalConfig.ScoreThreshold,
                RelevanceThreshold = perScraperDiscovery?.RelevanceThreshold > 0
                    ? perScraperDiscovery.RelevanceThreshold
                    : globalConfig.RelevanceThreshold,

                // Strategy settings
                Strategy = !string.IsNullOrEmpty(perScraperDiscovery?.Strategy) ? perScraperDiscovery.Strategy : "adaptive",
                UseAdaptiveFallback = perScraperDiscovery?.UseAdaptiveFallback ?? true,
                UseSitemapFallback = perScraperDiscovery?.UseSitemapFallback ?? true,
                MinResultsThreshold = perScraperDiscovery?.MinResultsThreshold ?? 3,
                AdaptiveQuery = !string.IsNullOrEmpty(perScraperDiscovery?.AdaptiveQuery)
                    ? perScraperDiscovery.AdaptiveQuery
                    : "boat sailboat yacht listing for sale specifications",
                AdaptiveMaxPages = perScraperDiscovery?.AdaptiveMaxPages > 0
                    ? perScraperDiscovery.AdaptiveMaxPages
                    : Math.Min(globalConfig.MaxPagesPerScraper, 150),
                AdaptiveConfidence = perScraperDiscovery?.AdaptiveConfidence > 0
                    ? perScraperDiscovery.AdaptiveConfidence
                    : 0.6,
                AdaptiveStrategy = !string.IsNullOrEmpty(perScraperDiscovery?.AdaptiveStrategy)
                    ? perScraperDiscovery.AdaptiveStrategy
                    : "embedding",
                AdaptiveTopK = perScraperDiscovery?.AdaptiveTopK > 0 ? perScraperDiscovery.AdaptiveTopK : 15,
                ScorerWeight = perScraperDiscovery?.ScorerWeight > 0 ? perScraperDiscovery.ScorerWeight : 0.8,
                IncludeExternal = perScraperDiscovery?.IncludeExternal ?? false,
                Verbose = perScraperDiscovery?.Verbose ?? true,

                // Page settings
                PageTimeout = perScraperDiscovery?.PageTimeout > 0 ? perScraperDiscovery.PageTimeout : globalConfig.RequestTimeout,
                SimulateUser = perScraperDiscovery?.SimulateUser ?? globalConfig.SimulateUser,
                Magic = perScraperDiscovery?.Magic ?? true,
                BypassCache = perScraperDiscovery?.BypassCache ?? false,
                WordCountThreshold = perScraperDiscovery?.WordCountThreshold ?? 100,

                // Virtual scroll config from per-scraper or defaults
                VirtualScrollConfig = perScraperDiscovery?.VirtualScrollConfig ?? new VirtualScrollConfig
                {
                    Enabled = true,
                    ContainerSelector = ".listing-container, .search-results, [class*='listing'], [class*='results']",
                    ScrollCount = 15,
                    ScrollBy = "viewport",
                    WaitAfterScroll = 2.0,
                    CheckInterval = 1.0,
                    Timeout = globalConfig.RequestTimeout / 1000,
                    AutoMergeContent = true,
                    MergeMethod = "smart_merge"
                },

                // Validation config from per-scraper or defaults
                ValidationConfig = perScraperDiscovery?.ValidationConfig ?? BuildDefaultValidationConfig(),

                // Extraction config from per-scraper config
                ExtractionConfig = BuildExtractionConfigFromScraper(scraperConfig)
            };
        }

        /// <summary>
        /// Build CrawlerRunConfig from per-scraper config
        /// </summary>
        private CrawlerRunConfig BuildCrawlerRunConfig(
            ScraperConfiguration scraperConfig,
            string llmProvider,
            string llmModel,
            string llmBaseUrl,
            double temperature,
            Models.Configuration.ScraperServiceConfiguration globalConfig)
        {
            var perScraperConfig = scraperConfig.Config;

            return new CrawlerRunConfig
            {
                WaitUntil = !string.IsNullOrEmpty(perScraperConfig?.WaitUntil) ? perScraperConfig.WaitUntil : "networkidle",
                PageTimeout = perScraperConfig?.PageTimeout > 0 ? perScraperConfig.PageTimeout : globalConfig.RequestTimeout,
                SimulateUser = perScraperConfig?.SimulateUser ?? globalConfig.SimulateUser,
                Magic = perScraperConfig?.Magic ?? true,
                Screenshot = perScraperConfig?.Screenshot ?? false,
                ExcludeExternalLinks = perScraperConfig?.ExcludeExternalLinks ?? true,
                ExcludedTags = perScraperConfig?.ExcludedTags?.Count > 0
                    ? perScraperConfig.ExcludedTags
                    : new List<string> { "nav", "footer", "aside", "script", "style" },

                // LLM extraction strategy - use per-scraper config if available
                ExtractionStrategy = new LLMExtractionStrategy
                {
                    Provider = perScraperConfig?.ExtractionStrategy?.Provider ?? llmProvider,
                    Model = perScraperConfig?.ExtractionStrategy?.Model ?? llmModel,
                    BaseUrl = perScraperConfig?.ExtractionStrategy?.BaseUrl ?? llmBaseUrl,
                    Instruction = !string.IsNullOrEmpty(perScraperConfig?.ExtractionStrategy?.Instruction)
                        ? perScraperConfig.ExtractionStrategy.Instruction
                        : GetExtractionInstruction(),
                    Temperature = perScraperConfig?.ExtractionStrategy?.Temperature ?? temperature,
                    Schema = perScraperConfig?.ExtractionStrategy?.Schema ?? new BoatListingSchema()
                }
            };
        }

        /// <summary>
        /// Build BrowserConfig from per-scraper config
        /// </summary>
        private BrowserConfig BuildBrowserConfig(ScraperConfiguration scraperConfig, Models.Configuration.ScraperServiceConfiguration globalConfig)
        {
            var perScraperBrowser = scraperConfig.BrowserConfig;

            return new BrowserConfig
            {
                Headless = perScraperBrowser?.Headless ?? globalConfig.Headless,
                JavaScriptEnabled = perScraperBrowser?.JavaScriptEnabled ?? true,
                UserAgent = !string.IsNullOrEmpty(perScraperBrowser?.UserAgent)
                    ? perScraperBrowser.UserAgent
                    : (!string.IsNullOrEmpty(globalConfig.UserAgent)
                        ? globalConfig.UserAgent
                        : "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36")
            };
        }

        /// <summary>
        /// Build ExtractionConfig from per-scraper config
        /// </summary>
        private ExtractionConfig? BuildExtractionConfigFromScraper(ScraperConfiguration scraperConfig)
        {
            var perScraperExtraction = scraperConfig.ExtractionConfig;
            if (perScraperExtraction == null)
                return GetDefaultExtractionConfig();

            return new ExtractionConfig
            {
                CssSelectors = perScraperExtraction.CssSelectors?.Count > 0
                    ? perScraperExtraction.CssSelectors
                    : GetDefaultCssSelectors(),
                XpathSelectors = perScraperExtraction.XpathSelectors,
                ContentAreas = perScraperExtraction.ContentAreas?.Count > 0
                    ? perScraperExtraction.ContentAreas
                    : GetDefaultContentAreas(),
                ExcludeAreas = perScraperExtraction.ExcludeAreas?.Count > 0
                    ? perScraperExtraction.ExcludeAreas
                    : GetDefaultExcludeAreas(),
                UrlFields = perScraperExtraction.UrlFields?.Count > 0
                    ? perScraperExtraction.UrlFields
                    : new List<string> { "detail_url", "url", "link", "href" },
                DataArrayKey = !string.IsNullOrEmpty(perScraperExtraction.DataArrayKey)
                    ? perScraperExtraction.DataArrayKey
                    : "boats",
                DataTypeMappings = perScraperExtraction.DataTypeMappings?.Count > 0
                    ? perScraperExtraction.DataTypeMappings
                    : new Dictionary<string, string>
                    {
                        ["boat_discovery"] = "boats",
                        ["boat_specifications"] = "specifications",
                        ["boat_listings"] = "listings"
                    }
            };
        }

        private ValidationConfig BuildDefaultValidationConfig()
        {
            return new ValidationConfig
            {
                RequiredFields = new List<string> { "title", "price" },
                MinDescriptionLength = 50,
                MaxDescriptionLength = 50000,
                MinQualityScore = 8,
                MinNumericFields = 4,
                MinPrice = 1000,
                MaxPrice = 50000000,
                ForbiddenIndicators = new List<string>
                {
                    "search results", "browse all", "view all", "category", "filter by",
                    "sort by", "page 1", "next page", "previous page", "home page",
                    "navigation", "menu", "sidebar", "footer", "advertisement"
                },
                QualityIndicators = new List<string>
                {
                    "price", "$", "asking", "USD", "year built", "make", "model",
                    "length", "beam", "draft", "engine", "specifications", "broker", "contact"
                }
            };
        }

        private ExtractionConfig GetDefaultExtractionConfig()
        {
            return new ExtractionConfig
            {
                CssSelectors = GetDefaultCssSelectors(),
                ContentAreas = GetDefaultContentAreas(),
                ExcludeAreas = GetDefaultExcludeAreas(),
                UrlFields = new List<string> { "detail_url", "url", "link", "href" }
            };
        }

        private Dictionary<string, string> GetDefaultCssSelectors()
        {
            return new Dictionary<string, string>
            {
                ["title"] = "h1, .listing-title, .boat-title, .yacht-title, .title, [class*='title']",
                ["price"] = ".price, .listing-price, .boat-price, [class*='price'], [data-price]",
                ["make"] = ".make, .manufacturer, .builder, [class*='make'], [class*='manufacturer']",
                ["model"] = ".model, .boat-model, [class*='model']",
                ["year"] = ".year, .boat-year, [class*='year']",
                ["length_overall"] = ".length, .loa, [class*='length'], [class*='loa']",
                ["location"] = ".location, .marina, .port, [class*='location']",
                ["description"] = ".description, .details, .about, [class*='description'], [class*='details']"
            };
        }

        private List<string> GetDefaultContentAreas()
        {
            return new List<string>
            {
                ".listing-content", ".boat-details", ".yacht-info", ".main-content",
                ".product-details", ".item-details", "#main", "#content",
                "[role='main']", ".container", ".wrapper"
            };
        }

        private List<string> GetDefaultExcludeAreas()
        {
            return new List<string>
            {
                ".advertisement", ".ad", ".ads", ".banner", ".sidebar", ".aside",
                ".navigation", ".nav", ".menu", ".header", ".footer", ".breadcrumb",
                ".social", ".share", ".comments", ".reviews", ".rating",
                ".related", ".similar", ".recommended", ".suggestions",
                ".popup", ".modal", ".overlay", ".widget", ".plugin",
                "[class*='ad-']", "[class*='ads-']", "[id*='ad-']", "[id*='ads-']"
            };
        }

        private List<string> GetDefaultExcludePatterns()
        {
            return new List<string>
            {
                "*login*", "*register*", "*signin*", "*signup*", "*auth*",
                "*contact*", "*about*", "*privacy*", "*terms*", "*conditions*",
                "*faq*", "*help*", "*support*", "*blog*", "*news*", "*articles*",
                "*.css", "*.js", "*.jpg", "*.png", "*.gif", "*.pdf", "*.xml",
                "*rss*", "*feed*", "*sitemap*", "*robots.txt*"
            };
        }

        private List<string> GetDefaultKeywords()
        {
            return new List<string>
            {
                "sailboat", "yacht", "boat", "listing", "for sale", "forsale",
                "price", "length", "year", "make", "model", "specifications",
                "marina", "harbor", "cruiser", "racing", "catamaran", "monohull",
                "ketch", "sloop", "cutter", "yawl", "schooner"
            };
        }

        private string GetExtractionInstruction()
        {
            return @"Extract ONLY actual sailboat/yacht listings for sale from this page. DO NOT extract advertisements, sponsored content, sidebar promotions, or navigation elements.

FOCUS ON: Individual boat listings that are actually for sale with specific details like price, make, model, year, and location.

AVOID: 
- General advertisements or promotional content
- Sidebar ads or banner advertisements  
- Navigation links or menu items
- Social media content or sharing buttons
- Newsletter signups or subscription prompts
- Generic boat photos without specific listing details
- Blog posts, articles, or news content
- Related/recommended links that aren't actual listings

Return the data as a JSON array of objects following the exact schema provided. Use null for any fields that are not available. Ensure numeric fields contain only numbers (no text, currency symbols, or units).

VALIDATION: Each listing must have at minimum a title and either a price or clear indication it's for sale. If content looks like an advertisement rather than a specific boat listing, do not include it.

Follow the exact field names in the schema. Extract ALL available information for each ACTUAL LISTING.";
        }

    }
}
