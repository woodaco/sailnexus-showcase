using Microsoft.EntityFrameworkCore;
using SailNexus.Models;
using SailNexus.Models.Alerts;
using SailNexus.Models.Analytics;
using SailNexus.Models.Atlas;
using SailNexus.Models.Catalog;
using SailNexus.Models.Auth;
using SailNexus.Models.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Configuration;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Extractions;
using SailNexus.Models.Extractions.Templates;
using SailNexus.Models.FeatureFlags;
using SailNexus.Models.Listings;
using SailNexus.Models.LlmTemplates;
using SailNexus.Models.LocationIntelligence;
using SailNexus.Models.Notifications;
using SailNexus.Models.Ownership;
using SailNexus.Models.Safety;
using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;
using SailNexus.Models.Security;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Models.Subscription;
using SailNexus.Models.Testing;
using SailNexus.Models.Travel;

namespace SailNexus.Data;

public class SailboatNexusContext : DbContext
{
    public SailboatNexusContext(DbContextOptions<SailboatNexusContext> options)
        : base(options)
    {
    }

    public virtual DbSet<User> Users { get; set; }
    public virtual DbSet<Boat> Boats { get; set; }
    public virtual DbSet<BoatListing> BoatListings { get; set; }
    public virtual DbSet<PriceHistory> PriceHistories { get; set; }
    public virtual DbSet<BlueWaterRating> BlueWaterRatings { get; set; }
    public virtual DbSet<SavedSearch> SavedSearches { get; set; }
    public virtual DbSet<UserFavorite> UserFavorites { get; set; }
    public virtual DbSet<UserFavoriteBoat> UserFavoriteBoats { get; set; }
    public virtual DbSet<UserBoatView> UserBoatViews { get; set; }
    public virtual DbSet<ListingImage> ListingImages { get; set; }
    public virtual DbSet<BoatImage> BoatImages { get; set; }
    public virtual DbSet<ScrapingJob> ScrapingJobs { get; set; }
    public virtual DbSet<UserPreferences> UserPreferences { get; set; }
    public virtual DbSet<UserInteraction> UserInteractions { get; set; }

    // Documentation System DbSets
    public virtual DbSet<BoatDocumentEntity> BoatDocuments { get; set; }

    // User device registration (FCM tokens for push) — kept; used by the new
    // PushChannelAdapter.
    public virtual DbSet<UserDeviceEntity> UserDevices { get; set; }

    // ===== Alert & Notification System (domain-driven rebuild) =====
    // Replaces the legacy PriceAlert / Notification / NotificationPreferencesEntity /
    // NotificationLog / NotificationRule tables. See plan harmonic-singing-reef.
    public virtual DbSet<AlertSubscription> AlertSubscriptions { get; set; }
    public virtual DbSet<AlertSubscriptionAudit> AlertSubscriptionAudits { get; set; }
    public virtual DbSet<NotificationPreferences> NotificationPreferences { get; set; }
    public virtual DbSet<NotificationEvent> NotificationEvents { get; set; }
    public virtual DbSet<NotificationDelivery> NotificationDeliveries { get; set; }
    public virtual DbSet<DigestBatch> DigestBatches { get; set; }
    public virtual DbSet<CatalogDomainEvent> CatalogDomainEvents { get; set; }

    // Web Push (VAPID / RFC 8030) — browser push subscriptions and server-side
    // VAPID configuration. Distinct from UserDevices (FCM/APNs native tokens).
    public virtual DbSet<PushSubscription> PushSubscriptions { get; set; }
    public virtual DbSet<PushNotificationConfiguration> PushNotificationConfigurations { get; set; }

    // Public contact-form submissions (anonymous intake + admin triage).
    public virtual DbSet<SailNexus.Models.Support.ContactSubmission> ContactSubmissions { get; set; }

    // Configuration DbSets
    public virtual DbSet<SystemSettings> SystemSettings { get; set; }
    public virtual DbSet<SystemSettingsHistory> SystemSettingsHistory { get; set; }
    public virtual DbSet<AdaptiveLearningConfiguration> AdaptiveLearningConfigurations { get; set; }
    public virtual DbSet<LlmConfiguration> LlmConfigurations { get; set; }

