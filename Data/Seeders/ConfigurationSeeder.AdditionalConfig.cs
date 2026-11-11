using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

public static partial class ConfigurationSeeder
{
    /// <summary>
    /// SearXNG URL for new rows and repoints: SEARXNG_BASE_URL, or the documented
    /// placeholder host when that is unset.
    /// </summary>
    internal static string DefaultSearxngBaseUrl => SearxngDefaults.ResolveBaseUrl();

    public static async Task SeedToolCallingConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        var existingConfig = await context.ToolCallingConfigurations.FirstOrDefaultAsync();
        if (existingConfig != null)
        {
            // Idempotent repoint: a stored URL that is still an unconfigured default
            // (the placeholder, or a previous default listed in
            // SEARXNG_STALE_BASE_URLS) is rewritten to SEARXNG_BASE_URL. An
            // admin-configured custom URL is preserved. Runs on every startup, so a
            // changed SEARXNG_BASE_URL reaches production on the next deploy.
            var currentSearxng = existingConfig.SearxngBaseUrl?.Trim().TrimEnd('/');
            var targetSearxng = DefaultSearxngBaseUrl;
            if (!string.Equals(currentSearxng, targetSearxng, StringComparison.OrdinalIgnoreCase)
                && SearxngDefaults.StaleBaseUrls().Any(stale =>
                    string.Equals(currentSearxng, stale, StringComparison.OrdinalIgnoreCase)))
            {
                existingConfig.SearxngBaseUrl = targetSearxng;
                existingConfig.UpdatedAt = DateTime.UtcNow;
                await context.SaveChangesAsync();
                logger?.LogInformation(
                    "Repointed SearXNG base URL from a stale default to {Url}", targetSearxng);
            }
            else
            {
                logger?.LogInformation("Tool calling configuration already exists, skipping seed");
            }
            return;
        }

        var toolCallingConfig = new ToolCallingConfiguration
        {
            // Global Settings
            IsEnabled = true,
            MaxIterations = 5,
            MaxToolCallsPerIteration = 5,
            MaxToolResultLength = 8000,
            VisionMaxTokens = 1024,
            ToolTimeoutSeconds = 30,
            RateLimitDelayMs = 1000,
            MaxResultsPerTool = 5,

            // Individual Tool Enable/Disable
            WebSearchEnabled = true,
            ForumsSearchEnabled = true,
            ReviewsSearchEnabled = true,
            ManufacturerSearchEnabled = true,
            HistorySearchEnabled = true,
            MarketDataSearchEnabled = true,

            // Configurable Sources - Forums
            ForumDomains = "cruisersforum.com,sailnet.com,sailinganarchy.com,goodoldboat.com",
            ForumSourcesJson = @"[
                {""domain"":""cruisersforum.com"",""name"":""Cruisers Forum"",""focus"":""blue water cruising, liveaboard, long-distance sailing""},
                {""domain"":""sailnet.com"",""name"":""SailNet"",""focus"":""general sailing, boat ownership, technical discussions""},
                {""domain"":""sailinganarchy.com"",""name"":""Sailing Anarchy"",""focus"":""racing, performance sailing, boat design""},
                {""domain"":""goodoldboat.com"",""name"":""Good Old Boat"",""focus"":""classic boats, restoration, older sailboats""}
            ]",

            // Configurable Sources - Publications
            PublicationDomains = "practical-sailor.com,sailmagazine.com,cruisingworld.com,yachtingworld.com,goodoldboat.com,sailingtoday.co.uk",
            PublicationSourcesJson = @"[
                {""domain"":""practical-sailor.com"",""name"":""Practical Sailor"",""focus"":""technical reviews, gear tests, used boat analysis""},
                {""domain"":""sailmagazine.com"",""name"":""Sail Magazine"",""focus"":""new boat reviews, sailing lifestyle""},
                {""domain"":""cruisingworld.com"",""name"":""Cruising World"",""focus"":""cruising boats, bluewater sailing""},
                {""domain"":""yachtingworld.com"",""name"":""Yachting World"",""focus"":""international reviews, racing and cruising""},
                {""domain"":""goodoldboat.com"",""name"":""Good Old Boat"",""focus"":""classic boats, used boat buyer's guide""},
                {""domain"":""sailingtoday.co.uk"",""name"":""Sailing Today"",""focus"":""UK market, practical sailing""}
            ]",

            // Configurable Sources - Market Data
            MarketDomains = "yachtworld.com,boats.com,sailboatlistings.com,boattrader.com",

            // Search Engine — SearXNG on clawbox (always-on Pi).
            SearxngBaseUrl = DefaultSearxngBaseUrl,

            // Search Behavior
            UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36",
            FetchPageContent = false,
            MaxPageContentLength = 5000,

