using Microsoft.AspNetCore.SignalR;
using Polly;
using SailNexus.Constants;
using SailNexus.Engines.Abstract;
using SailNexus.Engines.Concrete;
using SailNexus.Hubs;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Concrete;
using SailNexus.Monitoring;
using SailNexus.Repositories.Abstract;
using SailNexus.Repositories.Concrete;
using SailNexus.Services;
using SailNexus.Services.ABTesting;
using SailNexus.Services.Boats;
using SailNexus.Services.Audit;
using SailNexus.Services.Configuration;
using SailNexus.Services.DataQuality;
using SailNexus.Services.Enrichment;
using SailNexus.Services.Export;
using SailNexus.Services.Extraction;
using SailNexus.Services.Integration;
using SailNexus.Services.LlmTemplates;
using SailNexus.Services.Location;
using SailNexus.Services.Notifications;
using SailNexus.Services.Scheduling;
using SailNexus.Services.Scheduling.BackgroundJobs;
using SailNexus.Services.Scrapers;
using SailNexus.Services.Search;
using SailNexus.Services.Semantic;
using SailNexus.Services.Users;

namespace SailNexus.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Reject POST/PUT/PATCH requests with empty/null bodies up front (T-0280).
        // Registered globally via MvcOptions so individual controllers don't need
        // to opt in. See SailNexus.Filters.RequireNonEmptyBodyFilter.
        services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(options =>
        {
            options.Filters.Add<SailNexus.Filters.RequireNonEmptyBodyFilter>();

            // T-0313 — push a logging scope of {Action, UserId} around every
            // controller action so structured logs always carry the action
            // identity alongside the wave-27 T-0314 CorrelationId scope.
            options.Filters.Add<SailNexus.Filters.ControllerLoggingScopeFilter>();
        });

        // T-0294 — SignalR backpressure: per-connection 100 msg/s token
        // bucket + 50-slot per-method LATEST-wins ring buffer for high-
        // frequency hubs (ScraperHub, PriceUpdateHub, SemanticIntelligenceHub).
        // Must precede AddSignalR(...) in Program.cs for the hub-lifetime-
        // manager decorator to win the open-generic registration.
        services.AddSignalRBackpressure();

        services.AddScoped<IBoatRepository, BoatRepository>();
        services.AddScoped<IImageRepository, ImageRepository>();
        services.AddScoped<IScraperRepository, ScraperRepository>();
        services.AddScoped<IScraperConfigurationRepository, ScraperConfigurationRepository>();
        services.AddScoped<IScraperTemplateRepository, ScraperTemplateRepository>();
        services.AddScoped<IListingRepository, ListingRepository>();
        services.AddScoped<IPriceHistoryRepository, PriceHistoryRepository>();
        services.AddScoped<IScraperRunRepository, SailNexus.Repositories.Concrete.ScraperRunRepository>();
        services.AddScoped<IScraperActivityLogRepository, ScraperActivityLogRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IScraperAlertsRepository, ScraperAlertsRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<IScheduleRepository, ScheduleRepository>();
        services.AddScoped<ISavedSearchRepository, SavedSearchRepository>();
        services.AddScoped<IUserDeviceRepository, UserDeviceRepository>();
        services.AddScoped<IUserPreferencesRepository, UserPreferencesRepository>();
        services.AddScoped<ILlmTemplateRepository, LlmTemplateRepository>();
        services.AddScoped<IMarketAnalysisRepository, MarketAnalysisRepository>();
        services.AddScoped<IMarinaRepository, MarinaRepository>();

        services.AddScoped<ISemanticAnalysisRepository, SemanticAnalysisRepository>();
        services.AddScoped<ISemanticClusterRepository, SemanticClusterRepository>();
        services.AddScoped<ISemanticClusterItemRepository, SemanticClusterItemRepository>();
        services.AddScoped<IMarketIntelligenceRepository, MarketIntelligenceRepository>();
        services.AddScoped<ISemanticRecommendationRepository, SemanticRecommendationRepository>();
        services.AddScoped<ISemanticRecommendationItemRepository, SemanticRecommendationItemRepository>();
        services.AddScoped<IAdaptiveLearningRepository, AdaptiveLearningRepository>();
        services.AddScoped<IAdaptiveLearningRuleRepository, AdaptiveLearningRuleRepository>();

        services.AddScoped<IExtractionPipelineCaptureRepository, ExtractionPipelineCaptureRepository>();
        services.AddScoped<IDomReplayCaptureRepository, DomReplayCaptureRepository>();
        services.AddScoped<IExtractionReviewRepository, ExtractionReviewRepository>();
        services.AddScoped<IExtractionFeedbackRepository, ExtractionFeedbackRepository>();
        services.AddScoped<IExtractionRuleRepository, ExtractionRuleRepository>();

        services.AddScoped<IModelComparisonRunRepository, ModelComparisonRunRepository>();
        services.AddScoped<SailNexus.Services.ModelLab.IModelLabSourceService, SailNexus.Services.ModelLab.ModelLabSourceService>();
        services.AddScoped<SailNexus.Services.ModelLab.IModelLabRunService, SailNexus.Services.ModelLab.ModelLabRunService>();
        services.AddScoped<SailNexus.Services.ModelLab.IModelLabBatchService, SailNexus.Services.ModelLab.ModelLabBatchService>();
        services.AddScoped<SailNexus.Services.ModelLab.IModelLabCallbackService, SailNexus.Services.ModelLab.ModelLabCallbackService>();
        services.AddScoped<SailNexus.Services.ModelLab.IModelLabLiveBroadcaster, SailNexus.Services.ModelLab.ModelLabLiveBroadcaster>();

        services.AddSingleton<SailNexus.Services.Integration.IPythonScraperHttpClient, SailNexus.Services.Integration.PythonScraperHttpClient>();

        services.AddScoped<IUrlExclusionRuleRepository, UrlExclusionRuleRepository>();
        services.AddScoped<SailNexus.Services.UrlClassification.IUrlExclusionService, SailNexus.Services.UrlClassification.UrlExclusionService>();

        services.AddScoped<IUrlClassificationPatternRepository, UrlClassificationPatternRepository>();
        services.AddScoped<SailNexus.Services.UrlClassification.IUrlPatternLearningService, SailNexus.Services.UrlClassification.UrlPatternLearningService>();

        services.AddScoped<IPromotedFixtureRepository, PromotedFixtureRepository>();

        services.AddScoped<IBoatMatchingRepository, BoatMatchingRepository>();
        services.AddScoped<IEnrichmentStageRunRepository, EnrichmentStageRunRepository>();
        services.AddScoped<IDocumentationRepository, DocumentationRepository>();

        services.Configure<PythonScraperServiceOptions>(configuration.GetSection(ConfigurationKeys.PythonScraperService));
        services.Configure<SailNexus.Models.Configuration.WatchedBoatRescrapeSettings>(configuration.GetSection(ConfigurationKeys.WatchedBoatRescrape));

        // Feature flags: DB-backed, audited, hot-reloadable. The hosted service
        // hydrates the in-memory cache after migrations apply at host startup.
        services.AddSingleton<SailNexus.Services.FeatureFlags.FeatureFlagBroadcaster>();
        services.AddSingleton<SailNexus.Services.FeatureFlags.IFeatureFlagService, SailNexus.Services.FeatureFlags.FeatureFlagService>();
        services.AddHostedService<SailNexus.Services.FeatureFlags.FeatureFlagStartupHostedService>();

        // Cross-cutting boot-phase coordination. Singleton so the boot
        // timestamp is captured once at host startup and signals are visible
        // to every consumer in the process. See Infrastructure/Boot/IBootGate.cs.
        services.Configure<SailNexus.Infrastructure.Boot.BootGateOptions>(
            configuration.GetSection(SailNexus.Infrastructure.Boot.BootGateOptions.SectionName));
        services.AddSingleton<SailNexus.Infrastructure.Boot.IBootGate, SailNexus.Infrastructure.Boot.BootGate>();

        services.AddScoped<IGeoSpatialEngine, GeoSpatialEngine>();
        services.AddScoped<IDocumentationEngine, DocumentationEngine>();
        services.AddScoped<IRecommendationEngine, RecommendationEngine>();
        services.AddScoped<IDealAnalysisEngine, DealAnalysisEngine>();
        services.AddScoped<IBlueWaterRatingEngine, BlueWaterRatingEngine>();
        services.AddScoped<ILLMEngine, LLMEngine>();
        services.AddScoped<IScraperDataEngine, ScraperDataEngine>();
        services.AddScoped<IDataQualityEngine, DataQualityEngine>();
        services.AddScoped<IBoatMatchingEngine, BoatMatchingEngine>();
        services.AddScoped<IScheduleEngine, ScheduleEngine>();
        services.AddScoped<IFinancingEngine, FinancingEngine>();
        services.AddScoped<SailNexus.Services.Boats.IListingAnalysisOrchestrator, SailNexus.Services.Boats.ListingAnalysisOrchestrator>();
        services.AddScoped<SailNexus.Services.Boats.IAnalysisProgressBroadcaster, SailNexus.Services.Boats.AnalysisProgressBroadcaster>();
        services.AddScoped<SailNexus.Jobs.ListingAnalysisComponentJob>();
        services.AddScoped<SailNexus.Jobs.ListingAnalysisSweepJob>();
        services.AddScoped<IScraperAlertsEngine, ScraperAlertsEngine>();
        services.AddScoped<IWatchedBoatPriorityEngine, WatchedBoatPriorityEngine>();

        // T-0688 Wave F: the legacy ConfigurationManager god-class /
        // IConfigurationManager god-interface have been replaced by narrow
        // per-concern managers from two parallel sub-slices.
        //   sub-slice 1 (LLM family): Managers.Abstract.Configuration.Llm.*
        //   sub-slice 2 (Config family): Managers.Abstract.Configuration.*
        // The shared Python reload notifier sits in the Config-family
        // namespace but every other narrow manager (Config-family and LLM-
        // family alike) depends on it to fire the hot-reload webhook.
        services.AddScoped<Managers.Abstract.Configuration.IPythonConfigReloadNotifier,
            Managers.Concrete.Configuration.PythonConfigReloadNotifier>();
        // Sub-slice 1 — LLM family (8).
        services.AddScoped<Managers.Abstract.Configuration.Llm.ILlmConfigurationManager,
            Managers.Concrete.Configuration.Llm.LlmConfigurationManager>();
        services.AddScoped<Managers.Abstract.Configuration.Llm.ILlmProviderManager,
            Managers.Concrete.Configuration.Llm.LlmProviderManager>();
        services.AddScoped<Managers.Abstract.Configuration.Llm.ILlmModelRouteManager,
            Managers.Concrete.Configuration.Llm.LlmModelRouteManager>();
        services.AddScoped<Managers.Abstract.Configuration.Llm.ILlmServerManager,
            Managers.Concrete.Configuration.Llm.LlmServerManager>();
        services.AddScoped<Managers.Abstract.Configuration.Llm.ILlmServerModelManager,
            Managers.Concrete.Configuration.Llm.LlmServerModelManager>();
        services.AddScoped<Managers.Abstract.Configuration.Llm.ILlmRequestLogManager,
            Managers.Concrete.Configuration.Llm.LlmRequestLogManager>();
        services.AddScoped<Managers.Abstract.Configuration.Llm.ILlmServerHealthLogManager,
            Managers.Concrete.Configuration.Llm.LlmServerHealthLogManager>();
        services.AddScoped<Managers.Abstract.Configuration.Llm.ILlmUsageRecordManager,
            Managers.Concrete.Configuration.Llm.LlmUsageRecordManager>();
        // Sub-slice 2 — Config family (10).
        services.AddScoped<Managers.Abstract.Configuration.IToolCallingConfigurationManager,
            Managers.Concrete.Configuration.ToolCallingConfigurationManager>();
        services.AddScoped<Managers.Abstract.Configuration.IImageProcessingConfigurationManager,
            Managers.Concrete.Configuration.ImageProcessingConfigurationManager>();
        services.AddScoped<Managers.Abstract.Configuration.IAntiBotConfigurationManager,
            Managers.Concrete.Configuration.AntiBotConfigurationManager>();
        services.AddScoped<Managers.Abstract.Configuration.IScrapingBehaviorConfigurationManager,
            Managers.Concrete.Configuration.ScrapingBehaviorConfigurationManager>();
        services.AddScoped<Managers.Abstract.Configuration.IScraperServiceConfigurationManager,
            Managers.Concrete.Configuration.ScraperServiceConfigurationManager>();
        services.AddScoped<Managers.Abstract.Configuration.IServiceUrlConfigurationManager,
            Managers.Concrete.Configuration.ServiceUrlConfigurationManager>();
        services.AddScoped<Managers.Abstract.Configuration.IProxyProviderConfigurationManager,
            Managers.Concrete.Configuration.ProxyProviderConfigurationManager>();
        services.AddScoped<Managers.Abstract.Configuration.IReliabilityConfigurationManager,
            Managers.Concrete.Configuration.ReliabilityConfigurationManager>();
        services.AddScoped<Managers.Abstract.Configuration.ISystemSettingsManager,
            Managers.Concrete.Configuration.SystemSettingsManager>();
        services.AddScoped<Managers.Abstract.Configuration.IConfigurationImportExportManager,
            Managers.Concrete.Configuration.ConfigurationImportExportManager>();
        // Image manager (T-0688 image-trio split — old IImageManager god-interface
        // + ImageManager partial-class god replaced by five narrow managers).
        services.AddScoped<SailNexus.Managers.Abstract.Images.IListingImageQueryManager,
            SailNexus.Managers.Concrete.Images.ListingImageQueryManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Images.IListingImageProcessingManager,
            SailNexus.Managers.Concrete.Images.ListingImageProcessingManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Images.IListingImageRetryManager,
            SailNexus.Managers.Concrete.Images.ListingImageRetryManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Images.IListingImageAnalysisManager,
            SailNexus.Managers.Concrete.Images.ListingImageAnalysisManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Images.IBoatImageManager,
            SailNexus.Managers.Concrete.Images.BoatImageManager>();
        // T-0688 Wave G: BoatListingsManager god-class → 10 narrow managers.
        services.AddScoped<Managers.Abstract.Boats.IBoatListingSearchManager,
            Managers.Concrete.Boats.BoatListingSearchManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatListingDetailsManager,
            Managers.Concrete.Boats.BoatListingDetailsManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatListingAIAnalysisManager,
            Managers.Concrete.Boats.BoatListingAIAnalysisManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatListingComparisonManager,
            Managers.Concrete.Boats.BoatListingComparisonManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatListingLifecycleManager,
            Managers.Concrete.Boats.BoatListingLifecycleManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatListingRecommendationsManager,
            Managers.Concrete.Boats.BoatListingRecommendationsManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatListingDealAnalysisManager,
            Managers.Concrete.Boats.BoatListingDealAnalysisManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatListingFavoritesManager,
            Managers.Concrete.Boats.BoatListingFavoritesManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatListingFavoriteAlertsManager,
            Managers.Concrete.Boats.BoatListingFavoriteAlertsManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatListingMarketManager,
            Managers.Concrete.Boats.BoatListingMarketManager>();
        services.AddScoped<IUserManager, UserManager>();
        services.AddScoped<IScraperAlertsManager, ScraperAlertsManager>();
        services.AddScoped<IDashboardManager, DashboardManager>();
        services.AddScoped<Managers.Abstract.Support.IContactManager,
            Managers.Concrete.Support.ContactManager>();

        // Outbox: scoped publisher writes domain events via the caller's DbContext,
        // singleton notifier wakes the matcher service on SaveChanges.
        services.AddScoped<
            SailNexus.Services.DomainEvents.ICatalogDomainEventPublisher,
            SailNexus.Services.DomainEvents.CatalogDomainEventPublisher>();
        services.AddSingleton<
            SailNexus.Services.DomainEvents.IOutboxNotifier,
            SailNexus.Services.DomainEvents.OutboxNotifier>();

        services.AddSingleton<
            SailNexus.Services.Alerts.IPreferenceResolver,
            SailNexus.Services.Alerts.PreferenceResolver>();

        // Match strategies are resolved as IEnumerable<IAlertMatchStrategy>;
        // scoped because each takes a scoped DbContext.
        services.AddScoped<
            SailNexus.Services.Alerts.Matchers.IAlertMatchStrategy,
            SailNexus.Services.Alerts.Matchers.BoatWatchMatchStrategy>();
        services.AddScoped<
            SailNexus.Services.Alerts.Matchers.IAlertMatchStrategy,
            SailNexus.Services.Alerts.Matchers.SavedSearchWatchMatchStrategy>();
        services.AddScoped<
            SailNexus.Services.Alerts.Matchers.IAlertMatchStrategy,
            SailNexus.Services.Alerts.Matchers.SimilarBoatWatchMatchStrategy>();
        services.AddScoped<
            SailNexus.Services.Alerts.Matchers.IAlertMatchStrategy,
            SailNexus.Services.Alerts.Matchers.DealWatchMatchStrategy>();
        services.AddScoped<
            SailNexus.Services.Alerts.Matchers.IAlertMatchStrategy,
            SailNexus.Services.Alerts.Matchers.MarketWatchMatchStrategy>();
        services.AddScoped<
            SailNexus.Services.Alerts.Matchers.IAlertMatchStrategy,
            SailNexus.Services.Alerts.Matchers.DreamBoatWatchMatchStrategy>();

        // Channel adapters are resolved as IEnumerable<INotificationChannelAdapter>.
        services.AddScoped<
            SailNexus.Services.Alerts.Channels.INotificationChannelAdapter,
            SailNexus.Services.Alerts.Channels.InboxChannelAdapter>();
        services.AddScoped<
            SailNexus.Services.Alerts.Channels.INotificationChannelAdapter,
            SailNexus.Services.Alerts.Channels.EmailChannelAdapter>();
        services.AddScoped<
            SailNexus.Services.Alerts.Channels.INotificationChannelAdapter,
            SailNexus.Services.Alerts.Channels.PushChannelAdapter>();
        services.AddScoped<
            SailNexus.Services.Alerts.Channels.INotificationChannelAdapter,
            SailNexus.Services.Alerts.Channels.SmsChannelAdapter>();

        services.AddScoped<
            SailNexus.Services.Notifications.IWebPushService,
            SailNexus.Services.Notifications.WebPushService>();

        // One-shot startup probe that logs Web Push readiness — without this,
        // a fresh install silently skips every push send.
        services.AddHostedService<SailNexus.Services.Notifications.WebPushReadinessHostedService>();

        services.AddScoped<
            SailNexus.Services.Alerts.Channels.IChannelConfigResolver,
            SailNexus.Services.Alerts.Channels.ChannelConfigResolver>();

        // Both gate internally on the AlertSystemEnabled feature flag.
        services.AddHostedService<SailNexus.Services.Alerts.AlertMatcherBackgroundService>();
        services.AddHostedService<SailNexus.Services.Alerts.NotificationDispatcherBackgroundService>();

        services.AddScoped<
            SailNexus.Managers.Abstract.IAlertSubscriptionManager,
            SailNexus.Managers.Concrete.AlertSubscriptionManager>();

        // Every IJourneyEventCollector in this assembly is auto-registered scoped
        // so it shares the request-scoped DbContext with the manager.
        services.AddScoped<IJourneyManager, JourneyManager>();
        services.AddScoped<Managers.Concrete.Journey.JourneyStageCalculator>();
        services.AddScoped<Managers.Concrete.Journey.JourneyMilestoneCalculator>();
        services.AddScoped<Managers.Concrete.Journey.JourneyInsightsCalculator>();
        services.AddScoped<Managers.Concrete.Journey.JourneyThreadBuilder>();
        services.AddScoped<Services.Journey.IJourneyLiveBroadcaster, Services.Journey.JourneyLiveBroadcaster>();
        services.AddScoped<Services.Journey.IJourneySnapshotManager, Services.Journey.JourneySnapshotManager>();
        // W8-5: in-memory collector-result cache; singleton so the per-user
        // CancellationTokenSource invalidation works across requests.
        services.AddSingleton<Services.Journey.JourneyEventCache>();
        services.AddSingleton<Services.Journey.IJourneyEventCache>(
            sp => sp.GetRequiredService<Services.Journey.JourneyEventCache>());
        // W8-4: periodic janitor for VoyageSnapshot rows past their TTL + grace.
        services.AddHostedService<Services.Journey.VoyageSnapshotCleanupService>();
        foreach (var collectorType in typeof(Managers.Concrete.Journey.Collectors.IJourneyEventCollector).Assembly
                     .GetTypes()
                     .Where(t => typeof(Managers.Concrete.Journey.Collectors.IJourneyEventCollector).IsAssignableFrom(t)
                                 && t is { IsClass: true, IsAbstract: false }))
        {
            services.AddScoped(typeof(Managers.Concrete.Journey.Collectors.IJourneyEventCollector), collectorType);
        }

        // Mirrors the Journey block — scoped per-request, live updates reuse
        // NotificationHub per-user groups. The IAtlasIndexingService HttpClient
        // is registered further down with the other Python bridge clients.
        //
        // T-0688: the legacy IAtlasManager / AtlasManager god-class
        // (partials in Sub/) was split into six narrow interfaces +
        // impls plus a shared IAtlasProgressionWriter for streak/rank/
        // pillar-rollup plumbing. AtlasController takes the narrowest
        // interface for each route.
        services.AddScoped<SailNexus.Managers.Abstract.Atlas.IAtlasPillarManager,
            Managers.Concrete.Atlas.AtlasPillarManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Atlas.IAtlasEntryManager,
            Managers.Concrete.Atlas.AtlasEntryManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Atlas.IAtlasGlossaryManager,
            Managers.Concrete.Atlas.AtlasGlossaryManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Atlas.IAtlasProgressManager,
            Managers.Concrete.Atlas.AtlasProgressManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Atlas.IAtlasQuizManager,
            Managers.Concrete.Atlas.AtlasQuizManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Atlas.IAtlasHistoryManager,
            Managers.Concrete.Atlas.AtlasHistoryManager>();
        services.AddScoped<Managers.Concrete.Atlas.IAtlasProgressionWriter,
            Managers.Concrete.Atlas.AtlasProgressionWriter>();
        services.AddScoped<Managers.Concrete.Atlas.AtlasProgressionEngine>();
        services.AddScoped<Services.Atlas.IAtlasLiveBroadcaster, Services.Atlas.AtlasLiveBroadcaster>();
        // Idempotent content seed — populates codex entries, glossary terms,
        // and quizzes if missing. Swallows exceptions so boot isn't blocked.
        // Registered as a singleton too so the E2E test-fixtures surface can
        // re-run the same seed after a database reset wiped the corpus.
        services.AddSingleton<Services.Atlas.AtlasContentSeedRunner>();
        services.AddHostedService(sp => sp.GetRequiredService<Services.Atlas.AtlasContentSeedRunner>());
        services.AddScoped<SailNexus.Jobs.Atlas.IndexAtlasEntryJob>();

        // T-0688: legacy IAdminManager / AdminManager god-class split into
        // three narrow interfaces (analytics dashboard reads, audit reads +
        // maintenance, single-method audit writer). Every caller depends on
        // the narrowest interface it needs — no facade.
        services.AddScoped<SailNexus.Managers.Abstract.Admin.IAdminAnalyticsManager,
            SailNexus.Managers.Concrete.Admin.AdminAnalyticsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Admin.IAdminAuditManager,
            SailNexus.Managers.Concrete.Admin.AdminAuditManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Admin.IAdminAuditWriter,
            SailNexus.Managers.Concrete.Admin.AdminAuditWriter>();
        services.AddScoped<IAdminUserManager, AdminUserManager>();
        services.AddScoped<IAdminHealthManager, AdminHealthManager>();
        services.AddScoped<IHealthManager, HealthManager>();

        // Market Map feature
        services.AddScoped<SailNexus.Managers.Abstract.IMarketMapManager, SailNexus.Managers.Concrete.MarketMap.MarketMapManager>();

        // Idempotency: prefer Redis when IConnectionMultiplexer is registered,
        // otherwise fall back to in-process for unit tests / dev without Redis.
        // The factory inspects the service provider so a missing multiplexer
        // doesn't fail composition.
        services.AddSingleton<SailNexus.Services.Idempotency.IIdempotencyService>(sp =>
        {
            var multiplexer = sp.GetService<StackExchange.Redis.IConnectionMultiplexer>();
            if (multiplexer is not null)
            {
                return new SailNexus.Services.Idempotency.RedisIdempotencyService(
                    multiplexer,
                    sp.GetRequiredService<ILogger<SailNexus.Services.Idempotency.RedisIdempotencyService>>());
            }
            return new SailNexus.Services.Idempotency.InMemoryIdempotencyService();
        });

        services.AddSingleton<IDatabaseConfigurationProvider, DatabaseConfigurationProvider>();
        services.AddSingleton<IBoatMakeProvider, BoatMakeProvider>();

        // Live in-process snapshot of SystemSettings + scraper concurrency gate.
        // Hydrated on startup by SystemSettingsLiveStoreInitializer and updated
        // in-process on save so the gate and Polly policies react without restart.
        services.AddSingleton<ISystemSettingsLiveStore, SystemSettingsLiveStore>();
        services.AddSingleton<IScraperConcurrencyGate, ScraperConcurrencyGate>();
        services.AddHostedService<SystemSettingsLiveStoreInitializer>();
        services.AddScoped<IListingManager, ListingManager>();
        services.AddScoped<SailNexus.Services.Market.IMarketStatisticsCalculator, SailNexus.Services.Market.MarketStatisticsCalculator>();
        services.AddScoped<SailNexus.Services.Market.IMarketNarrativeClient, SailNexus.Services.Market.MarketNarrativeClient>();
        services.AddScoped<SailNexus.Services.Market.IMarketContextService, SailNexus.Services.Market.MarketContextService>();
        services.AddScoped<SailNexus.Services.Recommendations.ISwotBuilder, SailNexus.Services.Recommendations.SwotBuilder>();
        services.AddScoped<SailNexus.Services.Users.IUserPreferenceAggregationService, SailNexus.Services.Users.UserPreferenceAggregationService>();
        // RecommendationManager god-class split into 6 narrow managers (T-0688).
        // Each narrow manager takes only the helpers it actually uses; the
        // tightly-coupled scoring graph lives in internal helper services in
        // SailNexus.Managers.Concrete.Recommendations so every narrow manager
        // can compose only what it needs.
        services.AddScoped<SailNexus.Managers.Concrete.Recommendations.RecommendationPricingHelpers>();
        services.AddScoped<SailNexus.Managers.Concrete.Recommendations.RecommendationMarketTimingHelpers>();
        services.AddScoped<SailNexus.Managers.Concrete.Recommendations.RecommendationBehaviorHelpers>();
        services.AddScoped<SailNexus.Managers.Concrete.Recommendations.RecommendationSeasonalHelpers>();
        services.AddScoped<SailNexus.Managers.Concrete.Recommendations.RecommendationScoringHelpers>();
        services.AddScoped<SailNexus.Managers.Concrete.Recommendations.RecommendationDealHelpers>();
        services.AddScoped<SailNexus.Managers.Concrete.Recommendations.RecommendationAiHelpers>();
        services.AddScoped<SailNexus.Managers.Abstract.Recommendations.IPersonalizedRecommendationManager,
            SailNexus.Managers.Concrete.Recommendations.PersonalizedRecommendationManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Recommendations.IBoatSimilarityManager,
            SailNexus.Managers.Concrete.Recommendations.BoatSimilarityManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Recommendations.IDealQualityAnalyzer,
            SailNexus.Managers.Concrete.Recommendations.DealQualityAnalyzer>();
        services.AddScoped<SailNexus.Managers.Abstract.Recommendations.IInvestmentAnalyzer,
            SailNexus.Managers.Concrete.Recommendations.InvestmentAnalyzer>();
        services.AddScoped<SailNexus.Managers.Abstract.Recommendations.IMarketTrendsManager,
            SailNexus.Managers.Concrete.Recommendations.MarketTrendsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Recommendations.IUserPreferencesManager,
            SailNexus.Managers.Concrete.Recommendations.UserPreferencesManager>();
        // ScheduleManager god-class split into 14 narrow managers (T-0688).
        // Each new manager takes only the deps it actually uses.
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleJobCrudManager, SailNexus.Managers.Concrete.Schedule.ScheduleJobCrudManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleJobQueryManager, SailNexus.Managers.Concrete.Schedule.ScheduleJobQueryManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleJobExecutionManager, SailNexus.Managers.Concrete.Schedule.ScheduleJobExecutionManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleTemplateManager, SailNexus.Managers.Concrete.Schedule.ScheduleTemplateManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleConflictManager, SailNexus.Managers.Concrete.Schedule.ScheduleConflictManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleRecurrenceManager, SailNexus.Managers.Concrete.Schedule.ScheduleRecurrenceManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleAnalyticsManager, SailNexus.Managers.Concrete.Schedule.ScheduleAnalyticsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleHealthManager, SailNexus.Managers.Concrete.Schedule.ScheduleHealthManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleJobControlManager, SailNexus.Managers.Concrete.Schedule.ScheduleJobControlManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleBulkManager, SailNexus.Managers.Concrete.Schedule.ScheduleBulkManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleOptimizationManager, SailNexus.Managers.Concrete.Schedule.ScheduleOptimizationManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleConfigurationManager, SailNexus.Managers.Concrete.Schedule.ScheduleConfigurationManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleMaintenanceManager, SailNexus.Managers.Concrete.Schedule.ScheduleMaintenanceManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Schedule.IScheduleReportingManager, SailNexus.Managers.Concrete.Schedule.ScheduleReportingManager>();
        services.AddScoped<ISchedulingManager, SchedulingManager>();
        services.AddScoped<IScraperDataManager, ScraperDataManager>();
        services.AddScoped<IScraperConfigurationManager, ScraperConfigurationManager>();
        services.AddScoped<IScraperTemplateManager, ScraperTemplateManager>();
        // DocumentationManager god-class split into 12 narrow managers (T-0688).
        // Each new manager takes only the deps it actually uses.
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IBoatDocumentManager, SailNexus.Managers.Concrete.Documentation.BoatDocumentManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IMaintenanceRecordManager, SailNexus.Managers.Concrete.Documentation.MaintenanceRecordManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IMaintenanceScheduleManager, SailNexus.Managers.Concrete.Documentation.MaintenanceScheduleManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IInsuranceRecordManager, SailNexus.Managers.Concrete.Documentation.InsuranceRecordManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IRegistrationRecordManager, SailNexus.Managers.Concrete.Documentation.RegistrationRecordManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.ISurveyReportManager, SailNexus.Managers.Concrete.Documentation.SurveyReportManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.ISafetyComplianceManager, SailNexus.Managers.Concrete.Documentation.SafetyComplianceManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IBoatHistoryManager, SailNexus.Managers.Concrete.Documentation.BoatHistoryManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IBoatOwnershipManager, SailNexus.Managers.Concrete.Documentation.BoatOwnershipManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IDocumentationReportManager, SailNexus.Managers.Concrete.Documentation.DocumentationReportManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IDocumentationSearchManager, SailNexus.Managers.Concrete.Documentation.DocumentationSearchManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IDocumentationAlertsManager, SailNexus.Managers.Concrete.Documentation.DocumentationAlertsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IBulkDocumentManager, SailNexus.Managers.Concrete.Documentation.BulkDocumentManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Documentation.IDocumentVerificationManager, SailNexus.Managers.Concrete.Documentation.DocumentVerificationManager>();
        services.AddScoped<IBoatEnrichmentManager, BoatEnrichmentManager>();
        // T-0688 Wave G: BoatsManager god-class → 6 narrow managers.
        services.AddScoped<Managers.Abstract.Boats.IBoatModelQueryManager,
            Managers.Concrete.Boats.Models.BoatModelQueryManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatModelCrudManager,
            Managers.Concrete.Boats.Models.BoatModelCrudManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatModelComparisonManager,
            Managers.Concrete.Boats.Models.BoatModelComparisonManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatModelScrapingManager,
            Managers.Concrete.Boats.Models.BoatModelScrapingManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatModelCoverageManager,
            Managers.Concrete.Boats.Models.BoatModelCoverageManager>();
        services.AddScoped<Managers.Abstract.Boats.IBoatModelFavoritesManager,
            Managers.Concrete.Boats.Models.BoatModelFavoritesManager>();
        services.AddScoped<IMarketComparableManager, MarketComparableManager>();
        services.AddScoped<SailNexus.Utilities.IScraperConfigurationBuilder, SailNexus.Utilities.ScraperConfigurationBuilder>();
        services.AddScoped<SailNexus.Managers.Abstract.Admin.IAdminDatabaseDiagnosticsManager, SailNexus.Managers.Concrete.Admin.AdminDatabaseDiagnosticsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Admin.IAdminDatabaseResetManager, SailNexus.Managers.Concrete.Admin.AdminDatabaseResetManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Admin.IAdminDatabaseClearManager, SailNexus.Managers.Concrete.Admin.AdminDatabaseClearManager>();
        services.AddScoped<IInquiryManager, InquiryManager>();
        services.AddScoped<IDataQualityManager, DataQualityManager>();
        services.AddScoped<IExtractionReviewManager, ExtractionReviewManager>();
        // T-0688 Wave E: the IScraperCallbackManager god-interface
        // (Status/Semantic/Cancellation/Fixtures partials, 2538 LOC) was
        // split into five narrow services. Cross-narrow deps:
        //   * ScraperStatusCallbackService -> IScraperRunQueryService
        //     (DetectDataType resolution inside UpdateStatusAsync).
        //   * ScraperFixtureCallbackService -> IScraperStatusCallbackService
        //     (RecordErrorAsync funnels every error envelope through the
        //     normal failed-status path).
        // ScraperStatusCallbackService keeps a class-level static
        // ConcurrentDictionary<int, DateTime> for the 30-second
        // Clients.All broadcast grace window — survives the scoped
        // lifetime across per-message scopes.
        services.AddScoped<SailNexus.Managers.Abstract.Scrapers.IScraperRunQueryService,
            SailNexus.Managers.Concrete.Scrapers.Callbacks.ScraperRunQueryService>();
        services.AddScoped<SailNexus.Managers.Abstract.Scrapers.IScraperStatusCallbackService,
            SailNexus.Managers.Concrete.Scrapers.Callbacks.ScraperStatusCallbackService>();
        services.AddScoped<SailNexus.Managers.Abstract.Scrapers.IScraperSemanticCallbackService,
            SailNexus.Managers.Concrete.Scrapers.Callbacks.ScraperSemanticCallbackService>();
        services.AddScoped<SailNexus.Managers.Abstract.Scrapers.IScraperRunCancellationService,
            SailNexus.Managers.Concrete.Scrapers.Callbacks.ScraperRunCancellationService>();
        services.AddScoped<SailNexus.Managers.Abstract.Scrapers.IScraperFixtureCallbackService,
            SailNexus.Managers.Concrete.Scrapers.Callbacks.ScraperFixtureCallbackService>();
        services.AddScoped<IScraperErrorBoundaryManager, ScraperErrorBoundaryManager>();
        services.AddScoped<IScrapingProfileManager, ScrapingProfileManager>();
        services.AddScoped<IWatchedBoatRescrapeManager, WatchedBoatRescrapeManager>();

        // T-0688: SemanticIntelligenceManager god-class (5919 LOC, ~70 methods,
        // 14 partials) split into 14 narrow managers + 2 internal helpers.
        // Each manager takes only the dependencies it actually uses.
        services.AddScoped<SailNexus.Managers.Concrete.Semantic.Internal.ISemanticResultPersistence,
            SailNexus.Managers.Concrete.Semantic.Internal.SemanticResultPersistence>();
        services.AddScoped<SailNexus.Managers.Concrete.Semantic.Internal.ISemanticPoller,
            SailNexus.Managers.Concrete.Semantic.Internal.SemanticPoller>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticCallbacksManager,
            SailNexus.Managers.Concrete.Semantic.SemanticCallbacksManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticAnalysisOrchestrator,
            SailNexus.Managers.Concrete.Semantic.SemanticAnalysisOrchestrator>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticAnalysisLifecycle,
            SailNexus.Managers.Concrete.Semantic.SemanticAnalysisLifecycle>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticConfigurationManager,
            SailNexus.Managers.Concrete.Semantic.SemanticConfigurationManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticReadinessManager,
            SailNexus.Managers.Concrete.Semantic.SemanticReadinessManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.IAdaptiveLearningConfigurationManager,
            SailNexus.Managers.Concrete.Semantic.AdaptiveLearningConfigurationManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticDataOpsManager,
            SailNexus.Managers.Concrete.Semantic.SemanticDataOpsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticInsightsManager,
            SailNexus.Managers.Concrete.Semantic.SemanticInsightsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticLearningRulesManager,
            SailNexus.Managers.Concrete.Semantic.SemanticLearningRulesManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticLearningPerformanceManager,
            SailNexus.Managers.Concrete.Semantic.SemanticLearningPerformanceManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.IMarketIntelligenceManager,
            SailNexus.Managers.Concrete.Semantic.MarketIntelligenceManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.IPythonSemanticHealthManager,
            SailNexus.Managers.Concrete.Semantic.PythonSemanticHealthManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticRecommendationsManager,
            SailNexus.Managers.Concrete.Semantic.SemanticRecommendationsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Semantic.ISemanticProductionManager,
            SailNexus.Managers.Concrete.Semantic.SemanticProductionManager>();
        services.AddScoped<ILocationIntelligenceManager, LocationIntelligenceManager>();
        // T-0688 Wave F: MarketAnalysisManager god-class split into 8 narrow managers.
        // Every controller takes only the interface(s) it actually needs instead of
        // the old 10-method IMarketAnalysisManager.
        services.AddScoped<IMarketTrendAnalysisManager, MarketTrendAnalysisManager>();
        services.AddScoped<IMarketSegmentsManager, MarketSegmentsManager>();
        services.AddScoped<IMarketDemandManager, MarketDemandManager>();
        services.AddScoped<ICompetitiveAnalysisManager, CompetitiveAnalysisManager>();
        services.AddScoped<IInventoryAnalysisManager, InventoryAnalysisManager>();
        services.AddScoped<IMarketOpportunitiesManager, MarketOpportunitiesManager>();
        services.AddScoped<IMarketDashboardManager, MarketDashboardManager>();
        services.AddScoped<IMarketReportManager, MarketReportManager>();
        // T-0688 Wave C: AnalyticsManager god-class split into nine narrow managers.
        // Every controller takes only the interface(s) it actually needs instead of
        // the old 14-method IAnalyticsManager.
        services.AddScoped<SailNexus.Managers.Abstract.Analytics.IMarketAlertsManager, SailNexus.Managers.Concrete.Analytics.MarketAlertsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Analytics.ITopPerformersManager, SailNexus.Managers.Concrete.Analytics.TopPerformersManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Analytics.IMarketInsightsManager, SailNexus.Managers.Concrete.Analytics.MarketInsightsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Analytics.IGrowthForecastManager, SailNexus.Managers.Concrete.Analytics.GrowthForecastManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Analytics.IMarketStatisticsManager, SailNexus.Managers.Concrete.Analytics.MarketStatisticsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Analytics.IDailyMetricsManager, SailNexus.Managers.Concrete.Analytics.DailyMetricsManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Analytics.IWatchlistMoversManager, SailNexus.Managers.Concrete.Analytics.WatchlistMoversManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Analytics.IUserKpisManager, SailNexus.Managers.Concrete.Analytics.UserKpisManager>();
        services.AddScoped<SailNexus.Managers.Abstract.Analytics.ISegmentFilterResolver, SailNexus.Managers.Concrete.Analytics.SegmentFilterResolver>();
        services.AddScoped<SailNexus.Services.Analytics.IAnalyticsCacheInvalidator, SailNexus.Services.Analytics.AnalyticsCacheInvalidator>();

        services.AddScoped<IAuditTrailService, AuditTrailService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IDeduplicationService, DeduplicationService>();
        services.AddScoped<IDataQualityService, DataQualityService>();
        services.AddScoped<IQualityThresholdService, QualityThresholdService>();
        services.AddScoped<IQualityTrendService, QualityTrendService>();
        services.AddScoped<IQualityReportService, QualityReportService>();
        services.AddScoped<IQualityMonitoringService, QualityMonitoringService>();
        services.AddScoped<IExportService, ExportService>();
        // Cloud-storage abstraction layer (Azure / S3 / GCS / Local).
        // T-0688 image-trio split — old IImageStorageService god-interface +
        // ImageStorageService partial-class god replaced by four narrow
        // services backed by a shared ICloudStorageProviderClients holder.
        services.AddScoped<SailNexus.Services.Boats.CloudStorage.ICloudStorageProviderClients,
            SailNexus.Services.Boats.CloudStorage.CloudStorageProviderClients>();
        services.AddScoped<SailNexus.Services.Boats.CloudStorage.ICloudImageUploader,
            SailNexus.Services.Boats.CloudStorage.CloudImageUploader>();
        services.AddScoped<SailNexus.Services.Boats.CloudStorage.ICloudImageReader,
            SailNexus.Services.Boats.CloudStorage.CloudImageReader>();
        services.AddScoped<SailNexus.Services.Boats.CloudStorage.ICloudImageDeleter,
            SailNexus.Services.Boats.CloudStorage.CloudImageDeleter>();
        services.AddScoped<SailNexus.Services.Boats.CloudStorage.ICloudStorageSync,
            SailNexus.Services.Boats.CloudStorage.CloudStorageSync>();
        services.AddScoped<
            SailNexus.Services.Notifications.ITransactionalEmailService,
            SailNexus.Services.Notifications.TransactionalEmailService>();
        services.AddScoped<IPythonAuditService, PythonAuditService>();
        // PythonLlmClient (god) was split T-0688 Wave C into four narrow
        // clients backed by a shared PythonLlmClientHttp helper. The helper
        // owns the typed HttpClient registration further down (so the
        // "python-llm-client" name + PythonScraperAuthHandler pipeline are
        // preserved); the four narrow impls are scoped DI consumers of it.
        services.AddScoped<ILlmGenerationClient, LlmGenerationClient>();
        services.AddScoped<ILlmMarketAndValueClient, LlmMarketAndValueClient>();
        services.AddScoped<ILlmSearchAndExtractClient, LlmSearchAndExtractClient>();
        services.AddScoped<ILlmRouterClient, LlmRouterClient>();
        // T-0688: ISemanticRecommendationClient god-interface split into four
        // narrow clients backed by a shared SemanticRecommendationClientHttp
        // typed-HttpClient helper. The helper owns the typed HttpClient
        // registration further down (so the "python-semantic-client" name +
        // PythonScraperAuthHandler pipeline are preserved); the four narrow
        // impls are scoped DI consumers of it.
        services.AddScoped<ISemanticRecommendationsClient, SemanticRecommendationsClient>();
        services.AddScoped<ISemanticSearchClient, SemanticSearchClient>();
        services.AddScoped<ISemanticUserActivityClient, SemanticUserActivityClient>();
        services.AddScoped<ISemanticServiceHealthClient, SemanticServiceHealthClient>();
        services.AddScoped<IMatchReasonBuilder, MatchReasonBuilder>();
        services.AddScoped<ISemanticSearchMetricsService, SemanticSearchMetricsService>();
        services.AddScoped<IPythonScraperCallbackService, PythonScraperCallbackService>();
        services.AddScoped<IScheduleService, ScheduleService>();
        services.AddScoped<IScraperErrorBoundaryService, ScraperErrorBoundaryService>();
        services.AddSingleton<IScraperIdempotencyService, ScraperIdempotencyService>();
        services.AddScoped<IScraperCancellationSignal, ScraperCancellationSignal>();
        services.AddScoped<ISemanticBroadcaster, SemanticBroadcaster>();
        services.AddScoped<SailNexus.Services.Semantic.Sub.IClusterLineageAssigner,
            SailNexus.Services.Semantic.Sub.ClusterLineageAssigner>();
        services.AddScoped<SailNexus.Services.Semantic.Sub.IClusterAdminService,
            SailNexus.Services.Semantic.Sub.ClusterAdminService>();
        services.AddScoped<SailNexus.Services.Semantic.Sub.IClusterMutationService,
            SailNexus.Services.Semantic.Sub.ClusterMutationService>();
        services.AddScoped<SailNexus.Services.Semantic.Sub.IClusterMaintenanceService,
            SailNexus.Services.Semantic.Sub.ClusterMaintenanceService>();
        services.AddScoped<IClusterMembershipRepository, ClusterMembershipRepository>();
        services.AddScoped<SailNexus.Services.Python.IPythonClusterOpsClient,
            SailNexus.Services.Python.PythonClusterOpsClient>();
        services.AddScoped<Services.AdaptiveLearning.IAdaptiveLearningEventConsumer, Services.AdaptiveLearning.AdaptiveLearningEventConsumer>();
        services.AddScoped<Services.AdaptiveLearning.IAdaptiveLearningOptimizer, Services.AdaptiveLearning.AdaptiveLearningOptimizer>();
        services.AddScoped<Services.AdaptiveLearning.ILearningRulePublisher, Services.AdaptiveLearning.LearningRulePublisher>();
        // W4-10: in-memory publish-health tracker. Singleton so the publisher
        // and the admin diagnostics endpoint share one source of truth across
        // scoped DI scopes.
        services.AddSingleton<Services.AdaptiveLearning.ILearningRulePublishHealth, Services.AdaptiveLearning.LearningRulePublishHealth>();
        services.AddScoped<
            Services.AdaptiveLearning.IAdaptiveLearningInsightDismissalRepository,
            Services.AdaptiveLearning.AdaptiveLearningInsightDismissalRepository>();
        services.AddScoped<
            Services.AdaptiveLearning.IAdaptiveLearningRecommendationGenerator,
            Services.AdaptiveLearning.AdaptiveLearningRecommendationGenerator>();
        services.AddScoped<
            Services.AdaptiveLearning.IAdaptiveLearningInsightGenerator,
            Services.AdaptiveLearning.AdaptiveLearningInsightGenerator>();
        // Providers — explicit registration mirrors the IEnrichmentStage
        // pattern. Adding a new card = one new provider file + one AddScoped.
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IRecommendationProvider,
            Services.AdaptiveLearning.Providers.Recommendations.AutoOptimizationDisabledRecommendation>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IRecommendationProvider,
            Services.AdaptiveLearning.Providers.Recommendations.OverCapacityRecommendation>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IRecommendationProvider,
            Services.AdaptiveLearning.Providers.Recommendations.UnderperformingRulesRecommendation>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IRecommendationProvider,
            Services.AdaptiveLearning.Providers.Recommendations.OrphanedRulesRecommendation>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IRecommendationProvider,
            Services.AdaptiveLearning.Providers.Recommendations.DormantScraperRecommendation>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IRecommendationProvider,
            Services.AdaptiveLearning.Providers.Recommendations.UnlearnedPatternsRecommendation>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IInsightProvider,
            Services.AdaptiveLearning.Providers.Insights.OptimizerRunSummaryInsight>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IInsightProvider,
            Services.AdaptiveLearning.Providers.Insights.RuleTypeEffectivenessInsight>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IInsightProvider,
            Services.AdaptiveLearning.Providers.Insights.DomainExtractionQualityInsight>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IInsightProvider,
            Services.AdaptiveLearning.Providers.Insights.DeactivationTrendInsight>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IInsightProvider,
            Services.AdaptiveLearning.Providers.Insights.RulePerformanceShiftInsight>();
        services.AddScoped<
            Services.AdaptiveLearning.Providers.IInsightProvider,
            Services.AdaptiveLearning.Providers.Insights.RecommendationEffectivenessInsight>();
        // Outcome measurement (Addition D)
        services.AddScoped<
            Services.AdaptiveLearning.Outcomes.IRecommendationOutcomeService,
            Services.AdaptiveLearning.Outcomes.RecommendationOutcomeService>();
        services.AddScoped<Services.AdaptiveLearning.Outcomes.IMetricSampler,
            Services.AdaptiveLearning.Outcomes.AvgPerformanceMetricSampler>();
        services.AddScoped<Services.AdaptiveLearning.Outcomes.IMetricSampler,
            Services.AdaptiveLearning.Outcomes.DeactivationRateMetricSampler>();
        services.AddScoped<Services.AdaptiveLearning.Outcomes.IMetricSampler,
            Services.AdaptiveLearning.Outcomes.ActiveRuleCountMetricSampler>();
        services.AddScoped<Services.AdaptiveLearning.Outcomes.IMetricSampler,
            Services.AdaptiveLearning.Outcomes.UnlearnedPatternCountMetricSampler>();
        // Hangfire jobs are resolved on demand by Hangfire's job activator;
        // adding them as scoped here so DI can resolve their deps.
        services.AddScoped<Jobs.AdaptiveLearningOutcomeMeasurementJob>();
        services.AddScoped<Jobs.AdaptiveLearningDismissalCleanupJob>();
        services.AddScoped<ISearchFilterService, SearchFilterService>();
        services.AddScoped<IBoatSearchFilterService, BoatSearchFilterService>();
        services.AddScoped<ILlmTemplateMetricsService, LlmTemplateMetricsService>();
        // T-0688: replaced single AddScoped<ILlmTemplateGenerationService> god-registration
        // with three narrow registrations (Analysis / Batch / Adaptive). Batch delegates
        // per-URL work to Analysis via the narrow interface.
        services.AddScoped<ILlmTemplateAnalysisService, LlmTemplateAnalysisService>();
        services.AddScoped<ILlmTemplateBatchService, LlmTemplateBatchService>();
        services.AddScoped<ILlmTemplateAdaptiveService, LlmTemplateAdaptiveService>();
        services.AddScoped<IScrapingProfileService, ScrapingProfileService>();
        services.AddScoped<IExtractionFeedbackLearningService, ExtractionFeedbackLearningService>();

        // Boat enrichment pipeline — single source of truth
        services.AddScoped<IBoatEnrichmentPipeline, BoatEnrichmentPipeline>();
        services.AddScoped<IEnrichmentJobStore, EnrichmentJobStore>();
        services.AddSingleton<IEnrichmentTransport, RedisEnrichmentTransport>();
        services.AddScoped<IEnrichmentBroadcaster, EnrichmentBroadcaster>();
        services.AddSingleton<EnrichmentStageDurationCollector>();
        services.AddSingleton<EnrichmentMetrics>();
        services.AddScoped<Services.Enrichment.Stages.IEnrichmentStage, Services.Enrichment.Stages.SpecResolutionStage>();
        services.AddScoped<Services.Enrichment.Stages.IEnrichmentStage, Services.Enrichment.Stages.PerformanceRatioStage>();
        services.AddScoped<Services.Enrichment.Stages.IEnrichmentStage, Services.Enrichment.Stages.DescriptionStage>();
        services.AddScoped<Services.Enrichment.Stages.IEnrichmentStage, Services.Enrichment.Stages.ValidationStage>();
        services.AddScoped<Services.Enrichment.Stages.IEnrichmentStage, Services.Enrichment.Stages.PersistenceStage>();
        services.AddHostedService<EnrichmentResultsConsumer>();

        services.AddScoped<IBoatAnalysisPersistenceService, BoatAnalysisPersistenceService>();
        // T-0688: god BoatDataScrapingService split into three narrow services.
        services.AddScoped<IBoatUrlDiscoveryService, BoatUrlDiscoveryService>();
        services.AddScoped<IBoatSpecificationsScrapingService, BoatSpecificationsScrapingService>();
        services.AddScoped<IBoatIntelligentScrapingService, BoatIntelligentScrapingService>();
        // T-0688: god BoatScrapingService split into four narrow services
        // (trigger / source-scrape / validator / job-controller).
        services.AddScoped<IBoatSpecsScrapingTrigger, BoatSpecsScrapingTrigger>();
        services.AddScoped<IBoatSpecsSourceScraper, BoatSpecsSourceScraper>();
        services.AddScoped<IBoatSpecsScrapingValidator, BoatSpecsScrapingValidator>();
        services.AddScoped<IBoatScrapingJobController, BoatScrapingJobController>();
        services.AddScoped<ISchemaGenerationService, SchemaGenerationService>();
        services.AddScoped<IBoatDataValidator, BoatDataValidator>();
        services.AddScoped<IBoatDataProcessor, BoatDataProcessor>();

        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        // S17 (FIND-088): who may act on whom, and who may grant Admin/SuperAdmin.
        services.AddScoped<IRoleHierarchyGuard, RoleHierarchyGuard>();
        // S22 (FIND-085): who is reading a listing (owner / moderator / anonymous).
        services.AddScoped<SailNexus.Services.Listings.IListingViewerResolver, SailNexus.Services.Listings.ListingViewerResolver>();
        // User submissions — four narrow services replacing the old
        // IUserSubmissionService god-interface (T-0688 Wave D).
        services.AddScoped<IUserListingSubmissionService, UserListingSubmissionService>();
        services.AddScoped<IUserBoatModelSubmissionService, UserBoatModelSubmissionService>();
        services.AddScoped<IUserSubmissionModerationService, UserSubmissionModerationService>();
        services.AddScoped<IUserSubmissionSummaryService, UserSubmissionSummaryService>();
        // Location intelligence — six narrow services replacing the old
        // ILocationIntelligenceService god-interface (T-0688 Wave B).
        services.AddScoped<ILocationScoringService, LocationScoringService>();
        services.AddScoped<ITravelAnalysisService, TravelAnalysisService>();
        services.AddScoped<ITripOptimizationService, TripOptimizationService>();
        services.AddScoped<IMarketHotspotsService, MarketHotspotsService>();
        services.AddScoped<ISeasonalInsightsService, SeasonalInsightsService>();
        services.AddScoped<IUserLocationPreferencesService, UserLocationPreferencesService>();

        services.AddHttpClient<IGeocodingService, GeocodingService>();
        // Content-addressable image store (deduped, hash-keyed local store).
        // T-0688 image-trio split — old IContentAddressableImageStorage god-interface +
        // ContentAddressableImageStorage partial-class god replaced by five narrow
        // services backed by a shared IContentAddressablePaths layer. The downloader
        // keeps the typed HttpClient registration (only Tier-1 needs it).
        services.AddScoped<SailNexus.Services.Boats.ContentStorage.IContentAddressablePaths,
            SailNexus.Services.Boats.ContentStorage.ContentAddressablePaths>();
        services.AddScoped<SailNexus.Services.Boats.ContentStorage.IContentAddressableImageWriter,
            SailNexus.Services.Boats.ContentStorage.ContentAddressableImageWriter>();
        services.AddScoped<SailNexus.Services.Boats.ContentStorage.IContentAddressableImageReader,
            SailNexus.Services.Boats.ContentStorage.ContentAddressableImageReader>();
        services.AddScoped<SailNexus.Services.Boats.ContentStorage.IContentAddressableImageAdmin,
            SailNexus.Services.Boats.ContentStorage.ContentAddressableImageAdmin>();
        services.AddHttpClient<SailNexus.Services.Boats.ContentStorage.IContentAddressableImageDownloader,
            SailNexus.Services.Boats.ContentStorage.ContentAddressableImageDownloader>();

        services.AddScoped<SailNexus.Jobs.BoatNormalizationJob>();
        services.AddScoped<SailNexus.Jobs.GeocodingBackgroundJob>();
        services.AddScoped<SailNexus.Jobs.StaleRunCleanupJob>();
        services.AddScoped<SailNexus.Jobs.ScheduledJobPollerJob>();
        services.AddScoped<SailNexus.Jobs.AutoEnrichmentBackgroundJob>();
        services.AddScoped<SailNexus.Jobs.ListingImageProcessingJob>();
        services.AddScoped<SailNexus.Jobs.ImageAnalysisJob>();
        services.AddScoped<SailNexus.Jobs.ExtractionFeedbackLearningJob>();
        services.AddScoped<SailNexus.Jobs.LogIntegrityVerificationJob>();
        services.AddScoped<SailNexus.Jobs.SemanticAnalysisTriggerJob>();
        services.AddScoped<SailNexus.Jobs.RecommendationBroadcastJob>();
        services.AddScoped<SailNexus.Jobs.FeedbackLearningJob>();
        services.AddScoped<SailNexus.Jobs.PerUserRecommendationRefreshJob>();
        services.AddScoped<SailNexus.Jobs.DealQualityMonitorJob>();
        services.AddScoped<SailNexus.Jobs.CollaborativeFilteringJob>();
        services.AddScoped<SailNexus.Jobs.WatchedBoatRescrapeJob>();
        services.AddScoped<SailNexus.Jobs.DailyMetricsBackgroundJob>();
        services.AddScoped<SailNexus.Jobs.PriceModelRetrainJob>();
        // W7-14: async warm-up runner. Enqueued via Hangfire so the admin
        // POST returns 202 immediately instead of blocking on the full
        // fan-out.
        services.AddScoped<SailNexus.Jobs.AnalyticsWarmupJob>();
        services.AddScoped<SailNexus.Jobs.StaleEnrichmentJobRecoveryJob>();
        services.AddScoped<SailNexus.Jobs.UnprocessedImageSweepJob>();
        services.AddScoped<SailNexus.Jobs.UnanalyzedBoatImageSweepJob>();
        services.AddScoped<SailNexus.Jobs.BoatImageAnalysisJob>();
        services.AddScoped<SailNexus.Jobs.ScheduledJobExecutor>();
        services.AddScoped<SailNexus.Jobs.AutoReclusterJob>();
        services.AddScoped<SailNexus.Jobs.ClusterDriftReconcileJob>();
        services.AddScoped<SailNexus.Jobs.SegmentDigestJob>();

        // All alert pipeline jobs gate internally on the CatalogDomainEventsEnabled
        // or AlertSystemEnabled feature flags, so unconditional registration is safe.
        services.AddScoped<SailNexus.Jobs.CatalogDomainEventTtlCleanupJob>();
        services.AddScoped<SailNexus.Jobs.SellerActivityDetectorJob>();
        services.AddScoped<SailNexus.Jobs.MarketTrendAggregationJob>();
        services.AddScoped<SailNexus.Jobs.ListingDemandSnapshotJob>();
        // W7-11: demand-scoring policy extracted from ListingDemandSnapshotJob
        // so weights are tunable + testable in one place.
        services.AddSingleton<SailNexus.Services.Analytics.IDemandScoringPolicy,
            SailNexus.Services.Analytics.DemandScoringPolicy>();
        services.AddScoped<SailNexus.Jobs.DigestFlushJob>();
        services.AddScoped<SailNexus.Jobs.FixturePromotionJob>();
        services.AddScoped<SailNexus.Jobs.FixtureInvalidationJob>();

        services.AddScoped<ISystemJobExecutorService, SystemJobExecutorService>();
        services.AddScoped<SystemJobSeeder>();

        // T-0688: ISemanticIntelligenceService god-interface (45+ methods)
        // split into 14 narrow services aligned with the partial-file
        // boundaries (CRUD per entity + cross-cutting analytics + maintenance
        // + readiness + aggregator). Shared internal-static
        // SemanticDtoMappers holds the pure-DTO mapping helpers.
        services.AddScoped<IAnalysisResultService, AnalysisResultService>();
        services.AddScoped<IClusterPersistenceService, ClusterPersistenceService>();
        services.AddScoped<IMarketIntelligenceResultService, MarketIntelligenceResultService>();
        services.AddScoped<IMarketSegmentService, MarketSegmentService>();
        services.AddScoped<IRecommendationResultService, RecommendationResultService>();
        services.AddScoped<IRecommendationItemService, RecommendationItemService>();
        services.AddScoped<IAdaptiveLearningResultService, AdaptiveLearningResultService>();
        services.AddScoped<IAdaptiveLearningRuleService, AdaptiveLearningRuleService>();
        services.AddScoped<IAdaptiveLearningConfigurationService, AdaptiveLearningConfigurationService>();
        services.AddScoped<IPatternRecognitionService, PatternRecognitionService>();
        services.AddScoped<ISemanticAnalyticsService, SemanticAnalyticsService>();
        services.AddScoped<ISemanticIntelligenceMaintenanceService, SemanticIntelligenceMaintenanceService>();
        services.AddScoped<ISemanticIntelligenceReadinessService, SemanticIntelligenceReadinessService>();
        services.AddScoped<ISemanticIntelligenceSystemService, SemanticIntelligenceSystemService>();
        services.AddScoped<IABTestingService, ABTestingService>();
        services.AddScoped<IRecommendationPersistenceService, RecommendationPersistenceService>();

        services.AddScoped<IExtractionPipelineCaptureService, ExtractionPipelineCaptureService>();
        services.AddScoped<IFixturePipelineRunService, FixturePipelineRunService>();
        services.AddSingleton<IHtmlAnnotator, HtmlAnnotator>();
        services.AddScoped<IDomReplayCaptureService, DomReplayCaptureService>();

        // T-0688: the old IExtractionReviewService god-interface was split into
        // five narrow interfaces + one shared listing-builder helper. Every
        // caller now takes the narrowest interface it needs.
        services.AddScoped<IExtractionReviewListingBuilder, ExtractionReviewListingBuilder>();
        services.AddScoped<IExtractionReviewReader, ExtractionReviewReader>();
        services.AddScoped<IExtractionReviewWriter, ExtractionReviewWriter>();
        services.AddScoped<IExtractionReviewModerator, ExtractionReviewModerator>();
        services.AddScoped<IExtractionReviewBulkModerator, ExtractionReviewBulkModerator>();
        services.AddScoped<IExtractionReviewStatsService, ExtractionReviewStatsService>();

        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<ISmsService, SmsService>();

        // T-0688: SubscriptionManagementService god-class split into 5 narrow
        // services + shared Stripe context + singleton usage tracker + hosted
        // background refresher. Replaces the single ISubscriptionService /
        // SubscriptionManagementService registration.
        // S01: one singleton IStripeClient (+ the resolved StripeApiSettings)
        // that every Stripe.net service is built over.
        services.AddStripeClient();
        services.AddScoped<ISubscriptionStripeContext, SubscriptionStripeContext>();
        services.AddScoped<ISubscriptionPlanService, SubscriptionPlanService>();
        // S08 (FIND-101): past-due grace length (Subscription:PastDueGraceDays, default 7).
        services.Configure<SailNexus.Models.Subscription.SubscriptionGraceOptions>(
            configuration.GetSection(SailNexus.Models.Subscription.SubscriptionGraceOptions.SectionName));
        services.AddScoped<ISubscriptionLifecycleService, SubscriptionLifecycleService>();
        services.AddScoped<ISubscriptionCheckoutService, SubscriptionCheckoutService>();
        services.AddScoped<IStripeWebhookHandler, StripeWebhookHandler>();
        services.AddScoped<IStripeWebhookProcessor, StripeWebhookProcessor>();
        services.AddScoped<IBillingAndUsageService, BillingAndUsageService>();
        services.AddSingleton<ISubscriptionUsageTracker, SubscriptionUsageTracker>();
        services.AddHostedService<SubscriptionUsageTrackerHostedService>();

        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<ISubscriptionEnforcementService, SubscriptionEnforcementService>();

        // T-0688 Wave C: LlmModelAutoConfigService god-class split into 4 narrow services
        // + shared internal helpers (LlmModelClassifier static, LlmServerModelConfigSync).
        services.AddScoped<ILlmModelDiscoveryService, LlmModelDiscoveryService>();
        services.AddScoped<ILlmEmbeddingDimensionDetector, LlmEmbeddingDimensionDetector>();
        services.AddScoped<ILlmServerModelConfigSync, LlmServerModelConfigSync>();
        services.AddScoped<ILlmModelAutoConfigurator, LlmModelAutoConfigurator>();
        services.AddScoped<ILlmServerRegistrationService, LlmServerRegistrationService>();
        services.AddScoped<ILlmServerHealthProbe, LlmServerHealthProbe>();
        services.AddScoped<ILlmServerBroadcaster, LlmServerBroadcaster>();

        services.AddScoped<ICacheService, RedisCacheService>();
        services.AddScoped<ILlmCacheService, LlmCacheService>();
        services.AddScoped<IConfigurationAuditService, ConfigurationAuditService>();
        services.AddScoped<IPerformanceOptimizationService, PerformanceMonitoringService>();
        services.AddScoped<IRateLimitingService, RateLimitingService>();
        services.AddScoped<ILogIntegrityService, LogIntegrityService>();
        services.AddScoped<ISecurityAuditService, SecurityAuditService>();
        services.AddSingleton<IStructuredLoggingService, StructuredLoggingService>();
        services.AddScoped<IDatabaseSeedService, DatabaseSeedService>();

        services.Configure<ServiceDiscoveryOptions>(configuration.GetSection(ConfigurationKeys.ServiceDiscovery));
        services.AddSingleton<IServiceDiscoveryService, ServiceDiscoveryService>();

        // Service-discovery client can't use PythonScraperAuthHandler — the handler
        // depends on IServiceDiscoveryService, which would create a cycle. API key
        // is added manually on the client here.
        services.AddHttpClient("service-discovery", (serviceProvider, client) =>
            {
                var configuration = serviceProvider.GetRequiredService<IConfiguration>();
                var baseUrl = configuration.GetValue<string>("PythonScraperService:BaseUrl") ?? "http://python-scraper:8001";

                if (!baseUrl.EndsWith("/"))
                    baseUrl += "/";

                client.BaseAddress = new Uri(baseUrl);
                client.Timeout = TimeSpan.FromSeconds(30);

                var apiKey = configuration.GetValue<string>("PythonScraperService:ApiKey");
                if (!string.IsNullOrEmpty(apiKey))
                {
                    client.DefaultRequestHeaders.Add("X-API-Key", apiKey);
                }

                client.DefaultRequestHeaders.Add("User-Agent", "SailNexus-ServiceDiscovery/1.0");
                client.DefaultRequestHeaders.Add("X-Service-Name", "ServiceDiscovery");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                PooledConnectionIdleTimeout = TimeSpan.FromSeconds(90),
                MaxConnectionsPerServer = 5,
                ConnectTimeout = TimeSpan.FromSeconds(10),
                ResponseDrainTimeout = TimeSpan.FromSeconds(10),
                Expect100ContinueTimeout = TimeSpan.FromSeconds(1),
                AllowAutoRedirect = false,
                UseCookies = false,
                // uvicorn is HTTP/1.1 only.
                EnableMultipleHttp2Connections = false,
                AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
            });

        services.AddHttpClient("consul", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(5);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler());

        services.Configure<SailNexus.Monitoring.DiskHealthOptions>(configuration.GetSection("DiskHealth"));
        services.AddSingleton<SailNexus.Monitoring.IDiskHealthProbe, SailNexus.Monitoring.DiskHealthProbe>();
        services.AddScoped<IHealthCheckService, HealthCheckService>();
        services.AddScoped<IHealthService, HealthService>();
        services.AddScoped<ILlmHealthService, LlmHealthService>();
        services.AddScoped<IScraperHealthService, ScraperHealthService>();
        services.AddSingleton<IMetricsService, MetricsService>();

        services.AddTransient<PythonScraperAuthHandler>();

        var configurePythonClient = (IServiceProvider serviceProvider, HttpClient client) =>
        {
            var logger = serviceProvider.GetRequiredService<ILogger<Program>>();
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var metricsService = serviceProvider.GetService<IMetricsService>();

            var baseUrl = configuration.GetValue<string>("PythonScraperService:BaseUrl") ??
                          throw new InvalidOperationException("PythonScraperService:BaseUrl configuration is required");

            if (!baseUrl.EndsWith("/"))
                baseUrl += "/";

            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromMinutes(configuration.GetValue<int>("PythonScraperService:TimeoutMinutes", 2));

            client.DefaultRequestHeaders.Add("User-Agent", "SailNexus-ASP.NET/1.0");
            client.DefaultRequestHeaders.Add("X-Service-Name", "ASP.NET-Backend");
            // X-Request-ID and X-API-Key are added per-request by PythonScraperAuthHandler.

            logger.LogDebug("HttpClient created from pool for Python service - BaseAddress: {BaseAddress}, Timeout: {Timeout}min",
                client.BaseAddress, client.Timeout.TotalMinutes);

            metricsService?.IncrementCounter("http_client_configured",
                new string[] { "service:python-scraper" });
        };

        // uvicorn is HTTP/1.1 only; HTTP/2 keep-alive pings break it.
        var configureSocketHandler = () => new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            PooledConnectionIdleTimeout = TimeSpan.FromSeconds(90),
            MaxConnectionsPerServer = 5,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            ResponseDrainTimeout = TimeSpan.FromSeconds(10),
            Expect100ContinueTimeout = TimeSpan.FromSeconds(1),
            AllowAutoRedirect = false,
            UseCookies = false,
            EnableMultipleHttp2Connections = false,
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
        };

        // W4-6: Polly retry policy for transient failures hitting the Python
        // worker. HandleTransientHttpError catches 5xx + 408 + socket-level
        // exceptions; we also retry on 429 (Python sometimes throttles under
        // FlareSolverr load). Exponential backoff: 200ms / 400ms / 800ms.
        // The comments around this file have referenced "Polly retries" for
        // months but no AddPolicyHandler call existed — every named Python
        // client was firing one-and-done. Restoring the canonical policy
        // here means every consumer of the shared client picks it up.
        var pythonRetryPolicy = Polly.Extensions.Http.HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(r => r.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: attempt => TimeSpan.FromMilliseconds(200 * Math.Pow(2, attempt - 1)));

        // Each typed Python client MUST have a unique name — reusing a name causes
        // handlers to stack and produces duplicate X-API-Key headers.
        services.AddHttpClient("python-shared-client", configurePythonClient)
            .ConfigurePrimaryHttpMessageHandler(configureSocketHandler)
            .AddHttpMessageHandler<PythonScraperAuthHandler>()
            .AddPolicyHandler(pythonRetryPolicy);

        // Typed HttpClient is owned by PythonLlmClientHttp (the shared helper
        // for the four narrow LLM client impls — see ILlmGenerationClient,
        // ILlmMarketAndValueClient, ILlmSearchAndExtractClient,
        // ILlmRouterClient). Name + handler chain unchanged from the old
        // IPythonLlmClient registration so the Python auth pipeline behaves
        // identically after the T-0688 Wave C split.
        services.AddHttpClient<PythonLlmClientHttp>("python-llm-client", configurePythonClient)
            .ConfigurePrimaryHttpMessageHandler(configureSocketHandler)
            .AddHttpMessageHandler<PythonScraperAuthHandler>();

        services.AddHttpClient<SailNexus.Services.Integration.IPriceModelClient, SailNexus.Services.Integration.PriceModelClient>(
                "python-price-model-client", configurePythonClient)
            .ConfigurePrimaryHttpMessageHandler(configureSocketHandler)
            .AddHttpMessageHandler<PythonScraperAuthHandler>();

        // T-0688: ISemanticRecommendationClient god-interface split into
        // four narrow clients (Recommendations + Search + UserActivity +
        // Health). The typed HttpClient stays on the shared
        // SemanticRecommendationClientHttp helper (same "python-semantic-client"
        // name + PythonScraperAuthHandler pipeline preserved byte-for-byte);
        // the four narrow impls receive the helper through scoped DI.
        services.AddHttpClient<SemanticRecommendationClientHttp>("python-semantic-client", configurePythonClient)
            .ConfigurePrimaryHttpMessageHandler(configureSocketHandler)
            .AddHttpMessageHandler<PythonScraperAuthHandler>();

        // Posts listing payloads to /api/v1/semantic/embed-listings — the write-path
        // that keeps Qdrant in sync with the SQL BoatListings table.
        services.AddHttpClient<IBoatIndexingService, BoatIndexingService>("python-indexing-client", configurePythonClient)
            .ConfigurePrimaryHttpMessageHandler(configureSocketHandler)
            .AddHttpMessageHandler<PythonScraperAuthHandler>();

        // Posts codex-entry payloads to /api/v1/semantic/embed-atlas-entries so the
        // same Qdrant instance can answer semantic Q&A over the sailing codex.
        services.AddHttpClient<SailNexus.Services.Atlas.IAtlasIndexingService, SailNexus.Services.Atlas.AtlasIndexingService>(
                "python-atlas-indexing-client", configurePythonClient)
            .ConfigurePrimaryHttpMessageHandler(configureSocketHandler)
            .AddHttpMessageHandler<PythonScraperAuthHandler>();

        // Named client (not typed) because controllers can't receive typed HttpClient
        // via constructor — they're activated by IControllerActivator.
        services.AddHttpClient("python-bosun-client", configurePythonClient)
            .ConfigurePrimaryHttpMessageHandler(configureSocketHandler)
            .AddHttpMessageHandler<PythonScraperAuthHandler>();

        // Typed HttpClient is owned by PythonScraperServiceHttp (the shared helper
        // for the six narrow Python-scraper client impls — see
        // IPythonScraperHealthService, IPythonScraperOpsService,
        // IPythonScraperWorkerService, IPythonScraperWorkerAdminService,
        // IPythonScraperCrawl4AiSessionService, IPythonScraperBoatScrapingService).
        // Name + handler chain unchanged from the old IPythonScraperService
        // registration so the Python auth pipeline + Polly resilience behave
        // identically after the T-0688 Wave D split.
        services.AddHttpClient<PythonScraperServiceHttp>("python-scraper-service", configurePythonClient)
            .ConfigurePrimaryHttpMessageHandler(configureSocketHandler)
            .AddHttpMessageHandler<PythonScraperAuthHandler>();

        // T-0688 sub-slice 3: PythonScraperManager partial-class god-class
        // killed. The 10 narrow interfaces in Managers/Abstract/Scrapers/
        // replace the single AddScoped<IScraperManager> registration. Two
        // singletons back the previously-private shared state:
        //   * ScraperActiveRunsTracker — the ConcurrentDictionary<int,int>
        //     of in-flight runs, shared by Lifecycle (write on start,
        //     reaper on poll, CleanupActiveRun on stream callback) and
        //     Health (active-run count for the system-monitoring snapshot)
        //     and Admin (lookup on force-reset).
        //   * DryRunPreviewStore — the T-0324 dry-run preview buckets,
        //     shared by Lifecycle (init empty bucket on dry-run start),
        //     Extraction + CallbackProcessor (BufferIfApplicable on each
        //     extracted listing), and DryRunPreviewService (controller-
        //     facing GET / DELETE on /api/scrapers/runs/{id}/dry-run-preview).
        // The 4 internal worker callsites that used to live on the dead
        // Workers partial migrate to IPythonScraperWorkerService /
        // IPythonScraperWorkerAdminService (registered above as part of the
        // T-0688 Wave D Python-scraper split).
        services.AddHttpClient("PythonScraperManager", configurePythonClient)
            .ConfigurePrimaryHttpMessageHandler(configureSocketHandler)
            .AddHttpMessageHandler<PythonScraperAuthHandler>();

        services.AddSingleton<Managers.Concrete.Scrapers.ScraperActiveRunsTracker>();
        services.AddSingleton<Managers.Concrete.Scrapers.DryRunPreviewStore>();

        services.AddScoped<Managers.Abstract.Scrapers.IScraperCrudManager, Managers.Concrete.Scrapers.ScraperCrudManager>();
        services.AddScoped<Managers.Abstract.Scrapers.IScraperRunQueryManager, Managers.Concrete.Scrapers.ScraperRunQueryManager>();
        services.AddScoped<Managers.Abstract.Scrapers.IScraperRunControlManager, Managers.Concrete.Scrapers.ScraperRunControlManager>();
        services.AddScoped<Managers.Abstract.Scrapers.IScraperLogsManager, Managers.Concrete.Scrapers.ScraperLogsManager>();
        services.AddScoped<Managers.Abstract.Scrapers.IScraperCallbackProcessor, Managers.Concrete.Scrapers.ScraperCallbackProcessor>();
        services.AddScoped<Managers.Abstract.Scrapers.IScraperExtractionManager, Managers.Concrete.Scrapers.ScraperExtractionManager>();
        services.AddScoped<Managers.Abstract.Scrapers.IScraperAdminManager, Managers.Concrete.Scrapers.ScraperAdminManager>();
        services.AddScoped<Managers.Abstract.Scrapers.IDryRunPreviewService, Managers.Concrete.Scrapers.DryRunPreviewService>();

        services.AddScoped<Managers.Abstract.Scrapers.IScraperHealthQueryManager>(sp =>
        {
            var httpClient = sp.GetRequiredService<IHttpClientFactory>().CreateClient("PythonScraperManager");
            return new Managers.Concrete.Scrapers.ScraperHealthQueryManager(
                httpClient,
                sp.GetRequiredService<IScraperConfigurationRepository>(),
                sp.GetRequiredService<Managers.Concrete.Scrapers.ScraperActiveRunsTracker>(),
                sp.GetRequiredService<ILogger<Managers.Concrete.Scrapers.ScraperHealthQueryManager>>());
        });

        services.AddScoped<Managers.Abstract.Scrapers.IScraperLifecycleManager>(sp =>
        {
            var httpClient = sp.GetRequiredService<IHttpClientFactory>().CreateClient("PythonScraperManager");
            return new Managers.Concrete.Scrapers.ScraperLifecycleManager(
                httpClient,
                sp.GetRequiredService<IScraperConfigurationRepository>(),
                sp.GetRequiredService<IScraperRunRepository>(),
                sp.GetRequiredService<Managers.Abstract.Scrapers.IScraperCrudManager>(),
                sp.GetRequiredService<IHubContext<ScraperHub>>(),
                sp.GetRequiredService<Utilities.IScraperConfigurationBuilder>(),
                sp.GetRequiredService<IServiceScopeFactory>(),
                sp.GetRequiredService<Services.Configuration.IDatabaseConfigurationProvider>(),
                sp.GetRequiredService<Managers.Concrete.Scrapers.ScraperActiveRunsTracker>(),
                sp.GetRequiredService<Managers.Concrete.Scrapers.DryRunPreviewStore>(),
                sp.GetRequiredService<ILogger<Managers.Concrete.Scrapers.ScraperLifecycleManager>>());
        });

        // T-0688 Wave D: six narrow Python-scraper client interfaces replace
        // the single AddScoped<IPythonScraperService> god registration. Each
        // narrow service depends on the typed PythonScraperServiceHttp helper
        // (registered above) for shared HttpClient + Polly + concurrency-gate
        // plumbing; Worker / WorkerAdmin / Health additionally depend on
        // IPythonScraperCrawl4AiSessionService since worker semantics are a
        // thin compatibility view over Crawl4AI sessions.
        services.AddScoped<IPythonScraperCrawl4AiSessionService, PythonScraperCrawl4AiSessionService>();
        services.AddScoped<IPythonScraperHealthService, PythonScraperHealthService>();
        services.AddScoped<IPythonScraperOpsService, PythonScraperOpsService>();
        services.AddScoped<IPythonScraperWorkerService, PythonScraperWorkerService>();
        services.AddScoped<IPythonScraperWorkerAdminService, PythonScraperWorkerAdminService>();
        services.AddScoped<IPythonScraperBoatScrapingService, PythonScraperBoatScrapingService>();

        services.AddHttpClient<LlmHealthService>();

        // LlmStartupService MUST be registered after ManagedLlmAutoStartHostedService
        // (below) — see comment there. Only the health-monitor + activity stream
        // consumer can start immediately; they tolerate empty state.
        services.AddHostedService<LlmServerHealthMonitorService>();

        // Live LLM activity pipeline.
        // Python ``RedisStreamObserver`` publishes per-request lifecycle to
        // the ``llm:activity`` stream; the consumer below reads it, applies
        // events to ``ILlmActivityState`` (the single source of truth for
        // current LLM activity on the C# side), persists terminal events
        // to ``LlmRequestLog``, and fans out to ``LlmActivityHub`` groups.
        // Replaces the old 10s polling LlmRouterStatusPushService.
        services.AddSingleton<SailNexus.Services.Llm.Observability.ILlmActivityState,
            SailNexus.Services.Llm.Observability.LlmActivityState>();
        services.AddSingleton<SailNexus.Services.Llm.Observability.ILlmActivityConsumerProbe,
            SailNexus.Services.Llm.Observability.LlmActivityConsumerProbe>();
        services.AddHostedService<SailNexus.Services.Llm.Observability.LlmActivityStreamConsumerService>();

        // Retention sweep for LlmRequestLogs + LlmServerHealthLogs. Without
        // this both tables grow unboundedly; activity-stream traffic alone
        // emits tens of thousands of rows per day on a busy install. Default
        // 30d threshold, configurable via the LlmDiagnosticsRetention section.
        services.Configure<SailNexus.Services.Llm.Observability.LlmDiagnosticsRetentionOptions>(
            configuration.GetSection(SailNexus.Services.Llm.Observability.LlmDiagnosticsRetentionOptions.SectionName));
        services.AddHostedService<SailNexus.Services.Llm.Observability.LlmDiagnosticsRetentionHostedService>();

        // Managed LLM runtime (llama-server containers via Docker Engine API)
        services.Configure<SailNexus.Services.Llm.Managed.ManagedLlmOptions>(
            configuration.GetSection(SailNexus.Services.Llm.Managed.ManagedLlmOptions.SectionName));
        // Default-engine Docker client + four narrow services (T-0688
        // wave-0 god-class split). Remote-engine variants are constructed
        // on demand by IDockerRuntimeFactory with TLS material loaded from
        // the DockerEngines table.
        services.AddSingleton<SailNexus.Services.Llm.Managed.DockerEngineClient>(sp =>
            new SailNexus.Services.Llm.Managed.DockerEngineClient(
                sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<SailNexus.Services.Llm.Managed.ManagedLlmOptions>>(),
                sp.GetRequiredService<ILogger<SailNexus.Services.Llm.Managed.DockerEngineClient>>()));
        services.AddSingleton<SailNexus.Services.Llm.Managed.IDockerSetup, SailNexus.Services.Llm.Managed.DockerSetup>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IDockerContainerLifecycle, SailNexus.Services.Llm.Managed.DockerContainerLifecycle>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IDockerContainerInventory, SailNexus.Services.Llm.Managed.DockerContainerInventory>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IDockerLogsAndJobs, SailNexus.Services.Llm.Managed.DockerLogsAndJobs>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IDockerRuntimeFactory, SailNexus.Services.Llm.Managed.DockerRuntimeFactory>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IGpuScheduler, SailNexus.Services.Llm.Managed.GpuScheduler>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IGpuProber, SailNexus.Services.Llm.Managed.GpuProber>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IEngineProbeJob, SailNexus.Services.Llm.Managed.EngineProbeJob>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IModelCatalog, SailNexus.Services.Llm.Managed.ModelCatalog>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IManagedLlmBroadcaster, SailNexus.Services.Llm.Managed.ManagedLlmBroadcaster>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IManagedLlmReadinessGate, SailNexus.Services.Llm.Managed.ManagedLlmReadinessGate>();
        // Named client for model downloads: auto-redirect DISABLED so we can
        // re-check each hop's host against the SSRF guard, and a reasonable
        // idle timeout so stale sockets get reaped.
        services.AddHttpClient("ModelDownloader", c =>
            {
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SailNexus/ModelDownloader");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30),
                ConnectTimeout = TimeSpan.FromSeconds(15),
            });
        // Model-file management: three narrow services split out of the
        // former IModelFileManager god-interface (T-0688 wave-0).
        services.AddSingleton<SailNexus.Services.Llm.Managed.IModelFileDownloader, SailNexus.Services.Llm.Managed.ModelFileDownloader>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IModelFileLifecycle, SailNexus.Services.Llm.Managed.ModelFileLifecycle>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IModelFileMaintenance, SailNexus.Services.Llm.Managed.ModelFileMaintenance>();

        // Managed-LLM orchestrator: four narrow services split out of the
        // former IManagedLlmOrchestrator god-interface (T-0688 wave-0).
        // KeyManager depends on Lifecycle (RotateApiKey calls Restart).
        // Lifecycle depends on HealthProbe (readiness probe during spawn).
        services.AddSingleton<SailNexus.Services.Llm.Managed.IManagedLlmHealthProbe, SailNexus.Services.Llm.Managed.ManagedLlmHealthProbe>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IManagedLlmInstanceManager, SailNexus.Services.Llm.Managed.ManagedLlmInstanceManager>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IManagedLlmLifecycle, SailNexus.Services.Llm.Managed.ManagedLlmLifecycle>();
        services.AddSingleton<SailNexus.Services.Llm.Managed.IManagedLlmKeyManager, SailNexus.Services.Llm.Managed.ManagedLlmKeyManager>();

        // Admin system-metrics provider: composes Docker stats + Hangfire
        // monitoring + Redis INFO + SQL DMVs + in-process GC/CPU into a
        // single snapshot for /api/admin/analytics/system/metrics.
        services.AddScoped<SailNexus.Services.SystemMetrics.ISystemMetricsProvider,
            SailNexus.Services.SystemMetrics.SystemMetricsProvider>();

        // Admin sidebar System Status aggregator — composes the metrics
        // provider, scraper runs, LLM stats, managed-LLM, enrichment, and
        // Hangfire counts into a single DTO with a server-derived health
        // level. 10s cache via AnalyticsCachePolicy.SidebarSystemStatus.
        services.AddScoped<SailNexus.Services.Admin.ISidebarSystemStatusService,
            SailNexus.Services.Admin.SidebarSystemStatusService>();
        services.AddHostedService<SailNexus.Services.Admin.SidebarSystemStatusBroadcaster>();
        // Reconciler registered as singleton + forwarded HostedService so the
        // E2E bootstrap can resolve the same instance via the DI scope.
        // Cross-service signalling now goes through IBootGate
        // (BootSignals.ManagedLlmAdoption, BootSignals.ManagedLlmInitialReconcile)
        // — both fired from the reconciler's adoption pass + first steady-state
        // sweep, visible at /api/health/boot.
        services.AddSingleton<SailNexus.Services.Llm.Managed.ManagedLlmReconcilerHostedService>();
        services.AddHostedService(sp => sp.GetRequiredService<SailNexus.Services.Llm.Managed.ManagedLlmReconcilerHostedService>());
        services.AddHostedService<SailNexus.Services.Llm.Managed.ManagedLlmAutoStartHostedService>();
        // Idle reaper — auto-stops Running instances that haven't received a
        // request within ManagedLlm:Defaults:IdleStopMinutes. Additive to the
        // reconciler's crashed-flip / orphan-cleanup logic.
        services.AddHostedService<SailNexus.Services.Llm.Managed.ManagedLlmIdleReaperHostedService>();
        // LlmStartupService runs AFTER AutoStart so its per-server model
        // availability probes don't waste 10s per unreachable instance during
        // boot. Internally it awaits IManagedLlmReadinessGate.FirstPassCompletedTask
        // with a cap, so a hung AutoStart can't stall it indefinitely.
        services.AddHostedService<LlmStartupService>();
        services.AddHostedService<ScraperSystemStartupService>();
        // T-0688 Wave D: dispatch logic split out of the consumer into
        // IStreamMessageDispatcher (scoped) so the hosted service owns
        // polling + ACK + DLQ semantics and the dispatcher owns envelope
        // parsing + per-stream routing. The consumer creates a per-message
        // scope and resolves IStreamMessageDispatcher from it so payload
        // handlers keep their scoped lifetime. T-0688 Wave E narrowed the
        // single IScraperCallbackManager dep on the dispatcher into three
        // narrow services (status / semantic / fixture) — same per-message
        // scope, narrower deps per dispatch path.
        services.AddScoped<IStreamMessageDispatcher, StreamMessageDispatcher>();
        services.AddHostedService<ScraperStreamConsumerService>();

        // HeartbeatMonitorService is a singleton + hosted service so other services
        // can inject it to call TrackRun/UntrackRun when runs start or complete.
        services.AddSingleton<HeartbeatMonitorService>();
        services.AddHostedService(sp => sp.GetRequiredService<HeartbeatMonitorService>());

        // AlertTriggerService handles admin scraper alerts. User-facing alerts flow
        // through AlertMatcherBackgroundService + NotificationDispatcherBackgroundService
        // (registered above with the domain-event publisher).
        services.AddHostedService<AlertTriggerService>();

        services.AddHostedService<SailNexus.Monitoring.ScraperHealthMonitorService>();

        // Cluster dev bootstrap: triggers one initial recluster after the
        // dev/test seed corpus is loaded so /admin/clusters always has real
        // segments to render on first boot. NO-OP in Production (any
        // environment whose name is not Development/Testing/Staging).
        services.AddHostedService<SailNexus.Services.Hosted.ClusterDevBootstrapHostedService>();

        // Adaptive learning dev seeder: writes a small synthetic rule +
        // application bundle so /admin/adaptive-learning has real cards on
        // first boot, without waiting for a Python scrape to publish
        // rule_proposed / rule_applied envelopes. NO-OP in Production.
        services.AddHostedService<SailNexus.Services.Hosted.AdaptiveLearningDevSeederHostedService>();

        services.AddScoped<IScheduleExecutionService, ScheduleExecutionService>();
        services.AddScoped<IScheduleMaintenanceService, ScheduleMaintenanceService>();
        services.AddScoped<IScheduleReportingService, ScheduleReportingService>();

        // T-0688 — IScheduleBackgroundJobService god-interface split into
        // four narrow interfaces (enqueuer / canceller / reader / maintenance).
        services.AddScoped<IBackgroundJobEnqueuer, BackgroundJobEnqueuer>();
        services.AddScoped<IBackgroundJobCanceller, BackgroundJobCanceller>();
        services.AddScoped<IBackgroundJobReader, BackgroundJobReader>();
        services.AddScoped<IBackgroundJobMaintenance, BackgroundJobMaintenance>();

        services.AddScoped<ISchedulingStrategyService, SchedulingStrategyService>();

        services.Configure<ScheduleBackgroundJobOptions>(options =>
        {
            options.DefaultQueue = configuration.GetValue<string>("Hangfire:DefaultQueue", "default");
            options.JobRetentionDays = configuration.GetValue<int>("Hangfire:JobRetentionDays", 7);
            options.MaxRetryAttempts = configuration.GetValue<int>("Hangfire:MaxRetryAttempts", 3);
            options.EnableJobMonitoring = configuration.GetValue<bool>("Hangfire:EnableJobMonitoring", true);
            options.EnableAutoCleanup = configuration.GetValue<bool>("Hangfire:EnableAutoCleanup", true);
        });

        return services;
    }

    public static async Task InitializeApplicationServicesAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var configManager = scope.ServiceProvider.GetRequiredService<IScraperConfigurationManager>();
        await configManager.InitializeDefaultConfigurationsAsync();
    }
}