    // ── Extraction templates (Phase 2 refactor: replaces hardcoded Python prompts/schemas/enums) ──
    public virtual DbSet<ContentType> ContentTypes { get; set; }
    public virtual DbSet<TruncationPolicy> TruncationPolicies { get; set; }
    public virtual DbSet<PromptTemplate> PromptTemplates { get; set; }
    public virtual DbSet<ExtractionTemplate> ExtractionTemplates { get; set; }
    public virtual DbSet<FieldSchema> FieldSchemas { get; set; }
    public virtual DbSet<EnumMappingGroup> EnumMappingGroups { get; set; }
    public virtual DbSet<EnumMapping> EnumMappings { get; set; }
    public virtual DbSet<CleaningRule> CleaningRules { get; set; }
    public virtual DbSet<SiteProfile> SiteProfiles { get; set; }
    public virtual DbSet<LlmServer> LlmServers { get; set; }
    public virtual DbSet<LlmServerModelConfig> LlmServerModelConfigs { get; set; }
    public virtual DbSet<LlmModelFile> LlmModelFiles { get; set; }
    public virtual DbSet<ManagedLlmInstance> ManagedLlmInstances { get; set; }
    public virtual DbSet<DockerEngine> DockerEngines { get; set; }
    public virtual DbSet<ModelFileEnginePresence> ModelFileEnginePresences { get; set; }
    public virtual DbSet<ManagedGpuAllocation> ManagedGpuAllocations { get; set; }
    public virtual DbSet<LlmRequestLog> LlmRequestLogs { get; set; }
    public virtual DbSet<LlmActivityMinute> LlmActivityMinutes { get; set; }
    public virtual DbSet<LlmServerHealthLog> LlmServerHealthLogs { get; set; }
    public virtual DbSet<LlmProvider> LlmProviders { get; set; }
    public virtual DbSet<LlmProviderModel> LlmProviderModels { get; set; }
    public virtual DbSet<LlmUsageRecord> LlmUsageRecords { get; set; }
    public virtual DbSet<ModelTypeRoute> ModelTypeRoutes { get; set; }
    public virtual DbSet<ServiceUrlConfiguration> ServiceUrlConfigurations { get; set; }
    public virtual DbSet<ScraperServiceConfiguration> ScraperServiceConfigurations { get; set; }
    public virtual DbSet<ImageProcessingConfiguration> ImageProcessingConfigurations { get; set; }
    public virtual DbSet<QualityThresholdsConfiguration> QualityThresholdsConfigurations { get; set; }
    public virtual DbSet<ResilienceConfiguration> ResilienceConfigurations { get; set; }
    public virtual DbSet<StartupRetryConfiguration> StartupRetryConfigurations { get; set; }
    public virtual DbSet<QdrantConfiguration> QdrantConfigurations { get; set; }
    public virtual DbSet<ConfigPollingConfiguration> ConfigPollingConfigurations { get; set; }
    public virtual DbSet<ProxyProviderConfiguration> ProxyProviderConfigurations { get; set; }
    public virtual DbSet<ToolCallingConfiguration> ToolCallingConfigurations { get; set; }
    public virtual DbSet<JobExecutionConfiguration> JobExecutionConfigurations { get; set; }
    public virtual DbSet<SignalRConfiguration> SignalRConfigurations { get; set; }
    public virtual DbSet<MarketAnalysisConfiguration> MarketAnalysisConfigurations { get; set; }
    public virtual DbSet<CacheConfiguration> CacheConfigurations { get; set; }
    public virtual DbSet<AlertPollingConfiguration> AlertPollingConfigurations { get; set; }
    public virtual DbSet<AuthenticationConfiguration> AuthenticationConfigurations { get; set; }
    public virtual DbSet<OAuthConfiguration> OAuthConfigurations { get; set; }
    public virtual DbSet<ExternalServiceConfiguration> ExternalServiceConfigurations { get; set; }
    public virtual DbSet<ScrapingBehaviorConfiguration> ScrapingBehaviorConfigurations { get; set; }
    public virtual DbSet<AntiBotConfiguration> AntiBotConfigurations { get; set; }
    public virtual DbSet<DomainStrategyCache> DomainStrategyCaches { get; set; }
    public virtual DbSet<ExtractionPipelineConfiguration> ExtractionPipelineConfigurations { get; set; }

    // Scraper Management DbSets
    public virtual DbSet<ScraperConfiguration> ScraperConfigurations { get; set; }
    public virtual DbSet<ScraperRun> ScraperRuns { get; set; }
    public virtual DbSet<ScraperActivityLog> ScraperActivityLogs { get; set; }
    public virtual DbSet<ScraperStatistics> ScraperStatistics { get; set; }
    public virtual DbSet<ScraperAlert> ScraperAlerts { get; set; }
    public virtual DbSet<AlertHistory> AlertHistory { get; set; }
    public virtual DbSet<ScraperTemplate> ScraperTemplates { get; set; }
    public virtual DbSet<ScraperTemplateParameter> ScraperTemplateParameters { get; set; }
    public virtual DbSet<FixturePipelineRun> FixturePipelineRuns { get; set; }

