# Feature Map

A single lookup table for finding where any feature lives in the
codebase. Use this when you need to answer "where is X implemented?"
before diving into a deep-dive doc.

Conventions: `path/in/repo` for files, `route` for HTTP endpoints,
`name` for class/interface names. Backend paths are relative to the
repo root; frontend paths are relative to `frontend/src/`; Python paths
are relative to `scraper_service/`.

## Backend HTTP API

Controllers live in `Controllers/`. Grouped by domain.

### Auth & users
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/auth` | `AuthController` | Login, logout, JWT issuance, refresh tokens |
| `api/mfa` | `MfaController` | TOTP setup, recovery codes, MFA verify |
| `api/user` | `UserController` | Profile, settings, account management |
| `api/subscription` | `SubscriptionController` | User-facing subscription state |
| `api/submissions` | `UserSubmissionsController` | User-submitted data corrections |

### Boats & listings
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/boats` | `BoatsController` | Core boat CRUD + search |
| `api/listings` | `BoatListingsController` | Live listing data |
| `api/boatenrichment` | `BoatEnrichmentController` | Enrichment jobs + moderation (see `BOAT_ENRICHMENT.md`) |
| `api/boats/{id}/ai-analysis` | `BoatAIAnalysisController` | Pro+ AI analysis |
| `api/images` | `ImagesController` | Boat image management |
| `api/deal-score-thresholds` | `DealScoreController` | Deal quality thresholds |

### Search & discovery
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/saved-searches` | `SavedSearchController` | Persisted user search filters |
| `api/favorites` | `FavoritesController` | Watchlists |
| `api/alert-subscriptions` | `AlertSubscriptionsController` | User alert rules (see `ALERTS_NOTIFICATIONS.md`) |
| `api/recommendations` | `RecommendationController` | Personalized recs (see `RECOMMENDATIONS.md`) |

### Semantic / market intelligence
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/semantic` | `SemanticIntelligenceController` | Clustering, recs, market intel |
| `api/marketmap` | `MarketMapController` | Market segmentation visuals |
| `api/market/segments` | `MarketSegmentsController` | Segment metrics + trends |
| `api/market` | `MarketController` | Market aggregates |
| `api/analytics` | `AnalyticsController` | Event analytics dashboards |
| `api/dataQuality` | `DataQualityController` | Data quality reporting |
| `api/locationIntelligence` | `LocationIntelligenceController` | Geo-based pricing + supply |
| `api/atlas` | `AtlasController` | Knowledge-base / semantic clustering UI |
| `api/atlas/bosun` | `AtlasBosunController` | Cluster reconciliation + maintenance |
| `api/url-classification` | `UrlClassificationController` | URL source categorization |