            // Model Settings
            ToolCallingModelPatterns = "llama3,mistral,mixtral,qwen2,qwen3,command-r,firefunction,granite,hermes",
            RequireCompatibleModel = true,

            // Logging
            DetailedLoggingEnabled = true,
            LogToolArguments = true,
            LogToolResults = false,

            // Timestamps
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.ToolCallingConfigurations.AddAsync(toolCallingConfig);
        await context.SaveChangesAsync();

        logger?.LogInformation("Seeded initial tool calling configuration: Enabled={Enabled}, MaxIterations={MaxIterations}, Tools={ToolCount}",
            toolCallingConfig.IsEnabled, toolCallingConfig.MaxIterations, 6);
    }

    /// <summary>
    /// Seeds job execution configuration with default values.
    /// </summary>
    public static async Task SeedJobExecutionConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.JobExecutionConfigurations.AnyAsync())
        {
            logger?.LogDebug("Job execution configuration already exists, skipping seed");
            return;
        }

        var config = new JobExecutionConfiguration
        {
            MaxRunningExecutionMinutes = 15,
            StaleRunCleanupThresholdMinutes = 5,
            StaleEnrichmentJobThresholdMinutes = 30,
            ForceCleanupThresholdHours = 1,
            AiAnalysisBatchSize = 50,
            BatchProcessingDelaySeconds = 5,
            DelayBetweenEnrichmentJobsSeconds = 30,
            LogIntegrityBatchSize = 1000,
            DatabaseCommandTimeoutSeconds = 300,
            PythonScraperReadyTimeoutMinutes = 5,
            LlmServiceReadyTimeoutMinutes = 5,
            MaxRetryAttempts = 3,
            MaxRetryDelayMs = 30000,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.JobExecutionConfigurations.AddAsync(config);
        await context.SaveChangesAsync();
        logger?.LogInformation("Seeded job execution configuration");
    }

    /// <summary>
    /// Seeds SignalR configuration with default values.
    /// </summary>
    public static async Task SeedSignalRConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.SignalRConfigurations.AnyAsync())
        {
            logger?.LogDebug("SignalR configuration already exists, skipping seed");
            return;
        }

        var config = new SignalRConfiguration
        {
            MaxConnectionsPerUser = 10,
            MaxAdminConnections = 20,
            ConnectionActivityTimeoutMinutes = 30,
            ScraperHubMaxMessagesPerMinute = 1000,
            PriceUpdateThrottleSeconds = 30,
            ScraperStatusThrottleSeconds = 2,
            RecommendationCacheMinutes = 5,
            SignificantPriceChangeThreshold = 0.05m,
            PriceUpdateCircuitBreakerThreshold = 5,
            PriceUpdateCircuitBreakerTimeoutMinutes = 1,
            MaxIdempotencyKeys = 10000,
            IdempotencyKeyTtlMinutes = 60,
            IdempotencyKeyCleanupMinutes = 2,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.SignalRConfigurations.AddAsync(config);
        await context.SaveChangesAsync();
        logger?.LogInformation("Seeded SignalR configuration");
    }

    /// <summary>
    /// Seeds market analysis configuration with default values.
    /// </summary>
    public static async Task SeedMarketAnalysisConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.MarketAnalysisConfigurations.AnyAsync())
        {
            logger?.LogDebug("Market analysis configuration already exists, skipping seed");
            return;
        }

        var config = new MarketAnalysisConfiguration
        {
            SignificantPriceDropPercent = 5m,
            HotDealThreshold = 85m,
            DaysOnMarketScoringDivisor = 3m,
            MinimumSimilarityThreshold = 60m,
            HighSimilarityThreshold = 85m,
            MaxComparablesPerListing = 10,
            SemanticSearchMinSimilarity = 0.3m,
            DefaultDownPaymentPercent = 0.20m,
            DefaultInterestRate = 0.065m,
            DefaultLoanTermYears = 15,
            MinInteractionsPerUser = 3,
            MinInteractionsPerBoat = 2,
            CollaborativeMinSimilarity = 0.1m,
            MaxSimilaritiesPerEntity = 50,
            SimilarityExpirationDays = 7,
            ApprovalsForTrustedUser = 3,
            HighQualitySubmissionThreshold = 0.7m,
            MinPatternsForExtractionRule = 3,
            MinExtractionRuleConfidence = 0.6m,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.MarketAnalysisConfigurations.AddAsync(config);
        await context.SaveChangesAsync();
        logger?.LogInformation("Seeded market analysis configuration");
    }

    /// <summary>
    /// Seeds cache configuration with default values.
    /// </summary>
    public static async Task SeedCacheConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.CacheConfigurations.AnyAsync())
        {
            logger?.LogDebug("Cache configuration already exists, skipping seed");
            return;
        }

        var config = new CacheConfiguration
        {
            LlmConfigCacheMinutes = 5,
            SubscriptionLimitsCacheMinutes = 1,
            AdminSubscriptionCacheMinutes = 5,
            DatabaseConfigCacheMinutes = 5,
            IpGeolocationCacheHours = 24,
            BoatDiscoveryCacheHours = 1,
            PasswordBreachCacheHours = 1,
            RecommendationHubCacheMinutes = 15,
            RecommendationMemoryCacheMinutes = 10,
            RecommendationRedisCacheHours = 1,
            LlmMarketContextCacheMinutes = 15,
            LlmRecommendationInsightsCacheMinutes = 10,
            LlmAiAnalysisCacheHours = 1,
            LlmBoatResearchCacheHours = 24,
            LlmDefaultCacheMinutes = 30,
            SecurityMetricsCacheHours = 24,
            MfaSetupSecretCacheMinutes = 10,
            MfaChallengeCacheMinutes = 5,
            MfaFailureCacheHours = 1,
            JobStatisticsCacheMinutes = 5,
            RateLimitStatsCacheHours = 1,
            SemanticConfigCacheHours = 24,
            ScraperStatusCacheMinutes = 1,
            ScraperHealthCacheMinutes = 15,
            PriceUpdateTimestampCacheMinutes = 10,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.CacheConfigurations.AddAsync(config);
        await context.SaveChangesAsync();
        logger?.LogInformation("Seeded cache configuration");
    }

    /// <summary>
    /// Seeds alert polling configuration with default values.
    /// </summary>
    public static async Task SeedAlertPollingConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.AlertPollingConfigurations.AnyAsync())
        {
            logger?.LogDebug("Alert polling configuration already exists, skipping seed");
            return;
        }

        var config = new AlertPollingConfiguration
        {
            PriceAlertCheckIntervalMinutes = 5,
            UserAlertCheckIntervalMinutes = 5,
            SmartAlertCheckIntervalMinutes = 15,
            AlertTriggerCheckIntervalMinutes = 5,
            PriceAlertStartupDelaySeconds = 30,
            UserAlertStartupDelaySeconds = 30,
            SmartAlertStartupDelaySeconds = 60,
            AlertTriggerStartupDelaySeconds = 10,
            DigestBatchIntervalMinutes = 1,
            DigestStartupDelayMinutes = 1,
            DigestErrorRetryMinutes = 5,
            ScraperHealthCheckIntervalMinutes = 15,
            ScraperHealthErrorRetryMinutes = 5,
            HeartbeatCheckIntervalMinutes = 1,
            HeartbeatStaleThresholdMinutes = 5,
            HeartbeatStartupDelaySeconds = 30,
            HeartbeatWarningThresholdMinutes = 10,
            QualityMonitoringIntervalMinutes = 30,
            QualityAlertCooldownMinutes = 5,
            QualityMonitoringMaxEventsInQueue = 1000,
            QualityMonitoringMaxPerCycle = 100,
            MetricsAggregationIntervalMinutes = 1,
            RateLimitStatsIntervalMinutes = 1,
            LogMetricsAggregationIntervalMinutes = 1,
            StatusPollingStartDelaySeconds = 30,
            StatusPollingIntervalSeconds = 10,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.AlertPollingConfigurations.AddAsync(config);
        await context.SaveChangesAsync();
        logger?.LogInformation("Seeded alert polling configuration");
    }

    /// <summary>
    /// Seeds authentication configuration with default values.
    /// </summary>
    public static async Task SeedAuthenticationConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.AuthenticationConfigurations.AnyAsync())
        {
            logger?.LogDebug("Authentication configuration already exists, skipping seed");
            return;
        }

        var config = new AuthenticationConfiguration
        {
            AccessTokenExpirationMinutes = 30,
            RefreshTokenExpirationDays = 7,
            RememberMeTokenExpirationDays = 30,
            TokenClockSkewMinutes = 5,
            TokenTimeWindowHours = 1,
            ExtendedTokenWindowHours = 24,
            TotpStepSeconds = 30,
            TotpDigits = 6,
            RecoveryCodeCount = 10,
            MaxMfaFailedAttempts = 5,
            MfaLockoutMinutes = 15,
            MfaCodeValidityMinutes = 5,
            MaxMfaVerificationAttempts = 3,
            DefaultLockoutMinutes = 30,
            MaxFailedAccessAttempts = 5,
            LoginHistoryRetentionHours = 720,
            SuspiciousActivityWindowMinutes = 1,
            FailedAttemptWindowMinutes = 15,
            IpRateLimitWindowMinutes = 5,
            SecurityDashboardLookbackHours = 1,
            SecurityEventAggregationHours = 1,
            MaxReasonableTravelSpeedKmh = 1200.0,
            MaxRateLimitViolations = 5,
            DefaultRequestsPerMinute = 1000,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.AuthenticationConfigurations.AddAsync(config);
        await context.SaveChangesAsync();
        logger?.LogInformation("Seeded authentication configuration");
    }

    /// <summary>
    /// Seeds external service configuration with default values.
    /// </summary>
    public static async Task SeedExternalServiceConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.ExternalServiceConfigurations.AnyAsync())
        {
            logger?.LogDebug("External service configuration already exists, skipping seed");
            return;
        }

        var config = new ExternalServiceConfiguration
        {
            NominatimBaseUrl = "https://nominatim.openstreetmap.org/",
            NominatimRequestIntervalMs = 1100,
            IpApiBaseUrl = "http://ip-api.com/",
            IpApiRequestIntervalMs = 1400,
            SailboatDataUrl = "https://sailboatdata.com/",
            YachtSurveyUrl = "https://www.yachtsurvey.com/",
            BluewaterBoatsUrl = "https://bluewaterboats.org/",
            SailingMagazineUrl = "https://www.sailingmagazine.net/",

            DefaultRequestTimeoutSeconds = 30,
            GeocodingTimeoutSeconds = 10,
            IpGeolocationTimeoutSeconds = 10,
            BoatDataScrapingTimeoutSeconds = 30,
            HealthCheckTimeoutSeconds = 5,
            ServiceDiscoveryTimeoutSeconds = 15,
            ServiceReadinessPollSeconds = 5,
            DefaultServiceReadyTimeoutMinutes = 2,
            ServiceEndpointCacheMinutes = 5,
            ServiceStatusUnknownThresholdMinutes = 10,
            TravelMealCostDollars = 15m,
            HoursBetweenMeals = 4,
            MaxDrivingHoursPerDay = 8,
            DailyTripHoursWithStops = 10,
            HoursPerStop = 2,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.ExternalServiceConfigurations.AddAsync(config);
        await context.SaveChangesAsync();
        logger?.LogInformation("Seeded external service configuration");
    }

    /// <summary>
    /// Seeds scraping behavior configuration with default values.
    /// </summary>
    public static async Task SeedScrapingBehaviorConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.ScrapingBehaviorConfigurations.AnyAsync())
        {
            logger?.LogDebug("Scraping behavior configuration already exists, skipping seed");
            return;
        }

        var config = new ScrapingBehaviorConfiguration
        {
            DefaultPageTimeoutMs = 60000,
            BoatDataPageTimeoutMs = 90000,
            DiscoveryPageTimeoutMs = 60000,
            ListingPageTimeoutMs = 45000,
            ShortPageTimeoutMs = 30000,
            MinRequestDelayMs = 1000,
            MaxRequestDelayMs = 3000,
            PageNavigationDelayMs = 2000,
            ShortDelayMs = 500,
            DiscoveryDelayMs = 1500,
            TemplateMaxPages = 50,
            TemplateMinDelayMs = 3000,
            TemplateMaxDelayMs = 6000,
            SessionRotationInterval = 25,
            DefaultRequestsPerMinute = 30,
            DefaultItemsPerMinute = 30,
            DefaultScrapeTimeSeconds = 30,
            MinValidYear = 1950,
            MaxValidLength = 200,
            QualityFlagMissingFieldCount = 5,
            QualityFlagMinScore = 70,
            MaxConcurrentImageDownloads = 5,
            MaxImageSizeBytes = 10485760,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.ScrapingBehaviorConfigurations.AddAsync(config);
        await context.SaveChangesAsync();
        logger?.LogInformation("Seeded scraping behavior configuration");
    }

    /// <summary>
    /// Seeds the single-row anti-bot configuration with production defaults.
    /// All knobs for the anti-bot fetch pipeline (rate limiting, circuit
    /// breaker, session TTLs, timeout multipliers, protected domains,
    /// current UAs) live here — nothing in the scraper code is allowed
    /// to hard-code these.
    /// </summary>
    public static async Task SeedAntiBotConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.AntiBotConfigurations.AnyAsync())
        {
            logger?.LogDebug("Anti-bot configuration already exists, skipping seed");
            return;
        }

        // AntiBotConfiguration class defines all defaults via property
        // initializers — instantiating gives us the seeded values so
        // there's a single source of truth.
        var config = new AntiBotConfiguration
        {
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.AntiBotConfigurations.AddAsync(config);
        await context.SaveChangesAsync();
        logger?.LogInformation("Seeded anti-bot configuration");
    }
}