    // Extraction Pipeline Visibility DbSets
    public virtual DbSet<ExtractionPipelineCapture> ExtractionPipelineCaptures { get; set; }
    public virtual DbSet<ExtractionPipelineStep> ExtractionPipelineSteps { get; set; }

    // Extraction Review & DOM Replay DbSets
    public virtual DbSet<DomReplayCapture> DomReplayCaptures { get; set; }
    public virtual DbSet<ExtractedElement> ExtractedElements { get; set; }
    public virtual DbSet<ExtractionReview> ExtractionReviews { get; set; }

    // Fixture Library (promoted from approved moderation)
    public virtual DbSet<SailNexus.Models.Fixtures.PromotedFixture> PromotedFixtures { get; set; }

    // Model Comparison Lab
    public virtual DbSet<SailNexus.Models.ModelLab.ModelComparisonRun> ModelComparisonRuns { get; set; }
    public virtual DbSet<SailNexus.Models.ModelLab.ModelComparisonResult> ModelComparisonResults { get; set; }

    // LLM Template Generation System DbSets
    public virtual DbSet<LlmGeneratedTemplate> LlmGeneratedTemplates { get; set; }
    public virtual DbSet<LlmTemplateValidationResult> LlmTemplateValidationResults { get; set; }
    public virtual DbSet<LlmTemplateRefinement> LlmTemplateRefinements { get; set; }
    public virtual DbSet<WebsiteAnalysis> WebsiteAnalyses { get; set; }
    public virtual DbSet<WebsiteFieldMapping> WebsiteFieldMappings { get; set; }
    public virtual DbSet<LlmTemplateMetrics> LlmTemplateMetrics { get; set; }

    // Analytics and Performance DbSets
    public virtual DbSet<UserSession> UserSessions { get; set; }
    public virtual DbSet<SearchAnalytics> SearchAnalytics { get; set; }
    public virtual DbSet<SemanticSearchEvent> SemanticSearchEvents { get; set; }
    public virtual DbSet<SearchActivity> SearchActivities { get; set; }
    public virtual DbSet<ListingMetrics> ListingMetrics { get; set; }
    public virtual DbSet<ApiRateLimit> ApiRateLimits { get; set; }
    public virtual DbSet<ApiUsageLog> ApiUsageLogs { get; set; }
    public virtual DbSet<DataQualityMetric> DataQualityMetrics { get; set; }
    public virtual DbSet<DataQualityIssue> DataQualityIssues { get; set; }
    public virtual DbSet<AuditLog> AuditLogs { get; set; }
    public virtual DbSet<DailyMetrics> DailyMetrics { get; set; }
    public virtual DbSet<ScheduledJob> ScheduledJobs { get; set; }
    public virtual DbSet<ScheduledJobExecution> ScheduledJobExecutions { get; set; }
    public virtual DbSet<ScheduleTemplate> ScheduleTemplates { get; set; }
    public virtual DbSet<ScheduleConflict> ScheduleConflicts { get; set; }
    public virtual DbSet<ScheduleAnalytics> ScheduleAnalytics { get; set; }

    // Payment and Subscription DbSets
    public virtual DbSet<UserPaymentMethod> UserPaymentMethods { get; set; }
    public virtual DbSet<PaymentRecord> PaymentRecords { get; set; }
    public virtual DbSet<UserSubscription> UserSubscriptions { get; set; }
    public virtual DbSet<SubscriptionHistory> SubscriptionHistories { get; set; }
    public virtual DbSet<ProcessedStripeEvent> ProcessedStripeEvents { get; set; }

    // Boat Enrichment System (single table + match + dom + approved-cache)
    public virtual DbSet<BoatEnrichmentJob> BoatEnrichmentJobs { get; set; } = null!;
    public virtual DbSet<SailboatDataMatch> SailboatDataMatches { get; set; } = null!;
    public virtual DbSet<SailboatDataDomCapture> SailboatDataDomCaptures { get; set; } = null!;
    public virtual DbSet<ApprovedBoatMapping> ApprovedBoatMappings { get; set; } = null!;
    public virtual DbSet<BoatEnrichmentStageRun> BoatEnrichmentStageRuns { get; set; } = null!;