### Journey (Voyage)
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/journey` | `JourneyController` | Timeline feed, milestones, insights (see `VOYAGE.md`) |
| `api/journey/share/*` | `JourneyShareController` | Shareable journey links |

### Scrapers
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/scrapers` | `ScraperManagementController` | CRUD + lifecycle |
| `api/scrapers/admin` | `ScraperAdminController` | Operational admin |
| `api/scrapers/dashboard` | `ScraperDashboardController` | Real-time monitoring |
| `api/scrapers/run` | `ScraperRunController` | Run execution + logs |
| `api/scrapers/data` | `ScraperDataController` | Raw extraction inspection |
| `api/scrapers/lifecycle` | `ScraperLifecycleController` | **Python→.NET HTTP touchpoint** (boot/shutdown/registration) |
| `api/scrapers/python` | `ScraperPythonController` | Python worker coordination |
| `api/scrapers/templates` | `ScraperTemplateController` | Reusable templates |
| `api/scrapers/concurrency` | `ScraperConcurrencyController` | Rate-limit/queue mgmt |
| `api/anti-bot` | `AntiBotController` | Anti-bot status + reset (see `ANTI_BOT.md`) |
| `api/extraction-capture` | `ExtractionCaptureController` | Captured extraction samples |
| `api/extraction-review` | `ExtractionReviewController` | Manual extraction validation |
| `api/model-lab` | `ModelLabController` | Model performance testing |

### LLM runtime
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/llm` | `LlmController` | Core LLM query interface |
| `api/llm/activity` | `LlmActivityController` | Request/response history |
| `api/llm/activity/diagnostics` | `LlmActivityDiagnosticsController` | Detailed diagnostics |
| `api/llm/usage` | `LlmUsageController` | Token usage + billing |
| `api/llm/model-catalog` | `LlmModelCatalogController` | Available models |
| `api/llm/model-files` | `LlmModelFileController` | GGUF file mgmt |
| `api/llm/docker-engines` | `DockerEngineController` | Docker daemon mgmt (see `MANAGED_LLM_SETUP.md`) |
| `api/llm/managed-instances` | `ManagedLlmInstanceController` | Lifecycle for managed llama-server |
| `api/managed-llm/instances/{id}/ensure-running` | `ManagedLlmEnsureRunningController` | Auto-start on demand |
| `api/managed-llm/instances/{id}/touch` | `ManagedLlmTouchController` | Heartbeat |

### Admin / configuration
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/admin/health` | `AdminHealthController` | Aggregated 5-pill health (scrapers, enrichment, LLM, DB, queues) |
| `api/admin/audit` | `AdminAuditController` | Audit trails + logs |
| `api/admin/analytics` | `AdminAnalyticsController` | Admin dashboards |
| `api/admin/database` | `AdminDatabaseController` | DB diagnostics + ops |
| `api/admin/incidents` | `AdminIncidentsController` | Error tracking |
| `api/admin/notifications` | `AdminNotificationsController` | System-wide notifications |
| `api/admin/payments` | `AdminPaymentsController` | Billing admin |
| `api/admin/subscriptions` | `AdminSubscriptionsController` | Pro+ subscription mgmt |
| `api/admin/system-status` | `AdminSystemStatusController` | System health summary |
| `api/admin/system/containers` | `SystemContainersController` | Container orchestration |
| `api/admin/system/jobs` | `SystemJobsController` | Hangfire job mgmt |
| `api/admin/schedule` | `ScheduleController` | Manual job scheduling |
| `api/admin/alerts` | `ScraperAlertsController` | Scraper status alerts |
| `api/admin/boat-normalization` | `AdminBoatNormalizationController` | Boat data standardization |
| `api/admin/clusters` | `ClusterAdminController` | Semantic cluster ops + lineage |
| `api/admin/fixture-pipeline` | `FixturePipelineController` | Fixture ingestion |
| `api/admin/promoted-fixtures` | `PromotedFixturesController` | Featured listings |
| `api/admin/test-fixtures` | `TestFixturesController` | Test data generation |
| `api/admin/roles` | `RolesController` | User role mgmt |
| `api/feature-flags` | `FeatureFlagsController` | Toggles |
| `api/oauth-configuration` | `OAuthConfigurationController` | OAuth provider config |
| `api/dashboard` | `DashboardController` | Admin dashboard |
| `api/semantic-admin` | `SemanticAdminController` | AI clustering admin |
| `api/anti-bot-configuration` | `AntiBotConfigurationController` | Anti-bot knobs |
| `api/llm-configuration` | `LlmConfigurationController` | LLM model selection + tuning |
| `api/llm-provider` | `LlmProviderController` | Third-party LLM providers |
| `api/llm-server` | `LlmServerController` | LLM server endpoints |
| `api/llm-request-log` | `LlmRequestLogController` | LLM request log |
| `api/model-type-route` | `ModelTypeRouteController` | Model routing rules |
| `api/image-processing-configuration` | `ImageProcessingConfigurationController` | Image analysis settings |
| `api/extraction-pipeline-configuration` | `ExtractionPipelineConfigurationController` | Scraper extraction config |
| `api/proxy-provider-configuration` | `ProxyProviderConfigurationController` | Proxy service config |
| `api/python-bootstrap` | `PythonBootstrapController` | Python service init config |
| `api/quality-thresholds-configuration` | `QualityThresholdsConfigurationController` | Data quality gates |
| `api/resilience-configuration` | `ResilienceConfigurationController` | Retry/timeout policies |
| `api/scraper-service-configuration` | `ScraperServiceConfigurationController` | Scraper service params |
| `api/scraping-behavior-configuration` | `ScrapingBehaviorConfigurationController` | Scraper behavior rules |
| `api/service-url-configuration` | `ServiceUrlConfigurationController` | External service endpoints |
| `api/system-settings` | `SystemSettingsController` | Global system settings |
| `api/tool-calling-configuration` | `ToolCallingConfigurationController` | LLM tool-use config |
| `api/url-exclusion-rule` | `UrlExclusionRuleController` | Scraper URL filters |
| `api/configuration-import-export` | `ConfigurationImportExportController` | Config backup/restore |
| `api/enum-metadata` | `EnumMetadataController` | Enum definitions for UI |

### Notifications & billing
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/notifications` | `NotificationPreferencesController` | User notification settings |
| `api/push` | `PushSubscriptionController` | Web push subscriptions |
| `api/billing` | `BillingController` | Invoice + subscription lifecycle |

### Health & diagnostics
| Route prefix | Controller | Purpose |
|---|---|---|
| `api/health` | `HealthController` | Liveness + readiness |
| `api/python-health` | `PythonHealthController` | Python service health |
| `api/communication-test` | `ServiceCommunicationTestController` | Inter-service diagnostics |

## SignalR hubs (`Hubs/`)

| Hub | Path | What it broadcasts |
|---|---|---|
| `ScraperHub` | `/scraper-hub` | Scraper status + progress (per-run groups + admin) |
| `SemanticIntelligenceHub` | `/semantic-hub` | Clustering, market intel, learning optimization, recommendations changed |
| `RecommendationHub` | `/recommendation-hub` | Personalized recommendation deliveries + feedback |
| `NotificationHub` | `/notification-hub` | User notifications + Voyage events (reuses per-user groups) |
| `PriceUpdateHub` | `/price-update-hub` | Price changes + market data (`Boat_*`, `Market_*` groups) |
| `LlmActivityHub` | `/llm-activity-hub` | LLM request/response streaming + diagnostics |
| `SchedulingHub` | `/scheduling-hub` | Job scheduling UI updates |

All broadcasts originate from stream consumers / background services — **never from inbound HTTP handlers** (see `CLAUDE.md`).

## Background services (`Services/Hosted*.cs` or implementing `IHostedService`)

| Service | Type | Purpose |
|---|---|---|
| `ScraperStreamConsumerService` | Long-running | Reads every `scraper:*` Redis stream, dispatches to manager calls, ACKs |
| `EnrichmentResultsConsumer` | Long-running | Reads `enrichment:results`, applies to `BoatEnrichmentJob` (see `BOAT_ENRICHMENT.md`) |
| `AdaptiveLearningEventConsumer` | Long-running | Reads `scraper:learning_rules`, persists rules + applications (see `ADAPTIVE_LEARNING.md`) |
| `AlertMatcherBackgroundService` | Long-running | Matches new listings against alert subscriptions |
| `NotificationDispatcherBackgroundService` | Long-running | Dispatches notifications (email, push, in-app) |
| `ManagedLlmAutoStartHostedService` | Startup | Auto-starts default Ollama/llama-server on boot |
| `ManagedLlmIdleReaperHostedService` | Long-running | Stops idle LLM instances |
| `ManagedLlmReconcilerHostedService` | Long-running | Reconciles DB state vs Docker reality every 30s |
| `FeatureFlagStartupHostedService` | Startup | Loads feature flags into in-memory cache |
| `ClusterDemoBootstrapHostedService` | Startup | Seeds demo cluster data |
| `WebPushReadinessHostedService` | Startup | Initializes VAPID keys |
| `E2ELlmBootstrapHostedService` | Startup (E2E only) | Test-only LLM bootstrapping |

## Hangfire recurring jobs

All registered in `Services/Hangfire/RecurringJobs.cs` (or domain-specific schedulers).

### Adaptive learning + recommendations
| Job ID | Class | Cadence |
|---|---|---|
| `adaptive-learning-optimizer` | `AdaptiveLearningOptimizerJob` | Config-driven (see `ADAPTIVE_LEARNING.md`) |
| `adaptive-learning-dismissal-cleanup` | `AdaptiveLearningDismissalCleanupJob` | Daily 03:00 |
| `adaptive-learning-outcome-measurement` | `AdaptiveLearningOutcomeMeasurementJob` | Every 30 min |
| `semantic-recommendation-refresh` | `SemanticAnalysisTriggerJob` | Daily |
| `semantic-global-market-analysis` | `SemanticAnalysisTriggerJob` | 06:00 and 18:00 UTC |
| `semantic-index-reconcile` | `SemanticIndexReconcileJob` | Daily 03:00 |
| `semantic-feedback-sync` | `SemanticFeedbackSyncJob` | Hourly |
| `process-feedback-learning` | `FeedbackLearningJob` | Hourly |
| `update-effectiveness-scores` | `FeedbackLearningJob` | Daily |
| `analyze-feedback-patterns` | `FeedbackLearningJob` | Weekly |
| `cleanup-feedback-data` | `FeedbackLearningJob` | Monthly |
| `rebuild-cf-matrices` | `CollaborativeFilteringJob` | Hourly |
| `full-cf-rebuild` | `CollaborativeFilteringJob` | Weekly |
| `monitor-cf-health` | `CollaborativeFilteringJob` | Every 6h |
| `refresh-user-recommendations` | `PerUserRecommendationRefreshJob` | Daily |
| `process-new-listings-matching` | `PerUserRecommendationRefreshJob` | Every 4h |
| `refresh-trending-recommendations` | `PerUserRecommendationRefreshJob` | Every 6h |
| `broadcast-market-trends` | `RecommendationBroadcastJob` | Every 4h |
| `recalculate-broadcast-scores` | `RecommendationBroadcastJob` | Every 2h |
| `broadcast-seasonal-insights` | `RecommendationBroadcastJob` | Daily |

### Deal quality, pricing, market
| Job ID | Class | Cadence |
|---|---|---|
| `monitor-deal-quality` | `DealQualityMonitorJob` | Every 2h |
| `identify-hot-deals` | `DealQualityMonitorJob` | Every 4h |
| `update-all-deal-scores` | `DealQualityMonitorJob` | Daily 03:00 |
| `monitor-stale-listings` | `DealQualityMonitorJob` | Daily |
| `price-model-retrain` | `PriceModelRetrainJob` | Daily 03:30 |
| `daily-metrics-aggregation` | `DailyMetricsBackgroundJob` | Daily 02:00 |
| `market-trend-aggregation` | `MarketTrendAggregationJob` | Every 3h |
| `listing-demand-snapshot` | `ListingDemandSnapshotJob` | Hourly |

### Enrichment + image processing
| Job ID | Class | Cadence |
|---|---|---|
| `stale-enrichment-job-recovery` | `StaleEnrichmentJobRecoveryJob` | Every 5 min |
| `refresh-ai-analyses` | `ListingAnalysisSweepJob` | Daily 03:00 |
| `sweep-unprocessed-images` | `UnprocessedImageSweepJob` | Every 30 min |
| `sweep-unanalyzed-boat-images` | `UnanalyzedBoatImageSweepJob` | Every 2h |

### Alerts + notifications
| Job ID | Class | Cadence |
|---|---|---|
| `digest-flush` | `DigestFlushJob` | Every 5 min |
| `similar-boat-seed-resolver` | `SimilarBoatSeedResolverJob` | Hourly (at :05) |
| `pro-subscription-deactivation` | `ProSubscriptionDeactivationJob` | Hourly (at :15) |

### Maintenance + system
| Job ID | Class | Cadence |
|---|---|---|
| `scheduled-job-poller` | `ScheduledJobPollerJob` | Minutely |
| `log-integrity-quick-check` | `LogIntegrityVerificationJob` | Hourly |
| `log-integrity-full-check` | `LogIntegrityVerificationJob` | Daily |
| `catalog-domain-event-ttl-cleanup` | `CatalogDomainEventTtlCleanupJob` | Daily 03:00 |
| `seller-activity-detector` | `SellerActivityDetectorJob` | Every 6h (feature-flagged) |
| `watched-boat-rescrape` | `WatchedBoatRescrapeJob` | Every 15 min |

## Manager interfaces (`Managers/Interfaces/`)

Business logic orchestrators called from controllers. One per domain — controllers should be thin pass-throughs.

- **Boats / listings**: `IBoatsManager`, `IBoatListingsManager`, `IBoatEnrichmentManager`, `IListingManager`, `IImageManager`
- **Scrapers**: `IScraperManager`, `IScraperConfigurationManager`, `IScraperDataManager`, `IScraperTemplateManager`, `IScraperCallbackManager`, `IScraperErrorBoundaryManager`, `IScraperAlertsManager`, `IScrapingProfileManager`
- **Semantic / AI**: `ISemanticIntelligenceManager`, `IRecommendationManager`, `IAtlasManager`
- **Analytics / market**: `IAnalyticsManager`, `IDataQualityManager`, `IMarketAnalysisManager`, `IMarketComparableManager`, `IMarketMapManager`, `ILocationIntelligenceManager`
- **Users / journey**: `IUserManager`, `IJourneyManager`
- **Alerts / notifications**: `IAlertSubscriptionManager`, `IInquiryManager`
- **Admin / system**: `IAdminManager`, `IAdminHealthManager`, `IAdminUserManager`, `IAdminDatabaseClearManager`, `IAdminDatabaseDiagnosticsManager`, `IAdminDatabaseResetManager`, `IHealthManager`, `IConfigurationManager`, `IDashboardManager`, `IScheduleManager`, `ISchedulingManager`, `IExtractionReviewManager`, `IDocumentationManager`, `IWatchedBoatRescrapeManager`

## Frontend

### Routes (`frontend/src/routes/`)

**Public**: `/`, `/auth`, `/login`, `/signup`, `/forgot-password`,
`/reset-password`, `/mfa`, `/boats`, `/boat-listings`, `/blog`, `/faq`,
`/help`, `/learn`, `/voyage`, `/contact`, `/terms`, `/privacy`,
`/subscription`, `/checkout`.

**Authenticated `/app/*`**:
- `dashboard`, `overview`, `alerts`, `profile`, `settings`,
  `billing`, `notifications`, `help` — user-facing dashboards.
- `atlas/{bosun,constellation,entry/[slug],glossary,history,lab/[slug],pillar/[slug],progress}` — knowledge base.
- `boats/[id]`, `boat-listings/[id]`, `comparison/[id]`, `favorites`,
  `recommendations` — boat-centric views.
- `market-intelligence`, `market-analysis`, `market-map`,
  `analytics`, `location`, `globe` — market views.
- `semantic-clustering`, `deals`, `journey` — advanced features.
- `submit-listing`, `submit-model`, `my-submissions` — user
  contributions.

**Admin `/admin/*`** (separate route tree): mirrors the
`AdminController` API surface — anti-bot panel, scraper admin,
adaptive-learning, enrichment moderation, managed LLM, etc.

### Major stores (`frontend/src/lib/stores/`)

Svelte 5 runes-based. One per domain.

- **Session/profile**: `authStore`, `appStore`, `profileStore`,
  `userLocationStore`, `subscriptionStore`, `mfaStore`.
- **Boat data**: `boatStore`, `boatModelsStore`,
  `boatComparisonStore`, `boatFavoritesBulkStore`,
  `boatModelDraftStore`, `favoritesStore`, `filterStore`,
  `mapFilterStore`.
- **Notifications**: `notificationStore`, `notificationsStore`,
  `notificationManagementStore`, `toastStore`.
- **Analytics**: `analytics/{marketStore, dealsStore, kpiStore,
  pulseStore, nearMeStore}`, `adminAnalyticsStore`.
- **AI / semantic**: `atlasStore`, `semanticStore`,
  `clusterAdminStore`, `recommendationStore`, `modelLabStore`,
  `adaptiveLearningStore`, `managedLlmStore`, `llmActivityStore`.
- **Scraper / extraction**: `scraperStore`, `scraperMetricsStore`,
  `scraperTemplateStore`, `extractionCaptureStore`,
  `extractionReviewStore`, `enrichmentStore`, `enumStore`.
- **Journey**: `journeyStore` (see `VOYAGE.md`).
- **System**: `featureFlagStore`, `dashboardStore`,
  `schedulingStore`, `submissionStore`, `oceanStore`.

### Services

- **API client**: `frontend/src/lib/services/apiService.ts` (fetch
  wrapper with auth + retries).
- **SignalR**: `frontend/src/lib/services/signalrService.svelte.ts`
  (one connection per hub, exposed via runes).
- **Constants/types**: `frontend/src/lib/constants/signalr.ts`,
  `frontend/src/lib/types/signalr.ts` (hub names + payload types).

### Component groups (`frontend/src/lib/components/`)

`admin/`, `ai/`, `alerts/`, `analytics/`, `atlas/`, `auth/`,
`billing/`, `boat-detail/`, `boats/`, `charts/`, `clustering/`,
`common/`, `comparison/`, `conversion/`, `dashboard/`, `deals/`,
`favorites/`, `filters/`, `forms/`, `globe/`, `layout/`, `listings/`,
`llm-activity/`, `location/`, `map/`, `market-map/`, `notifications/`,
`pricing/`, `recommendations/`, `scheduling/`, `search/`, `semantic/`,
`settings/`, `submissions/`, `subscription/`, `ui/`.

## Python scraper

### Top-level packages (`scraper_service/`)

`adaptive/` (rejection feedback, URL learning), `api/` (FastAPI
routers), `browser/` (Crawl4AI + stealth), `cancellation/`,
`config/` (DB-sourced config singleton), `data/`, `engines/`,
`extraction/` (LLM-powered extraction + adaptive rule application),
`extraction_pipeline/`, `integrations/` (anti-bot, callback
publisher), `middleware/`, `ml/` (quality predictor, pattern
learning), `models/` (Pydantic wire models), `monitoring/`,
`observability/`, `optimization/`, `quality/`, `schemas/`,
`scripts/`, `semantic/`, `services/` (enrichment, scheduler),
`streams/` (Redis consumers/publishers), `templates/`, `testing/`,
`tests/`, `tools/`, `transport/` (LLM routing/load-balancing),
`utils/`, `validators/`, `vector/` (Qdrant).

### FastAPI routers

| Prefix | Module | Purpose |
|---|---|---|
| `/api/v1/scrapers` | `api/scraper_health_api.py` | Per-scraper reachability |
| `/api/v1` | `api/crawl4ai_api.py` | Browser fetch, HTML/markdown |
| `/api/v1/llm` | `api/llm_endpoints.py` | Inference routing, streaming |
| `/vision` | `api/vision_endpoints.py` | Image analysis |
| `/api/v1/anti-bot` | `api/anti_bot_api.py` | Status + reset (see `ANTI_BOT.md`) |
| `/api/v1/semantic` | `api/semantic_api.py` + nested | Clustering, recs, market |
| `/api/v1/semantic` (atlas) | `api/atlas_routes.py` | Atlas semantic ops |
| `/api/v1/adaptive-learning` | `api/adaptive_learning/__init__.py` | Rejection feedback + URL learning |
| `/api/v1/admin` | `api/admin_api_pkg/` | Reset, capture replay, config mgmt |
| `/optimization` | `api/optimization_routes.py` | Performance tuning |
| `/api/v1/images` | `api/image_download_api.py` | Image fetching + caching |
| `/api/v1/fixtures` | `api/fixture_pipeline_api.py` | Test fixture pipeline |
| `/api/v1/service` | `api/log_endpoints.py` | Service logs |
| `/api/v1/n8n` | `api/n8n_webhooks.py` | n8n workflow triggers |
| `/api/v1/webhooks` | `api/moderation_webhooks.py` | Content moderation |
| `/monitoring` | `api/monitoring_routes_pkg/` | Error tracking + performance |

### Stream consumers (started in `main.py` lifespan)

| Consumer | Reads | Does |
|---|---|---|
| `EnrichmentStreamConsumer` (`streams/enrichment_stream_consumer.py`) | `enrichment:requests` (group `python-enricher`) | Dispatches to `services.enrichment_service.handle`, publishes to `enrichment:results` (DLQ: `enrichment:results:dlq`) |
| `LearningRulesConsumer` (`streams/learning_rules_consumer.py`) | `scraper:learning_rules` (group `python-rules-mirror`) | Invalidates `extraction.adaptive_rules_cache.AdaptiveRulesCache` on rule deactivation/metric updates |

### Background services (`main.py` lifespan)

`CaptureRetryService`, `LlmTransport` + `LoadBalancer`,
`LlmCancellationSignal`, `VectorService` (Qdrant or sklearn fallback),
`ProxyService`, `RedisStreamsPublisher`, `PipelineStateManager`,
`CallbackPublisher`, semantic intelligence init, adaptive learning
init, `QualityPredictor`, `SchedulerService`, `ProductionOptimizer`,
`HealthMonitor`, `ConfigPollingService` (60s fallback refresh from
.NET), `ToolConfigAsyncInit`, `AutoPipeline` (fixture generation),
`ServiceCachePoller`.

## Redis streams (canonical inventory)

| Stream | Direction | Consumer group(s) | Purpose |
|---|---|---|---|
| `scraper:status` | py → .net | `sailnexus-backend` | Run lifecycle states |
| `scraper:progress` | py → .net | `sailnexus-backend` | Progress %, stage |
| `scraper:listings` | py → .net | `sailnexus-backend` | Extracted listings |
| `scraper:semantic` | py → .net | `sailnexus-backend` | Per-listing semantic payloads |
| `scraper:heartbeat` | py → .net | `sailnexus-backend` | Liveness pings |
| `scraper:errors` | py → .net | `sailnexus-backend` | Error events |
| `scraper:enrichment` | py → .net | `sailnexus-backend` | Enrichment progress markers |
| `scraper:fixture` | py → .net | `sailnexus-backend` | Test-fixture events |
| `scraper:worker` | py → .net | `sailnexus-backend` | Worker registration/state |
| `scraper:learning_rules` | py ↔ .net | `sailnexus-backend` (.net) + `python-rules-mirror` (py) | Rule proposed/applied/deactivated/metric updates |
| `enrichment:requests` | .net → py | `python-enricher` | Enrichment requests |
| `enrichment:results` | py → .net | `dotnet-enrichment` | Enrichment results |
| `enrichment:results:dlq` | py → (n/a) | (dead-letter) | Poison messages |
| `llm:activity` | py → .net | `sailnexus-backend` | LLM request/response activity |

Schemas: `scraper_service/streams/schemas.py` (Python) +
`DTOs/Scrapers/Streams/*.cs` (.NET). Both sides must agree on every
envelope shape.

## Where to next

- Subsystem deep-dives: `ANTI_BOT.md`, `BOAT_ENRICHMENT.md`,
  `ADAPTIVE_LEARNING.md`, `VOYAGE.md`, `MANAGED_LLM_SETUP.md`,
  `RECOMMENDATIONS.md`, `ALERTS_NOTIFICATIONS.md`.
- Architecture overviews: `BACKEND_ARCHITECTURE.md`,
  `FRONTEND_ARCHITECTURE.md`, `PYTHON_SCRAPER_ARCHITECTURE.md`.
- Wire-level contracts: `INTEGRATION_PATTERNS.md`.
- Repo conventions: `CLEANUP_CONVENTIONS.md`,
  `EF_MIGRATIONS_TROUBLESHOOTING.md`, `SECRETS.md`.