    // Enhanced Business Entities DbSets
    public virtual DbSet<Broker> Brokers { get; set; }
    public virtual DbSet<BrokerReview> BrokerReviews { get; set; }
    public virtual DbSet<GeographicRegion> GeographicRegions { get; set; }
    public virtual DbSet<Marina> Marinas { get; set; }
    public virtual DbSet<MarketComparable> MarketComparables { get; set; }
    public virtual DbSet<MarketTrend> MarketTrends { get; set; }
    public virtual DbSet<SailNexus.Models.Analytics.DataQualityAssessment> DataQualityAssessments { get; set; } = null!;
    public virtual DbSet<SailNexus.Models.Analytics.ModelPrediction> ModelPredictions { get; set; } = null!;

    // Documentation Model DbSets (from broken down Documentation.cs)
    public virtual DbSet<SurveyReport> SurveyReports { get; set; }
    public virtual DbSet<MaintenanceRecord> MaintenanceRecords { get; set; }
    public virtual DbSet<MaintenanceSchedule> MaintenanceSchedules { get; set; }
    public virtual DbSet<InsuranceRecord> InsuranceRecords { get; set; }
    public virtual DbSet<RegistrationRecord> RegistrationRecords { get; set; }
    public virtual DbSet<OwnershipHistory> OwnershipHistories { get; set; }
    public virtual DbSet<SafetyComplianceReport> SafetyComplianceReports { get; set; }
    public virtual DbSet<BoatHistoryEntry> BoatHistoryEntries { get; set; }

    // Data Quality System DbSets
    public virtual DbSet<DataQualityReport> DataQualityReports { get; set; }

    // Semantic Intelligence System DbSets
    public virtual DbSet<SemanticAnalysisResult> SemanticAnalysisResults { get; set; }
    public virtual DbSet<ArchivedSemanticAnalysisResult> ArchivedSemanticAnalysisResults { get; set; }
    public virtual DbSet<SemanticCluster> SemanticClusters { get; set; }
    public virtual DbSet<SemanticClusterItem> SemanticClusterItems { get; set; }
    public virtual DbSet<SemanticConfigChangeAudit> SemanticConfigChangeAudits { get; set; }
    public virtual DbSet<ClusterOperationAudit> ClusterOperationAudits { get; set; }
    public virtual DbSet<MarketIntelligenceResult> MarketIntelligenceResults { get; set; }
    public virtual DbSet<MarketSegmentResult> MarketSegmentResults { get; set; }
    public virtual DbSet<SemanticRecommendationResult> SemanticRecommendationResults { get; set; }
    public virtual DbSet<SemanticRecommendationItem> SemanticRecommendationItems { get; set; }
    public virtual DbSet<AdaptiveLearningResult> AdaptiveLearningResults { get; set; }
    public virtual DbSet<AdaptiveLearningRule> AdaptiveLearningRules { get; set; }
    public virtual DbSet<AdaptiveLearningRuleApplication> AdaptiveLearningRuleApplications { get; set; }
    public virtual DbSet<AdaptiveLearningInsightDismissal> AdaptiveLearningInsightDismissals { get; set; }
    public virtual DbSet<AdaptiveLearningRecommendationOutcome> AdaptiveLearningRecommendationOutcomes { get; set; }
    public virtual DbSet<PatternRecognitionResult> PatternRecognitionResults { get; set; }
    public virtual DbSet<ExtractionFeedback> ExtractionFeedbacks { get; set; }
    public virtual DbSet<ExtractionRule> ExtractionRules { get; set; }
    public virtual DbSet<ClusterMaintenanceRun> ClusterMaintenanceRuns { get; set; }
    public virtual DbSet<SailNexus.Models.Discovery.SegmentSubscription> SegmentSubscriptions { get; set; }
    public virtual DbSet<UserSimilarityScore> UserSimilarityScores { get; set; }
    public virtual DbSet<BoatSimilarityScore> BoatSimilarityScores { get; set; }
    public virtual DbSet<UserRejection> UserRejections { get; set; }
    public virtual DbSet<UserInteractionRecord> UserInteractionRecords { get; set; }

    // URL classification learning store — cross-run cache of LLM URL ranking
    // outcomes, keyed by normalized URL template. Drives the crawl frontier's
    // tier-1 short-circuit. Admin-editable exclusion rules live alongside it.
    public virtual DbSet<UrlClassificationPattern> UrlClassificationPatterns { get; set; }
    public virtual DbSet<UrlExclusionRule> UrlExclusionRules { get; set; }

    // A/B Testing Framework DbSets
    public virtual DbSet<ExperimentConfiguration> ExperimentConfigurations { get; set; }
    public virtual DbSet<ExperimentVariant> ExperimentVariants { get; set; }
    public virtual DbSet<ExperimentAssignment> ExperimentAssignments { get; set; }
    public virtual DbSet<ExperimentResult> ExperimentResults { get; set; }

    // NOTE: Removed ~100 over-engineered semantic intelligence entities from:
    // - LearningSystems/ folder (33 files)
    // - ClusteringSystem/ folder (32 files)
    // - RecommendationSystems/ folder (15 files)
    // - OtherSystems/ folder (19 files)
    // - Analytics/ folder (9 files)
    // Core entities retained in Models/SemanticIntelligence/ root

    // Location Intelligence System DbSets
    public virtual DbSet<GeographicMarketIntelligence> GeographicMarketIntelligence { get; set; }
    public virtual DbSet<UserLocationPreferences> UserLocationPreferences { get; set; }
    public virtual DbSet<TravelAnalysis> TravelAnalysis { get; set; }

    // Security and Log Integrity DbSets
    public virtual DbSet<LogIntegrityHash> LogIntegrityHashes { get; set; }
    public virtual DbSet<LoginLocation> LoginLocations { get; set; }
    public virtual DbSet<RevokedToken> RevokedTokens { get; set; }

    // Travel and Inquiry DbSets
    public virtual DbSet<TravelPlan> TravelPlans { get; set; }
    public virtual DbSet<OptimizedTrip> OptimizedTrips { get; set; }
    public virtual DbSet<BrokerInquiry> BrokerInquiries { get; set; }
    public virtual DbSet<ShowingRequest> ShowingRequests { get; set; }
    public virtual DbSet<SurveyRequest> SurveyRequests { get; set; }
    public virtual DbSet<FinancingInquiry> FinancingInquiries { get; set; }

    // ===== Sailing Atlas — knowledge codex, glossary, interactive labs,
    // history atlas, and per-user progression. Introduced by the
    // "Sailing Atlas" initiative (plan mossy-twirling-frog Phase 0). =====
    public virtual DbSet<Pillar> AtlasPillars { get; set; }
    public virtual DbSet<Topic> AtlasTopics { get; set; }
    public virtual DbSet<CodexEntry> AtlasCodexEntries { get; set; }
    public virtual DbSet<GlossaryTerm> AtlasGlossaryTerms { get; set; }
    public virtual DbSet<InteractiveLab> AtlasInteractiveLabs { get; set; }
    public virtual DbSet<HistoricalPort> AtlasHistoricalPorts { get; set; }
    public virtual DbSet<FamousVoyage> AtlasFamousVoyages { get; set; }
    public virtual DbSet<UserAtlasProgress> AtlasUserProgress { get; set; }
    public virtual DbSet<UserCodexEntryState> AtlasUserCodexEntryStates { get; set; }
    public virtual DbSet<UserInteractiveLabState> AtlasUserLabStates { get; set; }
    public virtual DbSet<UserGlossaryTermState> AtlasUserGlossaryTermStates { get; set; }
    public virtual DbSet<Quiz> AtlasQuizzes { get; set; }
    public virtual DbSet<QuizQuestion> AtlasQuizQuestions { get; set; }
    public virtual DbSet<AtlasAuthoringJob> AtlasAuthoringJobs { get; set; }
    public virtual DbSet<UserHistoricalPortVisit> AtlasUserHistoricalPortVisits { get; set; }
    public virtual DbSet<UserFamousVoyageVisit> AtlasUserFamousVoyageVisits { get; set; }
    public virtual DbSet<VoyageWaypoint> AtlasVoyageWaypoints { get; set; }

    public virtual DbSet<SailNexus.Models.Journey.VoyageSnapshot> VoyageSnapshots { get; set; }

    // Feature flag persistence + audit log. DB is the single source of truth;
    // missing rows fall back to FeatureFlagRegistry defaults.
    public virtual DbSet<FeatureFlagState> FeatureFlagStates { get; set; } = null!;
    public virtual DbSet<FeatureFlagAuditEntry> FeatureFlagAuditEntries { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply every IEntityTypeConfiguration in this assembly EXCEPT auth mappings.
        // ApplicationUser belongs to IdentityContext, so Data/Mappings/Auth/* must not be
        // pulled into this context's model — otherwise EF warns "mapped then ignored".
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(SailboatNexusContext).Assembly,
            type => type.Namespace is null
                 || !type.Namespace.Contains("Mappings.Auth", StringComparison.Ordinal));
    }

}


