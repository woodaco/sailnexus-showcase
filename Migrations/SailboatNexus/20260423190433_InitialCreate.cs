using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdaptiveLearningConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdaptationStrategy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "balanced"),
                    LearningRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.1m),
                    ConfidenceThreshold = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.7m),
                    MaxRulesPerScraper = table.Column<int>(type: "int", nullable: false, defaultValue: 50),
                    OptimizationFrequency = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "weekly"),
                    PerformanceThreshold = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.6m),
                    AutoOptimization = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    FeedbackIncorporation = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ExperimentalFeatures = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdaptiveLearningConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdminAudit",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UserEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: true),
                    OldValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Details = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsSuccessful = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminAudit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AlertPollingConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PriceAlertCheckIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    UserAlertCheckIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    SmartAlertCheckIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    AlertTriggerCheckIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    PriceAlertStartupDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    UserAlertStartupDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    SmartAlertStartupDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    AlertTriggerStartupDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    DigestBatchIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    DigestStartupDelayMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    DigestErrorRetryMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    ScraperHealthCheckIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    ScraperHealthErrorRetryMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    HeartbeatCheckIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    HeartbeatStaleThresholdMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    HeartbeatStartupDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    HeartbeatWarningThresholdMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    QualityMonitoringIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    QualityAlertCooldownMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    QualityMonitoringMaxEventsInQueue = table.Column<int>(type: "int", nullable: false, defaultValue: 1000),
                    QualityMonitoringMaxPerCycle = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    MetricsAggregationIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    RateLimitStatsIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    LogMetricsAggregationIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    StatusPollingStartDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    StatusPollingIntervalSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlertPollingConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AntiBotConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DefaultFetchStrategy = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "Auto"),
                    EnableSessionWarmup = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    WarmupTimeoutMs = table.Column<int>(type: "int", nullable: false, defaultValue: 10000),
                    SessionTtlSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 1500),
                    MaxSessionsPerDomain = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    RateLimitMinDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 1500),
                    RateLimitMaxDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 4000),
                    RateLimitMaxConcurrentPerDomain = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    CircuitBreakerOpenSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    CircuitBreakerBotDetectionOpenSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    CircuitBreakerGeoBlockOpenSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CircuitBreakerCloudflareOpenSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 120),
                    CircuitBreakerRateLimitOpenSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 180),
                    StrategyLearnerTtlSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 3600),
                    DomainTimeoutMultipliersJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ProtectedDomainsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DomainProxyRequirementsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CurrentChromeUaWindows = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    CurrentChromeUaMac = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    CurrentFirefoxUaWindows = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AntiBotConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApiRateLimits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    Endpoint = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RequestCount = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    WindowStart = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    WindowEnd = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsBlocked = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    BlockedUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BlockReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RateLimitType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LimitThreshold = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiRateLimits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApiUsageLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Endpoint = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    RequestMethod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ResponseStatusCode = table.Column<int>(type: "int", nullable: false),
                    ResponseTimeMs = table.Column<long>(type: "bigint", nullable: false),
                    RequestSizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    ResponseSizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    ClientIpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiUsageLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ArchivedSemanticAnalysisResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OriginalId = table.Column<int>(type: "int", nullable: false),
                    ScraperRunId = table.Column<int>(type: "int", nullable: false),
                    ScraperId = table.Column<int>(type: "int", nullable: false),
                    AnalysisId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AnalysisType = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    SimilarityScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    ResultData = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Tags = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ProcessingTimeMs = table.Column<long>(type: "bigint", nullable: false),
                    ComponentsUsed = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    InsightsSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Success = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    OriginalCreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ArchivedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ArchiveReason = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PermanentDeletionDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArchivedSemanticAnalysisResults", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_Pillars",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Slug = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Tagline = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IconName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    GradientFrom = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    GradientTo = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    ConstellationIauCode = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    ConstellationDisplayName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_Pillars", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_UserProgress",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    XpTotal = table.Column<int>(type: "int", nullable: false),
                    CurrentRank = table.Column<int>(type: "int", nullable: false),
                    CurrentRankReachedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EntriesRead = table.Column<int>(type: "int", nullable: false),
                    EntriesMastered = table.Column<int>(type: "int", nullable: false),
                    GlossaryTermsLearned = table.Column<int>(type: "int", nullable: false),
                    LabsStarted = table.Column<int>(type: "int", nullable: false),
                    LabsCompleted = table.Column<int>(type: "int", nullable: false),
                    LabsMastered = table.Column<int>(type: "int", nullable: false),
                    DistinctPillarsTouched = table.Column<int>(type: "int", nullable: false),
                    StreakDays = table.Column<int>(type: "int", nullable: false),
                    LongestStreakDays = table.Column<int>(type: "int", nullable: false),
                    LastActivityDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PillarProgressJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PreferencesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_UserProgress", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UserEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Details = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OldValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Severity = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "LOW")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuthenticationConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AccessTokenExpirationMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    RefreshTokenExpirationDays = table.Column<int>(type: "int", nullable: false, defaultValue: 7),
                    RememberMeTokenExpirationDays = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    TokenClockSkewMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    TokenTimeWindowHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    ExtendedTokenWindowHours = table.Column<int>(type: "int", nullable: false, defaultValue: 24),
                    TotpStepSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    TotpDigits = table.Column<int>(type: "int", nullable: false, defaultValue: 6),
                    RecoveryCodeCount = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    MaxMfaFailedAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    MfaLockoutMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    MfaCodeValidityMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    MaxMfaVerificationAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    DefaultLockoutMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    MaxFailedAccessAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    LoginHistoryRetentionHours = table.Column<int>(type: "int", nullable: false, defaultValue: 720),
                    SuspiciousActivityWindowMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    FailedAttemptWindowMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    IpRateLimitWindowMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    SecurityDashboardLookbackHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    SecurityEventAggregationHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    MaxReasonableTravelSpeedKmh = table.Column<double>(type: "float", nullable: false, defaultValue: 1200.0),
                    MaxRateLimitViolations = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    DefaultRequestsPerMinute = table.Column<int>(type: "int", nullable: false, defaultValue: 1000),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthenticationConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Brokers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Company = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LicenseNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    Website = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Biography = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Languages = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Specialties = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Rating = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false, defaultValue: 0m),
                    ReviewCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    State = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: "United States"),
                    Latitude = table.Column<decimal>(type: "decimal(10,8)", precision: 10, scale: 8, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(11,8)", precision: 11, scale: 8, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Brokers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CacheConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LlmConfigCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    SubscriptionLimitsCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    AdminSubscriptionCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    DatabaseConfigCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    IpGeolocationCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 24),
                    BoatDiscoveryCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    PasswordBreachCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    RecommendationHubCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    RecommendationMemoryCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    RecommendationRedisCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    LlmMarketContextCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    LlmRecommendationInsightsCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    LlmAiAnalysisCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    LlmBoatResearchCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 24),
                    LlmDefaultCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    SecurityMetricsCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 24),
                    MfaSetupSecretCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    MfaChallengeCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    MfaFailureCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    JobStatisticsCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    RateLimitStatsCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    SemanticConfigCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 24),
                    DashboardCacheMinutes = table.Column<int>(type: "int", nullable: false),
                    ActivityTimelineCacheMinutes = table.Column<int>(type: "int", nullable: false),
                    RecentViewsCacheMinutes = table.Column<int>(type: "int", nullable: false),
                    MarketAlertsCacheMinutes = table.Column<int>(type: "int", nullable: false),
                    TopPerformersCacheMinutes = table.Column<int>(type: "int", nullable: false),
                    MarketTrendsCacheHours = table.Column<int>(type: "int", nullable: false),
                    LocationSearchCacheHours = table.Column<int>(type: "int", nullable: false),
                    EnumMetadataCacheHours = table.Column<int>(type: "int", nullable: false),
                    ScraperStatusCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    ScraperHealthCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    PriceUpdateTimestampCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CacheConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CatalogDomainEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventType = table.Column<byte>(type: "tinyint", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    SemanticClusterId = table.Column<int>(type: "int", nullable: true),
                    SegmentKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastError = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogDomainEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ContentTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DailyMetrics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalListings = table.Column<int>(type: "int", nullable: false),
                    NewListings = table.Column<int>(type: "int", nullable: false),
                    PriceChanges = table.Column<int>(type: "int", nullable: false),
                    AveragePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AverageLength = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyMetrics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DataQualityMetrics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    QualityScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    CompletenessScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    AccuracyScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    ConsistencyScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    TimelinessScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    LastEvaluated = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Issues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Recommendations = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NextEvaluationDue = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EvaluatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataQualityMetrics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DataQualityReports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ListingId = table.Column<int>(type: "int", nullable: false),
                    ListingTitle = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ValidationDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Issues = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Suggestions = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    QualityScore = table.Column<int>(type: "int", nullable: false),
                    PassesValidation = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DetailedIssues = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataQualityReports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DockerEngines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Uri = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TlsCaCertPem = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TlsClientCertPem = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TlsClientKeyPem = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    IsReachable = table.Column<bool>(type: "bit", nullable: false),
                    LastChecked = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    GpusJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DockerEngines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EnumMappingGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CanonicalValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnumMappingGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExperimentId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ExperimentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    TargetMetric = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TrafficAllocation = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    MinSampleSize = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExternalServiceConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NominatimBaseUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "https://nominatim.openstreetmap.org/"),
                    NominatimRequestIntervalMs = table.Column<int>(type: "int", nullable: false, defaultValue: 1100),
                    IpApiBaseUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "http://ip-api.com/"),
                    IpApiRequestIntervalMs = table.Column<int>(type: "int", nullable: false, defaultValue: 1400),
                    SailboatDataUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "https://sailboatdata.com/"),
                    YachtSurveyUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "https://www.yachtsurvey.com/"),
                    BluewaterBoatsUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "https://bluewaterboats.org/"),
                    SailingMagazineUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "https://www.sailingmagazine.net/"),
                    LocalLlmFallbackUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "http://localhost:8080"),
                    DefaultRequestTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    GeocodingTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    IpGeolocationTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    BoatDataScrapingTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    HealthCheckTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    ServiceDiscoveryTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    ServiceReadinessPollSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    DefaultServiceReadyTimeoutMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    ServiceEndpointCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    ServiceStatusUnknownThresholdMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    TravelMealCostDollars = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 15m),
                    HoursBetweenMeals = table.Column<int>(type: "int", nullable: false, defaultValue: 4),
                    MaxDrivingHoursPerDay = table.Column<int>(type: "int", nullable: false, defaultValue: 8),
                    DailyTripHoursWithStops = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    HoursPerStop = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalServiceConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExtractionPipelineConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    ContextTokenBudget = table.Column<int>(type: "int", nullable: false, defaultValue: 15000),
                    OutputTokenBudget = table.Column<int>(type: "int", nullable: false, defaultValue: 4000),
                    PromptReservationTokens = table.Column<int>(type: "int", nullable: false, defaultValue: 1000),
                    MaxListingsPerExtraction = table.Column<int>(type: "int", nullable: false, defaultValue: 50),
                    QualityScoreAutoApprove = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.9m),
                    ConfidenceScoreAutoApprove = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.85m),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtractionPipelineConfigurations", x => x.Id);
                    table.CheckConstraint("CK_ExtractionPipelineConfig_SingleRow", "Id = 1");
                });

            migrationBuilder.CreateTable(
                name: "ExtractionRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    FieldName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RuleType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Selector = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RuleConfigJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Confidence = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: false),
                    SupportCount = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    ApplicationCount = table.Column<int>(type: "int", nullable: false),
                    SuccessCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastAppliedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtractionRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FixturePipelineRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PythonRunId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FixturesCaptured = table.Column<int>(type: "int", nullable: false),
                    ListingsExtracted = table.Column<int>(type: "int", nullable: false),
                    ModelsExtracted = table.Column<int>(type: "int", nullable: false),
                    CurrentFixture = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DurationMs = table.Column<int>(type: "int", nullable: true),
                    TriggeredBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RunMetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FixturePipelineRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GeographicRegions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RegionType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "General"),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CenterLatitude = table.Column<decimal>(type: "decimal(10,8)", precision: 10, scale: 8, nullable: true),
                    CenterLongitude = table.Column<decimal>(type: "decimal(11,8)", precision: 11, scale: 8, nullable: true),
                    NorthBound = table.Column<decimal>(type: "decimal(10,8)", precision: 10, scale: 8, nullable: true),
                    SouthBound = table.Column<decimal>(type: "decimal(10,8)", precision: 10, scale: 8, nullable: true),
                    EastBound = table.Column<decimal>(type: "decimal(11,8)", precision: 11, scale: 8, nullable: true),
                    WestBound = table.Column<decimal>(type: "decimal(11,8)", precision: 11, scale: 8, nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: "United States"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ParentRegionId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GeographicRegions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GeographicRegions_GeographicRegions_ParentRegionId",
                        column: x => x.ParentRegionId,
                        principalTable: "GeographicRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ImageProcessingConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StorageType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Local"),
                    LocalImagePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "wwwroot/images"),
                    LocalImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "/images"),
                    ProcessedImagePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "wwwroot/images/processed"),
                    ProcessedImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "/images/processed"),
                    CdnBaseUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    AzureContainerName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AwsRegion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "us-east-1"),
                    AwsBucketName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    GcsProjectId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    GcsBucketName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    MaxConcurrentUploads = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    MaxImageSizeBytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 52428800L),
                    MaxConcurrentProcessing = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    ImageQuality = table.Column<int>(type: "int", nullable: false, defaultValue: 85),
                    OutputFormat = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "webp"),
                    WatermarkText = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: "SailboatNexus.com"),
                    EnableAutoProcessing = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    BackgroundProcessingInterval = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    BackgroundBatchSize = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    MaxConcurrentDownloads = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    ImageDownloadTimeout = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    ImageDownloadRetryAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    EnableUrlValidation = table.Column<bool>(type: "bit", nullable: false),
                    UrlValidationTimeout = table.Column<int>(type: "int", nullable: false),
                    MaxConcurrentValidation = table.Column<int>(type: "int", nullable: false),
                    AllowDownloadOnValidationTimeout = table.Column<bool>(type: "bit", nullable: false),
                    VisionAnalysisModel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "Qwen3.5-9B-Q4_K_M"),
                    MaxConcurrentVisionAnalysis = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    VisionAnalysisTimeout = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    AutoSetPrimaryImage = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AutoReorderImages = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MinQualityScore = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImageProcessingConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JobExecutionConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaxRunningExecutionMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    StaleRunCleanupThresholdMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    StaleEnrichmentJobThresholdMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    ForceCleanupThresholdHours = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    AiAnalysisBatchSize = table.Column<int>(type: "int", nullable: false, defaultValue: 50),
                    BatchProcessingDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    DelayBetweenEnrichmentJobsSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    LogIntegrityBatchSize = table.Column<int>(type: "int", nullable: false, defaultValue: 1000),
                    DatabaseCommandTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    PythonScraperReadyTimeoutMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    LlmServiceReadyTimeoutMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    MaxRetryAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    MaxRetryDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 30000),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobExecutionConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LearningMetrics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LearningValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NewRulesCreated = table.Column<int>(type: "int", nullable: false),
                    AdaptationsApplied = table.Column<int>(type: "int", nullable: false),
                    PatternsProcessed = table.Column<int>(type: "int", nullable: false),
                    ExpectedImprovement = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ActualImprovement = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ReprocessedCount = table.Column<int>(type: "int", nullable: false),
                    ImprovedCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ReprocessCompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LearningMetrics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LlmModelFiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    LocalPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Architecture = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                    Quantization = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: ""),
                    RecommendedContextSize = table.Column<int>(type: "int", nullable: true),
                    EmbeddingDimension = table.Column<int>(type: "int", nullable: true),
                    SupportedCapabilities = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    License = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                    CatalogSlug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Source = table.Column<int>(type: "int", nullable: false),
                    SourceRef = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ProgressPercent = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    BytesDownloaded = table.Column<long>(type: "bigint", nullable: false),
                    DownloadError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmModelFiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LlmProviders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ProviderType = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    BaseUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ApiKeyConfigKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    DefaultModelId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OrganizationId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AzureDeploymentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AzureApiVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RateLimitRequestsPerMinute = table.Column<int>(type: "int", nullable: true),
                    RateLimitTokensPerMinute = table.Column<int>(type: "int", nullable: true),
                    DefaultInputCostPer1k = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    DefaultOutputCostPer1k = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    MaxRetries = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    TimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 120),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmProviders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LoginLocations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Region = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RegionCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CountryCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true),
                    Timezone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Isp = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsVpnOrProxy = table.Column<bool>(type: "bit", nullable: false),
                    IsHosting = table.Column<bool>(type: "bit", nullable: false),
                    IsMobile = table.Column<bool>(type: "bit", nullable: false),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsSuccessful = table.Column<bool>(type: "bit", nullable: false),
                    IsFlaggedAsAnomaly = table.Column<bool>(type: "bit", nullable: false),
                    AnomalyScore = table.Column<int>(type: "int", nullable: false),
                    AnomalyReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LoginTime = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoginLocations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LogIntegrityHashes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false),
                    AuditLogId = table.Column<int>(type: "int", nullable: true),
                    LogType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ContentHash = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                    PreviousHash = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                    ChainHash = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    LastVerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerificationCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    VerificationError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogIntegrityHashes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MarketAnalysisConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SignificantPriceDropPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 5m),
                    HotDealThreshold = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 85m),
                    DaysOnMarketScoringDivisor = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 3m),
                    MinimumSimilarityThreshold = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 60m),
                    HighSimilarityThreshold = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 85m),
                    MaxComparablesPerListing = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    SemanticSearchMinSimilarity = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0.3m),
                    DefaultDownPaymentPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0.20m),
                    DefaultInterestRate = table.Column<decimal>(type: "decimal(5,3)", precision: 5, scale: 3, nullable: false, defaultValue: 0.065m),
                    DefaultLoanTermYears = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    MinInteractionsPerUser = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    MinInteractionsPerBoat = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    CollaborativeMinSimilarity = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0.1m),
                    MaxSimilaritiesPerEntity = table.Column<int>(type: "int", nullable: false, defaultValue: 50),
                    SimilarityExpirationDays = table.Column<int>(type: "int", nullable: false, defaultValue: 7),
                    ApprovalsForTrustedUser = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    HighQualitySubmissionThreshold = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0.7m),
                    MinPatternsForExtractionRule = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    MinExtractionRuleConfidence = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0.6m),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketAnalysisConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MarketTrends",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Make = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    YearRange = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    LengthRange = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Region = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AveragePrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    MedianPrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    AveragePricePerFoot = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    MinPrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    MaxPrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    PriceChangePercent = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    PriceChangeAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    ActiveListingCount = table.Column<int>(type: "int", nullable: false),
                    SoldListingCount = table.Column<int>(type: "int", nullable: false),
                    AverageDaysOnMarket = table.Column<int>(type: "int", nullable: false),
                    InventoryVelocity = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    PriceVolatility = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    DemandScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SegmentKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    TrendDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    PeriodType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "monthly"),
                    PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketTrends", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NotificationSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    EnableEmailNotifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EnableSmsNotifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    EnablePushNotifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EmailFrequency = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SummaryFrequency = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ScraperStartEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScraperCompletedEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScraperFailedEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScraperErrorsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DataQualityIssuesEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    PerformanceAlertsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScheduleConflictsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    QuietHoursStart = table.Column<TimeSpan>(type: "time", nullable: true),
                    QuietHoursEnd = table.Column<TimeSpan>(type: "time", nullable: true),
                    TimeZone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NotificationTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TemplateType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    HtmlBody = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PlainTextBody = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    VariableNames = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastModified = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OAuthConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GoogleClientId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    GoogleClientSecretEncrypted = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    GoogleEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    AppleClientId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    AppleTeamId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    AppleKeyId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ApplePrivateKeyEncrypted = table.Column<string>(type: "nvarchar(max)", maxLength: 8192, nullable: true),
                    AppleEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CallbackBaseUrl = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false, defaultValue: ""),
                    FrontendCallbackPath = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, defaultValue: "/auth/oauth/callback"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OAuthConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProxyProviderConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProviderType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "IPRoyal"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CredentialsConfigKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ProxyHost = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ProxyPort = table.Column<int>(type: "int", nullable: false, defaultValue: 32101),
                    Protocol = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "http"),
                    Country = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    State = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SessionType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "rotating"),
                    SessionDurationMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    UseResidential = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    UseDatacenter = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    UseMobile = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MaxRequestsPerMinute = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MaxConcurrentConnections = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    ConnectionTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    TotalRequests = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    SuccessfulRequests = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    FailedRequests = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    AverageResponseTimeMs = table.Column<double>(type: "float", nullable: false, defaultValue: 0.0),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LastErrorAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProxyProviderConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PushNotificationConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    VapidPublicKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    VapidPrivateKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    VapidSubject = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: "mailto:admin@sailnexus.local"),
                    Enabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    GeneratedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PushNotificationConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QualityThresholdsConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SailboatQualityThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 25f),
                    GeneralQualityThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 35f),
                    BoatListingThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 25f),
                    YachtListingThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 25f),
                    MinConfidenceScore = table.Column<float>(type: "real", nullable: false, defaultValue: 0.5f),
                    ConfidenceValidityThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 0.2f),
                    SuccessRateThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 0.8f),
                    FieldSuccessRateThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 0.6f),
                    MinimumYear = table.Column<int>(type: "int", nullable: false, defaultValue: 1950),
                    MaximumYear = table.Column<int>(type: "int", nullable: false, defaultValue: 2030),
                    ExtractionAutoApprovalThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 0.9f),
                    ExtractionReviewThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 0.7f),
                    ExtractionRejectionThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 0.3f),
                    MinPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    MaxPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 100000000m),
                    MinLength = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 10m),
                    MaxLength = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 200m),
                    RequiredFields = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: "[\"title\", \"price\"]"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityThresholdsConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResilienceConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaxRetries = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    BaseDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    MaxDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    TimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    CircuitBreakerFailureThreshold = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    CircuitBreakerDurationSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    EnableCircuitBreaker = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    BulkheadMaxParallelization = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    BulkheadMaxQueuingActions = table.Column<int>(type: "int", nullable: false, defaultValue: 20),
                    PythonScraperMaxRetries = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    PythonScraperBaseDelay = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    PythonScraperMaxDelay = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    PythonScraperTimeout = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    PythonScraperCBDuration = table.Column<int>(type: "int", nullable: false, defaultValue: 120),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResilienceConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RevokedTokens",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TokenHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RevokedTokens", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SafetyComplianceReports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    InspectionDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    InspectorName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    InspectionAgency = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PassedInspection = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Certificates = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Deficiencies = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NextInspectionDue = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SafetyComplianceReports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SailboatDataDomCaptures",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Domain = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "sailboatdata.com"),
                    PageTitle = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FullHtmlBase64 = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ScreenshotBase64 = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ThumbnailBase64 = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ViewportWidth = table.Column<int>(type: "int", nullable: false, defaultValue: 1920),
                    ViewportHeight = table.Column<int>(type: "int", nullable: false, defaultValue: 1080),
                    ScrollX = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ScrollY = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CompressionType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "gzip"),
                    OriginalSize = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    CompressedSize = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    ExtractedElementsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CapturedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SailboatDataDomCaptures", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleAnalytics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AnalysisDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    PeriodStartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PeriodEndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalJobs = table.Column<int>(type: "int", nullable: false),
                    CompletedJobs = table.Column<int>(type: "int", nullable: false),
                    FailedJobs = table.Column<int>(type: "int", nullable: false),
                    RunningJobs = table.Column<int>(type: "int", nullable: false),
                    PendingJobs = table.Column<int>(type: "int", nullable: false),
                    SuccessRate = table.Column<double>(type: "float", nullable: false),
                    AverageExecutionTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    TotalExecutionTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    TotalExecutionTimeMinutes = table.Column<double>(type: "float", nullable: false),
                    ConflictCount = table.Column<int>(type: "int", nullable: false),
                    ResolvedConflictCount = table.Column<int>(type: "int", nullable: false),
                    ResourceUtilization = table.Column<double>(type: "float", nullable: false),
                    TotalJobsScheduled = table.Column<int>(type: "int", nullable: false),
                    TotalJobsExecuted = table.Column<int>(type: "int", nullable: false),
                    TotalJobsCompleted = table.Column<int>(type: "int", nullable: false),
                    TotalJobsFailed = table.Column<int>(type: "int", nullable: false),
                    TotalJobsCancelled = table.Column<int>(type: "int", nullable: false),
                    OverallSuccessRate = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    AverageExecutionTimeMinutes = table.Column<double>(type: "float(8)", precision: 8, scale: 2, nullable: false),
                    MedianExecutionTimeMinutes = table.Column<double>(type: "float(8)", precision: 8, scale: 2, nullable: false),
                    AverageCpuUtilization = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    PeakCpuUtilization = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    AverageMemoryUtilizationMB = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: false),
                    PeakMemoryUtilizationMB = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: false),
                    AverageNetworkUtilizationKB = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: false),
                    PeakNetworkUtilizationKB = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: false),
                    TotalConflictsDetected = table.Column<int>(type: "int", nullable: false),
                    TotalConflictsResolved = table.Column<int>(type: "int", nullable: false),
                    ConflictResolutionRate = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    ScheduleUtilizationRate = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    LoadBalancingScore = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    PerformanceTrendScore = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    ReliabilityScore = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    EfficiencyScore = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    AverageDataQualityScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: false),
                    TotalRecordsProcessed = table.Column<int>(type: "int", nullable: false),
                    TotalRecordsCreated = table.Column<int>(type: "int", nullable: false),
                    TotalRecordsUpdated = table.Column<int>(type: "int", nullable: false),
                    TotalRecordsSkipped = table.Column<int>(type: "int", nullable: false),
                    TotalErrorsEncountered = table.Column<int>(type: "int", nullable: false),
                    EstimatedResourceCostUSD = table.Column<double>(type: "float(12)", precision: 12, scale: 2, nullable: false),
                    CostPerCompletedJob = table.Column<double>(type: "float(8)", precision: 8, scale: 2, nullable: false),
                    CostEfficiencyScore = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    OptimizationOpportunities = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PerformanceBottlenecks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RecommendedActions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OverallHealthStatus = table.Column<int>(type: "int", nullable: false),
                    HealthStatusReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HourlyDistribution = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DailyDistribution = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ScraperPerformance = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PriorityDistribution = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CapacityForecast = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FailurePredictions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OptimalSchedulingSuggestions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleAnalytics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScraperServiceConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PythonServiceUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "http://127.0.0.1:8001"),
                    PythonServicePort = table.Column<int>(type: "int", nullable: false, defaultValue: 8001),
                    DelayBetweenRequests = table.Column<int>(type: "int", nullable: false, defaultValue: 2000),
                    RequestTimeout = table.Column<int>(type: "int", nullable: false, defaultValue: 30000),
                    RetryAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    MaxPagesPerScraper = table.Column<int>(type: "int", nullable: false, defaultValue: 50),
                    MaxDepth = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    MaxListingsToProcess = table.Column<int>(type: "int", nullable: false, defaultValue: 200),
                    ScoreThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 0.3f),
                    RelevanceThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 0.4f),
                    SimulateUser = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Headless = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    RespectRobotsTxt = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    EnableSessionPersistence = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"),
                    EnableProxies = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ProxyProvider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "iproyal"),
                    ProxyEndpoint = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, defaultValue: "rotating-residential.iproyal.com:32101"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScraperServiceConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScraperTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TargetUrl = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ConfigurationJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IconUrl = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Tags = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    DifficultyLevel = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    IsBuiltIn = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    PreviewUrl = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    DocumentationUrl = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Version = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SupportedFeatures = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ParametersJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "[]")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScraperTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScrapingBehaviorConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DefaultPageTimeoutMs = table.Column<int>(type: "int", nullable: false, defaultValue: 60000),
                    BoatDataPageTimeoutMs = table.Column<int>(type: "int", nullable: false, defaultValue: 90000),
                    DiscoveryPageTimeoutMs = table.Column<int>(type: "int", nullable: false, defaultValue: 60000),
                    ListingPageTimeoutMs = table.Column<int>(type: "int", nullable: false, defaultValue: 45000),
                    ShortPageTimeoutMs = table.Column<int>(type: "int", nullable: false, defaultValue: 30000),
                    MinRequestDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 1000),
                    MaxRequestDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 3000),
                    PageNavigationDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 2000),
                    ShortDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 500),
                    DiscoveryDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 1500),
                    TemplateMaxPages = table.Column<int>(type: "int", nullable: false, defaultValue: 50),
                    TemplateMinDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 3000),
                    TemplateMaxDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 6000),
                    SessionRotationInterval = table.Column<int>(type: "int", nullable: false, defaultValue: 25),
                    DefaultRequestsPerMinute = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    DefaultItemsPerMinute = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    DefaultScrapeTimeSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    MinValidYear = table.Column<int>(type: "int", nullable: false, defaultValue: 1950),
                    MaxValidLength = table.Column<int>(type: "int", nullable: false, defaultValue: 200),
                    QualityFlagMissingFieldCount = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    QualityFlagMinScore = table.Column<int>(type: "int", nullable: false, defaultValue: 70),
                    MaxConcurrentImageDownloads = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    MaxImageSizeBytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 10485760L),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScrapingBehaviorConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScrapingJobs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BaseUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(450)", nullable: false, defaultValue: "Pending"),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    StartedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TotalPages = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ProcessedPages = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    NewListingsFound = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    UpdatedListings = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    RemovedListings = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ErrorCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SearchParameters = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    MaxPages = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    DelayBetweenRequests = table.Column<int>(type: "int", nullable: false, defaultValue: 1000),
                    DownloadImages = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    UpdateExistingListings = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LogMessages = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RunBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RequestCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CacheHits = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CacheMisses = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    BytesDownloaded = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    NextScheduledRun = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsRecurring = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    RecurrencePattern = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScrapingJobs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SearchActivities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    SearchQuery = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SearchFilters = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResultCount = table.Column<int>(type: "int", nullable: false),
                    SearchDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    IsAuthenticated = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Duration = table.Column<TimeSpan>(type: "time", nullable: false),
                    SearchType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Basic")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchActivities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SemanticSearchEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    Query = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ExtractedFiltersJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Confidence = table.Column<int>(type: "int", nullable: false),
                    SqlResultCount = table.Column<int>(type: "int", nullable: false),
                    SemanticResultCount = table.Column<int>(type: "int", nullable: false),
                    TotalResultCount = table.Column<int>(type: "int", nullable: false),
                    SemanticWeight = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: false),
                    SearchTimeMs = table.Column<long>(type: "bigint", nullable: false),
                    ZeroResults = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    SessionId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ClickedBoatId = table.Column<int>(type: "int", nullable: true),
                    ClickedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SemanticSearchEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ServiceUrlConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QdrantUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "http://localhost:6333"),
                    FlareSolverrUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "http://localhost:8191"),
                    BackendUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "http://localhost:5000"),
                    RedisUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "redis://localhost:6379"),
                    QdrantUrlExternal = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "http://localhost:6333"),
                    FlareSolverrUrlExternal = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "http://localhost:8191"),
                    RedisUrlExternal = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "redis://localhost:6379"),
                    QdrantEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    RedisEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    FlareSolverrEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ConnectionTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    ReadTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceUrlConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SignalRConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaxConnectionsPerUser = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    MaxAdminConnections = table.Column<int>(type: "int", nullable: false, defaultValue: 20),
                    ConnectionActivityTimeoutMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    StaleConnectionThresholdMinutes = table.Column<int>(type: "int", nullable: false),
                    ScraperHubMaxMessagesPerMinute = table.Column<int>(type: "int", nullable: false, defaultValue: 1000),
                    PriceUpdateThrottleSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    ScraperStatusThrottleSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    RecommendationCacheMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    SignificantPriceChangeThreshold = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.05m),
                    PriceUpdateCircuitBreakerThreshold = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    PriceUpdateCircuitBreakerTimeoutMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    MaxIdempotencyKeys = table.Column<int>(type: "int", nullable: false, defaultValue: 10000),
                    IdempotencyKeyTtlMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    IdempotencyKeyCleanupMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignalRConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApplicationName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "SailNexus"),
                    Environment = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Development"),
                    Timezone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "UTC"),
                    MaxConcurrentScrapers = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    DefaultTimeout = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    RetryAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    EnableLogging = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    LogLevel = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Information"),
                    LoadBalancingStrategy = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MinDelayBetweenScrapersSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    LastExecutedScraperId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SystemSettingsHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Version = table.Column<int>(type: "int", nullable: false),
                    ChangedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ChangedByUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ChangeType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Updated"),
                    ChangeDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SettingsSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChangesDiff = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsStable = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ApplicationName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "SailNexus"),
                    Environment = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Development"),
                    Timezone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "UTC"),
                    MaxConcurrentScrapers = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    DefaultTimeout = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    RetryAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    EnableLogging = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    LogLevel = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Information"),
                    LoadBalancingStrategy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "RoundRobin"),
                    MinDelayBetweenScrapersSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettingsHistory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ToolCallingConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MaxIterations = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    MaxToolCallsPerIteration = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    MaxToolResultLength = table.Column<int>(type: "int", nullable: false, defaultValue: 8000),
                    VisionMaxTokens = table.Column<int>(type: "int", nullable: false, defaultValue: 1024),
                    ToolTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    RateLimitDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 1000),
                    MaxResultsPerTool = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    WebSearchEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ForumsSearchEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ReviewsSearchEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ManufacturerSearchEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    HistorySearchEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MarketDataSearchEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ForumDomains = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: "cruisersforum.com,sailnet.com,sailinganarchy.com,goodoldboat.com"),
                    ForumSourcesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    PublicationDomains = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: "practical-sailor.com,sailmagazine.com,cruisingworld.com,yachtingworld.com,goodoldboat.com,sailingtoday.co.uk"),
                    PublicationSourcesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    MarketDomains = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: "yachtworld.com,boats.com,sailboatlistings.com,boattrader.com"),
                    SearxngBaseUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "http://searxng-legacy.example.internal:8568"),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36"),
                    FetchPageContent = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MaxPageContentLength = table.Column<int>(type: "int", nullable: false, defaultValue: 5000),
                    ToolCallingModelPatterns = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: "llama3,mistral,mixtral,qwen2,qwen3,command-r,firefunction,granite,hermes"),
                    RequireCompatibleModel = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DetailedLoggingEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    LogToolArguments = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    LogToolResults = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ToolCallingConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TruncationPolicies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PreserveBeginning = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    PreserveEnding = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    BeginningRatio = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.8m),
                    EndingRatio = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.2m),
                    SafetyMarginTokens = table.Column<int>(type: "int", nullable: false, defaultValue: 256),
                    TruncationMarker = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TruncationPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UrlClassificationPatterns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    Template = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TemplateHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "unknown"),
                    ScoreEma = table.Column<double>(type: "float(8)", precision: 8, scale: 4, nullable: false, defaultValue: 0.0),
                    Confidence = table.Column<double>(type: "float(8)", precision: 8, scale: 4, nullable: false, defaultValue: 0.0),
                    SupportCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    PositiveOutcomes = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    NegativeOutcomes = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsBlacklisted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsUserOverride = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastObservedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StaleAfter = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UrlClassificationPatterns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UrlExclusionRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    RuleType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "keyword"),
                    Pattern = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UrlExclusionRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserDevices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DeviceType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DeviceToken = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    FcmToken = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DeviceId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DeviceName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Platform = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AppVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    OsVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    LastSeen = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserDevices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AspNetUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    StripeCustomerId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    TimeZone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ProfileImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MinPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MaxPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MinLength = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    MaxLength = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    MinYear = table.Column<int>(type: "int", nullable: false),
                    MaxYear = table.Column<int>(type: "int", nullable: false),
                    PreferredLocations = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PreferredMakes = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OnlyBluewaterCapable = table.Column<bool>(type: "bit", nullable: false),
                    MinBluewaterRating = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    EmailAlerts = table.Column<bool>(type: "bit", nullable: false),
                    SMSAlerts = table.Column<bool>(type: "bit", nullable: false),
                    PushNotifications = table.Column<bool>(type: "bit", nullable: false),
                    AlertFrequency = table.Column<int>(type: "int", nullable: false),
                    PreferredCurrency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Location = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Bio = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastSyncedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastLoginDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmissionCount = table.Column<int>(type: "int", nullable: false),
                    ApprovedSubmissionCount = table.Column<int>(type: "int", nullable: false),
                    IsVerifiedSubmitter = table.Column<bool>(type: "bit", nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.UniqueConstraint("AK_Users_AspNetUserId", x => x.AspNetUserId);
                });

            migrationBuilder.CreateTable(
                name: "UserSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DeviceInfo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    LastActivity = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSessions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VoyageSnapshots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Token = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    AspNetUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ViewCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VoyageSnapshots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WebsiteAnalyses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TargetUrl = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Domain = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    WebsiteName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    WebsiteType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "sailboat_marketplace"),
                    StructuralAnalysisJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExtractedSampleDataJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DetectedTechnologies = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AntiScrapingMeasures = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PaginationPatterns = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SearchFormAnalysis = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AnalysisConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.0m),
                    DetectedListingCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SuccessfulFieldExtractions = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TotalFieldAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    AnalyzedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastReanalyzedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LlmModel = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Qwen3.5-9B-Q4_K_M"),
                    RequiresReanalysis = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ReanalysisReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReanalysisCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    AnalyzedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    IsJavaScriptHeavy = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    RequiresBrowserRendering = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasDynamicContent = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasLazyLoading = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    RequiresAuthentication = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PreferredScrapingMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RecommendedDelayMs = table.Column<int>(type: "int", nullable: false, defaultValue: 2000),
                    RecommendedRetries = table.Column<int>(type: "int", nullable: false, defaultValue: 3)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebsiteAnalyses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_InteractiveLabs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Slug = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    PillarId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Difficulty = table.Column<int>(type: "int", nullable: false),
                    EstimatedMinutes = table.Column<int>(type: "int", nullable: false),
                    XpReward = table.Column<int>(type: "int", nullable: false),
                    XpReplayBonus = table.Column<int>(type: "int", nullable: false),
                    ConfigJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    HeroImageUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_InteractiveLabs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_InteractiveLabs_Atlas_Pillars_PillarId",
                        column: x => x.PillarId,
                        principalTable: "Atlas_Pillars",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_Topics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PillarId = table.Column<int>(type: "int", nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Tagline = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IconName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_Topics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_Topics_Atlas_Pillars_PillarId",
                        column: x => x.PillarId,
                        principalTable: "Atlas_Pillars",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PromptTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContentTypeId = table.Column<int>(type: "int", nullable: false),
                    SystemPrompt = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UserPromptTemplate = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SchemaText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MeasuredOverheadTokens = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromptTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PromptTemplates_ContentTypes_ContentTypeId",
                        column: x => x.ContentTypeId,
                        principalTable: "ContentTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EnumMappings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GroupId = table.Column<int>(type: "int", nullable: false),
                    RawValue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CanonicalValue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Confidence = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 1.0m),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnumMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EnumMappings_EnumMappingGroups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "EnumMappingGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentVariants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExperimentConfigurationId = table.Column<int>(type: "int", nullable: false),
                    VariantId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    VariantName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TrafficWeight = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    IsControl = table.Column<bool>(type: "bit", nullable: false),
                    StrategyConfiguration = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TotalAssignments = table.Column<int>(type: "int", nullable: false),
                    TotalConversions = table.Column<int>(type: "int", nullable: false),
                    ConversionRate = table.Column<decimal>(type: "decimal(10,4)", precision: 10, scale: 4, nullable: true),
                    AverageMetricValue = table.Column<decimal>(type: "decimal(10,4)", precision: 10, scale: 4, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentVariants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExperimentVariants_ExperimentConfigurations_ExperimentConfigurationId",
                        column: x => x.ExperimentConfigurationId,
                        principalTable: "ExperimentConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Marinas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    State = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, defaultValue: "United States"),
                    Latitude = table.Column<decimal>(type: "decimal(10,8)", precision: 10, scale: 8, nullable: false),
                    Longitude = table.Column<decimal>(type: "decimal(11,8)", precision: 11, scale: 8, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Website = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Amenities = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SlipCount = table.Column<int>(type: "int", nullable: true),
                    MaxBeam = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MaxLength = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MaxDraft = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    DockageRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    HasFuel = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasPumpOut = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasElectricity = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasWater = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasWifi = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasShower = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasLaundry = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    GeographicRegionId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Marinas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Marinas_GeographicRegions_GeographicRegionId",
                        column: x => x.GeographicRegionId,
                        principalTable: "GeographicRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ModelFileEnginePresences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ModelFileId = table.Column<int>(type: "int", nullable: false),
                    EngineId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelFileEnginePresences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelFileEnginePresences_DockerEngines_EngineId",
                        column: x => x.EngineId,
                        principalTable: "DockerEngines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ModelFileEnginePresences_LlmModelFiles_ModelFileId",
                        column: x => x.ModelFileId,
                        principalTable: "LlmModelFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LlmConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DefaultProviderId = table.Column<int>(type: "int", nullable: true),
                    ModelName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "Qwen3.5-9B-Q4_K_M"),
                    VisionModelName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "Qwen3.5-9B-Q4_K_M"),
                    VisionEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EmbeddingModelName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "nomic-embed-text:latest"),
                    EmbeddingEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EmbeddingDimension = table.Column<int>(type: "int", nullable: false, defaultValue: 768),
                    EmbeddingTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 120),
                    MaxTokens = table.Column<int>(type: "int", nullable: false, defaultValue: 32768),
                    Temperature = table.Column<float>(type: "real", nullable: false, defaultValue: 0f),
                    ContextWindowSize = table.Column<int>(type: "int", nullable: false, defaultValue: 131072),
                    NumPredict = table.Column<int>(type: "int", nullable: false, defaultValue: 8192),
                    MaxContentTokens = table.Column<int>(type: "int", nullable: true),
                    TimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 600),
                    ConditionAnalysisTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    MarketPredictionTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    MarketContextTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 45),
                    NegotiationStrategyTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    AuthenticityCheckTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    NaturalLanguageSearchTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    DataExtractionTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 900),
                    SailboatDataExtractionTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 900),
                    EnrichmentTotalTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 900),
                    BoatResearchTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 600),
                    TextGenerationTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    SemanticRecommendationsTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    SemanticSearchTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    SemanticInvestmentAnalysisTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 300),
                    SemanticTrackingTimeoutSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    TopK = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    TopP = table.Column<float>(type: "real", nullable: false, defaultValue: 0.9f),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AutoDownloadModels = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EnableCloudFallback = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    EnableCostTracking = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ServerSelectionStrategy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "PriorityFailover"),
                    EnableLlmUrlRanking = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MaxLlmUrlRankingCallsPerRun = table.Column<int>(type: "int", nullable: false, defaultValue: 20),
                    MaxLlmUrlRankingCallsPerDomain = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    LlmUrlRankingBatchSize = table.Column<int>(type: "int", nullable: false, defaultValue: 25),
                    UrlPatternCacheMinConfidence = table.Column<double>(type: "float(8)", precision: 8, scale: 4, nullable: false, defaultValue: 0.80000000000000004),
                    UrlPatternCacheMinSupport = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    UrlPatternStalenessDays = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    EnableUrlEmbeddingFastPath = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ExtractionMaxRetries = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    ExtractionRetryDelaySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    ExtractionCircuitBreakerFailureThreshold = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    ExtractionCircuitBreakerRecoverySeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    ExtractionCircuitBreakerSuccessThreshold = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    ExtractionPatternCacheTtlSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 3600),
                    ExtractionPatternCacheMaxEntries = table.Column<int>(type: "int", nullable: false, defaultValue: 500),
                    ExtractionPatternMinSimilarity = table.Column<float>(type: "real", nullable: false, defaultValue: 0.75f),
                    SimilarityFallbackMultiplier = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: false, defaultValue: 0.90000000000000002),
                    ExtractionBaseConfidence = table.Column<float>(type: "real", nullable: false, defaultValue: 0.7f),
                    SailboatDataQualityThreshold = table.Column<float>(type: "real", nullable: false, defaultValue: 0.5f),
                    TextProviderId = table.Column<int>(type: "int", nullable: true),
                    EmbeddingProviderId = table.Column<int>(type: "int", nullable: true),
                    VisionProviderId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmConfigurations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmConfigurations_LlmProviders_DefaultProviderId",
                        column: x => x.DefaultProviderId,
                        principalTable: "LlmProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_LlmConfigurations_LlmProviders_EmbeddingProviderId",
                        column: x => x.EmbeddingProviderId,
                        principalTable: "LlmProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LlmConfigurations_LlmProviders_TextProviderId",
                        column: x => x.TextProviderId,
                        principalTable: "LlmProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LlmConfigurations_LlmProviders_VisionProviderId",
                        column: x => x.VisionProviderId,
                        principalTable: "LlmProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LlmProviderModels",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProviderId = table.Column<int>(type: "int", nullable: false),
                    ModelId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Capabilities = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    ContextWindowSize = table.Column<int>(type: "int", nullable: true),
                    MaxOutputTokens = table.Column<int>(type: "int", nullable: true),
                    InputCostPer1k = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    OutputCostPer1k = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsDefaultText = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsDefaultVision = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsDefaultEmbedding = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    EmbeddingDimension = table.Column<int>(type: "int", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmProviderModels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmProviderModels_LlmProviders_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "LlmProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LlmServers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    Weight = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    MaxConcurrentRequests = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    OperatorEnabled = table.Column<bool>(type: "bit", nullable: false),
                    HealthStatus = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastHealthCheck = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastResponseTimeMs = table.Column<double>(type: "float(18)", precision: 18, scale: 2, nullable: false),
                    LastCpuPercent = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    LastMemoryPercent = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: false),
                    LastGpuMemoryPercent = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: true),
                    ConsecutiveFailures = table.Column<int>(type: "int", nullable: false),
                    TotalRequestsProcessed = table.Column<long>(type: "bigint", nullable: false),
                    TotalSuccessfulRequests = table.Column<long>(type: "bigint", nullable: false),
                    TotalFailedRequests = table.Column<long>(type: "bigint", nullable: false),
                    AverageResponseTimeMs = table.Column<double>(type: "float(18)", precision: 18, scale: 2, nullable: false),
                    LoadedModels = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, defaultValue: ""),
                    Tags = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, defaultValue: ""),
                    ServerType = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, defaultValue: ""),
                    UseModelWhitelist = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    UseModelBlacklist = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ProviderId = table.Column<int>(type: "int", nullable: true),
                    DetectedContextWindow = table.Column<int>(type: "int", nullable: true),
                    ContextWindowSource = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TimeoutSecondsOverride = table.Column<int>(type: "int", nullable: true),
                    ApiKey = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmServers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmServers_LlmProviders_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "LlmProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "DomainStrategyCaches",
                columns: table => new
                {
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    NeedsFlareSolverr = table.Column<bool>(type: "bit", nullable: true),
                    UseProxy = table.Column<bool>(type: "bit", nullable: true),
                    LastProxyId = table.Column<int>(type: "int", nullable: true),
                    SuccessCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FailureCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastSuccessAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DomainStrategyCaches", x => x.Domain);
                    table.ForeignKey(
                        name: "FK_DomainStrategyCaches_ProxyProviderConfigurations_LastProxyId",
                        column: x => x.LastProxyId,
                        principalTable: "ProxyProviderConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "LlmGeneratedTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TargetUrl = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Domain = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    WebsiteName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    GeneratedTemplateJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LlmAnalysisJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.0m),
                    Status = table.Column<string>(type: "nvarchar(450)", nullable: false, defaultValue: "Generated"),
                    ValidationAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SuccessfulExtractions = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FailedExtractions = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastValidationError = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastValidatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSuccessfulExtractionAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LlmModel = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Qwen3.5-9B-Q4_K_M"),
                    LlmVersion = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "1.0"),
                    GeneratedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    GeneratedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    RequiresHumanReview = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PromotedToScraperTemplateId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmGeneratedTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmGeneratedTemplates_ScraperTemplates_PromotedToScraperTemplateId",
                        column: x => x.PromotedToScraperTemplateId,
                        principalTable: "ScraperTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ScraperTemplateParameters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScraperTemplateId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Type = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DefaultValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValidationRegex = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ValidationMessage = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MinValue = table.Column<int>(type: "int", nullable: true),
                    MaxValue = table.Column<int>(type: "int", nullable: true),
                    AllowedValues = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    HelpText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Group = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsAdvanced = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PlaceholderText = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScraperTemplateParameters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScraperTemplateParameters_ScraperTemplates_ScraperTemplateId",
                        column: x => x.ScraperTemplateId,
                        principalTable: "ScraperTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AlertSubscriptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    PausedUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RequiresProTier = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CriteriaJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CriteriaHash = table.Column<string>(type: "char(64)", maxLength: 64, nullable: false, computedColumnSql: "CONVERT(CHAR(64), HASHBYTES('SHA2_256', CONCAT(CONVERT(NVARCHAR(10), [Kind]), '|', [CriteriaJson])), 2)", stored: true),
                    PreferencesOverrideJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastMatchedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MatchCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MigratedFromPriceAlertId = table.Column<int>(type: "int", nullable: true),
                    SeedStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlertSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AlertSubscriptions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BrokerReviews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BrokerId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Rating = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ReviewerName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReviewText = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: true),
                    TransactionType = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReviewDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsApproved = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsFlagged = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ModerationNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BrokerReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BrokerReviews_Brokers_BrokerId",
                        column: x => x.BrokerId,
                        principalTable: "Brokers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BrokerReviews_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DigestBatches",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Channel = table.Column<byte>(type: "tinyint", nullable: false),
                    Frequency = table.Column<byte>(type: "tinyint", nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    FlushAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    EventCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    AttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DigestBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DigestBatches_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LlmUsageRecords",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProviderId = table.Column<int>(type: "int", nullable: false),
                    ModelId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OperationType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PromptTokens = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CompletionTokens = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TotalTokens = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    InputCost = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false, defaultValue: 0m),
                    OutputCost = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false, defaultValue: 0m),
                    TotalCost = table.Column<decimal>(type: "decimal(18,8)", precision: 18, scale: 8, nullable: false, defaultValue: 0m),
                    RequestId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    Success = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    InputCostPer1kAtTime = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    OutputCostPer1kAtTime = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmUsageRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmUsageRecords_LlmProviders_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "LlmProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LlmUsageRecords_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "NotificationPreferences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    GlobalJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    PerKindJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    QuietHoursStart = table.Column<TimeSpan>(type: "time", nullable: true),
                    QuietHoursEnd = table.Column<TimeSpan>(type: "time", nullable: true),
                    QuietHoursBehavior = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    TimeZone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, defaultValue: "UTC"),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    PhoneE164 = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationPreferences_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OptimizedTrips",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BoatCount = table.Column<int>(type: "int", nullable: false),
                    TotalCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalDistance = table.Column<double>(type: "float", nullable: false),
                    TotalTimeHours = table.Column<double>(type: "float", nullable: false),
                    RecommendedMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Driving"),
                    TripDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    OptimizationDetailsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OptimizedTrips", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OptimizedTrips_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaymentRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    StripePaymentIntentId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, defaultValue: "USD"),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FailureMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RefundedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    RefundStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubscriptionId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    InvoiceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CustomerId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReceiptUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsDisputed = table.Column<bool>(type: "bit", nullable: false),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentRecords_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "AspNetUserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PushSubscriptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Endpoint = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    P256dh = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Auth = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UserAgent = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastSeenAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PushSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PushSubscriptions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SavedSearches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SearchType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "listings"),
                    Make = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MinYear = table.Column<int>(type: "int", nullable: true),
                    MaxYear = table.Column<int>(type: "int", nullable: true),
                    MinPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    MaxPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    MinLength = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MaxLength = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MinBeam = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MaxBeam = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MinDraft = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MaxDraft = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MaxDistanceFromLocation = table.Column<int>(type: "int", nullable: true),
                    HullMaterial = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    HullConfiguration = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    EngineType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    MinBerths = table.Column<int>(type: "int", nullable: true),
                    MaxBerths = table.Column<int>(type: "int", nullable: true),
                    MinHeads = table.Column<int>(type: "int", nullable: true),
                    MinBluewaterRating = table.Column<decimal>(type: "decimal(3,1)", precision: 3, scale: 1, nullable: true),
                    OnlyBluewaterCapable = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Keywords = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Sources = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EnableAlerts = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AlertFrequency = table.Column<int>(type: "int", nullable: false, defaultValue: 24),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastRunDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastExecutedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResultCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SearchCriteria = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NotificationEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    LastResultCount = table.Column<int>(type: "int", nullable: true),
                    NewMatchCount = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedSearches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SavedSearches_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DefaultPriority = table.Column<int>(type: "int", nullable: false),
                    DefaultRecurrenceType = table.Column<int>(type: "int", nullable: false),
                    DefaultCronExpression = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DefaultDurationMinutes = table.Column<int>(type: "int", nullable: false),
                    DefaultMaxRetries = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    DefaultRetryDelayMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    DefaultTags = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ConfigurationDefaults = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DefaultScraperConfigurationId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<int>(type: "int", nullable: true),
                    TimesUsed = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastUsedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsSystemTemplate = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Keywords = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ValidationRules = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduleTemplates_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduleTemplates_Users_ModifiedBy",
                        column: x => x.ModifiedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserLocationPreferences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    HomeLatitude = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: true),
                    HomeLongitude = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: true),
                    HomeCity = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    HomeState = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    HomeCountry = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    MaxTravelDistance = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 500m),
                    TravelBudget = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 2000m),
                    PreferCoastal = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PreferFreshwater = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PreferMajorMarinas = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AvoidHurricaneZones = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PreferNearAirports = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    PreferredStates = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: "[]"),
                    AvoidStates = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: "[]"),
                    PreferredRegions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, defaultValue: "[]"),
                    FrequentlyViewedRegions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, defaultValue: "[]"),
                    FavoritedRegions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, defaultValue: "[]"),
                    AverageViewDistance = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 0m),
                    AverageFavoriteDistance = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 0m),
                    WillingToFly = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    PreferDrivable = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ConsiderShipping = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MaxFlightCost = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 800m),
                    TotalInteractionsAnalyzed = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastPreferenceUpdate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastAnalysisDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastUpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserLocationPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserLocationPreferences_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserPaymentMethods",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    StripePaymentMethodId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CardLast4 = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    CardBrand = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ExpiryMonth = table.Column<int>(type: "int", nullable: false),
                    ExpiryYear = table.Column<int>(type: "int", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    PostalCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPaymentMethods", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPaymentMethods_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "AspNetUserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserPreferences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    PreferredMinPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PreferredMaxPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PreferredMinLength = table.Column<int>(type: "int", nullable: true),
                    PreferredMaxLength = table.Column<int>(type: "int", nullable: true),
                    PreferredMakesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PreferredLocationsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RequiredFeaturesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AvoidFeaturesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PreferredBoatTypesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FeatureWeightsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PreferredEquipmentJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IntendedUse = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: ""),
                    ExperienceLevel = table.Column<int>(type: "int", nullable: false),
                    RiskTolerance = table.Column<decimal>(type: "decimal(3,1)", precision: 3, scale: 1, nullable: false),
                    PrefersNewBoats = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PrefersProjectBoats = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MaxTravelDistance = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    LastUpdated = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    MinPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    MaxPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    MinLength = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MaxLength = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    PreferredPriceRange = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PreferredLengthRange = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PreferredYearRange = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    MaxBudget = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    BluewaterCruising = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    EmailNotifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SmsNotifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PushNotifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AutoSaveSearches = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ShowAdvancedFilters = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DefaultSearchRadius = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 100m),
                    PreferredCurrency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "USD"),
                    PreferredLanguage = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "en"),
                    TimeZone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "UTC"),
                    Theme = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "light")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPreferences_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserSimilarityScores",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId1 = table.Column<int>(type: "int", nullable: false),
                    UserId2 = table.Column<int>(type: "int", nullable: false),
                    SimilarityScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    SharedInteractionCount = table.Column<int>(type: "int", nullable: false),
                    LastCalculated = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSimilarityScores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSimilarityScores_Users_UserId1",
                        column: x => x.UserId1,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserSimilarityScores_Users_UserId2",
                        column: x => x.UserId2,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserSubscriptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AspNetUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    StripeSubscriptionId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StripeCustomerId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StripePriceId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    PlanId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CurrentPeriodStart = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CurrentPeriodEnd = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CancelAtPeriodEnd = table.Column<bool>(type: "bit", nullable: false),
                    TrialStart = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TrialEnd = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AmountCents = table.Column<long>(type: "bigint", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, defaultValue: "USD"),
                    Interval = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "month"),
                    IntervalCount = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    Metadata = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UsageData = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PlanFeatures = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastPaymentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CanceledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SearchAnalytics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    SearchQuery = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    FiltersCriteria = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResultCount = table.Column<int>(type: "int", nullable: false),
                    ClickThroughRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: true),
                    SearchTimestamp = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResponseTimeMs = table.Column<int>(type: "int", nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchAnalytics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SearchAnalytics_UserSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "UserSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "WebsiteFieldMappings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WebsiteAnalysisId = table.Column<int>(type: "int", nullable: false),
                    SailboatField = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CssSelector = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AlternativeSelectors = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FieldConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.0m),
                    ExtractionMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "text"),
                    ExtractionPattern = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AttributeName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DataType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "string"),
                    ValidationRules = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TransformationRules = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsReliable = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SuccessfulExtractions = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TotalExtractionAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastExtractedValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastSuccessfulExtractionAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebsiteFieldMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WebsiteFieldMappings_WebsiteAnalyses_WebsiteAnalysisId",
                        column: x => x.WebsiteAnalysisId,
                        principalTable: "WebsiteAnalyses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_UserLabStates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    InteractiveLabId = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    BestScorePct = table.Column<int>(type: "int", nullable: false),
                    LastScorePct = table.Column<int>(type: "int", nullable: false),
                    FirstStartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FirstCompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MasteredAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SecondsSpent = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_UserLabStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_UserLabStates_Atlas_InteractiveLabs_InteractiveLabId",
                        column: x => x.InteractiveLabId,
                        principalTable: "Atlas_InteractiveLabs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_CodexEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Slug = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PillarId = table.Column<int>(type: "int", nullable: false),
                    TopicId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Subtitle = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    BodyMdx = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Difficulty = table.Column<int>(type: "int", nullable: false),
                    EstimatedMinutes = table.Column<int>(type: "int", nullable: false),
                    VisualKind = table.Column<int>(type: "int", nullable: false),
                    HeroImageUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    HeroImageAttribution = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    InteractiveLabId = table.Column<int>(type: "int", nullable: true),
                    TagsJson = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    PrerequisiteSlugsJson = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    RelatedEntrySlugsJson = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    BoatAnchorSpecsJson = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    SourceCitationsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    LastIndexedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IndexVersion = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    IndexFailureCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AuthoredByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_CodexEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_CodexEntries_Atlas_InteractiveLabs_InteractiveLabId",
                        column: x => x.InteractiveLabId,
                        principalTable: "Atlas_InteractiveLabs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Atlas_CodexEntries_Atlas_Pillars_PillarId",
                        column: x => x.PillarId,
                        principalTable: "Atlas_Pillars",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Atlas_CodexEntries_Atlas_Topics_TopicId",
                        column: x => x.TopicId,
                        principalTable: "Atlas_Topics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExtractionTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContentTypeId = table.Column<int>(type: "int", nullable: false),
                    PromptTemplateId = table.Column<int>(type: "int", nullable: false),
                    TruncationPolicyId = table.Column<int>(type: "int", nullable: false),
                    QualityWeightsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    QualityThresholdsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtractionTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExtractionTemplates_ContentTypes_ContentTypeId",
                        column: x => x.ContentTypeId,
                        principalTable: "ContentTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExtractionTemplates_PromptTemplates_PromptTemplateId",
                        column: x => x.PromptTemplateId,
                        principalTable: "PromptTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExtractionTemplates_TruncationPolicies_TruncationPolicyId",
                        column: x => x.TruncationPolicyId,
                        principalTable: "TruncationPolicies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentAssignments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExperimentConfigurationId = table.Column<int>(type: "int", nullable: false),
                    ExperimentVariantId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    AssignmentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExperimentAssignments_ExperimentConfigurations_ExperimentConfigurationId",
                        column: x => x.ExperimentConfigurationId,
                        principalTable: "ExperimentConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExperimentAssignments_ExperimentVariants_ExperimentVariantId",
                        column: x => x.ExperimentVariantId,
                        principalTable: "ExperimentVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentAssignments_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GeographicMarketIntelligence",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MarinaId = table.Column<int>(type: "int", nullable: true),
                    GeographicRegionId = table.Column<int>(type: "int", nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    State = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    UserDemandScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    InventoryTurnover = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 0m),
                    SeasonalDemandVariance = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    AverageDaysOnMarket = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false, defaultValue: 0m),
                    PriceAppreciationRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    NegotiationStrength = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 50m),
                    AverageTransportCost = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 0m),
                    FlightAccessibility = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    LogisticsNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    WeatherRiskScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    EconomicStability = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 50m),
                    InsuranceConsiderations = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MedianPrice = table.Column<decimal>(type: "decimal(8,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    AveragePrice = table.Column<decimal>(type: "decimal(8,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    ActiveListingsCount = table.Column<int>(type: "int", nullable: false),
                    SoldListingsLast6Months = table.Column<int>(type: "int", nullable: false),
                    MarketVelocity = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 0m),
                    AnalysisDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    NextUpdateDue = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "DATEADD(day, 7, GETUTCDATE())"),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastUpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GeographicMarketIntelligence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GeographicMarketIntelligence_GeographicRegions_GeographicRegionId",
                        column: x => x.GeographicRegionId,
                        principalTable: "GeographicRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_GeographicMarketIntelligence_Marinas_MarinaId",
                        column: x => x.MarinaId,
                        principalTable: "Marinas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_GeographicMarketIntelligence_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "LlmRequestLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServerId = table.Column<int>(type: "int", nullable: true),
                    ServerUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ServerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RequestTimestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OperationType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "generate"),
                    PromptHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    PromptPreview = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FullPrompt = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SystemPrompt = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Temperature = table.Column<double>(type: "float", nullable: true),
                    TopK = table.Column<int>(type: "int", nullable: true),
                    TopP = table.Column<double>(type: "float", nullable: true),
                    MaxTokens = table.Column<int>(type: "int", nullable: true),
                    ContextWindowSize = table.Column<int>(type: "int", nullable: true),
                    ResponsePreview = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FullResponse = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResponseTimestamp = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PromptTokens = table.Column<int>(type: "int", nullable: true),
                    CompletionTokens = table.Column<int>(type: "int", nullable: true),
                    TotalTokens = table.Column<int>(type: "int", nullable: true),
                    ThinkingTokens = table.Column<int>(type: "int", nullable: true),
                    OutputTokens = table.Column<int>(type: "int", nullable: true),
                    QueueWaitMs = table.Column<double>(type: "float", nullable: true),
                    GenerationMs = table.Column<double>(type: "float", nullable: true),
                    TotalDurationMs = table.Column<double>(type: "float", nullable: true),
                    LlmTotalDurationNs = table.Column<long>(type: "bigint", nullable: true),
                    Success = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ErrorCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RetryAttempt = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    TriedServers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TimeoutPhase = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ElapsedBeforeTimeoutMs = table.Column<double>(type: "float", nullable: true),
                    ConfiguredTimeoutMs = table.Column<double>(type: "float", nullable: true),
                    ModelLoadingStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ServerState = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PromptSizeChars = table.Column<int>(type: "int", nullable: true),
                    ErrorDetails = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmRequestLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmRequestLogs_LlmServers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "LlmServers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "LlmServerHealthLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ServerId = table.Column<int>(type: "int", nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    HealthStatus = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CpuPercent = table.Column<double>(type: "float", nullable: true),
                    MemoryPercent = table.Column<double>(type: "float", nullable: true),
                    GpuMemoryPercent = table.Column<double>(type: "float", nullable: true),
                    QueueDepth = table.Column<int>(type: "int", nullable: false),
                    ActiveRequests = table.Column<int>(type: "int", nullable: false),
                    LoadScore = table.Column<double>(type: "float", nullable: false),
                    ResponseTimeMs = table.Column<double>(type: "float", nullable: false),
                    SuccessRate = table.Column<double>(type: "float", nullable: false),
                    LoadedModels = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsModelLoading = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmServerHealthLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmServerHealthLogs_LlmServers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "LlmServers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LlmServerModelConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ServerId = table.Column<int>(type: "int", nullable: false),
                    ModelName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ModelType = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ListMode = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ContextWindowOverride = table.Column<int>(type: "int", nullable: true),
                    NumPredictOverride = table.Column<int>(type: "int", nullable: true),
                    MaxTokensOverride = table.Column<int>(type: "int", nullable: true),
                    TemperatureOverride = table.Column<double>(type: "float", nullable: true),
                    TopKOverride = table.Column<int>(type: "int", nullable: true),
                    TopPOverride = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmServerModelConfigs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmServerModelConfigs_LlmServers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "LlmServers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ManagedLlmInstances",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LlmServerId = table.Column<int>(type: "int", nullable: false),
                    LlmModelFileId = table.Column<int>(type: "int", nullable: false),
                    MmprojModelFileId = table.Column<int>(type: "int", nullable: true),
                    EngineId = table.Column<int>(type: "int", nullable: true),
                    TensorSplitGpuRefs = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    Variant = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    HostPort = table.Column<int>(type: "int", nullable: false),
                    ContextSize = table.Column<int>(type: "int", nullable: false, defaultValue: 8192),
                    Parallel = table.Column<int>(type: "int", nullable: false, defaultValue: 2),
                    GpuLayers = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    EmbeddingMode = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    RerankerMode = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MainGpuIndex = table.Column<int>(type: "int", nullable: true),
                    AdditionalArgs = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CacheTypeK = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CacheTypeV = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FlashAttention = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Threads = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ThreadsBatch = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    BatchSize = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    UBatchSize = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TensorSplit = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UseMlock = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    NoMmap = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MemoryLimitBytes = table.Column<long>(type: "bigint", nullable: false),
                    CpuLimit = table.Column<double>(type: "float(8)", precision: 8, scale: 2, nullable: false),
                    Capabilities = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ContainerId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    LastStartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastStoppedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    RestartCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManagedLlmInstances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ManagedLlmInstances_DockerEngines_EngineId",
                        column: x => x.EngineId,
                        principalTable: "DockerEngines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ManagedLlmInstances_LlmModelFiles_LlmModelFileId",
                        column: x => x.LlmModelFileId,
                        principalTable: "LlmModelFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManagedLlmInstances_LlmModelFiles_MmprojModelFileId",
                        column: x => x.MmprojModelFileId,
                        principalTable: "LlmModelFiles",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ManagedLlmInstances_LlmServers_LlmServerId",
                        column: x => x.LlmServerId,
                        principalTable: "LlmServers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ModelTypeRoutes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ModelType = table.Column<int>(type: "int", nullable: false),
                    TargetType = table.Column<int>(type: "int", nullable: false),
                    ServerId = table.Column<int>(type: "int", nullable: true),
                    ProviderId = table.Column<int>(type: "int", nullable: true),
                    ModelId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelTypeRoutes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelTypeRoutes_LlmProviders_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "LlmProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ModelTypeRoutes_LlmServers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "LlmServers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LlmTemplateMetrics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LlmTemplateId = table.Column<int>(type: "int", nullable: true),
                    Domain = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    MetricDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "CAST(GETUTCDATE() AS DATE)"),
                    TemplatesGenerated = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TemplatesValidated = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TemplatesPromoted = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TemplatesRefined = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SuccessfulExtractions = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FailedExtractions = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TotalListingsExtracted = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    AverageConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.0m),
                    AverageDataQuality = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.0m),
                    AverageGenerationTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    AverageValidationTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    AverageExtractionTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    CommonErrors = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImprovementSuggestions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmTemplateMetrics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmTemplateMetrics_LlmGeneratedTemplates_LlmTemplateId",
                        column: x => x.LlmTemplateId,
                        principalTable: "LlmGeneratedTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "LlmTemplateRefinements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LlmTemplateId = table.Column<int>(type: "int", nullable: false),
                    RefinementIteration = table.Column<int>(type: "int", nullable: false),
                    RefinedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    PreviousTemplateJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RefinedTemplateJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RefinementReason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FailurePatterns = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImprovementsSummary = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PreviousConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.0m),
                    NewConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.0m),
                    RefinementMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "llm_analysis"),
                    RefinedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmTemplateRefinements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmTemplateRefinements_LlmGeneratedTemplates_LlmTemplateId",
                        column: x => x.LlmTemplateId,
                        principalTable: "LlmGeneratedTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LlmTemplateValidationResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LlmTemplateId = table.Column<int>(type: "int", nullable: false),
                    ValidatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    WasSuccessful = table.Column<bool>(type: "bit", nullable: false),
                    ExtractedListingCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    DataQualityScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 0.0m),
                    ValidationError = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExtractedSampleJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValidationDetails = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TestUrl = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ValidationType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "automated"),
                    ValidatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ProcessingDuration = table.Column<TimeSpan>(type: "time", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmTemplateValidationResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LlmTemplateValidationResults_LlmGeneratedTemplates_LlmTemplateId",
                        column: x => x.LlmTemplateId,
                        principalTable: "LlmGeneratedTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScraperConfigurations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TargetUrl = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScheduleCron = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    BatchSize = table.Column<int>(type: "int", nullable: false),
                    PageDelay = table.Column<int>(type: "int", nullable: false),
                    TimeoutSeconds = table.Column<int>(type: "int", nullable: false),
                    LastRun = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextRun = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(450)", nullable: false, defaultValue: "Idle"),
                    LastError = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SuccessfulRuns = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FailedRuns = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TotalItemsScraped = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    BrowserConfig = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Config = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DiscoveryConfig = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DomainConfig = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExtractionConfig = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IntelligentScrapingEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DataType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "intelligent_dual"),
                    AutoCreateBoatModels = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScraperTemplateId = table.Column<int>(type: "int", nullable: true),
                    TimeZone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    LlmGeneratedTemplateId = table.Column<int>(type: "int", nullable: true),
                    BoatSpecsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SpecsTargetSites = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    BoatSpecsSchema = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BoatSpecsDataType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AutoApproveEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AutoApproveMinQuality = table.Column<double>(type: "float", nullable: false),
                    AutoApproveMinConfidence = table.Column<double>(type: "float", nullable: false),
                    RequireHumanReviewAlways = table.Column<bool>(type: "bit", nullable: false),
                    LearnedRulesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LearnedRulesAppliedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FeedbacksProcessed = table.Column<int>(type: "int", nullable: false),
                    LearnedRulesCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScraperConfigurations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScraperConfigurations_LlmGeneratedTemplates_LlmGeneratedTemplateId",
                        column: x => x.LlmGeneratedTemplateId,
                        principalTable: "LlmGeneratedTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ScraperConfigurations_ScraperTemplates_ScraperTemplateId",
                        column: x => x.ScraperTemplateId,
                        principalTable: "ScraperTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "WebsiteAnalysisLlmTemplates",
                columns: table => new
                {
                    GeneratedTemplatesId = table.Column<int>(type: "int", nullable: false),
                    WebsiteAnalysisId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebsiteAnalysisLlmTemplates", x => new { x.GeneratedTemplatesId, x.WebsiteAnalysisId });
                    table.ForeignKey(
                        name: "FK_WebsiteAnalysisLlmTemplates_LlmGeneratedTemplates_GeneratedTemplatesId",
                        column: x => x.GeneratedTemplatesId,
                        principalTable: "LlmGeneratedTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WebsiteAnalysisLlmTemplates_WebsiteAnalyses_WebsiteAnalysisId",
                        column: x => x.WebsiteAnalysisId,
                        principalTable: "WebsiteAnalyses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AlertSubscriptionAudits",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AlertSubscriptionId = table.Column<int>(type: "int", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ChangedBy = table.Column<int>(type: "int", nullable: true),
                    ChangeType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    BeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlertSubscriptionAudits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AlertSubscriptionAudits_AlertSubscriptions_AlertSubscriptionId",
                        column: x => x.AlertSubscriptionId,
                        principalTable: "AlertSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AlertSubscriptionAudits_Users_ChangedBy",
                        column: x => x.ChangedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "NotificationEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    AlertSubscriptionId = table.Column<int>(type: "int", nullable: true),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Severity = table.Column<byte>(type: "tinyint", nullable: false),
                    TriggerEventType = table.Column<byte>(type: "tinyint", nullable: false),
                    CatalogDomainEventId = table.Column<long>(type: "bigint", nullable: true),
                    PrimaryBoatListingId = table.Column<int>(type: "int", nullable: true),
                    MatchedBoatIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MatchCount = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    MatchScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: true),
                    DedupKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "{}"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ReadAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DismissedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PinnedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RolledUpIntoId = table.Column<long>(type: "bigint", nullable: true),
                    MigratedFromPriceAlertHistoryId = table.Column<long>(type: "bigint", nullable: true),
                    MigratedFromNotificationId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationEvents_AlertSubscriptions_AlertSubscriptionId",
                        column: x => x.AlertSubscriptionId,
                        principalTable: "AlertSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_NotificationEvents_CatalogDomainEvents_CatalogDomainEventId",
                        column: x => x.CatalogDomainEventId,
                        principalTable: "CatalogDomainEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_NotificationEvents_NotificationEvents_RolledUpIntoId",
                        column: x => x.RolledUpIntoId,
                        principalTable: "NotificationEvents",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_NotificationEvents_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserSubscriptionId = table.Column<int>(type: "int", nullable: false),
                    SubscriptionId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    AspNetUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PreviousStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    NewStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PreviousPlanId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    NewPlanId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    AmountCents = table.Column<long>(type: "bigint", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    StripeEventId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    EventMetadata = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Metadata = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorDetails = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    EventDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubscriptionHistories_UserSubscriptions_UserSubscriptionId",
                        column: x => x.UserSubscriptionId,
                        principalTable: "UserSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionHistories_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_AuthoringJobs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Source = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    TargetPillarSlug = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    TargetTopicSlug = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RawText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DraftBodyMdx = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DraftTitle = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DraftSummary = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    DraftTagsJson = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    ResultingCodexEntryId = table.Column<int>(type: "int", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    ReviewNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ReviewedByUserId = table.Column<int>(type: "int", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_AuthoringJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_AuthoringJobs_Atlas_CodexEntries_ResultingCodexEntryId",
                        column: x => x.ResultingCodexEntryId,
                        principalTable: "Atlas_CodexEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_FamousVoyages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Slug = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    StartYear = table.Column<int>(type: "int", nullable: false),
                    EndYear = table.Column<int>(type: "int", nullable: false),
                    PersonName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    VesselName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    TrackGeoJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    LinkedCodexEntryId = table.Column<int>(type: "int", nullable: true),
                    DistanceNauticalMiles = table.Column<int>(type: "int", nullable: true),
                    CrewSize = table.Column<int>(type: "int", nullable: true),
                    VesselType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VesselDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_FamousVoyages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_FamousVoyages_Atlas_CodexEntries_LinkedCodexEntryId",
                        column: x => x.LinkedCodexEntryId,
                        principalTable: "Atlas_CodexEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_GlossaryTerms",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Slug = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Term = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Pronunciation = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ShortDefinition = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    LongDefinition = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AliasesJson = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    Rarity = table.Column<int>(type: "int", nullable: false),
                    LinkedCodexEntryId = table.Column<int>(type: "int", nullable: true),
                    ImageUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    PrimaryPillarId = table.Column<int>(type: "int", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_GlossaryTerms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_GlossaryTerms_Atlas_CodexEntries_LinkedCodexEntryId",
                        column: x => x.LinkedCodexEntryId,
                        principalTable: "Atlas_CodexEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Atlas_GlossaryTerms_Atlas_Pillars_PrimaryPillarId",
                        column: x => x.PrimaryPillarId,
                        principalTable: "Atlas_Pillars",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_HistoricalPorts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Slug = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Latitude = table.Column<double>(type: "float(9)", precision: 9, scale: 6, nullable: false),
                    Longitude = table.Column<double>(type: "float(9)", precision: 9, scale: 6, nullable: false),
                    EraStartYear = table.Column<int>(type: "int", nullable: false),
                    EraEndYear = table.Column<int>(type: "int", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    LinkedCodexEntryId = table.Column<int>(type: "int", nullable: true),
                    CulturalArtworkUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    CulturalArtworkAttribution = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_HistoricalPorts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_HistoricalPorts_Atlas_CodexEntries_LinkedCodexEntryId",
                        column: x => x.LinkedCodexEntryId,
                        principalTable: "Atlas_CodexEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_Quizzes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Slug = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    CodexEntryId = table.Column<int>(type: "int", nullable: true),
                    QuestionsPerAttempt = table.Column<int>(type: "int", nullable: false),
                    PassingScorePct = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_Quizzes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_Quizzes_Atlas_CodexEntries_CodexEntryId",
                        column: x => x.CodexEntryId,
                        principalTable: "Atlas_CodexEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_UserCodexEntryStates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    CodexEntryId = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    LastQuizScorePct = table.Column<int>(type: "int", nullable: true),
                    BestQuizScorePct = table.Column<int>(type: "int", nullable: false),
                    QuizAttempts = table.Column<int>(type: "int", nullable: false),
                    IsBookmarked = table.Column<bool>(type: "bit", nullable: false),
                    FirstReadAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastReadAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MasteredAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReadCount = table.Column<int>(type: "int", nullable: false),
                    SecondsSpent = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_UserCodexEntryStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_UserCodexEntryStates_Atlas_CodexEntries_CodexEntryId",
                        column: x => x.CodexEntryId,
                        principalTable: "Atlas_CodexEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CleaningRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Pattern = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PatternType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "regex"),
                    Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "remove"),
                    ReplacementText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    ExtractionTemplateId = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CleaningRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CleaningRules_ExtractionTemplates_ExtractionTemplateId",
                        column: x => x.ExtractionTemplateId,
                        principalTable: "ExtractionTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FieldSchemas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExtractionTemplateId = table.Column<int>(type: "int", nullable: false),
                    FieldName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DataType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "string"),
                    Required = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MinValue = table.Column<double>(type: "float", nullable: true),
                    MaxValue = table.Column<double>(type: "float", nullable: true),
                    EnumMappingGroupId = table.Column<int>(type: "int", nullable: true),
                    AliasesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldSchemas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldSchemas_EnumMappingGroups_EnumMappingGroupId",
                        column: x => x.EnumMappingGroupId,
                        principalTable: "EnumMappingGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FieldSchemas_ExtractionTemplates_ExtractionTemplateId",
                        column: x => x.ExtractionTemplateId,
                        principalTable: "ExtractionTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SiteProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Domain = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExtractionTemplateId = table.Column<int>(type: "int", nullable: false),
                    OverridePromptTemplateId = table.Column<int>(type: "int", nullable: true),
                    OverrideCleaningRuleIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OverrideLlmConfigJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PreExtractionHook = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ContentSelectorOverride = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SiteProfiles_ExtractionTemplates_ExtractionTemplateId",
                        column: x => x.ExtractionTemplateId,
                        principalTable: "ExtractionTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SiteProfiles_PromptTemplates_OverridePromptTemplateId",
                        column: x => x.OverridePromptTemplateId,
                        principalTable: "PromptTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExperimentVariantId = table.Column<int>(type: "int", nullable: false),
                    ExperimentAssignmentId = table.Column<int>(type: "int", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MetricValue = table.Column<decimal>(type: "decimal(10,4)", precision: 10, scale: 4, nullable: false),
                    EventContext = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecordedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    SessionId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExperimentResults_ExperimentAssignments_ExperimentAssignmentId",
                        column: x => x.ExperimentAssignmentId,
                        principalTable: "ExperimentAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentResults_ExperimentVariants_ExperimentVariantId",
                        column: x => x.ExperimentVariantId,
                        principalTable: "ExperimentVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ManagedGpuAllocations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EngineId = table.Column<int>(type: "int", nullable: false),
                    GpuRef = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ManagedInstanceId = table.Column<int>(type: "int", nullable: false),
                    ReservedMemoryMB = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManagedGpuAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ManagedGpuAllocations_DockerEngines_EngineId",
                        column: x => x.EngineId,
                        principalTable: "DockerEngines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ManagedGpuAllocations_ManagedLlmInstances_ManagedInstanceId",
                        column: x => x.ManagedInstanceId,
                        principalTable: "ManagedLlmInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledJobs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobType = table.Column<int>(type: "int", nullable: false),
                    SystemJobType = table.Column<int>(type: "int", nullable: false),
                    SystemJobParameters = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsSystemJob = table.Column<bool>(type: "bit", nullable: false),
                    ScraperConfigurationId = table.Column<int>(type: "int", nullable: true),
                    StartTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    JobName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RecurrenceType = table.Column<int>(type: "int", nullable: false),
                    CronExpression = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ScheduledTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    StartedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RecurrenceStartDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RecurrenceEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextScheduledTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MaxOccurrences = table.Column<int>(type: "int", nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MaxRetries = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    RetryDelayMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 5),
                    SuccessCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FailureCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TotalExecutions = table.Column<int>(type: "int", nullable: false),
                    TotalSuccessfulExecutions = table.Column<int>(type: "int", nullable: false),
                    TotalFailedExecutions = table.Column<int>(type: "int", nullable: false),
                    LastRunTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextRunTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSuccessTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastFailureTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastRetryTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EstimatedDurationMinutes = table.Column<int>(type: "int", nullable: true),
                    ActualDurationMinutes = table.Column<int>(type: "int", nullable: true),
                    DataQualityScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: true),
                    PerformanceScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: true),
                    ReliabilityScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: true),
                    ConfigurationOverrides = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Tags = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TimeoutMinutes = table.Column<int>(type: "int", nullable: true, defaultValue: 60),
                    AllowConcurrentExecution = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SendNotificationOnFailure = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SendNotificationOnSuccess = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DependsOnJobIds = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PrerequisiteConditions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ResourceWeight = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    ResourceTags = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    HangfireJobId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TemplateId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<int>(type: "int", nullable: false),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    LastErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LastErrorTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ArchivedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduledJobs_ScheduleTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "ScheduleTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ScheduledJobs_ScraperConfigurations_ScraperConfigurationId",
                        column: x => x.ScraperConfigurationId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledJobs_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ScraperAlerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScraperConfigurationId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AlertType = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Condition = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ThresholdValue = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    NotificationEmails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    LastDismissedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SnoozedUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScraperAlerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScraperAlerts_ScraperConfigurations_ScraperConfigurationId",
                        column: x => x.ScraperConfigurationId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScraperRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScraperConfigurationId = table.Column<int>(type: "int", nullable: false),
                    StartTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastHeartbeat = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(450)", nullable: false, defaultValue: "Running"),
                    ItemsFound = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ItemsProcessed = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ItemsAdded = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ItemsUpdated = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ItemsSkipped = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ItemsErrored = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    StackTrace = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Errors = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    HttpRequests = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    HttpErrors = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    BytesDownloaded = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    AverageResponseTime = table.Column<double>(type: "float", nullable: false, defaultValue: 0.0),
                    LogOutput = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FrontierUrlsScored = table.Column<int>(type: "int", nullable: true),
                    FrontierLlmCallsUsed = table.Column<int>(type: "int", nullable: true),
                    FrontierPatternCacheHitRate = table.Column<double>(type: "float(8)", precision: 8, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScraperRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScraperRuns_ScraperConfigurations_ScraperConfigurationId",
                        column: x => x.ScraperConfigurationId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScraperStatistics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScraperConfigurationId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalRuns = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SuccessfulRuns = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FailedRuns = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TotalItemsScraped = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    TotalRunTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    AverageRunTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    LastUpdated = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScraperStatistics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScraperStatistics_ScraperConfigurations_ScraperConfigurationId",
                        column: x => x.ScraperConfigurationId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NotificationDeliveries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NotificationEventId = table.Column<long>(type: "bigint", nullable: false),
                    Channel = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false, defaultValue: (byte)0),
                    SkipReason = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    AttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FirstAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ProviderMessageId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DigestBatchId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationDeliveries_DigestBatches_DigestBatchId",
                        column: x => x.DigestBatchId,
                        principalTable: "DigestBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_NotificationDeliveries_NotificationEvents_NotificationEventId",
                        column: x => x.NotificationEventId,
                        principalTable: "NotificationEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_UserFamousVoyageVisits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    FamousVoyageId = table.Column<int>(type: "int", nullable: false),
                    FirstExploredAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_UserFamousVoyageVisits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_UserFamousVoyageVisits_Atlas_FamousVoyages_FamousVoyageId",
                        column: x => x.FamousVoyageId,
                        principalTable: "Atlas_FamousVoyages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_VoyageWaypoints",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamousVoyageId = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Latitude = table.Column<double>(type: "float", nullable: false),
                    Longitude = table.Column<double>(type: "float", nullable: false),
                    EventDescription = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    EventDate = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Kind = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_VoyageWaypoints", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_VoyageWaypoints_Atlas_FamousVoyages_FamousVoyageId",
                        column: x => x.FamousVoyageId,
                        principalTable: "Atlas_FamousVoyages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_UserGlossaryTermStates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    GlossaryTermId = table.Column<int>(type: "int", nullable: false),
                    FirstLearnedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    HoverCount = table.Column<int>(type: "int", nullable: false),
                    LastHoverAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_UserGlossaryTermStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_UserGlossaryTermStates_Atlas_GlossaryTerms_GlossaryTermId",
                        column: x => x.GlossaryTermId,
                        principalTable: "Atlas_GlossaryTerms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_UserHistoricalPortVisits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    HistoricalPortId = table.Column<int>(type: "int", nullable: false),
                    FirstVisitedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_UserHistoricalPortVisits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_UserHistoricalPortVisits_Atlas_HistoricalPorts_HistoricalPortId",
                        column: x => x.HistoricalPortId,
                        principalTable: "Atlas_HistoricalPorts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Atlas_QuizQuestions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QuizId = table.Column<int>(type: "int", nullable: false),
                    Prompt = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ChoicesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    CorrectChoiceIndex = table.Column<int>(type: "int", nullable: false),
                    Explanation = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ImageUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Atlas_QuizQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Atlas_QuizQuestions_Atlas_Quizzes_QuizId",
                        column: x => x.QuizId,
                        principalTable: "Atlas_Quizzes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleConflicts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrimaryJobId = table.Column<int>(type: "int", nullable: false),
                    ConflictingJobId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Severity = table.Column<int>(type: "int", nullable: false),
                    ConflictStartTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConflictEndTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DetailedDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SuggestedResolutions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsResolved = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ResolvedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolvedBy = table.Column<int>(type: "int", nullable: true),
                    ResolutionMethod = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ResolutionNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DetectedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    DetectedBy = table.Column<int>(type: "int", nullable: true),
                    ImpactScore = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: true),
                    AffectedResourceCount = table.Column<int>(type: "int", nullable: true),
                    ImpactAnalysis = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CanAutoResolve = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    AutoResolutionAttemptDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AutoResolutionSucceeded = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    AutoResolutionMethod = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ScheduledJobId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleConflicts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_ScheduledJobs_ConflictingJobId",
                        column: x => x.ConflictingJobId,
                        principalTable: "ScheduledJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_ScheduledJobs_PrimaryJobId",
                        column: x => x.PrimaryJobId,
                        principalTable: "ScheduledJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduleConflicts_ScheduledJobs_ScheduledJobId",
                        column: x => x.ScheduledJobId,
                        principalTable: "ScheduledJobs",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ScheduledJobExecutions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScheduledJobId = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Result = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    LogFilePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DurationSeconds = table.Column<double>(type: "float(10)", precision: 10, scale: 3, nullable: true),
                    CpuUsagePercent = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: true),
                    MemoryUsageMB = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    NetworkUsageKB = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    RecordsProcessed = table.Column<int>(type: "int", nullable: true),
                    RecordsCreated = table.Column<int>(type: "int", nullable: true),
                    RecordsUpdated = table.Column<int>(type: "int", nullable: true),
                    RecordsSkipped = table.Column<int>(type: "int", nullable: true),
                    ErrorsEncountered = table.Column<int>(type: "int", nullable: true),
                    DataQualityScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: true),
                    CompletionPercentage = table.Column<double>(type: "float(5)", precision: 5, scale: 2, nullable: true),
                    AdditionalMetrics = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledJobExecutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduledJobExecutions_ScheduledJobs_ScheduledJobId",
                        column: x => x.ScheduledJobId,
                        principalTable: "ScheduledJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AlertHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AlertId = table.Column<int>(type: "int", nullable: false),
                    TriggeredAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CurrentValue = table.Column<double>(type: "float", nullable: false),
                    ThresholdValue = table.Column<int>(type: "int", nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NotificationSent = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    NotificationError = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlertHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AlertHistory_ScraperAlerts_AlertId",
                        column: x => x.AlertId,
                        principalTable: "ScraperAlerts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExtractionPipelineCaptures",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScraperRunId = table.Column<int>(type: "int", nullable: true),
                    ScraperConfigurationId = table.Column<int>(type: "int", nullable: true),
                    CapturedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ExtractionSuccess = table.Column<bool>(type: "bit", nullable: false),
                    FinalStage = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TotalDurationMs = table.Column<double>(type: "float", nullable: false),
                    OverallError = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    QualityScore = table.Column<double>(type: "float", nullable: false),
                    QualityLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ExtractedDataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastReplayedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReplayResultJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReplayImproved = table.Column<bool>(type: "bit", nullable: true),
                    ReplayRegressed = table.Column<bool>(type: "bit", nullable: true),
                    HasVisualCapture = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ReviewStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    FrontierScore = table.Column<double>(type: "float(8)", precision: 8, scale: 4, nullable: true),
                    FrontierCategory = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    FrontierScoreTier = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    FrontierTemplateHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    AppliedLearningRulesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AppliedLearningRulesCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtractionPipelineCaptures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExtractionPipelineCaptures_ScraperConfigurations_ScraperConfigurationId",
                        column: x => x.ScraperConfigurationId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExtractionPipelineCaptures_ScraperRuns_ScraperRunId",
                        column: x => x.ScraperRunId,
                        principalTable: "ScraperRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScraperActivityLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScraperRunId = table.Column<int>(type: "int", nullable: false),
                    ScraperConfigurationId = table.Column<int>(type: "int", nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Phase = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SubPhase = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PhaseDisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SubPhaseDisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ProgressPercentage = table.Column<int>(type: "int", nullable: false),
                    PhaseProgress = table.Column<int>(type: "int", nullable: false),
                    ItemsFound = table.Column<int>(type: "int", nullable: false),
                    ItemsProcessed = table.Column<int>(type: "int", nullable: false),
                    ItemsSuccessful = table.Column<int>(type: "int", nullable: false),
                    ItemsFailed = table.Column<int>(type: "int", nullable: false),
                    CurrentUrl = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CurrentAction = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CurrentElement = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PhaseElapsedMs = table.Column<long>(type: "bigint", nullable: false),
                    EstimatedRemainingMs = table.Column<long>(type: "bigint", nullable: true),
                    TotalElapsedMs = table.Column<long>(type: "bigint", nullable: false),
                    AverageQualityScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    ExtractionConfidence = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    PagesLoaded = table.Column<int>(type: "int", nullable: false),
                    BytesDownloaded = table.Column<long>(type: "bigint", nullable: false),
                    RequestsMade = table.Column<int>(type: "int", nullable: false),
                    ErrorsEncountered = table.Column<int>(type: "int", nullable: false),
                    BrowserStateJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DiscoveryStatsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExtraDataJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScraperActivityLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScraperActivityLogs_ScraperConfigurations_ScraperConfigurationId",
                        column: x => x.ScraperConfigurationId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScraperActivityLogs_ScraperRuns_ScraperRunId",
                        column: x => x.ScraperRunId,
                        principalTable: "ScraperRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DomReplayCaptures",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExtractionCaptureId = table.Column<int>(type: "int", nullable: false),
                    FullHtmlBase64 = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ComputedStylesBase64 = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ViewportWidth = table.Column<int>(type: "int", nullable: false),
                    ViewportHeight = table.Column<int>(type: "int", nullable: false),
                    ScrollPositionJson = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ScreenshotBase64 = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ThumbnailBase64 = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompressionType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "gzip"),
                    OriginalSize = table.Column<long>(type: "bigint", nullable: false),
                    CompressedSize = table.Column<long>(type: "bigint", nullable: false),
                    PageTitle = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CapturedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DomReplayCaptures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DomReplayCaptures_ExtractionPipelineCaptures_ExtractionCaptureId",
                        column: x => x.ExtractionCaptureId,
                        principalTable: "ExtractionPipelineCaptures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExtractionPipelineSteps",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CaptureId = table.Column<int>(type: "int", nullable: false),
                    StepNumber = table.Column<int>(type: "int", nullable: false),
                    StageName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DurationMs = table.Column<double>(type: "float", nullable: false),
                    Success = table.Column<bool>(type: "bit", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InputJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OutputJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Decision = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FieldCount = table.Column<int>(type: "int", nullable: true),
                    ErrorCount = table.Column<int>(type: "int", nullable: true),
                    WarningCount = table.Column<int>(type: "int", nullable: true),
                    LlmModel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TokenCount = table.Column<int>(type: "int", nullable: true),
                    RepairMethodUsed = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RepairNotesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValidationErrorsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValidationWarningsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompletenessScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: true),
                    SemanticRelevanceScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: true),
                    SchemaComplianceScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: true),
                    ContentAccuracyScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: true),
                    ExtractionConfidenceScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtractionPipelineSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExtractionPipelineSteps_ExtractionPipelineCaptures_CaptureId",
                        column: x => x.CaptureId,
                        principalTable: "ExtractionPipelineCaptures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExtractedElements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DomReplayCaptureId = table.Column<int>(type: "int", nullable: false),
                    XPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CssSelector = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ElementId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    BoundingBoxJson = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FieldName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ExtractedValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Confidence = table.Column<double>(type: "float", nullable: false),
                    InnerHtml = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OuterHtml = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TextContent = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExtractedAtStage = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StepNumber = table.Column<int>(type: "int", nullable: false),
                    IsFlagged = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    FlagReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    WasCorrected = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CorrectedValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtractedElements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExtractedElements_DomReplayCaptures_DomReplayCaptureId",
                        column: x => x.DomReplayCaptureId,
                        principalTable: "DomReplayCaptures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ModelComparisonRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RunGuid = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    SourceType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DomReplayCaptureId = table.Column<int>(type: "int", nullable: true),
                    FixtureKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TemplateKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SourceHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    GroundTruthJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    DurationMs = table.Column<int>(type: "int", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    WarningsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    WinnersJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BatchId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelComparisonRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelComparisonRuns_DomReplayCaptures_DomReplayCaptureId",
                        column: x => x.DomReplayCaptureId,
                        principalTable: "DomReplayCaptures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ModelComparisonResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RunId = table.Column<int>(type: "int", nullable: false),
                    LlmProviderId = table.Column<int>(type: "int", nullable: true),
                    LlmServerId = table.Column<int>(type: "int", nullable: true),
                    ModelId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Ordinal = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DurationMs = table.Column<int>(type: "int", nullable: true),
                    LlmLatencyMs = table.Column<int>(type: "int", nullable: true),
                    QueueWaitMs = table.Column<int>(type: "int", nullable: true),
                    ExtractedDataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FieldScoresJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OverallAccuracyPct = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    CriticalAccuracyPct = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    CompletenessPct = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    WeightedAccuracyPct = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    QualityScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: true),
                    JsonValidity = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Error = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ErrorKind = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RawLlmResponseJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LlmUsageRecordId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelComparisonResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelComparisonResults_LlmProviders_LlmProviderId",
                        column: x => x.LlmProviderId,
                        principalTable: "LlmProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ModelComparisonResults_LlmServers_LlmServerId",
                        column: x => x.LlmServerId,
                        principalTable: "LlmServers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ModelComparisonResults_LlmUsageRecords_LlmUsageRecordId",
                        column: x => x.LlmUsageRecordId,
                        principalTable: "LlmUsageRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ModelComparisonResults_ModelComparisonRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "ModelComparisonRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AdaptiveLearningResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScraperRunId = table.Column<int>(type: "int", nullable: false),
                    ScraperId = table.Column<int>(type: "int", nullable: false),
                    AnalysisId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LearningEventId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    LearningValue = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: false),
                    NewRulesCreated = table.Column<int>(type: "int", nullable: false),
                    AdaptationsApplied = table.Column<int>(type: "int", nullable: false),
                    PerformanceImprovement = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    PatternsDiscovered = table.Column<int>(type: "int", nullable: false),
                    ModelUpdates = table.Column<int>(type: "int", nullable: false),
                    LearningMode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ProcessingTimeMs = table.Column<long>(type: "bigint", nullable: false),
                    Success = table.Column<bool>(type: "bit", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    RuleApplied = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ImprovementType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,3)", precision: 5, scale: 3, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SemanticAnalysisResultId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdaptiveLearningResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningResults_ScraperConfigurations_ScraperId",
                        column: x => x.ScraperId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningResults_ScraperRuns_ScraperRunId",
                        column: x => x.ScraperRunId,
                        principalTable: "ScraperRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AdaptiveLearningRules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdaptiveLearningResultId = table.Column<int>(type: "int", nullable: false),
                    RuleId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RuleName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RuleDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RuleType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RuleCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ConditionsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ActionsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    ImpactScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    ApplicationCount = table.Column<int>(type: "int", nullable: false),
                    SuccessCount = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastAppliedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PerformanceScore = table.Column<decimal>(type: "decimal(5,4)", nullable: false),
                    ScraperId = table.Column<int>(type: "int", nullable: false),
                    RuleConditions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ApplicationHistory = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdaptiveLearningRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningRules_AdaptiveLearningResults_AdaptiveLearningResultId",
                        column: x => x.AdaptiveLearningResultId,
                        principalTable: "AdaptiveLearningResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningRules_ScraperConfigurations_ScraperId",
                        column: x => x.ScraperId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApprovedBoatMappings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MakeNormalized = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ModelNormalized = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LookupKey = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    MakeOriginal = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ModelOriginal = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SailboatDataUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SailboatDataSlug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SailboatDataName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CachedSpecsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SpecsCachedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SpecsCacheHours = table.Column<int>(type: "int", nullable: false, defaultValue: 720),
                    ConfidenceScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    TimesUsed = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastUsedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SourceJobId = table.Column<int>(type: "int", nullable: true),
                    CreationMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "moderator_approved")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovedBoatMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovedBoatMappings_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "BlueWaterRatings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    SeaworthinessScore = table.Column<int>(type: "int", nullable: false),
                    SelfSufficiencyScore = table.Column<int>(type: "int", nullable: false),
                    HandlingScore = table.Column<int>(type: "int", nullable: false),
                    SafetyScore = table.Column<int>(type: "int", nullable: false),
                    ComfortScore = table.Column<int>(type: "int", nullable: false),
                    ReliabilityScore = table.Column<int>(type: "int", nullable: false),
                    OverallScore = table.Column<decimal>(type: "decimal(3,1)", precision: 3, scale: 1, nullable: false),
                    HasProtectedCockpit = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasStormSails = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasWatermaker = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasSSBRadio = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasSolarPanels = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasWindVane = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasLiferaft = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasEPIRB = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasRadar = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasGPS = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasAutopilot = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasChartplotter = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasVHFRadio = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasAIS = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MeetsMinimumWaterCapacity = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MeetsMinimumFuelCapacity = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasAdequateStorage = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasSolidGlassHull = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasReinforcedBow = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasSkegRudder = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasReefableMainsail = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasStaysail = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasFurlingJib = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasReliableDieselEngine = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HasSparePartsKit = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    AnalysisNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecommendedUpgrades = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PotentialConcerns = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpgradeRecommendations = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RatingDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastUpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    RatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlueWaterRatings", x => x.Id);
                    table.CheckConstraint("CK_BlueWaterRatings_ComfortScore", "[ComfortScore] >= 0 AND [ComfortScore] <= 10");
                    table.CheckConstraint("CK_BlueWaterRatings_HandlingScore", "[HandlingScore] >= 0 AND [HandlingScore] <= 10");
                    table.CheckConstraint("CK_BlueWaterRatings_OverallScore", "[OverallScore] >= 0.0 AND [OverallScore] <= 10.0");
                    table.CheckConstraint("CK_BlueWaterRatings_ReliabilityScore", "[ReliabilityScore] >= 0 AND [ReliabilityScore] <= 10");
                    table.CheckConstraint("CK_BlueWaterRatings_SafetyScore", "[SafetyScore] >= 0 AND [SafetyScore] <= 10");
                    table.CheckConstraint("CK_BlueWaterRatings_SeaworthinessScore", "[SeaworthinessScore] >= 0 AND [SeaworthinessScore] <= 10");
                    table.CheckConstraint("CK_BlueWaterRatings_SelfSufficiencyScore", "[SelfSufficiencyScore] >= 0 AND [SelfSufficiencyScore] <= 10");
                });

            migrationBuilder.CreateTable(
                name: "BoatDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    FilePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileSize = table.Column<long>(type: "bigint", nullable: false),
                    DocumentDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UploadedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TagsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RelatedCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    RelatedVendor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ExpirationDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoatDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoatDocuments_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BoatEnrichmentJobs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Scope = table.Column<int>(type: "int", nullable: false),
                    BoatId = table.Column<int>(type: "int", nullable: true),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    Make = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Year = table.Column<int>(type: "int", nullable: true),
                    ParentJobId = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Priority = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    CurrentStage = table.Column<int>(type: "int", nullable: true),
                    Moderation = table.Column<int>(type: "int", nullable: true),
                    ModeratedByUserId = table.Column<int>(type: "int", nullable: true),
                    ModerationNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    StartedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AttemptCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false, defaultValue: 3),
                    FailureReason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    IsRetryable = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SelectedMatchId = table.Column<int>(type: "int", nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ForceRefresh = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoatEnrichmentJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoatEnrichmentJobs_BoatEnrichmentJobs_ParentJobId",
                        column: x => x.ParentJobId,
                        principalTable: "BoatEnrichmentJobs",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SailboatDataMatches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatEnrichmentJobId = table.Column<int>(type: "int", nullable: false),
                    BoatName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SailboatDataUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SailboatDataSlug = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ConfidenceScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: false),
                    ConfidenceReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Rank = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    Loa = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    Lwl = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    Beam = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    Draft = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    Displacement = table.Column<double>(type: "float(12)", precision: 12, scale: 2, nullable: true),
                    Ballast = table.Column<double>(type: "float(12)", precision: 12, scale: 2, nullable: true),
                    SailArea = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    HullType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RigType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Construction = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Designer = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Builder = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    YearIntroduced = table.Column<int>(type: "int", nullable: true),
                    YearDiscontinued = table.Column<int>(type: "int", nullable: true),
                    IMeasurement = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    JMeasurement = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    PMeasurement = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    EMeasurement = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    SailAreaFore = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    ForestayLength = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    MastHeight = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    SailAreaDisplacementRatio = table.Column<double>(type: "float(8)", precision: 8, scale: 4, nullable: true),
                    DisplacementLengthRatio = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    StiffnessNumber = table.Column<double>(type: "float(8)", precision: 8, scale: 4, nullable: true),
                    KeelSailPlanRatio = table.Column<double>(type: "float(8)", precision: 8, scale: 4, nullable: true),
                    BallastNumber = table.Column<double>(type: "float(8)", precision: 8, scale: 4, nullable: true),
                    ComfortRatio = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: true),
                    Headroom = table.Column<double>(type: "float(6)", precision: 6, scale: 2, nullable: true),
                    WaterCapacity = table.Column<int>(type: "int", nullable: true),
                    FuelCapacity = table.Column<int>(type: "int", nullable: true),
                    EngineCount = table.Column<int>(type: "int", nullable: true),
                    EnginePower = table.Column<int>(type: "int", nullable: true),
                    EngineMake = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EngineType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    MainImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SailPlanImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExtractedSpecsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImageUrlsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DomCaptureId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SailboatDataMatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SailboatDataMatches_BoatEnrichmentJobs_BoatEnrichmentJobId",
                        column: x => x.BoatEnrichmentJobId,
                        principalTable: "BoatEnrichmentJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SailboatDataMatches_SailboatDataDomCaptures_DomCaptureId",
                        column: x => x.DomCaptureId,
                        principalTable: "SailboatDataDomCaptures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Boats",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Make = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    YearIntroduced = table.Column<int>(type: "int", nullable: true),
                    YearDiscontinued = table.Column<int>(type: "int", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Engine = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EngineHP = table.Column<int>(type: "int", nullable: true),
                    LengthOverall = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    LengthWaterline = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    Beam = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    Draft = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    DraftMinimum = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    DraftMaximum = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    Displacement = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Ballast = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    BallastRatio = table.Column<decimal>(type: "decimal(5,3)", precision: 5, scale: 3, nullable: true),
                    HullType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    HullMaterial = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    HullConfiguration = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    KeelType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    KeelOptions = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    HullTypeDetailed = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ConstructionMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BallastType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RigType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RiggingTypeDetailed = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SailAreaMain = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    SailAreaJib = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    SailAreaTotal = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    SailAreaReported = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    SailAreaFore = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    SailAreaSpinnaker = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    SailAreaDisplacementRatio = table.Column<decimal>(type: "decimal(5,3)", precision: 5, scale: 3, nullable: true),
                    SailArea = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    IMeasurement = table.Column<decimal>(type: "decimal(6,2)", precision: 8, scale: 2, nullable: true),
                    JMeasurement = table.Column<decimal>(type: "decimal(6,2)", precision: 8, scale: 2, nullable: true),
                    PMeasurement = table.Column<decimal>(type: "decimal(6,2)", precision: 8, scale: 2, nullable: true),
                    EMeasurement = table.Column<decimal>(type: "decimal(6,2)", precision: 8, scale: 2, nullable: true),
                    MastHeight = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    EngineStandard = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    EngineMakeModel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EngineHorsepowerStandard = table.Column<int>(type: "int", nullable: true),
                    EngineFuelType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    EngineOptions = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Berths = table.Column<int>(type: "int", nullable: true),
                    Cabins = table.Column<int>(type: "int", nullable: true),
                    Heads = table.Column<int>(type: "int", nullable: true),
                    Showers = table.Column<int>(type: "int", nullable: true),
                    Headroom = table.Column<decimal>(type: "decimal(4,2)", precision: 5, scale: 2, nullable: true),
                    InteriorLayout = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    GalleyType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FuelCapacity = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    WaterCapacity = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    HoldingCapacity = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    HoldingTankCapacity = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MaxSpeed = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    CruisingSpeed = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MotorRange = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    HullSpeed = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    ComfortRatio = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    CapsizeScreeningFormula = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    BalanceDisplacementRatio = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    DisplacementLengthRatio = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    PoundsPerInchImmersion = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    StiffnessNumber = table.Column<decimal>(type: "decimal(5,2)", precision: 8, scale: 2, nullable: true),
                    Designer = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Builder = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BuildQuality = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    UnitsBuilt = table.Column<int>(type: "int", nullable: true),
                    BuilderHistory = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DesignerFull = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ClassApprovals = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastKnownBuilder = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SailboatDataUrl = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    WikipediaUrl = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OfficialWebsite = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AssociationLinks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HistoricalNotes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    PHRFRating = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    CECategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BoatType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IntendedUse = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    OriginalPrice = table.Column<decimal>(type: "decimal(10,2)", precision: 14, scale: 2, nullable: true),
                    CurrentMarketValueLow = table.Column<decimal>(type: "decimal(10,2)", precision: 14, scale: 2, nullable: true),
                    CurrentMarketValueHigh = table.Column<decimal>(type: "decimal(10,2)", precision: 14, scale: 2, nullable: true),
                    DataQualityScore = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false, defaultValue: 0.5m),
                    DataSources = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastEnrichedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastUpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SubmittedByUserId = table.Column<int>(type: "int", nullable: true),
                    IsUserSubmitted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SubmissionStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Approved"),
                    ApprovedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovedByUserId = table.Column<int>(type: "int", nullable: true),
                    ModerationNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    EnrichmentSource = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    LastEnriched = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EnrichmentQualityScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    SourceMatchId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Boats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Boats_SailboatDataMatches_SourceMatchId",
                        column: x => x.SourceMatchId,
                        principalTable: "SailboatDataMatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Boats_Users_ApprovedByUserId",
                        column: x => x.ApprovedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Boats_Users_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BoatHistoryEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    EventDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Location = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Cost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Vendor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DocumentsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    VerifiedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    VerifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoatHistoryEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoatHistoryEntries_Boats_BoatId",
                        column: x => x.BoatId,
                        principalTable: "Boats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BoatImages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LocalPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    StoragePath = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsStored = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    StorageError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MimeType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ProcessedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AltText = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ImageType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Width = table.Column<int>(type: "int", nullable: true),
                    Height = table.Column<int>(type: "int", nullable: true),
                    SizeInBytes = table.Column<long>(type: "bigint", nullable: true),
                    FileFormat = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastUpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    QualityScore = table.Column<int>(type: "int", nullable: true),
                    AiGeneratedAltText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsPrimaryCandidate = table.Column<bool>(type: "bit", nullable: true),
                    AnalysisConfidence = table.Column<float>(type: "real", nullable: true),
                    AnalyzedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsAnalyzed = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    FocalPointX = table.Column<float>(type: "real", nullable: true),
                    FocalPointY = table.Column<float>(type: "real", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoatImages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoatImages_Boats_BoatId",
                        column: x => x.BoatId,
                        principalTable: "Boats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BoatListings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ExternalListingId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    HIN = table.Column<string>(type: "nvarchar(17)", maxLength: 17, nullable: true),
                    NormalizedHIN = table.Column<string>(type: "nvarchar(17)", maxLength: 17, nullable: true),
                    NormalizedSourceUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BoatId = table.Column<int>(type: "int", nullable: true),
                    Make = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Year = table.Column<int>(type: "int", nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    LengthOverall = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    Beam = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    Draft = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    Displacement = table.Column<decimal>(type: "decimal(8,2)", precision: 10, scale: 2, nullable: true),
                    BoatType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DealScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    ConditionAnalysisJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MarketAnalysisJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NegotiationAnalysisJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AuthenticityAnalysisJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AnalysisBatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConditionScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MarketPosition = table.Column<int>(type: "int", nullable: true),
                    AuthenticityScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    AnalysisStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "NeverAnalyzed"),
                    ConditionAnalyzedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MarketAnalyzedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NegotiationAnalyzedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AuthenticityAnalyzedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastAnalysisErrorMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AnalysisFailureCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MainImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ImageProcessingStartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EngineType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EngineMake = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EngineModel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EngineHorsepower = table.Column<int>(type: "int", nullable: true),
                    EngineYear = table.Column<int>(type: "int", nullable: true),
                    EngineHours = table.Column<int>(type: "int", nullable: true),
                    HullMaterial = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    HullConfiguration = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    KeelType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RigType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    MainsailArea = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    JibArea = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    TotalSailArea = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    Berths = table.Column<int>(type: "int", nullable: true),
                    Heads = table.Column<int>(type: "int", nullable: true),
                    Cabins = table.Column<int>(type: "int", nullable: true),
                    FuelCapacity = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    WaterCapacity = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    HoldingTankCapacity = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    MarinaId = table.Column<int>(type: "int", nullable: true),
                    GeographicRegionId = table.Column<int>(type: "int", nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    State = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(10,7)", precision: 10, scale: 7, nullable: true),
                    Condition = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LastSurveyDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Surveyor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BrokerId = table.Column<int>(type: "int", nullable: true),
                    BrokerName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BrokerCompany = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BrokerPhone = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: true),
                    BrokerEmail = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SellerType = table.Column<int>(type: "int", nullable: true),
                    SourcePlatform = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ExternalUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SourceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Equipment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Electronics = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Safety = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsEnriched = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    EnrichmentSource = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    LastEnrichedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EnrichmentRequestId = table.Column<int>(type: "int", nullable: true),
                    ExtractionPipelineCaptureId = table.Column<int>(type: "int", nullable: true),
                    Designer = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LastIndexedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IndexVersion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IndexFailureCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FirstSeenDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastSeenDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastUpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    LastWatchScrapedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextWatchScrapeAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WatcherCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    SoldDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedByUserId = table.Column<int>(type: "int", nullable: true),
                    IsUserSubmitted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SubmissionStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Approved"),
                    ApprovedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovedByUserId = table.Column<int>(type: "int", nullable: true),
                    ModerationNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContactName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ContactEmail = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ContactPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ShowContactPublicly = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false, defaultValue: 0.5m),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoatListings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoatListings_Boats_BoatId",
                        column: x => x.BoatId,
                        principalTable: "Boats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BoatListings_Brokers_BrokerId",
                        column: x => x.BrokerId,
                        principalTable: "Brokers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BoatListings_ExtractionPipelineCaptures_ExtractionPipelineCaptureId",
                        column: x => x.ExtractionPipelineCaptureId,
                        principalTable: "ExtractionPipelineCaptures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BoatListings_GeographicRegions_GeographicRegionId",
                        column: x => x.GeographicRegionId,
                        principalTable: "GeographicRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BoatListings_Marinas_MarinaId",
                        column: x => x.MarinaId,
                        principalTable: "Marinas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BoatListings_Users_ApprovedByUserId",
                        column: x => x.ApprovedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_BoatListings_Users_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OwnershipHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    CurrentTitleStatus = table.Column<int>(type: "int", nullable: false),
                    LastUpdated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnershipHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OwnershipHistories_Boats_BoatId",
                        column: x => x.BoatId,
                        principalTable: "Boats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserFavoriteBoats",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserFavoriteBoats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserFavoriteBoats_Boats_BoatId",
                        column: x => x.BoatId,
                        principalTable: "Boats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserFavoriteBoats_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BoatSimilarityScores",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatListingId1 = table.Column<int>(type: "int", nullable: false),
                    BoatListingId2 = table.Column<int>(type: "int", nullable: false),
                    InteractionSimilarity = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    ContentSimilarity = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    CombinedSimilarity = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    CoViewCount = table.Column<int>(type: "int", nullable: false),
                    LastCalculated = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoatSimilarityScores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoatSimilarityScores_BoatListings_BoatListingId1",
                        column: x => x.BoatListingId1,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BoatSimilarityScores_BoatListings_BoatListingId2",
                        column: x => x.BoatListingId2,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BrokerInquiries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    UserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UserEmail = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    UserPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PreferredContactMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Email"),
                    Message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    SentDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    IsForwarded = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ForwardedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BrokerInquiries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BrokerInquiries_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BrokerInquiries_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "DataQualityAssessments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ListingId = table.Column<int>(type: "int", nullable: false),
                    OverallScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Breakdown = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EngineVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AssessedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataQualityAssessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DataQualityAssessments_BoatListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DataQualityIssues",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ListingId = table.Column<int>(type: "int", nullable: false),
                    IssueType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SuggestedFix = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Open"),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ResolvedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolvedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ResolutionNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataQualityIssues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DataQualityIssues_BoatListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExtractionReviews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExtractionCaptureId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewedByUserId = table.Column<int>(type: "int", nullable: true),
                    ReviewNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AutoApproved = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    QualityScore = table.Column<double>(type: "float", nullable: false),
                    QualityLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FieldCorrectionsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FlaggedFieldsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FieldsEditedCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    RejectionCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AffectedFieldsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FeedbackProcessed = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    FeedbackProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtractionReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExtractionReviews_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ExtractionReviews_ExtractionPipelineCaptures_ExtractionCaptureId",
                        column: x => x.ExtractionCaptureId,
                        principalTable: "ExtractionPipelineCaptures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExtractionReviews_Users_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "FinancingInquiries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ContactEmail = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContactPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    BoatPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DownPaymentPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 20m),
                    LoanTermMonths = table.Column<int>(type: "int", nullable: false, defaultValue: 120),
                    CreditScoreRange = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Good"),
                    EstimatedMonthlyPayment = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EstimatedAPR = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    WantsPartnerContact = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    RequestDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancingInquiries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinancingInquiries_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FinancingInquiries_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "InsuranceRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    InsuranceCompany = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PolicyNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PolicyType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CoverageAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AnnualPremium = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Deductible = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PolicyStartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PolicyEndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CoverageDetailsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AgentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AgentPhone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AgentEmail = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InsuranceRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InsuranceRecords_BoatListings_BoatId",
                        column: x => x.BoatId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ListingImages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    StoragePath = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AltText = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ImageType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Width = table.Column<int>(type: "int", nullable: true),
                    Height = table.Column<int>(type: "int", nullable: true),
                    SizeInBytes = table.Column<long>(type: "bigint", nullable: true),
                    FileFormat = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    MimeType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ProcessedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastUpdatedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsStored = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    StorageError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    QualityScore = table.Column<int>(type: "int", nullable: true),
                    AiGeneratedAltText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsPrimaryCandidate = table.Column<bool>(type: "bit", nullable: true),
                    AnalysisConfidence = table.Column<float>(type: "real", nullable: true),
                    AnalyzedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsAnalyzed = table.Column<bool>(type: "bit", nullable: false),
                    FocalPointX = table.Column<float>(type: "real", nullable: true),
                    FocalPointY = table.Column<float>(type: "real", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListingImages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ListingImages_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ListingMetrics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    ViewCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    FavoriteCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ShareCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ContactBrokerCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ImageViewCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ComparisonCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    LastViewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AverageTimeOnListing = table.Column<TimeSpan>(type: "time", nullable: true),
                    ConversionScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    EngagementScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    WeeklyViews = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    MonthlyViews = table.Column<int>(type: "int", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListingMetrics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ListingMetrics_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    MaintenanceDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MaintenanceType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ServiceProvider = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Cost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    HoursWorked = table.Column<int>(type: "int", nullable: true),
                    PartsUsedJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    WarrantyInfo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NextServiceDue = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ServiceIntervalHours = table.Column<int>(type: "int", nullable: true),
                    ServiceIntervalMonths = table.Column<int>(type: "int", nullable: true),
                    DocumentsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsScheduledMaintenance = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaintenanceRecords_BoatListings_BoatId",
                        column: x => x.BoatId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MaintenanceSchedules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IntervalHours = table.Column<int>(type: "int", nullable: true),
                    IntervalMonths = table.Column<int>(type: "int", nullable: true),
                    LastPerformed = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextDue = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EstimatedCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Priority = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "Medium"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsOverdue = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    NotesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaintenanceSchedules_BoatListings_BoatId",
                        column: x => x.BoatId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MarketComparables",
                columns: table => new
                {
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    ComparableListingId = table.Column<int>(type: "int", nullable: false),
                    SimilarityScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ComparisonFactors = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PriceDifference = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    PricePerFootDifference = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    AnalysisDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    AlgorithmVersion = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true, defaultValue: "1.0"),
                    IsValid = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketComparables", x => new { x.BoatListingId, x.ComparableListingId });
                    table.ForeignKey(
                        name: "FK_MarketComparables_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MarketComparables_BoatListings_ComparableListingId",
                        column: x => x.ComparableListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ModelPredictions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ListingId = table.Column<int>(type: "int", nullable: true),
                    PredictionKind = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PredictedValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    ConfidenceLower = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ConfidenceUpper = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    ModelVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FeaturesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PredictedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelPredictions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelPredictions_BoatListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PriceHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RecordedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceHistory_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PromotedFixtures",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    ExtractionCaptureId = table.Column<int>(type: "int", nullable: true),
                    ExtractionReviewId = table.Column<int>(type: "int", nullable: true),
                    Site = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FixtureName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    HtmlSizeBytes = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    PromotedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PromotedByUserId = table.Column<int>(type: "int", nullable: true),
                    InvalidatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InvalidationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastCaptureError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotedFixtures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PromotedFixtures_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PromotedFixtures_ExtractionPipelineCaptures_ExtractionCaptureId",
                        column: x => x.ExtractionCaptureId,
                        principalTable: "ExtractionPipelineCaptures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PromotedFixtures_Users_PromotedByUserId",
                        column: x => x.PromotedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "RegistrationRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    RegistrationNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RegistrationState = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RegistrationType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RegistrationDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpirationDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RegistrationFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DocumentPath = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrationRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RegistrationRecords_BoatListings_BoatId",
                        column: x => x.BoatId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SemanticAnalysisResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScraperRunId = table.Column<int>(type: "int", nullable: false),
                    ScraperId = table.Column<int>(type: "int", nullable: false),
                    AnalysisId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AnalysisType = table.Column<int>(type: "int", maxLength: 100, nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 2, nullable: false),
                    SimilarityScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    ResultData = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Tags = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ProcessingTimeMs = table.Column<long>(type: "bigint", nullable: false),
                    ComponentsUsed = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    InsightsSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Success = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    SchemaVersion = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "v1"),
                    ValidationStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "pending")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SemanticAnalysisResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SemanticAnalysisResults_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SemanticAnalysisResults_ScraperConfigurations_ScraperId",
                        column: x => x.ScraperId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SemanticAnalysisResults_ScraperRuns_ScraperRunId",
                        column: x => x.ScraperRunId,
                        principalTable: "ScraperRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SemanticAnalysisResults_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ShowingRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ContactEmail = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContactPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    PreferredDate1 = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PreferredDate2 = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PreferredDate3 = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PreferredTimeSlot = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Flexible"),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    ConfirmedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RequestDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShowingRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ShowingRequests_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ShowingRequests_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SurveyReports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatId = table.Column<int>(type: "int", nullable: false),
                    SurveyDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SurveyType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SurveyorName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SurveyorCompany = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SurveyorLicense = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EstimatedValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ReplacementValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    OverallCondition = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    HullCondition = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    EngineCondition = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ElectricalCondition = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    PlumbingCondition = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SailsRiggingCondition = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SummaryFindings = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecommendationsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DeficienciesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReportFilePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SurveyReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SurveyReports_BoatListings_BoatId",
                        column: x => x.BoatId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SurveyRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ContactEmail = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContactPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SurveyType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "PrePurchase"),
                    PreferredSurveyor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PreferredStartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PreferredEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SpecialRequirements = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    RequestDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ScheduledDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SurveyRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SurveyRequests_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SurveyRequests_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TravelAnalysis",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    FromLatitude = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: false),
                    FromLongitude = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: false),
                    ToLatitude = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: false),
                    ToLongitude = table.Column<decimal>(type: "decimal(10,6)", precision: 10, scale: 6, nullable: false),
                    Distance = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    DrivingCost = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    DrivingTimeHours = table.Column<decimal>(type: "decimal(8,2)", precision: 6, scale: 2, nullable: true),
                    FlightCost = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    FlightTimeHours = table.Column<decimal>(type: "decimal(8,2)", precision: 6, scale: 2, nullable: true),
                    NearestAirport = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    AirportDistance = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    OverlandTransportCost = table.Column<decimal>(type: "decimal(8,2)", precision: 10, scale: 2, nullable: true),
                    SeaTransportCost = table.Column<decimal>(type: "decimal(8,2)", precision: 10, scale: 2, nullable: true),
                    RecommendedTravelMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Driving"),
                    RecommendedTotalCost = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    TravelNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LogisticsAdvice = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AnalysisDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ExpiresDate = table.Column<DateTime>(type: "datetime2", nullable: true, defaultValueSql: "DATEADD(day, 30, GETUTCDATE())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TravelAnalysis", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TravelAnalysis_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TravelAnalysis_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TravelPlans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    BoatTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TravelMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Driving"),
                    EstimatedCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Travelers = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    TravelDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DrivingDetailsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FlightDetailsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TravelPlans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TravelPlans_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TravelPlans_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserBoatViews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    ViewedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserBoatViews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserBoatViews_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserBoatViews_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserFavorites",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    StatusChangedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserFavorites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserFavorites_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserFavorites_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserInteractions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    InteractionType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    InteractionDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Referrer = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Duration = table.Column<TimeSpan>(type: "time", nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BoatId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserInteractions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserInteractions_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_UserInteractions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LienRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LienHolder = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LienAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    LienDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReleaseDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsReleased = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OwnershipHistoryId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LienRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LienRecords_OwnershipHistories_OwnershipHistoryId",
                        column: x => x.OwnershipHistoryId,
                        principalTable: "OwnershipHistories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OwnershipRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PurchaseDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SaleDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PurchasePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SalePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    OwnershipType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OwnershipHistoryId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnershipRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OwnershipRecords_OwnershipHistories_OwnershipHistoryId",
                        column: x => x.OwnershipHistoryId,
                        principalTable: "OwnershipHistories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExtractionFeedbacks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExtractionReviewId = table.Column<int>(type: "int", nullable: false),
                    ExtractionCaptureId = table.Column<int>(type: "int", nullable: false),
                    ScraperConfigurationId = table.Column<int>(type: "int", nullable: true),
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RejectionCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FeedbackNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AffectedFieldsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FailedElementsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CorrectValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    QualityScore = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: false),
                    QualityLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LearningProcessed = table.Column<bool>(type: "bit", nullable: false),
                    LearningProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AdaptiveLearningResultId = table.Column<int>(type: "int", nullable: true),
                    RulesUpdated = table.Column<bool>(type: "bit", nullable: false),
                    RulesUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PatternHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    SimilarPatternCount = table.Column<int>(type: "int", nullable: false),
                    PatternConfidence = table.Column<double>(type: "float(5)", precision: 5, scale: 4, nullable: false),
                    RejectedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtractionFeedbacks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExtractionFeedbacks_AdaptiveLearningResults_AdaptiveLearningResultId",
                        column: x => x.AdaptiveLearningResultId,
                        principalTable: "AdaptiveLearningResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ExtractionFeedbacks_ExtractionPipelineCaptures_ExtractionCaptureId",
                        column: x => x.ExtractionCaptureId,
                        principalTable: "ExtractionPipelineCaptures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExtractionFeedbacks_ExtractionReviews_ExtractionReviewId",
                        column: x => x.ExtractionReviewId,
                        principalTable: "ExtractionReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExtractionFeedbacks_ScraperConfigurations_ScraperConfigurationId",
                        column: x => x.ScraperConfigurationId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "MarketIntelligenceResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScraperRunId = table.Column<int>(type: "int", nullable: false),
                    ScraperId = table.Column<int>(type: "int", nullable: false),
                    AnalysisId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AnalysisScope = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MarketOverview = table.Column<string>(type: "text", nullable: true),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    ProcessingTimeMs = table.Column<long>(type: "bigint", nullable: false),
                    DataPointsAnalyzed = table.Column<int>(type: "int", nullable: false),
                    Success = table.Column<bool>(type: "bit", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SemanticAnalysisResultId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketIntelligenceResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarketIntelligenceResults_ScraperConfigurations_ScraperId",
                        column: x => x.ScraperId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarketIntelligenceResults_ScraperRuns_ScraperRunId",
                        column: x => x.ScraperRunId,
                        principalTable: "ScraperRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarketIntelligenceResults_SemanticAnalysisResults_SemanticAnalysisResultId",
                        column: x => x.SemanticAnalysisResultId,
                        principalTable: "SemanticAnalysisResults",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PatternRecognitionResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SemanticAnalysisResultId = table.Column<int>(type: "int", nullable: false),
                    PatternId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PatternName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PatternDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PatternType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PatternCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    AccuracyScore = table.Column<decimal>(type: "decimal(5,2)", nullable: true),
                    RelevanceScore = table.Column<decimal>(type: "decimal(5,2)", nullable: true),
                    Frequency = table.Column<int>(type: "int", nullable: false),
                    PatternStrength = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    BusinessImpactScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    SuccessRate = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    PatternDataJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FeaturesUsedJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PredictionsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExamplesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SupportingEvidenceJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FeatureImportanceJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImplementationRecommendationsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DiscoveredAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    RecognitionDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastObservedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatternRecognitionResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatternRecognitionResults_SemanticAnalysisResults_SemanticAnalysisResultId",
                        column: x => x.SemanticAnalysisResultId,
                        principalTable: "SemanticAnalysisResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SemanticClusters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SemanticAnalysisResultId = table.Column<int>(type: "int", nullable: false),
                    ClusterId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Size = table.Column<int>(type: "int", nullable: false),
                    CoherenceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    CentroidFeaturesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RepresentativeItemsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    KeyThemes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MarketCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AveragePriceFrom = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    AveragePriceTo = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SemanticClusters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SemanticClusters_SemanticAnalysisResults_SemanticAnalysisResultId",
                        column: x => x.SemanticAnalysisResultId,
                        principalTable: "SemanticAnalysisResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SemanticRecommendationResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    ScraperRunId = table.Column<int>(type: "int", nullable: true),
                    ScraperId = table.Column<int>(type: "int", nullable: true),
                    AnalysisId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RecommendationType = table.Column<int>(type: "int", nullable: false),
                    RecommendationContext = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", nullable: false),
                    TotalRecommendations = table.Column<int>(type: "int", nullable: false),
                    Explanation = table.Column<string>(type: "text", nullable: true),
                    ProcessingTimeMs = table.Column<long>(type: "bigint", nullable: false),
                    Success = table.Column<bool>(type: "bit", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PersonalizationFactorsSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MarketContextSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SemanticAnalysisResultId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SemanticRecommendationResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SemanticRecommendationResults_ScraperConfigurations_ScraperId",
                        column: x => x.ScraperId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SemanticRecommendationResults_ScraperRuns_ScraperRunId",
                        column: x => x.ScraperRunId,
                        principalTable: "ScraperRuns",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SemanticRecommendationResults_SemanticAnalysisResults_SemanticAnalysisResultId",
                        column: x => x.SemanticAnalysisResultId,
                        principalTable: "SemanticAnalysisResults",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SemanticRecommendationResults_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "MarketSegmentResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MarketIntelligenceResultId = table.Column<int>(type: "int", nullable: false),
                    SegmentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SegmentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    MarketSize = table.Column<int>(type: "int", nullable: false),
                    MarketSharePercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    AveragePrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    PriceRangeMin = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    PriceRangeMax = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    GrowthRate = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                    DemandLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SupplyLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CompetitiveIntensity = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    SegmentScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    CharacteristicsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OpportunitiesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RisksJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecommendationsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    AnalysisDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    MetricsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketSegmentResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarketSegmentResults_MarketIntelligenceResults_MarketIntelligenceResultId",
                        column: x => x.MarketIntelligenceResultId,
                        principalTable: "MarketIntelligenceResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SemanticClusterItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SemanticClusterId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    ExternalItemId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ItemTitle = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ItemUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SimilarityScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 2, nullable: false),
                    DistanceFromCentroid = table.Column<decimal>(type: "decimal(10,6)", precision: 8, scale: 4, nullable: true),
                    IsRepresentative = table.Column<bool>(type: "bit", nullable: false),
                    ItemContentJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClusterWeight = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false, defaultValue: 1.0m),
                    ItemType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FeatureVector = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FeatureVectorJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AddedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ExtractedData = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    QualityScore = table.Column<decimal>(type: "decimal(5,4)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SemanticClusterItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SemanticClusterItems_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SemanticClusterItems_SemanticClusters_SemanticClusterId",
                        column: x => x.SemanticClusterId,
                        principalTable: "SemanticClusters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SemanticRecommendationItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SemanticRecommendationResultId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    ItemId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BoatDataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SimilarityScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    RelevanceScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    InvestmentScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: true),
                    MarketAnalysisJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RecommendationReasonsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RankingPosition = table.Column<int>(type: "int", nullable: false),
                    IsViewed = table.Column<bool>(type: "bit", nullable: false),
                    IsClicked = table.Column<bool>(type: "bit", nullable: false),
                    IsLiked = table.Column<bool>(type: "bit", nullable: false),
                    UserFeedbackScore = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastInteractionAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", nullable: false),
                    Reasons = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InteractionMetadata = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InteractionCount = table.Column<int>(type: "int", nullable: false),
                    FeedbackMetadata = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EffectivenessScore = table.Column<decimal>(type: "decimal(5,4)", nullable: false),
                    FeedbackSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SemanticRecommendationItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SemanticRecommendationItems_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SemanticRecommendationItems_SemanticRecommendationResults_SemanticRecommendationResultId",
                        column: x => x.SemanticRecommendationResultId,
                        principalTable: "SemanticRecommendationResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserPreferencesEntity",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SemanticRecommendationResultId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    PreferredBoatTypes = table.Column<string>(type: "text", nullable: true),
                    PreferredSizeMinFeet = table.Column<int>(type: "int", nullable: true),
                    PreferredSizeMaxFeet = table.Column<int>(type: "int", nullable: true),
                    BudgetMin = table.Column<decimal>(type: "decimal(12,2)", nullable: true),
                    BudgetMax = table.Column<decimal>(type: "decimal(12,2)", nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    PreferredRegions = table.Column<string>(type: "text", nullable: true),
                    MaxAge = table.Column<int>(type: "int", nullable: true),
                    PreferredManufacturers = table.Column<string>(type: "text", nullable: true),
                    RequiredFeatures = table.Column<string>(type: "text", nullable: true),
                    NiceToHaveFeatures = table.Column<string>(type: "text", nullable: true),
                    ExcludedFeatures = table.Column<string>(type: "text", nullable: true),
                    IntendedUse = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ExperienceLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    RiskTolerance = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    InvestmentHorizonMonths = table.Column<int>(type: "int", nullable: true),
                    LiquidityRequirements = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MaintenancePreference = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    FinancingPreference = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ImportanceWeightsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SearchBehaviorJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    HistoricalPreferencesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPreferencesEntity", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPreferencesEntity_SemanticRecommendationResults_SemanticRecommendationResultId",
                        column: x => x.SemanticRecommendationResultId,
                        principalTable: "SemanticRecommendationResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserPreferencesEntity_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserInteractionRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    InteractionType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    InteractionScore = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RecommendationItemId = table.Column<int>(type: "int", nullable: true),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SessionId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserInteractionRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserInteractionRecords_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserInteractionRecords_SemanticRecommendationItems_RecommendationItemId",
                        column: x => x.RecommendationItemId,
                        principalTable: "SemanticRecommendationItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_UserInteractionRecords_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserRejections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    BoatListingId = table.Column<int>(type: "int", nullable: false),
                    RecommendationItemId = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RejectionCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RejectedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsProcessed = table.Column<bool>(type: "bit", nullable: false),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserRejections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserRejections_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserRejections_SemanticRecommendationItems_RecommendationItemId",
                        column: x => x.RecommendationItemId,
                        principalTable: "SemanticRecommendationItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_UserRejections_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Atlas_Pillars",
                columns: new[] { "Id", "ConstellationDisplayName", "ConstellationIauCode", "CreatedDate", "Description", "GradientFrom", "GradientTo", "IconName", "Name", "Slug", "SortOrder", "Tagline" },
                values: new object[,]
                {
                    { 1, "Ursa Minor", "UMi", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Everything a first-timer needs before stepping aboard: points of sail, true vs apparent wind, hull speed and righting moment, the vocabulary of lines and sails, and the intuition that turns wind into forward motion.", "from-ocean-500", "to-aqua-400", "Compass", "Fundamentals", "fundamentals", 1, "The physics, language, and core feel of sailing" },
                    { 2, "Vela", "Vel", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Monohulls, catamarans, trimarans, full keels and fin keels, sloops and cutters and ketches, mainsails and genoas and Code 0s. Learn to read a boat the way a designer does.", "from-ocean-600", "to-ocean-400", "Sailboat", "Boat Anatomy & Types", "boat-anatomy", 2, "Hulls, keels, rigs, sails — what every boat is made of" },
                    { 3, "Orion", "Ori", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "The working knowledge of running a boat: twenty essential knots, how to cleat a line, how to set and retrieve an anchor, how to dock in wind, how to reef before it gets bad, how to trim for speed.", "from-coral-500", "to-sunset-400", "Anchor", "Seamanship", "seamanship", 3, "Knots, lines, anchoring, docking, sail trim — the hands-on craft" },
                    { 4, "Ursa Major", "UMa", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Dead reckoning and coastal piloting, chart reading and IALA buoyage, magnetic variation and deviation, AIS and radar, and the old arts of the sextant and sight reduction.", "from-aqua-500", "to-ocean-300", "Navigation", "Navigation", "navigation", 4, "Charts, compass, celestial, GPS — finding your way at sea" },
                    { 5, "Aquarius", "Aqr", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Synoptic charts and fronts, trade winds and sea breezes, squalls and tropical systems, Beaufort scale and weather windows. The skills that keep you in the good weather and out of the bad.", "from-aqua-400", "to-aqua-200", "Wind", "Weather & Meteorology", "weather", 5, "Reading the sky, GRIB files, tropical systems, routing" },
                    { 6, "Libra", "Lib", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "The 38 International Regulations for Preventing Collisions at Sea: who gives way, who stands on, what the lights mean at night, what the shapes mean by day, and how to read a crossing situation instantly.", "from-coral-600", "to-coral-400", "TrafficCone", "Rules of the Road", "colregs", 6, "COLREGS — stand-on, give-way, lights, shapes, sound signals" },
                    { 7, "Crux", "Cru", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Life jackets and harnesses, jacklines and tethers, EPIRBs and PLBs, liferafts and flares, man-overboard recovery, fire at sea, dismasting, medical emergencies, and cold-water survival.", "from-coral-500", "to-coral-300", "LifeBuoy", "Safety & Emergency", "safety", 7, "PFDs, tethers, EPIRBs, MOB, liferafts — staying alive at sea" },
                    { 8, "Cygnus", "Cyg", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Planning and executing an ocean crossing: provisioning, watches, departure weather, heavy weather tactics, heaving-to, drogues and sea anchors, and the judgment that comes with thousands of miles under the keel.", "from-ocean-700", "to-ocean-400", "Waves", "Passage-Making", "passage-making", 8, "Bluewater cruising, watch schedules, heavy weather, storm tactics" },
                    { 9, "Leo", "Leo", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "From club dinghy races to the Vendée Globe: start sequences, mark roundings, the Racing Rules of Sailing, PHRF and IRC and ORC handicapping, and the greatest ocean races in the world.", "from-sunset-500", "to-coral-400", "Trophy", "Racing", "racing", 9, "Starts, tactics, rules, handicapping, major events" },
                    { 10, "Cassiopeia", "Cas", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Standing and running rigging, diesel engine care, 12V and 24V electrical systems, watermakers and refrigeration, autopilots and windvanes, anti-fouling and osmosis. The work that never stops.", "from-ocean-500", "to-ocean-300", "Wrench", "Boat Systems & Maintenance", "boat-systems", 10, "Rigging, engines, electrical, plumbing, autopilot, keeping it all running" },
                    { 11, "Scorpius", "Sco", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Phoenician traders and Greek triremes, Polynesian wayfinding, Viking longships, Arab dhows, Chinese junks, caravels and galleons, clipper ships, Slocum and Moitessier, the foiling era. The longest continuous human story on water.", "from-sunset-600", "to-coral-400", "Scroll", "History of Sail", "history", 11, "2,000 years: Phoenicians, Polynesians, Vikings, clippers, foils" },
                    { 12, "Puppis", "Pup", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Lasers and Optimists and 420s, J/24 and Dragon and Star, Mini 6.50 and Class 40 and IMOCA 60, Maxi and TP52, and the America's Cup classes from J-class through the AC75 foilers.", "from-ocean-600", "to-aqua-400", "Ship", "Iconic Boats & Classes", "iconic-boats", 12, "From the Optimist to the AC75 — the boats that define the sport" },
                    { 13, "Centaurus", "Cen", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "The Caribbean, Med, and Pacific Northwest; the Baltic, Aegean, and South Pacific; the Atlantic Circle, the Coconut Milk Run, and the Southern Ocean; Cape Horn, Cape of Good Hope, and the Drake Passage.", "from-aqua-600", "to-aqua-300", "Globe2", "Geography of Sailing", "geography", 13, "Cruising grounds, passages, trade wind routes, famous capes" },
                    { 14, "Lyra", "Lyr", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "American Practical Navigator, Sailing Alone Around the World, The Long Way, Heavy Weather Sailing, The Annapolis Book of Seamanship, Calder's mechanical manual, and the YouTube era that made the cruising dream viral.", "from-coral-500", "to-sunset-300", "BookOpen", "Culture & Literature", "culture", 14, "Bowditch, Slocum, Moitessier, Pardey — the canon of sailing writing" },
                    { 15, "Gemini", "Gem", new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "USCG licensing from OUPV to 100-ton Master, RYA from Competent Crew to Yachtmaster Ocean, ASA 101 through 118, International Certificate of Competence, STCW, flag state registration, and insurance categories.", "from-ocean-700", "to-ocean-500", "FileBadge", "Regulations & Certifications", "regulations", 15, "USCG, RYA, ASA, ICC, STCW — the papers that matter" }
                });

            migrationBuilder.InsertData(
                table: "Atlas_Topics",
                columns: new[] { "Id", "CreatedDate", "Description", "IconName", "Name", "PillarId", "Slug", "SortOrder", "Tagline" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Close-hauled, reach, run, and the no-go zone", "Waypoints", "Points of Sail", 1, "points-of-sail", 1, "Close-hauled, reach, run, and the no-go zone" },
                    { 2, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "True vs apparent wind, lift, drag, and hull speed", "Waypoints", "Wind & Physics", 1, "wind-and-physics", 2, "True vs apparent wind, lift, drag, and hull speed" },
                    { 3, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "The working vocabulary of a sailing vessel", "Waypoints", "Nomenclature", 1, "nomenclature", 3, "The working vocabulary of a sailing vessel" },
                    { 4, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Monohull, catamaran, trimaran, proa", "Waypoints", "Hull Types", 2, "hull-types", 4, "Monohull, catamaran, trimaran, proa" },
                    { 5, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Full, fin, bulb, lifting, and balanced rudders", "Waypoints", "Keel & Rudder", 2, "keel-and-rudder", 5, "Full, fin, bulb, lifting, and balanced rudders" },
                    { 6, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Sloops, cutters, ketches, and the sails they fly", "Waypoints", "Rigs & Sails", 2, "rigs-and-sails", 6, "Sloops, cutters, ketches, and the sails they fly" },
                    { 7, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "The twenty knots every sailor must know", "Waypoints", "Knots", 3, "knots", 7, "The twenty knots every sailor must know" },
                    { 8, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Setting, scope, and the sleep-at-anchor contract", "Waypoints", "Anchoring", 3, "anchoring", 8, "Setting, scope, and the sleep-at-anchor contract" },
                    { 9, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Spring lines, prop walk, and the docking dance", "Waypoints", "Docking & Line Handling", 3, "docking", 9, "Spring lines, prop walk, and the docking dance" },
                    { 10, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Reading telltales and tuning for drive", "Waypoints", "Sail Trim", 3, "sail-trim", 10, "Reading telltales and tuning for drive" },
                    { 11, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Coastal piloting, dead reckoning, and fixes", "Waypoints", "Charts & Piloting", 4, "charts-and-piloting", 11, "Coastal piloting, dead reckoning, and fixes" },
                    { 12, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "IALA-A, IALA-B, lateral, cardinal, and safe water marks", "Waypoints", "Buoyage & Lights", 4, "buoyage", 12, "IALA-A, IALA-B, lateral, cardinal, and safe water marks" },
                    { 13, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "The sextant, sight reduction, and the noon sight", "Waypoints", "Celestial Navigation", 4, "celestial", 13, "The sextant, sight reduction, and the noon sight" },
                    { 14, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "GPS, AIS, radar, chartplotters, and ECDIS", "Waypoints", "Electronics", 4, "electronics", 14, "GPS, AIS, radar, chartplotters, and ECDIS" },
                    { 15, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Fronts, isobars, and the big picture", "Waypoints", "Synoptic Weather", 5, "synoptic", 15, "Fronts, isobars, and the big picture" },
                    { 16, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Hurricanes, cyclones, and how to avoid them", "Waypoints", "Tropical Systems", 5, "tropical-systems", 16, "Hurricanes, cyclones, and how to avoid them" },
                    { 17, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "GRIB files, polar diagrams, and weather windows", "Waypoints", "Weather Routing", 5, "routing", 17, "GRIB files, polar diagrams, and weather windows" },
                    { 18, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Who yields to whom and why", "Waypoints", "Give-Way & Stand-On", 6, "give-way-and-stand-on", 18, "Who yields to whom and why" },
                    { 19, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "What the lights mean at night", "Waypoints", "Lights & Shapes", 6, "lights-and-shapes", 19, "What the lights mean at night" },
                    { 20, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Recovery under sail and power", "Waypoints", "Man Overboard", 7, "man-overboard", 20, "Recovery under sail and power" },
                    { 21, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "EPIRBs, PLBs, flares, and liferafts", "Waypoints", "Emergency Gear", 7, "emergency-gear", 21, "EPIRBs, PLBs, flares, and liferafts" },
                    { 22, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Heaving-to, running off, and storm tactics", "Waypoints", "Heavy Weather Tactics", 8, "heavy-weather", 22, "Heaving-to, running off, and storm tactics" },
                    { 23, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Feeding and resting the crew across oceans", "Waypoints", "Provisioning & Watches", 8, "provisioning", 23, "Feeding and resting the crew across oceans" },
                    { 24, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Right of way, protests, and mark roundings", "Waypoints", "Racing Rules", 9, "rules-of-sailing", 24, "Right of way, protests, and mark roundings" },
                    { 25, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "America's Cup, Vendée Globe, Fastnet, Sydney-Hobart", "Waypoints", "The Great Races", 9, "great-races", 25, "America's Cup, Vendée Globe, Fastnet, Sydney-Hobart" },
                    { 26, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Diesel care, batteries, and charging", "Waypoints", "Engines & Electrical", 10, "engines-and-electrical", 26, "Diesel care, batteries, and charging" },
                    { 27, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Standing and running rigging inspection and replacement", "Waypoints", "Rigging Care", 10, "rigging-care", 27, "Standing and running rigging inspection and replacement" },
                    { 28, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Caravels, galleons, East Indiamen, and clipper ships", "Waypoints", "Age of Sail", 11, "age-of-sail", 28, "Caravels, galleons, East Indiamen, and clipper ships" },
                    { 29, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Slocum, Moitessier, Knox-Johnston, MacArthur", "Waypoints", "Modern Voyagers", 11, "modern-voyagers", 29, "Slocum, Moitessier, Knox-Johnston, MacArthur" },
                    { 30, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "The classes that shaped modern sailing", "Waypoints", "Dinghies & Keelboats", 12, "dinghies-and-keelboats", 30, "The classes that shaped modern sailing" },
                    { 31, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "The world's great sailing regions", "Waypoints", "Cruising Grounds", 13, "cruising-grounds", 31, "The world's great sailing regions" },
                    { 32, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Ocean crossings and legendary routes", "Waypoints", "Famous Passages", 13, "famous-passages", 32, "Ocean crossings and legendary routes" },
                    { 33, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "The canon of sailing books and writing", "Waypoints", "Sailing Literature", 14, "sailing-literature", 33, "The canon of sailing books and writing" },
                    { 34, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Podcasts, YouTube, and the digital cruising generation", "Waypoints", "Modern Media", 14, "modern-media", 34, "Podcasts, YouTube, and the digital cruising generation" },
                    { 35, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "USCG, RYA, ASA, ICC, and STCW", "Waypoints", "Licensing & Certifications", 15, "licensing-and-certifications", 35, "USCG, RYA, ASA, ICC, and STCW" },
                    { 36, new DateTime(2026, 4, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Registration, documentation, and marine insurance", "Waypoints", "Flag State & Insurance", 15, "flag-state-and-insurance", 36, "Registration, documentation, and marine insurance" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningResults_ScraperId",
                table: "AdaptiveLearningResults",
                column: "ScraperId");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningResults_ScraperRunId",
                table: "AdaptiveLearningResults",
                column: "ScraperRunId");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningResults_SemanticAnalysisResultId",
                table: "AdaptiveLearningResults",
                column: "SemanticAnalysisResultId");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_Active_Priority_Confidence",
                table: "AdaptiveLearningRules",
                columns: new[] { "IsActive", "Priority", "ConfidenceScore" },
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_AdaptiveLearningResultId",
                table: "AdaptiveLearningRules",
                column: "AdaptiveLearningResultId");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_ConfidenceScore",
                table: "AdaptiveLearningRules",
                column: "ConfidenceScore");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_ImpactScore",
                table: "AdaptiveLearningRules",
                column: "ImpactScore");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_IsActive",
                table: "AdaptiveLearningRules",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_Priority",
                table: "AdaptiveLearningRules",
                column: "Priority");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_RuleType",
                table: "AdaptiveLearningRules",
                column: "RuleType");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_ScraperId",
                table: "AdaptiveLearningRules",
                column: "ScraperId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAudit_Action",
                table: "AdminAudit",
                column: "Action");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAudit_Action_Timestamp",
                table: "AdminAudit",
                columns: new[] { "Action", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAudit_EntityType",
                table: "AdminAudit",
                column: "EntityType");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAudit_EntityType_EntityId",
                table: "AdminAudit",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAudit_IsSuccessful",
                table: "AdminAudit",
                column: "IsSuccessful");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAudit_Timestamp",
                table: "AdminAudit",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAudit_UserId",
                table: "AdminAudit",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminAudit_UserId_Timestamp",
                table: "AdminAudit",
                columns: new[] { "UserId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_AlertHistory_AlertId",
                table: "AlertHistory",
                column: "AlertId");

            migrationBuilder.CreateIndex(
                name: "IX_AlertHistory_AlertId_TriggeredAt",
                table: "AlertHistory",
                columns: new[] { "AlertId", "TriggeredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AlertHistory_Severity",
                table: "AlertHistory",
                column: "Severity");

            migrationBuilder.CreateIndex(
                name: "IX_AlertHistory_TriggeredAt",
                table: "AlertHistory",
                column: "TriggeredAt");

            migrationBuilder.CreateIndex(
                name: "IX_AlertSubscriptionAudits_ChangedBy",
                table: "AlertSubscriptionAudits",
                column: "ChangedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AlertSubscriptionAudits_Sub_ChangedAt",
                table: "AlertSubscriptionAudits",
                columns: new[] { "AlertSubscriptionId", "ChangedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_AlertSubscriptions_Kind_Active_Deleted",
                table: "AlertSubscriptions",
                columns: new[] { "Kind", "IsActive", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AlertSubscriptions_LastMatchedAt",
                table: "AlertSubscriptions",
                column: "LastMatchedAt",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_AlertSubscriptions_User_Active_Deleted",
                table: "AlertSubscriptions",
                columns: new[] { "UserId", "IsActive", "DeletedAt" });

            migrationBuilder.CreateIndex(
                name: "UX_AlertSubscriptions_MigratedFromPriceAlertId",
                table: "AlertSubscriptions",
                column: "MigratedFromPriceAlertId",
                unique: true,
                filter: "[MigratedFromPriceAlertId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_AlertSubscriptions_User_Kind_CriteriaHash",
                table: "AlertSubscriptions",
                columns: new[] { "UserId", "Kind", "CriteriaHash" },
                unique: true,
                filter: "[DeletedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ApiRateLimits_Endpoint",
                table: "ApiRateLimits",
                column: "Endpoint");

            migrationBuilder.CreateIndex(
                name: "IX_ApiRateLimits_IP_Endpoint_Window",
                table: "ApiRateLimits",
                columns: new[] { "IpAddress", "Endpoint", "WindowStart" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiRateLimits_IpAddress",
                table: "ApiRateLimits",
                column: "IpAddress");

            migrationBuilder.CreateIndex(
                name: "IX_ApiRateLimits_IsBlocked",
                table: "ApiRateLimits",
                column: "IsBlocked",
                filter: "[IsBlocked] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ApiRateLimits_User_Endpoint_Window",
                table: "ApiRateLimits",
                columns: new[] { "UserId", "Endpoint", "WindowStart" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiRateLimits_UserId",
                table: "ApiRateLimits",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApiRateLimits_WindowStart",
                table: "ApiRateLimits",
                column: "WindowStart");

            migrationBuilder.CreateIndex(
                name: "IX_ApiUsageLogs_Endpoint",
                table: "ApiUsageLogs",
                column: "Endpoint");

            migrationBuilder.CreateIndex(
                name: "IX_ApiUsageLogs_Endpoint_Timestamp",
                table: "ApiUsageLogs",
                columns: new[] { "Endpoint", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiUsageLogs_Timestamp",
                table: "ApiUsageLogs",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_ApiUsageLogs_UserId",
                table: "ApiUsageLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApiUsageLogs_UserId_Endpoint_Timestamp",
                table: "ApiUsageLogs",
                columns: new[] { "UserId", "Endpoint", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiUsageLogs_UserId_Timestamp",
                table: "ApiUsageLogs",
                columns: new[] { "UserId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedBoatMappings_CreatedAt",
                table: "ApprovedBoatMappings",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedBoatMappings_CreatedByUserId",
                table: "ApprovedBoatMappings",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedBoatMappings_IsActive",
                table: "ApprovedBoatMappings",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedBoatMappings_LookupKey",
                table: "ApprovedBoatMappings",
                column: "LookupKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedBoatMappings_Make_Model",
                table: "ApprovedBoatMappings",
                columns: new[] { "MakeNormalized", "ModelNormalized" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedBoatMappings_SailboatDataUrl",
                table: "ApprovedBoatMappings",
                column: "SailboatDataUrl");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedBoatMappings_SourceJobId",
                table: "ApprovedBoatMappings",
                column: "SourceJobId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovedBoatMappings_TimesUsed",
                table: "ApprovedBoatMappings",
                column: "TimesUsed");

            migrationBuilder.CreateIndex(
                name: "IX_ArchivedSemanticAnalysisResults_AnalysisType",
                table: "ArchivedSemanticAnalysisResults",
                column: "AnalysisType");

            migrationBuilder.CreateIndex(
                name: "IX_ArchivedSemanticAnalysisResults_ArchivedAt",
                table: "ArchivedSemanticAnalysisResults",
                column: "ArchivedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ArchivedSemanticAnalysisResults_ArchiveReason_ArchivedAt",
                table: "ArchivedSemanticAnalysisResults",
                columns: new[] { "ArchiveReason", "ArchivedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ArchivedSemanticAnalysisResults_BoatListingId",
                table: "ArchivedSemanticAnalysisResults",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_ArchivedSemanticAnalysisResults_OriginalCreatedAt",
                table: "ArchivedSemanticAnalysisResults",
                column: "OriginalCreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ArchivedSemanticAnalysisResults_OriginalId_AnalysisType",
                table: "ArchivedSemanticAnalysisResults",
                columns: new[] { "OriginalId", "AnalysisType" });

            migrationBuilder.CreateIndex(
                name: "IX_ArchivedSemanticAnalysisResults_PermanentDeletionDate",
                table: "ArchivedSemanticAnalysisResults",
                column: "PermanentDeletionDate",
                filter: "[PermanentDeletionDate] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ArchivedSemanticAnalysisResults_ScraperRunId",
                table: "ArchivedSemanticAnalysisResults",
                column: "ScraperRunId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_AuthoringJobs_ResultingCodexEntryId",
                table: "Atlas_AuthoringJobs",
                column: "ResultingCodexEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_AuthoringJobs_Source",
                table: "Atlas_AuthoringJobs",
                column: "Source");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_AuthoringJobs_Status",
                table: "Atlas_AuthoringJobs",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_CodexEntries_InteractiveLabId",
                table: "Atlas_CodexEntries",
                column: "InteractiveLabId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_CodexEntries_LastIndexedAt",
                table: "Atlas_CodexEntries",
                column: "LastIndexedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_CodexEntries_PillarId",
                table: "Atlas_CodexEntries",
                column: "PillarId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_CodexEntries_Slug",
                table: "Atlas_CodexEntries",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_CodexEntries_Status",
                table: "Atlas_CodexEntries",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_CodexEntries_Status_Pillar_Difficulty",
                table: "Atlas_CodexEntries",
                columns: new[] { "Status", "PillarId", "Difficulty" });

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_CodexEntries_TopicId",
                table: "Atlas_CodexEntries",
                column: "TopicId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_FamousVoyages_LinkedCodexEntryId",
                table: "Atlas_FamousVoyages",
                column: "LinkedCodexEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_FamousVoyages_Slug",
                table: "Atlas_FamousVoyages",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_FamousVoyages_Years",
                table: "Atlas_FamousVoyages",
                columns: new[] { "StartYear", "EndYear" });

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_GlossaryTerms_LinkedCodexEntryId",
                table: "Atlas_GlossaryTerms",
                column: "LinkedCodexEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_GlossaryTerms_PrimaryPillarId",
                table: "Atlas_GlossaryTerms",
                column: "PrimaryPillarId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_GlossaryTerms_Slug",
                table: "Atlas_GlossaryTerms",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_GlossaryTerms_Term",
                table: "Atlas_GlossaryTerms",
                column: "Term");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_HistoricalPorts_Era",
                table: "Atlas_HistoricalPorts",
                columns: new[] { "EraStartYear", "EraEndYear" });

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_HistoricalPorts_LinkedCodexEntryId",
                table: "Atlas_HistoricalPorts",
                column: "LinkedCodexEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_HistoricalPorts_Slug",
                table: "Atlas_HistoricalPorts",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_InteractiveLabs_Kind",
                table: "Atlas_InteractiveLabs",
                column: "Kind");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_InteractiveLabs_PillarId",
                table: "Atlas_InteractiveLabs",
                column: "PillarId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_InteractiveLabs_Slug",
                table: "Atlas_InteractiveLabs",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_Pillars_Slug",
                table: "Atlas_Pillars",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_Pillars_SortOrder",
                table: "Atlas_Pillars",
                column: "SortOrder");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_QuizQuestions_QuizId",
                table: "Atlas_QuizQuestions",
                column: "QuizId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_Quizzes_CodexEntryId",
                table: "Atlas_Quizzes",
                column: "CodexEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_Quizzes_Slug",
                table: "Atlas_Quizzes",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_Topics_PillarId",
                table: "Atlas_Topics",
                column: "PillarId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_Topics_PillarId_Slug",
                table: "Atlas_Topics",
                columns: new[] { "PillarId", "Slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserCodexEntryStates_CodexEntryId",
                table: "Atlas_UserCodexEntryStates",
                column: "CodexEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserCodexEntryStates_User_Entry",
                table: "Atlas_UserCodexEntryStates",
                columns: new[] { "UserId", "CodexEntryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserCodexEntryStates_User_MasteredAt",
                table: "Atlas_UserCodexEntryStates",
                columns: new[] { "UserId", "MasteredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserCodexEntryStates_User_State",
                table: "Atlas_UserCodexEntryStates",
                columns: new[] { "UserId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserCodexEntryStates_UserId",
                table: "Atlas_UserCodexEntryStates",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserFamousVoyageVisits_FamousVoyageId",
                table: "Atlas_UserFamousVoyageVisits",
                column: "FamousVoyageId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserFamousVoyageVisits_User_Voyage",
                table: "Atlas_UserFamousVoyageVisits",
                columns: new[] { "UserId", "FamousVoyageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserFamousVoyageVisits_UserId",
                table: "Atlas_UserFamousVoyageVisits",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserGlossaryTermStates_GlossaryTermId",
                table: "Atlas_UserGlossaryTermStates",
                column: "GlossaryTermId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserGlossaryTermStates_User_Term",
                table: "Atlas_UserGlossaryTermStates",
                columns: new[] { "UserId", "GlossaryTermId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserGlossaryTermStates_UserId",
                table: "Atlas_UserGlossaryTermStates",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserHistoricalPortVisits_HistoricalPortId",
                table: "Atlas_UserHistoricalPortVisits",
                column: "HistoricalPortId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserHistoricalPortVisits_User_Port",
                table: "Atlas_UserHistoricalPortVisits",
                columns: new[] { "UserId", "HistoricalPortId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserHistoricalPortVisits_UserId",
                table: "Atlas_UserHistoricalPortVisits",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserLabStates_InteractiveLabId",
                table: "Atlas_UserLabStates",
                column: "InteractiveLabId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserLabStates_User_Lab",
                table: "Atlas_UserLabStates",
                columns: new[] { "UserId", "InteractiveLabId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserLabStates_UserId",
                table: "Atlas_UserLabStates",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_UserProgress_UserId",
                table: "Atlas_UserProgress",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Atlas_VoyageWaypoints_Voyage_Order",
                table: "Atlas_VoyageWaypoints",
                columns: new[] { "FamousVoyageId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Action",
                table: "AuditLogs",
                column: "Action");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Entity_Timestamp",
                table: "AuditLogs",
                columns: new[] { "EntityType", "EntityId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityId",
                table: "AuditLogs",
                column: "EntityId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_EntityType",
                table: "AuditLogs",
                column: "EntityType");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Severity",
                table: "AuditLogs",
                column: "Severity");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Timestamp",
                table: "AuditLogs",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId",
                table: "AuditLogs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_BlueWaterRatings_BoatListingId",
                table: "BlueWaterRatings",
                column: "BoatListingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BlueWaterRatings_OverallScore",
                table: "BlueWaterRatings",
                column: "OverallScore");

            migrationBuilder.CreateIndex(
                name: "IX_BlueWaterRatings_OverallScore_RatingDate",
                table: "BlueWaterRatings",
                columns: new[] { "OverallScore", "RatingDate" });

            migrationBuilder.CreateIndex(
                name: "IX_BlueWaterRatings_RatedBy",
                table: "BlueWaterRatings",
                column: "RatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BlueWaterRatings_RatingDate",
                table: "BlueWaterRatings",
                column: "RatingDate");

            migrationBuilder.CreateIndex(
                name: "IX_BoatDocuments_BoatId",
                table: "BoatDocuments",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatDocuments_Category",
                table: "BoatDocuments",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_BoatDocuments_DocumentDate",
                table: "BoatDocuments",
                column: "DocumentDate");

            migrationBuilder.CreateIndex(
                name: "IX_BoatDocuments_UploadedAt",
                table: "BoatDocuments",
                column: "UploadedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BoatDocuments_UserId",
                table: "BoatDocuments",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentJobs_BoatId",
                table: "BoatEnrichmentJobs",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentJobs_BoatListingId",
                table: "BoatEnrichmentJobs",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentJobs_CorrelationId",
                table: "BoatEnrichmentJobs",
                column: "CorrelationId",
                unique: true,
                filter: "[CorrelationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentJobs_Make_Model",
                table: "BoatEnrichmentJobs",
                columns: new[] { "Make", "Model" });

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentJobs_ParentJobId",
                table: "BoatEnrichmentJobs",
                column: "ParentJobId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentJobs_Scope_Status",
                table: "BoatEnrichmentJobs",
                columns: new[] { "Scope", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentJobs_SelectedMatchId",
                table: "BoatEnrichmentJobs",
                column: "SelectedMatchId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentJobs_Status_Priority_Created",
                table: "BoatEnrichmentJobs",
                columns: new[] { "Status", "Priority", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BoatHistoryEntries_BoatId",
                table: "BoatHistoryEntries",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatHistoryEntries_BoatId_EventDate",
                table: "BoatHistoryEntries",
                columns: new[] { "BoatId", "EventDate" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_BoatHistoryEntries_EventDate",
                table: "BoatHistoryEntries",
                column: "EventDate");

            migrationBuilder.CreateIndex(
                name: "IX_BoatHistoryEntries_EventType",
                table: "BoatHistoryEntries",
                column: "EventType");

            migrationBuilder.CreateIndex(
                name: "IX_BoatHistoryEntries_IsVerified",
                table: "BoatHistoryEntries",
                column: "IsVerified");

            migrationBuilder.CreateIndex(
                name: "IX_BoatImages_BoatId",
                table: "BoatImages",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatImages_BoatId_DisplayOrder",
                table: "BoatImages",
                columns: new[] { "BoatId", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_BoatImages_BoatId_PrimaryUnique",
                table: "BoatImages",
                columns: new[] { "BoatId", "IsPrimary" },
                unique: true,
                filter: "[IsPrimary] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_BoatImages_ContentHash",
                table: "BoatImages",
                column: "ContentHash");

            migrationBuilder.CreateIndex(
                name: "IX_BoatImages_CreatedDate",
                table: "BoatImages",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_BoatImages_ImageType",
                table: "BoatImages",
                column: "ImageType");

            migrationBuilder.CreateIndex(
                name: "IX_BoatImages_IsActive",
                table: "BoatImages",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_BoatImages_IsAnalyzed",
                table: "BoatImages",
                column: "IsAnalyzed",
                filter: "[IsAnalyzed] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BoatImages_IsStored",
                table: "BoatImages",
                column: "IsStored",
                filter: "[IsStored] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_Active_Enrichment",
                table: "BoatListings",
                columns: new[] { "IsActive", "IsEnriched" },
                filter: "[IsActive] = 1 AND [IsDeleted] = 0 AND [IsEnriched] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_Active_LastIndexedAt",
                table: "BoatListings",
                columns: new[] { "IsActive", "IsDeleted", "LastIndexedAt" },
                filter: "[IsActive] = 1 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_Active_NotDeleted_Price",
                table: "BoatListings",
                columns: new[] { "IsActive", "IsDeleted", "Price" },
                filter: "[IsActive] = 1 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_AnalysisStatus_BatchId",
                table: "BoatListings",
                columns: new[] { "AnalysisStatus", "AnalysisBatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_ApprovedByUserId",
                table: "BoatListings",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_BoatId",
                table: "BoatListings",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_BrokerId",
                table: "BoatListings",
                column: "BrokerId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_City_State",
                table: "BoatListings",
                columns: new[] { "City", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_EnrichmentRequestId",
                table: "BoatListings",
                column: "EnrichmentRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_ExternalListingId",
                table: "BoatListings",
                column: "ExternalListingId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_ExtractionPipelineCaptureId",
                table: "BoatListings",
                column: "ExtractionPipelineCaptureId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_FirstSeenDate",
                table: "BoatListings",
                column: "FirstSeenDate");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_GeographicRegionId",
                table: "BoatListings",
                column: "GeographicRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_IsActive",
                table: "BoatListings",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_IsDeleted",
                table: "BoatListings",
                column: "IsDeleted",
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_IsEnriched",
                table: "BoatListings",
                column: "IsEnriched");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_IsUserSubmitted",
                table: "BoatListings",
                column: "IsUserSubmitted");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_LastSeenDate",
                table: "BoatListings",
                column: "LastSeenDate");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_LengthOverall",
                table: "BoatListings",
                column: "LengthOverall");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_Make_Model",
                table: "BoatListings",
                columns: new[] { "Make", "Model" });

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_MarinaId",
                table: "BoatListings",
                column: "MarinaId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_NextWatchScrapeAt",
                table: "BoatListings",
                column: "NextWatchScrapeAt",
                filter: "[NextWatchScrapeAt] IS NOT NULL AND [IsActive] = 1 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_NormalizedHIN",
                table: "BoatListings",
                column: "NormalizedHIN",
                filter: "[NormalizedHIN] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_NormalizedSourceUrl",
                table: "BoatListings",
                column: "NormalizedSourceUrl",
                unique: true,
                filter: "[NormalizedSourceUrl] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_Price",
                table: "BoatListings",
                column: "Price");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_Source",
                table: "BoatListings",
                column: "Source");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_Source_ExternalListingId",
                table: "BoatListings",
                columns: new[] { "Source", "ExternalListingId" },
                unique: true,
                filter: "[ExternalListingId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_SourceUrl",
                table: "BoatListings",
                column: "SourceUrl");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_SubmissionStatus",
                table: "BoatListings",
                column: "SubmissionStatus");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_SubmittedByUserId",
                table: "BoatListings",
                column: "SubmittedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_UserSubmission_Status",
                table: "BoatListings",
                columns: new[] { "IsUserSubmitted", "SubmissionStatus" },
                filter: "[IsUserSubmitted] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_Year",
                table: "BoatListings",
                column: "Year");

            migrationBuilder.CreateIndex(
                name: "IX_BoatListings_Year_Make_Model",
                table: "BoatListings",
                columns: new[] { "Year", "Make", "Model" });

            migrationBuilder.CreateIndex(
                name: "IX_Boats_ApprovedByUserId",
                table: "Boats",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_CreatedDate",
                table: "Boats",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_DataQualityScore",
                table: "Boats",
                column: "DataQualityScore");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_IsActive",
                table: "Boats",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_IsUserSubmitted",
                table: "Boats",
                column: "IsUserSubmitted");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_LastEnrichedDate",
                table: "Boats",
                column: "LastEnrichedDate");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_LengthOverall",
                table: "Boats",
                column: "LengthOverall");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_Make",
                table: "Boats",
                column: "Make");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_Make_Model",
                table: "Boats",
                columns: new[] { "Make", "Model" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Boats_Model",
                table: "Boats",
                column: "Model");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_SourceMatchId",
                table: "Boats",
                column: "SourceMatchId");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_SubmissionStatus",
                table: "Boats",
                column: "SubmissionStatus");

            migrationBuilder.CreateIndex(
                name: "IX_Boats_SubmittedByUserId",
                table: "Boats",
                column: "SubmittedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatSimilarityScores_Active_Score",
                table: "BoatSimilarityScores",
                columns: new[] { "IsActive", "CombinedSimilarity" });

            migrationBuilder.CreateIndex(
                name: "IX_BoatSimilarityScores_BoatId1",
                table: "BoatSimilarityScores",
                column: "BoatListingId1");

            migrationBuilder.CreateIndex(
                name: "IX_BoatSimilarityScores_BoatId2",
                table: "BoatSimilarityScores",
                column: "BoatListingId2");

            migrationBuilder.CreateIndex(
                name: "IX_BoatSimilarityScores_BoatPair",
                table: "BoatSimilarityScores",
                columns: new[] { "BoatListingId1", "BoatListingId2" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BoatSimilarityScores_CombinedScore",
                table: "BoatSimilarityScores",
                column: "CombinedSimilarity");

            migrationBuilder.CreateIndex(
                name: "IX_BoatSimilarityScores_CoViewCount",
                table: "BoatSimilarityScores",
                column: "CoViewCount");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerInquiries_BoatListingId",
                table: "BrokerInquiries",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerInquiries_BoatListingId_SentDate",
                table: "BrokerInquiries",
                columns: new[] { "BoatListingId", "SentDate" });

            migrationBuilder.CreateIndex(
                name: "IX_BrokerInquiries_IsForwarded",
                table: "BrokerInquiries",
                column: "IsForwarded",
                filter: "[IsForwarded] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerInquiries_SentDate",
                table: "BrokerInquiries",
                column: "SentDate");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerInquiries_UserId",
                table: "BrokerInquiries",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerReviews_Broker_Approved_Date",
                table: "BrokerReviews",
                columns: new[] { "BrokerId", "IsApproved", "ReviewDate" },
                filter: "[IsApproved] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerReviews_BrokerId",
                table: "BrokerReviews",
                column: "BrokerId");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerReviews_IsApproved",
                table: "BrokerReviews",
                column: "IsApproved",
                filter: "[IsApproved] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerReviews_IsVerified",
                table: "BrokerReviews",
                column: "IsVerified");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerReviews_Rating",
                table: "BrokerReviews",
                column: "Rating");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerReviews_ReviewDate",
                table: "BrokerReviews",
                column: "ReviewDate");

            migrationBuilder.CreateIndex(
                name: "IX_BrokerReviews_UserId",
                table: "BrokerReviews",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Brokers_City_State",
                table: "Brokers",
                columns: new[] { "City", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_Brokers_Company",
                table: "Brokers",
                column: "Company");

            migrationBuilder.CreateIndex(
                name: "IX_Brokers_Email",
                table: "Brokers",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Brokers_IsActive",
                table: "Brokers",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Brokers_Location",
                table: "Brokers",
                columns: new[] { "Latitude", "Longitude" });

            migrationBuilder.CreateIndex(
                name: "IX_Brokers_Name",
                table: "Brokers",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Brokers_Phone",
                table: "Brokers",
                column: "Phone");

            migrationBuilder.CreateIndex(
                name: "IX_Brokers_Rating",
                table: "Brokers",
                column: "Rating");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogDomainEvents_Drain",
                table: "CatalogDomainEvents",
                columns: new[] { "Status", "OccurredAt" },
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogDomainEvents_Listing_Timeline",
                table: "CatalogDomainEvents",
                columns: new[] { "BoatListingId", "EventType", "OccurredAt" },
                descending: new[] { false, false, true },
                filter: "[BoatListingId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CleaningRules_ExtractionTemplateId_Priority",
                table: "CleaningRules",
                columns: new[] { "ExtractionTemplateId", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_CleaningRules_IsActive",
                table: "CleaningRules",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ContentTypes_Name",
                table: "ContentTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DailyMetrics_CreatedDate",
                table: "DailyMetrics",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_DailyMetrics_Date",
                table: "DailyMetrics",
                column: "Date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityAssessments_Listing_AssessedAt",
                table: "DataQualityAssessments",
                columns: new[] { "ListingId", "AssessedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityIssues_CreatedDate",
                table: "DataQualityIssues",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityIssues_IssueType",
                table: "DataQualityIssues",
                column: "IssueType");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityIssues_Listing_Status",
                table: "DataQualityIssues",
                columns: new[] { "ListingId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityIssues_ListingId",
                table: "DataQualityIssues",
                column: "ListingId");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityIssues_ResolvedDate",
                table: "DataQualityIssues",
                column: "ResolvedDate");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityIssues_Status",
                table: "DataQualityIssues",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityIssues_Status_Created",
                table: "DataQualityIssues",
                columns: new[] { "Status", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityMetrics_Entity",
                table: "DataQualityMetrics",
                columns: new[] { "EntityType", "EntityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityMetrics_LastEvaluated",
                table: "DataQualityMetrics",
                column: "LastEvaluated");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityMetrics_NextEvaluationDue",
                table: "DataQualityMetrics",
                column: "NextEvaluationDue");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityMetrics_QualityScore",
                table: "DataQualityMetrics",
                column: "QualityScore");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityMetrics_Type_Score_Date",
                table: "DataQualityMetrics",
                columns: new[] { "EntityType", "QualityScore", "LastEvaluated" });

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityReports_ListingId",
                table: "DataQualityReports",
                column: "ListingId");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityReports_ListingId_ValidationDate",
                table: "DataQualityReports",
                columns: new[] { "ListingId", "ValidationDate" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityReports_PassesValidation",
                table: "DataQualityReports",
                column: "PassesValidation");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityReports_QualityScore",
                table: "DataQualityReports",
                column: "QualityScore");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityReports_Source",
                table: "DataQualityReports",
                column: "Source");

            migrationBuilder.CreateIndex(
                name: "IX_DataQualityReports_ValidationDate",
                table: "DataQualityReports",
                column: "ValidationDate");

            migrationBuilder.CreateIndex(
                name: "IX_DigestBatches_Flush_Scan",
                table: "DigestBatches",
                columns: new[] { "Status", "FlushAt" },
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_DigestBatches_Open_Lookup",
                table: "DigestBatches",
                columns: new[] { "UserId", "Channel", "Frequency", "Status" },
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_DockerEngines_IsDefault_Unique",
                table: "DockerEngines",
                column: "IsDefault",
                unique: true,
                filter: "[IsDefault] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_DockerEngines_Name_Unique",
                table: "DockerEngines",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DomainStrategyCaches_LastProxyId",
                table: "DomainStrategyCaches",
                column: "LastProxyId");

            migrationBuilder.CreateIndex(
                name: "IX_DomainStrategyCaches_UpdatedAt",
                table: "DomainStrategyCaches",
                column: "UpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DomReplayCaptures_CapturedAt",
                table: "DomReplayCaptures",
                column: "CapturedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DomReplayCaptures_ExtractionCaptureId",
                table: "DomReplayCaptures",
                column: "ExtractionCaptureId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EnumMappingGroups_Name",
                table: "EnumMappingGroups",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EnumMappings_GroupId_RawValue",
                table: "EnumMappings",
                columns: new[] { "GroupId", "RawValue" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentAssignments_Experiment_User",
                table: "ExperimentAssignments",
                columns: new[] { "ExperimentConfigurationId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentAssignments_UserId",
                table: "ExperimentAssignments",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentAssignments_Variant_Active",
                table: "ExperimentAssignments",
                columns: new[] { "ExperimentVariantId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentConfigurations_Active",
                table: "ExperimentConfigurations",
                columns: new[] { "Status", "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentConfigurations_ExperimentId",
                table: "ExperimentConfigurations",
                column: "ExperimentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentConfigurations_Status",
                table: "ExperimentConfigurations",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentResults_AssignmentId",
                table: "ExperimentResults",
                column: "ExperimentAssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentResults_Variant_EventType",
                table: "ExperimentResults",
                columns: new[] { "ExperimentVariantId", "EventType" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentResults_Variant_Time",
                table: "ExperimentResults",
                columns: new[] { "ExperimentVariantId", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentResults_VariantId",
                table: "ExperimentResults",
                column: "ExperimentVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentVariants_Control",
                table: "ExperimentVariants",
                columns: new[] { "ExperimentConfigurationId", "IsControl" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentVariants_Experiment_VariantId",
                table: "ExperimentVariants",
                columns: new[] { "ExperimentConfigurationId", "VariantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExtractedElements_CaptureId_FieldName",
                table: "ExtractedElements",
                columns: new[] { "DomReplayCaptureId", "FieldName" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractedElements_DomReplayCaptureId",
                table: "ExtractedElements",
                column: "DomReplayCaptureId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractedElements_FieldName",
                table: "ExtractedElements",
                column: "FieldName");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractedElements_IsFlagged",
                table: "ExtractedElements",
                column: "IsFlagged");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_AdaptiveLearningResultId",
                table: "ExtractionFeedbacks",
                column: "AdaptiveLearningResultId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_CreatedAt",
                table: "ExtractionFeedbacks",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_Domain",
                table: "ExtractionFeedbacks",
                column: "Domain");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_Domain_Category",
                table: "ExtractionFeedbacks",
                columns: new[] { "Domain", "RejectionCategory" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_ExtractionCaptureId",
                table: "ExtractionFeedbacks",
                column: "ExtractionCaptureId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_ExtractionReviewId",
                table: "ExtractionFeedbacks",
                column: "ExtractionReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_LearningProcessed",
                table: "ExtractionFeedbacks",
                column: "LearningProcessed");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_PatternHash",
                table: "ExtractionFeedbacks",
                column: "PatternHash");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_RejectionCategory",
                table: "ExtractionFeedbacks",
                column: "RejectionCategory");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_ScraperConfigurationId",
                table: "ExtractionFeedbacks",
                column: "ScraperConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionFeedbacks_Unprocessed",
                table: "ExtractionFeedbacks",
                columns: new[] { "LearningProcessed", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineCaptures_AppliedLearningRulesCount",
                table: "ExtractionPipelineCaptures",
                column: "AppliedLearningRulesCount");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineCaptures_CapturedAt",
                table: "ExtractionPipelineCaptures",
                column: "CapturedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineCaptures_Domain",
                table: "ExtractionPipelineCaptures",
                column: "Domain");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineCaptures_ExtractionSuccess",
                table: "ExtractionPipelineCaptures",
                column: "ExtractionSuccess");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineCaptures_FrontierCategory",
                table: "ExtractionPipelineCaptures",
                column: "FrontierCategory");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineCaptures_ReviewStatus",
                table: "ExtractionPipelineCaptures",
                column: "ReviewStatus");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineCaptures_RunId_Success",
                table: "ExtractionPipelineCaptures",
                columns: new[] { "ScraperRunId", "ExtractionSuccess" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineCaptures_ScraperConfigurationId",
                table: "ExtractionPipelineCaptures",
                column: "ScraperConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineCaptures_ScraperRunId",
                table: "ExtractionPipelineCaptures",
                column: "ScraperRunId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineSteps_CaptureId",
                table: "ExtractionPipelineSteps",
                column: "CaptureId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineSteps_CaptureId_StepNumber",
                table: "ExtractionPipelineSteps",
                columns: new[] { "CaptureId", "StepNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineSteps_StageName",
                table: "ExtractionPipelineSteps",
                column: "StageName");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionPipelineSteps_Success",
                table: "ExtractionPipelineSteps",
                column: "Success");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionReviews_BoatListingId",
                table: "ExtractionReviews",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionReviews_CreatedAt",
                table: "ExtractionReviews",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionReviews_ExtractionCaptureId",
                table: "ExtractionReviews",
                column: "ExtractionCaptureId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionReviews_FeedbackProcessed",
                table: "ExtractionReviews",
                column: "FeedbackProcessed");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionReviews_QualityLevel",
                table: "ExtractionReviews",
                column: "QualityLevel");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionReviews_RejectionCategory",
                table: "ExtractionReviews",
                column: "RejectionCategory");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionReviews_ReviewedByUserId",
                table: "ExtractionReviews",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionReviews_Status",
                table: "ExtractionReviews",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionReviews_Status_CreatedAt",
                table: "ExtractionReviews",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionRules_Domain",
                table: "ExtractionRules",
                column: "Domain");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionRules_Domain_Active",
                table: "ExtractionRules",
                columns: new[] { "Domain", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionRules_Domain_FieldName",
                table: "ExtractionRules",
                columns: new[] { "Domain", "FieldName" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionRules_Domain_Type_Active",
                table: "ExtractionRules",
                columns: new[] { "Domain", "RuleType", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionRules_IsActive",
                table: "ExtractionRules",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionRules_RuleType",
                table: "ExtractionRules",
                column: "RuleType");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionTemplates_ContentTypeId_IsActive",
                table: "ExtractionTemplates",
                columns: new[] { "ContentTypeId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionTemplates_Key",
                table: "ExtractionTemplates",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionTemplates_PromptTemplateId",
                table: "ExtractionTemplates",
                column: "PromptTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_ExtractionTemplates_TruncationPolicyId",
                table: "ExtractionTemplates",
                column: "TruncationPolicyId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldSchemas_EnumMappingGroupId",
                table: "FieldSchemas",
                column: "EnumMappingGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldSchemas_ExtractionTemplateId_FieldName",
                table: "FieldSchemas",
                columns: new[] { "ExtractionTemplateId", "FieldName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancingInquiries_BoatListingId",
                table: "FinancingInquiries",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancingInquiries_RequestDate",
                table: "FinancingInquiries",
                column: "RequestDate");

            migrationBuilder.CreateIndex(
                name: "IX_FinancingInquiries_UserId",
                table: "FinancingInquiries",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancingInquiries_WantsPartnerContact",
                table: "FinancingInquiries",
                column: "WantsPartnerContact",
                filter: "[WantsPartnerContact] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_FixturePipelineRuns_CompletedAt",
                table: "FixturePipelineRuns",
                column: "CompletedAt",
                filter: "[CompletedAt] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FixturePipelineRuns_PythonRunId",
                table: "FixturePipelineRuns",
                column: "PythonRunId");

            migrationBuilder.CreateIndex(
                name: "IX_FixturePipelineRuns_StartedAt",
                table: "FixturePipelineRuns",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FixturePipelineRuns_Status",
                table: "FixturePipelineRuns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_FixturePipelineRuns_Status_CompletedAt",
                table: "FixturePipelineRuns",
                columns: new[] { "Status", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_FixturePipelineRuns_Status_StartedAt",
                table: "FixturePipelineRuns",
                columns: new[] { "Status", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_GeographicMarketIntelligence_AnalysisDate",
                table: "GeographicMarketIntelligence",
                column: "AnalysisDate");

            migrationBuilder.CreateIndex(
                name: "IX_GeographicMarketIntelligence_Location",
                table: "GeographicMarketIntelligence",
                columns: new[] { "City", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_GeographicMarketIntelligence_Marina",
                table: "GeographicMarketIntelligence",
                column: "MarinaId");

            migrationBuilder.CreateIndex(
                name: "IX_GeographicMarketIntelligence_Region",
                table: "GeographicMarketIntelligence",
                column: "GeographicRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_GeographicMarketIntelligence_UserId",
                table: "GeographicMarketIntelligence",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_GeographicRegions_Center",
                table: "GeographicRegions",
                columns: new[] { "CenterLatitude", "CenterLongitude" });

            migrationBuilder.CreateIndex(
                name: "IX_GeographicRegions_IsActive",
                table: "GeographicRegions",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_GeographicRegions_Name",
                table: "GeographicRegions",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_GeographicRegions_ParentRegionId",
                table: "GeographicRegions",
                column: "ParentRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_GeographicRegions_RegionType",
                table: "GeographicRegions",
                column: "RegionType");

            migrationBuilder.CreateIndex(
                name: "IX_GeographicRegions_State_Country",
                table: "GeographicRegions",
                columns: new[] { "State", "Country" });

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceRecords_BoatId",
                table: "InsuranceRecords",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceRecords_IsActive",
                table: "InsuranceRecords",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceRecords_PolicyEndDate",
                table: "InsuranceRecords",
                column: "PolicyEndDate");

            migrationBuilder.CreateIndex(
                name: "IX_InsuranceRecords_PolicyNumber",
                table: "InsuranceRecords",
                column: "PolicyNumber");

            migrationBuilder.CreateIndex(
                name: "IX_LearningMetrics_CreatedAt",
                table: "LearningMetrics",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LearningMetrics_Domain",
                table: "LearningMetrics",
                column: "Domain");

            migrationBuilder.CreateIndex(
                name: "IX_LearningMetrics_Domain_Category",
                table: "LearningMetrics",
                columns: new[] { "Domain", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_LearningMetrics_Domain_CreatedAt",
                table: "LearningMetrics",
                columns: new[] { "Domain", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LienRecords_IsReleased",
                table: "LienRecords",
                column: "IsReleased");

            migrationBuilder.CreateIndex(
                name: "IX_LienRecords_LienDate",
                table: "LienRecords",
                column: "LienDate");

            migrationBuilder.CreateIndex(
                name: "IX_LienRecords_LienHolder",
                table: "LienRecords",
                column: "LienHolder");

            migrationBuilder.CreateIndex(
                name: "IX_LienRecords_OwnershipHistoryId",
                table: "LienRecords",
                column: "OwnershipHistoryId");

            migrationBuilder.CreateIndex(
                name: "IX_LienRecords_ReleaseDate",
                table: "LienRecords",
                column: "ReleaseDate");

            migrationBuilder.CreateIndex(
                name: "IX_ListingImages_BoatListingId",
                table: "ListingImages",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_ListingImages_BoatListingId_DisplayOrder",
                table: "ListingImages",
                columns: new[] { "BoatListingId", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ListingImages_BoatListingId_PrimaryUnique",
                table: "ListingImages",
                columns: new[] { "BoatListingId", "IsPrimary" },
                unique: true,
                filter: "[IsPrimary] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ListingImages_ContentHash",
                table: "ListingImages",
                column: "ContentHash");

            migrationBuilder.CreateIndex(
                name: "IX_ListingImages_CreatedDate",
                table: "ListingImages",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_ListingImages_ImageType",
                table: "ListingImages",
                column: "ImageType");

            migrationBuilder.CreateIndex(
                name: "IX_ListingImages_IsActive",
                table: "ListingImages",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ListingImages_IsStored",
                table: "ListingImages",
                column: "IsStored",
                filter: "[IsStored] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_ListingMetrics_BoatListingId",
                table: "ListingMetrics",
                column: "BoatListingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ListingMetrics_ConversionScore",
                table: "ListingMetrics",
                column: "ConversionScore");

            migrationBuilder.CreateIndex(
                name: "IX_ListingMetrics_EngagementScore",
                table: "ListingMetrics",
                column: "EngagementScore");

            migrationBuilder.CreateIndex(
                name: "IX_ListingMetrics_FavoriteCount",
                table: "ListingMetrics",
                column: "FavoriteCount");

            migrationBuilder.CreateIndex(
                name: "IX_ListingMetrics_LastViewedAt",
                table: "ListingMetrics",
                column: "LastViewedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ListingMetrics_ViewCount",
                table: "ListingMetrics",
                column: "ViewCount");

            migrationBuilder.CreateIndex(
                name: "IX_ListingMetrics_Views_Favorites",
                table: "ListingMetrics",
                columns: new[] { "ViewCount", "FavoriteCount" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmConfigurations_DefaultProviderId",
                table: "LlmConfigurations",
                column: "DefaultProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmConfigurations_EmbeddingProviderId",
                table: "LlmConfigurations",
                column: "EmbeddingProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmConfigurations_TextProviderId",
                table: "LlmConfigurations",
                column: "TextProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmConfigurations_VisionProviderId",
                table: "LlmConfigurations",
                column: "VisionProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmGeneratedTemplates_ConfidenceScore",
                table: "LlmGeneratedTemplates",
                column: "ConfidenceScore");

            migrationBuilder.CreateIndex(
                name: "IX_LlmGeneratedTemplates_Domain",
                table: "LlmGeneratedTemplates",
                column: "Domain");

            migrationBuilder.CreateIndex(
                name: "IX_LlmGeneratedTemplates_Domain_Status",
                table: "LlmGeneratedTemplates",
                columns: new[] { "Domain", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmGeneratedTemplates_GeneratedAt",
                table: "LlmGeneratedTemplates",
                column: "GeneratedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LlmGeneratedTemplates_IsActive",
                table: "LlmGeneratedTemplates",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_LlmGeneratedTemplates_PromotedToScraperTemplateId",
                table: "LlmGeneratedTemplates",
                column: "PromotedToScraperTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmGeneratedTemplates_RequiresHumanReview",
                table: "LlmGeneratedTemplates",
                column: "RequiresHumanReview");

            migrationBuilder.CreateIndex(
                name: "IX_LlmGeneratedTemplates_Status",
                table: "LlmGeneratedTemplates",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_LlmGeneratedTemplates_TargetUrl",
                table: "LlmGeneratedTemplates",
                column: "TargetUrl");

            migrationBuilder.CreateIndex(
                name: "IX_LlmModelFiles_CatalogSlug_Unique",
                table: "LlmModelFiles",
                column: "CatalogSlug",
                unique: true,
                filter: "[CatalogSlug] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LlmModelFiles_FileName_Unique",
                table: "LlmModelFiles",
                column: "FileName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LlmModelFiles_Status",
                table: "LlmModelFiles",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviderModels_Capabilities",
                table: "LlmProviderModels",
                column: "Capabilities");

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviderModels_IsDefaultEmbedding",
                table: "LlmProviderModels",
                column: "IsDefaultEmbedding");

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviderModels_IsDefaultText",
                table: "LlmProviderModels",
                column: "IsDefaultText");

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviderModels_IsDefaultVision",
                table: "LlmProviderModels",
                column: "IsDefaultVision");

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviderModels_IsEnabled",
                table: "LlmProviderModels",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviderModels_ProviderId_ModelId_Unique",
                table: "LlmProviderModels",
                columns: new[] { "ProviderId", "ModelId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviders_IsDefault",
                table: "LlmProviders",
                column: "IsDefault");

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviders_IsEnabled",
                table: "LlmProviders",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviders_IsEnabled_Priority",
                table: "LlmProviders",
                columns: new[] { "IsEnabled", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviders_Name_Unique",
                table: "LlmProviders",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LlmProviders_ProviderType",
                table: "LlmProviders",
                column: "ProviderType");

            migrationBuilder.CreateIndex(
                name: "IX_LlmRequestLogs_Model_RequestTimestamp",
                table: "LlmRequestLogs",
                columns: new[] { "Model", "RequestTimestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmRequestLogs_OperationType_RequestTimestamp",
                table: "LlmRequestLogs",
                columns: new[] { "OperationType", "RequestTimestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmRequestLogs_PromptHash",
                table: "LlmRequestLogs",
                column: "PromptHash");

            migrationBuilder.CreateIndex(
                name: "IX_LlmRequestLogs_RequestId_Unique",
                table: "LlmRequestLogs",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LlmRequestLogs_RequestTimestamp",
                table: "LlmRequestLogs",
                column: "RequestTimestamp");

            migrationBuilder.CreateIndex(
                name: "IX_LlmRequestLogs_ServerId_RequestTimestamp",
                table: "LlmRequestLogs",
                columns: new[] { "ServerId", "RequestTimestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmRequestLogs_Success_RequestTimestamp",
                table: "LlmRequestLogs",
                columns: new[] { "Success", "RequestTimestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmServerHealthLogs_HealthStatus_Timestamp",
                table: "LlmServerHealthLogs",
                columns: new[] { "HealthStatus", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmServerHealthLogs_ServerId_Timestamp",
                table: "LlmServerHealthLogs",
                columns: new[] { "ServerId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmServerHealthLogs_Timestamp",
                table: "LlmServerHealthLogs",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_LlmServerModelConfigs_ListMode",
                table: "LlmServerModelConfigs",
                column: "ListMode");

            migrationBuilder.CreateIndex(
                name: "IX_LlmServerModelConfigs_ModelName",
                table: "LlmServerModelConfigs",
                column: "ModelName");

            migrationBuilder.CreateIndex(
                name: "IX_LlmServerModelConfigs_ModelType",
                table: "LlmServerModelConfigs",
                column: "ModelType");

            migrationBuilder.CreateIndex(
                name: "IX_LlmServerModelConfigs_Server_Model_Unique",
                table: "LlmServerModelConfigs",
                columns: new[] { "ServerId", "ModelName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LlmServerModelConfigs_Server_Type_Enabled",
                table: "LlmServerModelConfigs",
                columns: new[] { "ServerId", "ModelType", "IsEnabled" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmServerModelConfigs_ServerId",
                table: "LlmServerModelConfigs",
                column: "ServerId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmServers_HealthStatus",
                table: "LlmServers",
                column: "HealthStatus");

            migrationBuilder.CreateIndex(
                name: "IX_LlmServers_IsEnabled",
                table: "LlmServers",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_LlmServers_IsEnabled_HealthStatus",
                table: "LlmServers",
                columns: new[] { "IsEnabled", "HealthStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmServers_Name_Unique",
                table: "LlmServers",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LlmServers_Priority",
                table: "LlmServers",
                column: "Priority");

            migrationBuilder.CreateIndex(
                name: "IX_LlmServers_ProviderId",
                table: "LlmServers",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateMetrics_CreatedAt",
                table: "LlmTemplateMetrics",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateMetrics_Domain",
                table: "LlmTemplateMetrics",
                column: "Domain");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateMetrics_Domain_MetricDate",
                table: "LlmTemplateMetrics",
                columns: new[] { "Domain", "MetricDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateMetrics_LlmTemplateId",
                table: "LlmTemplateMetrics",
                column: "LlmTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateMetrics_MetricDate",
                table: "LlmTemplateMetrics",
                column: "MetricDate");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateMetrics_TemplateId_MetricDate",
                table: "LlmTemplateMetrics",
                columns: new[] { "LlmTemplateId", "MetricDate" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateRefinements_LlmTemplateId",
                table: "LlmTemplateRefinements",
                column: "LlmTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateRefinements_RefinedAt",
                table: "LlmTemplateRefinements",
                column: "RefinedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateRefinements_RefinementIteration",
                table: "LlmTemplateRefinements",
                column: "RefinementIteration");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateRefinements_RefinementMethod",
                table: "LlmTemplateRefinements",
                column: "RefinementMethod");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateRefinements_TemplateId_Iteration",
                table: "LlmTemplateRefinements",
                columns: new[] { "LlmTemplateId", "RefinementIteration" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateValidationResults_DataQualityScore",
                table: "LlmTemplateValidationResults",
                column: "DataQualityScore");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateValidationResults_LlmTemplateId",
                table: "LlmTemplateValidationResults",
                column: "LlmTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateValidationResults_TemplateId_ValidatedAt",
                table: "LlmTemplateValidationResults",
                columns: new[] { "LlmTemplateId", "ValidatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateValidationResults_ValidatedAt",
                table: "LlmTemplateValidationResults",
                column: "ValidatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateValidationResults_ValidationType",
                table: "LlmTemplateValidationResults",
                column: "ValidationType");

            migrationBuilder.CreateIndex(
                name: "IX_LlmTemplateValidationResults_WasSuccessful",
                table: "LlmTemplateValidationResults",
                column: "WasSuccessful");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_CreatedAt",
                table: "LlmUsageRecords",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_ModelId",
                table: "LlmUsageRecords",
                column: "ModelId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_ModelId_CreatedAt",
                table: "LlmUsageRecords",
                columns: new[] { "ModelId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_OperationType",
                table: "LlmUsageRecords",
                column: "OperationType");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_ProviderId",
                table: "LlmUsageRecords",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_ProviderId_CreatedAt",
                table: "LlmUsageRecords",
                columns: new[] { "ProviderId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_RequestId",
                table: "LlmUsageRecords",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_Success",
                table: "LlmUsageRecords",
                column: "Success");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_UserId",
                table: "LlmUsageRecords",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmUsageRecords_UserId_CreatedAt",
                table: "LlmUsageRecords",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginLocations_IpAddress",
                table: "LoginLocations",
                column: "IpAddress");

            migrationBuilder.CreateIndex(
                name: "IX_LoginLocations_IsFlaggedAsAnomaly",
                table: "LoginLocations",
                column: "IsFlaggedAsAnomaly",
                filter: "[IsFlaggedAsAnomaly] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_LoginLocations_UserId_CountryCode",
                table: "LoginLocations",
                columns: new[] { "UserId", "CountryCode" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginLocations_UserId_Geo_LoginTime",
                table: "LoginLocations",
                columns: new[] { "UserId", "Latitude", "Longitude", "LoginTime" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginLocations_UserId_IsVpnOrProxy",
                table: "LoginLocations",
                columns: new[] { "UserId", "IsVpnOrProxy" },
                filter: "[IsVpnOrProxy] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_LoginLocations_UserId_LoginTime",
                table: "LoginLocations",
                columns: new[] { "UserId", "LoginTime" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_LoginLocations_UserId_Success_LoginTime",
                table: "LoginLocations",
                columns: new[] { "UserId", "IsSuccessful", "LoginTime" });

            migrationBuilder.CreateIndex(
                name: "IX_LogIntegrityHashes_AuditLogId",
                table: "LogIntegrityHashes",
                column: "AuditLogId",
                filter: "[AuditLogId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LogIntegrityHashes_CreatedAt",
                table: "LogIntegrityHashes",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LogIntegrityHashes_IsVerified",
                table: "LogIntegrityHashes",
                column: "IsVerified",
                filter: "[IsVerified] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_LogIntegrityHashes_LogType",
                table: "LogIntegrityHashes",
                column: "LogType");

            migrationBuilder.CreateIndex(
                name: "IX_LogIntegrityHashes_LogType_Sequence",
                table: "LogIntegrityHashes",
                columns: new[] { "LogType", "SequenceNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_LogIntegrityHashes_Sequence_ChainHash",
                table: "LogIntegrityHashes",
                columns: new[] { "SequenceNumber", "ChainHash" });

            migrationBuilder.CreateIndex(
                name: "IX_LogIntegrityHashes_SequenceNumber",
                table: "LogIntegrityHashes",
                column: "SequenceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogIntegrityHashes_Verification",
                table: "LogIntegrityHashes",
                columns: new[] { "IsVerified", "LastVerifiedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_BoatId",
                table: "MaintenanceRecords",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_BoatId_MaintenanceDate",
                table: "MaintenanceRecords",
                columns: new[] { "BoatId", "MaintenanceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_MaintenanceDate",
                table: "MaintenanceRecords",
                column: "MaintenanceDate");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_MaintenanceType",
                table: "MaintenanceRecords",
                column: "MaintenanceType");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRecords_NextServiceDue",
                table: "MaintenanceRecords",
                column: "NextServiceDue");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceSchedules_BoatId",
                table: "MaintenanceSchedules",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceSchedules_BoatId_Active_NextDue",
                table: "MaintenanceSchedules",
                columns: new[] { "BoatId", "IsActive", "NextDue" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceSchedules_Category",
                table: "MaintenanceSchedules",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceSchedules_IsActive",
                table: "MaintenanceSchedules",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceSchedules_IsOverdue",
                table: "MaintenanceSchedules",
                column: "IsOverdue",
                filter: "[IsOverdue] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceSchedules_NextDue",
                table: "MaintenanceSchedules",
                column: "NextDue");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedGpuAllocations_Engine_Gpu_Instance_Unique",
                table: "ManagedGpuAllocations",
                columns: new[] { "EngineId", "GpuRef", "ManagedInstanceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManagedGpuAllocations_ManagedInstanceId",
                table: "ManagedGpuAllocations",
                column: "ManagedInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedLlmInstances_EngineId",
                table: "ManagedLlmInstances",
                column: "EngineId");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedLlmInstances_HostPort_Unique",
                table: "ManagedLlmInstances",
                column: "HostPort",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManagedLlmInstances_LlmModelFileId",
                table: "ManagedLlmInstances",
                column: "LlmModelFileId");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedLlmInstances_LlmServerId_Unique",
                table: "ManagedLlmInstances",
                column: "LlmServerId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManagedLlmInstances_MmprojModelFileId",
                table: "ManagedLlmInstances",
                column: "MmprojModelFileId");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedLlmInstances_Name_Unique",
                table: "ManagedLlmInstances",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManagedLlmInstances_Status",
                table: "ManagedLlmInstances",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Marinas_BasicAmenities",
                table: "Marinas",
                columns: new[] { "HasFuel", "HasPumpOut", "HasElectricity" });

            migrationBuilder.CreateIndex(
                name: "IX_Marinas_City_State",
                table: "Marinas",
                columns: new[] { "City", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_Marinas_GeographicRegionId",
                table: "Marinas",
                column: "GeographicRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_Marinas_IsActive",
                table: "Marinas",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Marinas_Location",
                table: "Marinas",
                columns: new[] { "Latitude", "Longitude" });

            migrationBuilder.CreateIndex(
                name: "IX_Marinas_Name",
                table: "Marinas",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_MarketComparables_AnalysisDate",
                table: "MarketComparables",
                column: "AnalysisDate");

            migrationBuilder.CreateIndex(
                name: "IX_MarketComparables_BoatListingId",
                table: "MarketComparables",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketComparables_ComparableListingId",
                table: "MarketComparables",
                column: "ComparableListingId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketComparables_IsValid",
                table: "MarketComparables",
                column: "IsValid",
                filter: "[IsValid] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_MarketComparables_SimilarityScore",
                table: "MarketComparables",
                column: "SimilarityScore");

            migrationBuilder.CreateIndex(
                name: "IX_MarketIntelligenceResults_ScraperId",
                table: "MarketIntelligenceResults",
                column: "ScraperId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketIntelligenceResults_ScraperRunId",
                table: "MarketIntelligenceResults",
                column: "ScraperRunId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketIntelligenceResults_SemanticAnalysisResultId",
                table: "MarketIntelligenceResults",
                column: "SemanticAnalysisResultId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_AnalysisDate",
                table: "MarketSegmentResults",
                column: "AnalysisDate");

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_AveragePrice",
                table: "MarketSegmentResults",
                column: "AveragePrice");

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_CreatedAt",
                table: "MarketSegmentResults",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_GrowthRate",
                table: "MarketSegmentResults",
                column: "GrowthRate");

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_MarketIntelligence_Type",
                table: "MarketSegmentResults",
                columns: new[] { "MarketIntelligenceResultId", "SegmentType" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_MarketIntelligenceId",
                table: "MarketSegmentResults",
                column: "MarketIntelligenceResultId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_MarketShare",
                table: "MarketSegmentResults",
                column: "MarketSharePercentage");

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_SegmentScore",
                table: "MarketSegmentResults",
                column: "SegmentScore");

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_SegmentType",
                table: "MarketSegmentResults",
                column: "SegmentType");

            migrationBuilder.CreateIndex(
                name: "IX_MarketSegmentResults_Type_Share",
                table: "MarketSegmentResults",
                columns: new[] { "SegmentType", "MarketSharePercentage" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketTrends_Make_Model",
                table: "MarketTrends",
                columns: new[] { "Make", "Model" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketTrends_MakeModel_Date",
                table: "MarketTrends",
                columns: new[] { "Make", "Model", "TrendDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketTrends_Period",
                table: "MarketTrends",
                columns: new[] { "PeriodStart", "PeriodEnd" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketTrends_PeriodType",
                table: "MarketTrends",
                column: "PeriodType");

            migrationBuilder.CreateIndex(
                name: "IX_MarketTrends_Region",
                table: "MarketTrends",
                column: "Region");

            migrationBuilder.CreateIndex(
                name: "IX_MarketTrends_Segment_Period_Date",
                table: "MarketTrends",
                columns: new[] { "SegmentKey", "PeriodType", "TrendDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketTrends_TrendDate",
                table: "MarketTrends",
                column: "TrendDate");

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonResults_LlmProviderId",
                table: "ModelComparisonResults",
                column: "LlmProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonResults_LlmServerId",
                table: "ModelComparisonResults",
                column: "LlmServerId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonResults_LlmUsageRecordId",
                table: "ModelComparisonResults",
                column: "LlmUsageRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonResults_ModelId_CompletedAt",
                table: "ModelComparisonResults",
                columns: new[] { "ModelId", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonResults_RunId_Ordinal",
                table: "ModelComparisonResults",
                columns: new[] { "RunId", "Ordinal" });

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonRuns_BatchId",
                table: "ModelComparisonRuns",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonRuns_CreatedAt",
                table: "ModelComparisonRuns",
                column: "CreatedAt",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonRuns_DomReplayCaptureId",
                table: "ModelComparisonRuns",
                column: "DomReplayCaptureId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonRuns_RunGuid",
                table: "ModelComparisonRuns",
                column: "RunGuid",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelComparisonRuns_Source",
                table: "ModelComparisonRuns",
                columns: new[] { "SourceType", "DomReplayCaptureId" });

            migrationBuilder.CreateIndex(
                name: "IX_ModelFileEnginePresences_EngineId",
                table: "ModelFileEnginePresences",
                column: "EngineId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelFileEnginePresences_File_Engine_Unique",
                table: "ModelFileEnginePresences",
                columns: new[] { "ModelFileId", "EngineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelPredictions_Listing_Kind_PredictedAt",
                table: "ModelPredictions",
                columns: new[] { "ListingId", "PredictionKind", "PredictedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ModelTypeRoutes_ModelType_Priority",
                table: "ModelTypeRoutes",
                columns: new[] { "ModelType", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_ModelTypeRoutes_ProviderId",
                table: "ModelTypeRoutes",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelTypeRoutes_ServerId",
                table: "ModelTypeRoutes",
                column: "ServerId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveries_DigestBatchId",
                table: "NotificationDeliveries",
                column: "DigestBatchId",
                filter: "[DigestBatchId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveries_Dispatcher_Scan",
                table: "NotificationDeliveries",
                columns: new[] { "Status", "NextAttemptAt" },
                filter: "[Status] = 0 AND [DigestBatchId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveries_EventId",
                table: "NotificationDeliveries",
                column: "NotificationEventId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_CatalogDomainEventId",
                table: "NotificationEvents",
                column: "CatalogDomainEventId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_Inbox_Feed",
                table: "NotificationEvents",
                columns: new[] { "UserId", "DismissedAt", "CreatedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_RolledUpIntoId",
                table: "NotificationEvents",
                column: "RolledUpIntoId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_Sub_Timeline",
                table: "NotificationEvents",
                columns: new[] { "AlertSubscriptionId", "CreatedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_Unread",
                table: "NotificationEvents",
                columns: new[] { "UserId", "CreatedAt" },
                descending: new[] { false, true },
                filter: "[ReadAt] IS NULL AND [DismissedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_NotificationEvents_MigFromHistory",
                table: "NotificationEvents",
                column: "MigratedFromPriceAlertHistoryId",
                unique: true,
                filter: "[MigratedFromPriceAlertHistoryId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_NotificationEvents_MigFromNotification",
                table: "NotificationEvents",
                column: "MigratedFromNotificationId",
                unique: true,
                filter: "[MigratedFromNotificationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_NotificationEvents_Sub_DedupKey",
                table: "NotificationEvents",
                columns: new[] { "AlertSubscriptionId", "DedupKey" },
                unique: true,
                filter: "[AlertSubscriptionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_NotificationPreferences_UserId",
                table: "NotificationPreferences",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationSettings_UpdatedAt",
                table: "NotificationSettings",
                column: "UpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationSettings_UserId",
                table: "NotificationSettings",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationTemplates_Category",
                table: "NotificationTemplates",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationTemplates_CreatedAt",
                table: "NotificationTemplates",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationTemplates_EventType",
                table: "NotificationTemplates",
                column: "EventType");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationTemplates_IsActive",
                table: "NotificationTemplates",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationTemplates_IsActive_Category",
                table: "NotificationTemplates",
                columns: new[] { "IsActive", "Category" },
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationTemplates_Name",
                table: "NotificationTemplates",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationTemplates_TemplateType",
                table: "NotificationTemplates",
                column: "TemplateType");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationTemplates_TemplateType_EventType",
                table: "NotificationTemplates",
                columns: new[] { "TemplateType", "EventType" });

            migrationBuilder.CreateIndex(
                name: "IX_OptimizedTrips_CreatedAt",
                table: "OptimizedTrips",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OptimizedTrips_TripDate",
                table: "OptimizedTrips",
                column: "TripDate");

            migrationBuilder.CreateIndex(
                name: "IX_OptimizedTrips_UserCreated",
                table: "OptimizedTrips",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OptimizedTrips_UserId",
                table: "OptimizedTrips",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipHistories_BoatId",
                table: "OwnershipHistories",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipHistories_CurrentTitleStatus",
                table: "OwnershipHistories",
                column: "CurrentTitleStatus");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipHistories_LastUpdated",
                table: "OwnershipHistories",
                column: "LastUpdated");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipRecords_OwnerName",
                table: "OwnershipRecords",
                column: "OwnerName");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipRecords_OwnershipHistoryId",
                table: "OwnershipRecords",
                column: "OwnershipHistoryId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipRecords_PurchaseDate",
                table: "OwnershipRecords",
                column: "PurchaseDate");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipRecords_SaleDate",
                table: "OwnershipRecords",
                column: "SaleDate");

            migrationBuilder.CreateIndex(
                name: "IX_PatternRecognitionResults_Active_Type_Date",
                table: "PatternRecognitionResults",
                columns: new[] { "IsActive", "PatternType", "DiscoveredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PatternRecognitionResults_ConfidenceScore",
                table: "PatternRecognitionResults",
                column: "ConfidenceScore");

            migrationBuilder.CreateIndex(
                name: "IX_PatternRecognitionResults_DiscoveredAt",
                table: "PatternRecognitionResults",
                column: "DiscoveredAt");

            migrationBuilder.CreateIndex(
                name: "IX_PatternRecognitionResults_IsActive",
                table: "PatternRecognitionResults",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_PatternRecognitionResults_PatternCategory",
                table: "PatternRecognitionResults",
                column: "PatternCategory");

            migrationBuilder.CreateIndex(
                name: "IX_PatternRecognitionResults_PatternId",
                table: "PatternRecognitionResults",
                column: "PatternId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PatternRecognitionResults_PatternType",
                table: "PatternRecognitionResults",
                column: "PatternType");

            migrationBuilder.CreateIndex(
                name: "IX_PatternRecognitionResults_SemanticAnalysisId",
                table: "PatternRecognitionResults",
                column: "SemanticAnalysisResultId");

            migrationBuilder.CreateIndex(
                name: "IX_PatternRecognitionResults_Type_Confidence",
                table: "PatternRecognitionResults",
                columns: new[] { "PatternType", "ConfidenceScore" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_CreatedAt",
                table: "PaymentRecords",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_Status",
                table: "PaymentRecords",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_StripePaymentIntentId",
                table: "PaymentRecords",
                column: "StripePaymentIntentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_UserId",
                table: "PaymentRecords",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_UserId_Status",
                table: "PaymentRecords",
                columns: new[] { "UserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PriceHistory_BoatListingId",
                table: "PriceHistory",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceHistory_BoatListingId_RecordedDate",
                table: "PriceHistory",
                columns: new[] { "BoatListingId", "RecordedDate" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_PriceHistory_Price",
                table: "PriceHistory",
                column: "Price");

            migrationBuilder.CreateIndex(
                name: "IX_PriceHistory_RecordedDate",
                table: "PriceHistory",
                column: "RecordedDate");

            migrationBuilder.CreateIndex(
                name: "IX_PromotedFixtures_BoatListingId_Active",
                table: "PromotedFixtures",
                column: "BoatListingId",
                unique: true,
                filter: "[BoatListingId] IS NOT NULL AND [Status] IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_PromotedFixtures_BoatListingId_Status",
                table: "PromotedFixtures",
                columns: new[] { "BoatListingId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PromotedFixtures_ExtractionCaptureId",
                table: "PromotedFixtures",
                column: "ExtractionCaptureId");

            migrationBuilder.CreateIndex(
                name: "IX_PromotedFixtures_PromotedByUserId",
                table: "PromotedFixtures",
                column: "PromotedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PromotedFixtures_Site",
                table: "PromotedFixtures",
                column: "Site");

            migrationBuilder.CreateIndex(
                name: "IX_PromotedFixtures_Site_FixtureName",
                table: "PromotedFixtures",
                columns: new[] { "Site", "FixtureName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PromotedFixtures_Status_PromotedAt",
                table: "PromotedFixtures",
                columns: new[] { "Status", "PromotedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PromptTemplates_ContentTypeId_IsActive",
                table: "PromptTemplates",
                columns: new[] { "ContentTypeId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_PromptTemplates_Name",
                table: "PromptTemplates",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProxyProviderConfigurations_IsEnabled",
                table: "ProxyProviderConfigurations",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_ProxyProviderConfigurations_Name",
                table: "ProxyProviderConfigurations",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProxyProviderConfigurations_ProviderType",
                table: "ProxyProviderConfigurations",
                column: "ProviderType");

            migrationBuilder.CreateIndex(
                name: "IX_PushSubscriptions_Endpoint_Unique",
                table: "PushSubscriptions",
                column: "Endpoint",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PushSubscriptions_UserId_IsActive",
                table: "PushSubscriptions",
                columns: new[] { "UserId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRecords_BoatId",
                table: "RegistrationRecords",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRecords_BoatId_IsActive",
                table: "RegistrationRecords",
                columns: new[] { "BoatId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRecords_ExpirationDate",
                table: "RegistrationRecords",
                column: "ExpirationDate");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRecords_IsActive",
                table: "RegistrationRecords",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrationRecords_RegistrationNumber",
                table: "RegistrationRecords",
                column: "RegistrationNumber");

            migrationBuilder.CreateIndex(
                name: "IX_RevokedTokens_ExpiresAt",
                table: "RevokedTokens",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_RevokedTokens_TokenHash",
                table: "RevokedTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RevokedTokens_UserId",
                table: "RevokedTokens",
                column: "UserId",
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyComplianceReports_BoatId",
                table: "SafetyComplianceReports",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyComplianceReports_BoatId_InspectionDate",
                table: "SafetyComplianceReports",
                columns: new[] { "BoatId", "InspectionDate" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_SafetyComplianceReports_InspectionDate",
                table: "SafetyComplianceReports",
                column: "InspectionDate");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyComplianceReports_NextInspectionDue",
                table: "SafetyComplianceReports",
                column: "NextInspectionDue");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyComplianceReports_PassedInspection",
                table: "SafetyComplianceReports",
                column: "PassedInspection");

            migrationBuilder.CreateIndex(
                name: "IX_SailboatDataDomCaptures_CapturedAt",
                table: "SailboatDataDomCaptures",
                column: "CapturedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SailboatDataDomCaptures_Url",
                table: "SailboatDataDomCaptures",
                column: "Url");

            migrationBuilder.CreateIndex(
                name: "IX_SailboatDataMatches_BoatEnrichmentJobId",
                table: "SailboatDataMatches",
                column: "BoatEnrichmentJobId");

            migrationBuilder.CreateIndex(
                name: "IX_SailboatDataMatches_ConfidenceScore",
                table: "SailboatDataMatches",
                column: "ConfidenceScore");

            migrationBuilder.CreateIndex(
                name: "IX_SailboatDataMatches_DomCaptureId",
                table: "SailboatDataMatches",
                column: "DomCaptureId");

            migrationBuilder.CreateIndex(
                name: "IX_SailboatDataMatches_SailboatDataUrl",
                table: "SailboatDataMatches",
                column: "SailboatDataUrl");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_Alerts_Processing",
                table: "SavedSearches",
                columns: new[] { "EnableAlerts", "IsActive", "LastRunDate" },
                filter: "[EnableAlerts] = 1 AND [IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_CreatedDate",
                table: "SavedSearches",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_EnableAlerts",
                table: "SavedSearches",
                column: "EnableAlerts",
                filter: "[EnableAlerts] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_IsActive",
                table: "SavedSearches",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_LastRunDate",
                table: "SavedSearches",
                column: "LastRunDate");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_UserId",
                table: "SavedSearches",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_UserId_Name",
                table: "SavedSearches",
                columns: new[] { "UserId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAnalytics_AnalysisDate",
                table: "ScheduleAnalytics",
                column: "AnalysisDate");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAnalytics_OverallHealthStatus",
                table: "ScheduleAnalytics",
                column: "OverallHealthStatus");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAnalytics_PeriodEndDate",
                table: "ScheduleAnalytics",
                column: "PeriodEndDate");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAnalytics_PeriodStartDate",
                table: "ScheduleAnalytics",
                column: "PeriodStartDate");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleAnalytics_PeriodStartDate_PeriodEndDate",
                table: "ScheduleAnalytics",
                columns: new[] { "PeriodStartDate", "PeriodEndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_ConflictingJobId",
                table: "ScheduleConflicts",
                column: "ConflictingJobId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_DetectedDate",
                table: "ScheduleConflicts",
                column: "DetectedDate");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_IsResolved",
                table: "ScheduleConflicts",
                column: "IsResolved");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_IsResolved_Severity",
                table: "ScheduleConflicts",
                columns: new[] { "IsResolved", "Severity" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_PrimaryJobId",
                table: "ScheduleConflicts",
                column: "PrimaryJobId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_PrimaryJobId_ConflictingJobId_IsResolved",
                table: "ScheduleConflicts",
                columns: new[] { "PrimaryJobId", "ConflictingJobId", "IsResolved" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_ScheduledJobId",
                table: "ScheduleConflicts",
                column: "ScheduledJobId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_Severity",
                table: "ScheduleConflicts",
                column: "Severity");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleConflicts_Type",
                table: "ScheduleConflicts",
                column: "Type");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobExecutions_CompletedAt",
                table: "ScheduledJobExecutions",
                column: "CompletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobExecutions_ScheduledJobId",
                table: "ScheduledJobExecutions",
                column: "ScheduledJobId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobExecutions_ScheduledJobId_Status",
                table: "ScheduledJobExecutions",
                columns: new[] { "ScheduledJobId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobExecutions_StartedAt",
                table: "ScheduledJobExecutions",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobExecutions_Status",
                table: "ScheduledJobExecutions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobExecutions_Status_StartedAt",
                table: "ScheduledJobExecutions",
                columns: new[] { "Status", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_CreatedAt",
                table: "ScheduledJobs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_CreatedBy",
                table: "ScheduledJobs",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_CreatedBy_Status",
                table: "ScheduledJobs",
                columns: new[] { "CreatedBy", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_ScheduledTime",
                table: "ScheduledJobs",
                column: "ScheduledTime");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_ScraperConfigurationId",
                table: "ScheduledJobs",
                column: "ScraperConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_Status",
                table: "ScheduledJobs",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_Status_ScheduledTime",
                table: "ScheduledJobs",
                columns: new[] { "Status", "ScheduledTime" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_TemplateId",
                table: "ScheduledJobs",
                column: "TemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledJobs_UserId",
                table: "ScheduledJobs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleTemplates_Category",
                table: "ScheduleTemplates",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleTemplates_CreatedBy",
                table: "ScheduleTemplates",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleTemplates_IsActive",
                table: "ScheduleTemplates",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleTemplates_IsActive_Category",
                table: "ScheduleTemplates",
                columns: new[] { "IsActive", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleTemplates_IsSystemTemplate",
                table: "ScheduleTemplates",
                column: "IsSystemTemplate");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleTemplates_ModifiedBy",
                table: "ScheduleTemplates",
                column: "ModifiedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleTemplates_Name",
                table: "ScheduleTemplates",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperActivityLogs_RunId_Timestamp",
                table: "ScraperActivityLogs",
                columns: new[] { "ScraperRunId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_ScraperActivityLogs_ScraperConfigurationId",
                table: "ScraperActivityLogs",
                column: "ScraperConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperActivityLogs_ScraperRunId",
                table: "ScraperActivityLogs",
                column: "ScraperRunId");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperActivityLogs_Timestamp",
                table: "ScraperActivityLogs",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperAlerts_AlertType",
                table: "ScraperAlerts",
                column: "AlertType");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperAlerts_ConfigId_IsActive",
                table: "ScraperAlerts",
                columns: new[] { "ScraperConfigurationId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ScraperAlerts_CreatedAt",
                table: "ScraperAlerts",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperAlerts_IsActive",
                table: "ScraperAlerts",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperAlerts_ScraperConfigurationId",
                table: "ScraperAlerts",
                column: "ScraperConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperConfigurations_CreatedAt",
                table: "ScraperConfigurations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperConfigurations_IsActive",
                table: "ScraperConfigurations",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperConfigurations_LlmGeneratedTemplateId",
                table: "ScraperConfigurations",
                column: "LlmGeneratedTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperConfigurations_Name",
                table: "ScraperConfigurations",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScraperConfigurations_NextRun",
                table: "ScraperConfigurations",
                column: "NextRun");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperConfigurations_ScraperTemplateId",
                table: "ScraperConfigurations",
                column: "ScraperTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperConfigurations_Status",
                table: "ScraperConfigurations",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperRuns_Config_Status_StartTime",
                table: "ScraperRuns",
                columns: new[] { "ScraperConfigurationId", "Status", "StartTime" });

            migrationBuilder.CreateIndex(
                name: "IX_ScraperRuns_ConfigId_StartTime",
                table: "ScraperRuns",
                columns: new[] { "ScraperConfigurationId", "StartTime" });

            migrationBuilder.CreateIndex(
                name: "IX_ScraperRuns_ScraperConfigurationId",
                table: "ScraperRuns",
                column: "ScraperConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperRuns_StartTime",
                table: "ScraperRuns",
                column: "StartTime");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperRuns_Status",
                table: "ScraperRuns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperStatistics_ConfigId_Date",
                table: "ScraperStatistics",
                columns: new[] { "ScraperConfigurationId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScraperStatistics_Date",
                table: "ScraperStatistics",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperStatistics_LastUpdated",
                table: "ScraperStatistics",
                column: "LastUpdated");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperStatistics_ScraperConfigurationId",
                table: "ScraperStatistics",
                column: "ScraperConfigurationId");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplateParameters_DisplayOrder",
                table: "ScraperTemplateParameters",
                column: "DisplayOrder");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplateParameters_Group",
                table: "ScraperTemplateParameters",
                column: "Group");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplateParameters_Name",
                table: "ScraperTemplateParameters",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplateParameters_ScraperTemplateId",
                table: "ScraperTemplateParameters",
                column: "ScraperTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplateParameters_TemplateId_DisplayOrder",
                table: "ScraperTemplateParameters",
                columns: new[] { "ScraperTemplateId", "DisplayOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplates_CreatedAt",
                table: "ScraperTemplates",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplates_DifficultyLevel",
                table: "ScraperTemplates",
                column: "DifficultyLevel");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplates_IsActive",
                table: "ScraperTemplates",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplates_IsBuiltIn",
                table: "ScraperTemplates",
                column: "IsBuiltIn");

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplates_Name",
                table: "ScraperTemplates",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScraperTemplates_Tags",
                table: "ScraperTemplates",
                column: "Tags");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_CompletedDate",
                table: "ScrapingJobs",
                column: "CompletedDate");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_CreatedDate",
                table: "ScrapingJobs",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_IsRecurring",
                table: "ScrapingJobs",
                column: "IsRecurring",
                filter: "[IsRecurring] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_NextScheduledRun",
                table: "ScrapingJobs",
                column: "NextScheduledRun");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_Recurring_NextRun",
                table: "ScrapingJobs",
                columns: new[] { "IsRecurring", "NextScheduledRun" },
                filter: "[IsRecurring] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_Source",
                table: "ScrapingJobs",
                column: "Source");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_Source_Status",
                table: "ScrapingJobs",
                columns: new[] { "Source", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_StartedDate",
                table: "ScrapingJobs",
                column: "StartedDate");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_Status",
                table: "ScrapingJobs",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ScrapingJobs_Status_CreatedDate",
                table: "ScrapingJobs",
                columns: new[] { "Status", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SearchActivities_Date_Type",
                table: "SearchActivities",
                columns: new[] { "SearchDate", "SearchType" });

            migrationBuilder.CreateIndex(
                name: "IX_SearchActivities_IsAuthenticated",
                table: "SearchActivities",
                column: "IsAuthenticated");

            migrationBuilder.CreateIndex(
                name: "IX_SearchActivities_SearchDate",
                table: "SearchActivities",
                column: "SearchDate");

            migrationBuilder.CreateIndex(
                name: "IX_SearchActivities_SearchType",
                table: "SearchActivities",
                column: "SearchType");

            migrationBuilder.CreateIndex(
                name: "IX_SearchActivities_UserId",
                table: "SearchActivities",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchAnalytics_SearchTimestamp",
                table: "SearchAnalytics",
                column: "SearchTimestamp");

            migrationBuilder.CreateIndex(
                name: "IX_SearchAnalytics_SessionId",
                table: "SearchAnalytics",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchAnalytics_Source",
                table: "SearchAnalytics",
                column: "Source");

            migrationBuilder.CreateIndex(
                name: "IX_SearchAnalytics_User_Timestamp",
                table: "SearchAnalytics",
                columns: new[] { "UserId", "SearchTimestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_SearchAnalytics_UserId",
                table: "SearchAnalytics",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticAnalysisResults_AnalysisType",
                table: "SemanticAnalysisResults",
                column: "AnalysisType");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticAnalysisResults_BoatListingId",
                table: "SemanticAnalysisResults",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticAnalysisResults_Category_CreatedAt",
                table: "SemanticAnalysisResults",
                columns: new[] { "Category", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SemanticAnalysisResults_CreatedDate",
                table: "SemanticAnalysisResults",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticAnalysisResults_ScraperId",
                table: "SemanticAnalysisResults",
                column: "ScraperId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticAnalysisResults_ScraperRunId",
                table: "SemanticAnalysisResults",
                column: "ScraperRunId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticAnalysisResults_UserId",
                table: "SemanticAnalysisResults",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusterItems_BoatListingId",
                table: "SemanticClusterItems",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusterItems_Cluster_Score",
                table: "SemanticClusterItems",
                columns: new[] { "SemanticClusterId", "SimilarityScore" });

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusterItems_ItemType",
                table: "SemanticClusterItems",
                column: "ItemType");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusterItems_SemanticClusterId",
                table: "SemanticClusterItems",
                column: "SemanticClusterId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusterItems_SimilarityScore",
                table: "SemanticClusterItems",
                column: "SimilarityScore");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusters_SemanticAnalysisResultId",
                table: "SemanticClusters",
                column: "SemanticAnalysisResultId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationItems_BoatListingId",
                table: "SemanticRecommendationItems",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationItems_Position",
                table: "SemanticRecommendationItems",
                column: "RankingPosition");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationItems_Result_Score",
                table: "SemanticRecommendationItems",
                columns: new[] { "SemanticRecommendationResultId", "RelevanceScore" });

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationItems_ResultId",
                table: "SemanticRecommendationItems",
                column: "SemanticRecommendationResultId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationItems_Score",
                table: "SemanticRecommendationItems",
                column: "RelevanceScore");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationResults_CreatedAt",
                table: "SemanticRecommendationResults",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationResults_RecommendationType",
                table: "SemanticRecommendationResults",
                column: "RecommendationType");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationResults_ScraperId",
                table: "SemanticRecommendationResults",
                column: "ScraperId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationResults_ScraperRunId",
                table: "SemanticRecommendationResults",
                column: "ScraperRunId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationResults_SemanticAnalysisResultId",
                table: "SemanticRecommendationResults",
                column: "SemanticAnalysisResultId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationResults_User_Type_Created",
                table: "SemanticRecommendationResults",
                columns: new[] { "UserId", "RecommendationType", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SemanticRecommendationResults_UserId",
                table: "SemanticRecommendationResults",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticSearchEvents_ClickedBoatId",
                table: "SemanticSearchEvents",
                column: "ClickedBoatId",
                filter: "[ClickedBoatId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticSearchEvents_CreatedAt",
                table: "SemanticSearchEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticSearchEvents_UserId",
                table: "SemanticSearchEvents",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticSearchEvents_ZeroResults_CreatedAt",
                table: "SemanticSearchEvents",
                columns: new[] { "ZeroResults", "CreatedAt" },
                filter: "[ZeroResults] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ShowingRequests_BoatListingId",
                table: "ShowingRequests",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_ShowingRequests_PreferredDate1",
                table: "ShowingRequests",
                column: "PreferredDate1");

            migrationBuilder.CreateIndex(
                name: "IX_ShowingRequests_RequestDate",
                table: "ShowingRequests",
                column: "RequestDate");

            migrationBuilder.CreateIndex(
                name: "IX_ShowingRequests_Status",
                table: "ShowingRequests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ShowingRequests_Status_RequestDate",
                table: "ShowingRequests",
                columns: new[] { "Status", "RequestDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ShowingRequests_UserId",
                table: "ShowingRequests",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SiteProfiles_Domain",
                table: "SiteProfiles",
                column: "Domain",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SiteProfiles_ExtractionTemplateId",
                table: "SiteProfiles",
                column: "ExtractionTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_SiteProfiles_OverridePromptTemplateId",
                table: "SiteProfiles",
                column: "OverridePromptTemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionHistories_AspNetUserId",
                table: "SubscriptionHistories",
                column: "AspNetUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionHistories_EventDate",
                table: "SubscriptionHistories",
                column: "EventDate");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionHistories_EventType",
                table: "SubscriptionHistories",
                column: "EventType");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionHistories_SubscriptionId",
                table: "SubscriptionHistories",
                column: "SubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionHistories_UserId",
                table: "SubscriptionHistories",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionHistories_UserId_EventDate",
                table: "SubscriptionHistories",
                columns: new[] { "UserId", "EventDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionHistories_UserSubscriptionId",
                table: "SubscriptionHistories",
                column: "UserSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_SurveyReports_BoatId",
                table: "SurveyReports",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_SurveyReports_BoatId_SurveyDate",
                table: "SurveyReports",
                columns: new[] { "BoatId", "SurveyDate" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_SurveyReports_OverallCondition",
                table: "SurveyReports",
                column: "OverallCondition");

            migrationBuilder.CreateIndex(
                name: "IX_SurveyReports_SurveyDate",
                table: "SurveyReports",
                column: "SurveyDate");

            migrationBuilder.CreateIndex(
                name: "IX_SurveyReports_SurveyType",
                table: "SurveyReports",
                column: "SurveyType");

            migrationBuilder.CreateIndex(
                name: "IX_SurveyRequests_BoatListingId",
                table: "SurveyRequests",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_SurveyRequests_RequestDate",
                table: "SurveyRequests",
                column: "RequestDate");

            migrationBuilder.CreateIndex(
                name: "IX_SurveyRequests_Status",
                table: "SurveyRequests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_SurveyRequests_Status_RequestDate",
                table: "SurveyRequests",
                columns: new[] { "Status", "RequestDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SurveyRequests_SurveyType",
                table: "SurveyRequests",
                column: "SurveyType");

            migrationBuilder.CreateIndex(
                name: "IX_SurveyRequests_UserId",
                table: "SurveyRequests",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SystemSettingsHistory_ChangedByUserId",
                table: "SystemSettingsHistory",
                column: "ChangedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SystemSettingsHistory_ChangeType",
                table: "SystemSettingsHistory",
                column: "ChangeType");

            migrationBuilder.CreateIndex(
                name: "IX_SystemSettingsHistory_CreatedAt",
                table: "SystemSettingsHistory",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SystemSettingsHistory_IsStable",
                table: "SystemSettingsHistory",
                column: "IsStable");

            migrationBuilder.CreateIndex(
                name: "IX_SystemSettingsHistory_Version",
                table: "SystemSettingsHistory",
                column: "Version");

            migrationBuilder.CreateIndex(
                name: "IX_TravelAnalysis_AnalysisDate",
                table: "TravelAnalysis",
                column: "AnalysisDate");

            migrationBuilder.CreateIndex(
                name: "IX_TravelAnalysis_BoatListingId",
                table: "TravelAnalysis",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_TravelAnalysis_Coordinates",
                table: "TravelAnalysis",
                columns: new[] { "FromLatitude", "FromLongitude", "ToLatitude", "ToLongitude" });

            migrationBuilder.CreateIndex(
                name: "IX_TravelAnalysis_ExpiresDate",
                table: "TravelAnalysis",
                column: "ExpiresDate");

            migrationBuilder.CreateIndex(
                name: "IX_TravelAnalysis_UserBoat",
                table: "TravelAnalysis",
                columns: new[] { "UserId", "BoatListingId" });

            migrationBuilder.CreateIndex(
                name: "IX_TravelAnalysis_UserId",
                table: "TravelAnalysis",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TravelPlans_BoatListingId",
                table: "TravelPlans",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_TravelPlans_TravelDate",
                table: "TravelPlans",
                column: "TravelDate");

            migrationBuilder.CreateIndex(
                name: "IX_TravelPlans_UserId",
                table: "TravelPlans",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TravelPlans_UserId_TravelDate",
                table: "TravelPlans",
                columns: new[] { "UserId", "TravelDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TruncationPolicies_Name",
                table: "TruncationPolicies",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UrlClassificationPatterns_Domain_Category",
                table: "UrlClassificationPatterns",
                columns: new[] { "Domain", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_UrlClassificationPatterns_Domain_TemplateHash",
                table: "UrlClassificationPatterns",
                columns: new[] { "Domain", "TemplateHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UrlClassificationPatterns_IsBlacklisted",
                table: "UrlClassificationPatterns",
                column: "IsBlacklisted");

            migrationBuilder.CreateIndex(
                name: "IX_UrlClassificationPatterns_UpdatedAt",
                table: "UrlClassificationPatterns",
                column: "UpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_UrlExclusionRules_Domain_IsActive",
                table: "UrlExclusionRules",
                columns: new[] { "Domain", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_UrlExclusionRules_RuleType",
                table: "UrlExclusionRules",
                column: "RuleType");

            migrationBuilder.CreateIndex(
                name: "IX_UserBoatViews_BoatListingId",
                table: "UserBoatViews",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_UserBoatViews_UserId",
                table: "UserBoatViews",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserBoatViews_UserId_ViewedAt",
                table: "UserBoatViews",
                columns: new[] { "UserId", "ViewedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UserBoatViews_ViewedAt",
                table: "UserBoatViews",
                column: "ViewedAt");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_CreatedAt",
                table: "UserDevices",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_DeviceId",
                table: "UserDevices",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_DeviceToken",
                table: "UserDevices",
                column: "DeviceToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_DeviceType",
                table: "UserDevices",
                column: "DeviceType");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_FcmToken",
                table: "UserDevices",
                column: "FcmToken");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_IsActive",
                table: "UserDevices",
                column: "IsActive",
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_IsActive_LastSeen",
                table: "UserDevices",
                columns: new[] { "IsActive", "LastSeen" },
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_LastSeen",
                table: "UserDevices",
                column: "LastSeen");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_UserId",
                table: "UserDevices",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_UserId_DeviceId_Unique",
                table: "UserDevices",
                columns: new[] { "UserId", "DeviceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_UserId_DeviceType",
                table: "UserDevices",
                columns: new[] { "UserId", "DeviceType" });

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_UserId_IsActive",
                table: "UserDevices",
                columns: new[] { "UserId", "IsActive" },
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_UserFavoriteBoats_BoatId",
                table: "UserFavoriteBoats",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_UserFavoriteBoats_CreatedDate",
                table: "UserFavoriteBoats",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_UserFavoriteBoats_UserId",
                table: "UserFavoriteBoats",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserFavoriteBoats_UserId_BoatId",
                table: "UserFavoriteBoats",
                columns: new[] { "UserId", "BoatId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserFavoriteBoats_UserId_CreatedDate",
                table: "UserFavoriteBoats",
                columns: new[] { "UserId", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_UserFavorites_BoatListingId",
                table: "UserFavorites",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_UserFavorites_CreatedDate",
                table: "UserFavorites",
                column: "CreatedDate");

            migrationBuilder.CreateIndex(
                name: "IX_UserFavorites_UserId",
                table: "UserFavorites",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserFavorites_UserId_BoatListingId",
                table: "UserFavorites",
                columns: new[] { "UserId", "BoatListingId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserFavorites_UserId_CreatedDate",
                table: "UserFavorites",
                columns: new[] { "UserId", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractionRecords_BoatListingId",
                table: "UserInteractionRecords",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractionRecords_InteractionType",
                table: "UserInteractionRecords",
                column: "InteractionType");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractionRecords_RecommendationItemId",
                table: "UserInteractionRecords",
                column: "RecommendationItemId");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractionRecords_Timestamp",
                table: "UserInteractionRecords",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractionRecords_User_Boat_Type",
                table: "UserInteractionRecords",
                columns: new[] { "UserId", "BoatListingId", "InteractionType" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractionRecords_UserId",
                table: "UserInteractionRecords",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractionRecords_UserId_Timestamp",
                table: "UserInteractionRecords",
                columns: new[] { "UserId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_Analytics",
                table: "UserInteractions",
                columns: new[] { "UserId", "BoatListingId", "InteractionType", "InteractionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_BoatId",
                table: "UserInteractions",
                column: "BoatId");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_BoatListingId",
                table: "UserInteractions",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_BoatListingId_InteractionType",
                table: "UserInteractions",
                columns: new[] { "BoatListingId", "InteractionType" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_InteractionDate",
                table: "UserInteractions",
                column: "InteractionDate");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_InteractionType",
                table: "UserInteractions",
                column: "InteractionType");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_InteractionType_InteractionDate",
                table: "UserInteractions",
                columns: new[] { "InteractionType", "InteractionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_UserId",
                table: "UserInteractions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_UserId_InteractionDate",
                table: "UserInteractions",
                columns: new[] { "UserId", "InteractionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_UserId_InteractionType",
                table: "UserInteractions",
                columns: new[] { "UserId", "InteractionType" });

            migrationBuilder.CreateIndex(
                name: "IX_UserLocationPreferences_HomeCoordinates",
                table: "UserLocationPreferences",
                columns: new[] { "HomeLatitude", "HomeLongitude" });

            migrationBuilder.CreateIndex(
                name: "IX_UserLocationPreferences_LastAnalysis",
                table: "UserLocationPreferences",
                column: "LastAnalysisDate");

            migrationBuilder.CreateIndex(
                name: "IX_UserLocationPreferences_UserId",
                table: "UserLocationPreferences",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPaymentMethods_StripePaymentMethodId",
                table: "UserPaymentMethods",
                column: "StripePaymentMethodId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPaymentMethods_UserId",
                table: "UserPaymentMethods",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPaymentMethods_UserId_IsDefault",
                table: "UserPaymentMethods",
                columns: new[] { "UserId", "IsDefault" });

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_BluewaterCruising",
                table: "UserPreferences",
                column: "BluewaterCruising",
                filter: "[BluewaterCruising] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_ExperienceLevel",
                table: "UserPreferences",
                column: "ExperienceLevel");

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_IntendedUse",
                table: "UserPreferences",
                column: "IntendedUse");

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_LastUpdated",
                table: "UserPreferences",
                column: "LastUpdated");

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_LengthRange",
                table: "UserPreferences",
                columns: new[] { "PreferredMinLength", "PreferredMaxLength" });

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_PriceRange",
                table: "UserPreferences",
                columns: new[] { "PreferredMinPrice", "PreferredMaxPrice" });

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_UserId",
                table: "UserPreferences",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferencesEntity_SemanticRecommendationResultId",
                table: "UserPreferencesEntity",
                column: "SemanticRecommendationResultId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferencesEntity_UserId",
                table: "UserPreferencesEntity",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRejections_BoatListingId",
                table: "UserRejections",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRejections_RecommendationItemId",
                table: "UserRejections",
                column: "RecommendationItemId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRejections_RejectedAt",
                table: "UserRejections",
                column: "RejectedAt");

            migrationBuilder.CreateIndex(
                name: "IX_UserRejections_UserId",
                table: "UserRejections",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserRejections_UserId_BoatListingId",
                table: "UserRejections",
                columns: new[] { "UserId", "BoatListingId" });

            migrationBuilder.CreateIndex(
                name: "IX_UserRejections_UserId_IsProcessed",
                table: "UserRejections",
                columns: new[] { "UserId", "IsProcessed" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_AspNetUserId",
                table: "Users",
                column: "AspNetUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSimilarityScores_Expiry",
                table: "UserSimilarityScores",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_UserSimilarityScores_Score",
                table: "UserSimilarityScores",
                column: "SimilarityScore");

            migrationBuilder.CreateIndex(
                name: "IX_UserSimilarityScores_UserId1",
                table: "UserSimilarityScores",
                column: "UserId1");

            migrationBuilder.CreateIndex(
                name: "IX_UserSimilarityScores_UserId2",
                table: "UserSimilarityScores",
                column: "UserId2");

            migrationBuilder.CreateIndex(
                name: "IX_UserSimilarityScores_UserPair",
                table: "UserSimilarityScores",
                columns: new[] { "UserId1", "UserId2" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_AspNetUserId",
                table: "UserSubscriptions",
                column: "AspNetUserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_Status",
                table: "UserSubscriptions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_StripeCustomerId",
                table: "UserSubscriptions",
                column: "StripeCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_StripeSubscriptionId",
                table: "UserSubscriptions",
                column: "StripeSubscriptionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_UserId",
                table: "UserSubscriptions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_VoyageSnapshots_AspNetUserId",
                table: "VoyageSnapshots",
                column: "AspNetUserId");

            migrationBuilder.CreateIndex(
                name: "IX_VoyageSnapshots_ExpiresAt",
                table: "VoyageSnapshots",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_VoyageSnapshots_Token",
                table: "VoyageSnapshots",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteAnalyses_AnalysisConfidenceScore",
                table: "WebsiteAnalyses",
                column: "AnalysisConfidenceScore");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteAnalyses_AnalyzedAt",
                table: "WebsiteAnalyses",
                column: "AnalyzedAt");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteAnalyses_Domain",
                table: "WebsiteAnalyses",
                column: "Domain");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteAnalyses_Domain_AnalyzedAt",
                table: "WebsiteAnalyses",
                columns: new[] { "Domain", "AnalyzedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteAnalyses_RequiresReanalysis",
                table: "WebsiteAnalyses",
                column: "RequiresReanalysis");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteAnalyses_TargetUrl",
                table: "WebsiteAnalyses",
                column: "TargetUrl",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteAnalyses_WebsiteType",
                table: "WebsiteAnalyses",
                column: "WebsiteType");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteAnalysisLlmTemplates_WebsiteAnalysisId",
                table: "WebsiteAnalysisLlmTemplates",
                column: "WebsiteAnalysisId");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteFieldMappings_DataType",
                table: "WebsiteFieldMappings",
                column: "DataType");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteFieldMappings_FieldConfidenceScore",
                table: "WebsiteFieldMappings",
                column: "FieldConfidenceScore");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteFieldMappings_IsReliable",
                table: "WebsiteFieldMappings",
                column: "IsReliable");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteFieldMappings_IsRequired",
                table: "WebsiteFieldMappings",
                column: "IsRequired");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteFieldMappings_SailboatField",
                table: "WebsiteFieldMappings",
                column: "SailboatField");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteFieldMappings_WebsiteAnalysisId",
                table: "WebsiteFieldMappings",
                column: "WebsiteAnalysisId");

            migrationBuilder.CreateIndex(
                name: "IX_WebsiteFieldMappings_WebsiteId_SailboatField",
                table: "WebsiteFieldMappings",
                columns: new[] { "WebsiteAnalysisId", "SailboatField" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AdaptiveLearningResults_SemanticAnalysisResults_SemanticAnalysisResultId",
                table: "AdaptiveLearningResults",
                column: "SemanticAnalysisResultId",
                principalTable: "SemanticAnalysisResults",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovedBoatMappings_BoatEnrichmentJobs_SourceJobId",
                table: "ApprovedBoatMappings",
                column: "SourceJobId",
                principalTable: "BoatEnrichmentJobs",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_BlueWaterRatings_BoatListings_BoatListingId",
                table: "BlueWaterRatings",
                column: "BoatListingId",
                principalTable: "BoatListings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BoatDocuments_Boats_BoatId",
                table: "BoatDocuments",
                column: "BoatId",
                principalTable: "Boats",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BoatEnrichmentJobs_BoatListings_BoatListingId",
                table: "BoatEnrichmentJobs",
                column: "BoatListingId",
                principalTable: "BoatListings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BoatEnrichmentJobs_Boats_BoatId",
                table: "BoatEnrichmentJobs",
                column: "BoatId",
                principalTable: "Boats",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_BoatEnrichmentJobs_SailboatDataMatches_SelectedMatchId",
                table: "BoatEnrichmentJobs",
                column: "SelectedMatchId",
                principalTable: "SailboatDataMatches",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExtractionPipelineCaptures_ScraperConfigurations_ScraperConfigurationId",
                table: "ExtractionPipelineCaptures");

            migrationBuilder.DropForeignKey(
                name: "FK_ScraperRuns_ScraperConfigurations_ScraperConfigurationId",
                table: "ScraperRuns");

            migrationBuilder.DropForeignKey(
                name: "FK_ExtractionPipelineCaptures_ScraperRuns_ScraperRunId",
                table: "ExtractionPipelineCaptures");

            migrationBuilder.DropForeignKey(
                name: "FK_BoatListings_Users_ApprovedByUserId",
                table: "BoatListings");

            migrationBuilder.DropForeignKey(
                name: "FK_BoatListings_Users_SubmittedByUserId",
                table: "BoatListings");

            migrationBuilder.DropForeignKey(
                name: "FK_Boats_Users_ApprovedByUserId",
                table: "Boats");

            migrationBuilder.DropForeignKey(
                name: "FK_Boats_Users_SubmittedByUserId",
                table: "Boats");

            migrationBuilder.DropForeignKey(
                name: "FK_SailboatDataMatches_BoatEnrichmentJobs_BoatEnrichmentJobId",
                table: "SailboatDataMatches");

            migrationBuilder.DropTable(
                name: "AdaptiveLearningConfigurations");

            migrationBuilder.DropTable(
                name: "AdaptiveLearningRules");

            migrationBuilder.DropTable(
                name: "AdminAudit");

            migrationBuilder.DropTable(
                name: "AlertHistory");

            migrationBuilder.DropTable(
                name: "AlertPollingConfigurations");

            migrationBuilder.DropTable(
                name: "AlertSubscriptionAudits");

            migrationBuilder.DropTable(
                name: "AntiBotConfigurations");

            migrationBuilder.DropTable(
                name: "ApiRateLimits");

            migrationBuilder.DropTable(
                name: "ApiUsageLogs");

            migrationBuilder.DropTable(
                name: "ApprovedBoatMappings");

            migrationBuilder.DropTable(
                name: "ArchivedSemanticAnalysisResults");

            migrationBuilder.DropTable(
                name: "Atlas_AuthoringJobs");

            migrationBuilder.DropTable(
                name: "Atlas_QuizQuestions");

            migrationBuilder.DropTable(
                name: "Atlas_UserCodexEntryStates");

            migrationBuilder.DropTable(
                name: "Atlas_UserFamousVoyageVisits");

            migrationBuilder.DropTable(
                name: "Atlas_UserGlossaryTermStates");

            migrationBuilder.DropTable(
                name: "Atlas_UserHistoricalPortVisits");

            migrationBuilder.DropTable(
                name: "Atlas_UserLabStates");

            migrationBuilder.DropTable(
                name: "Atlas_UserProgress");

            migrationBuilder.DropTable(
                name: "Atlas_VoyageWaypoints");

            migrationBuilder.DropTable(
                name: "AuditLogs");

            migrationBuilder.DropTable(
                name: "AuthenticationConfigurations");

            migrationBuilder.DropTable(
                name: "BlueWaterRatings");

            migrationBuilder.DropTable(
                name: "BoatDocuments");

            migrationBuilder.DropTable(
                name: "BoatHistoryEntries");

            migrationBuilder.DropTable(
                name: "BoatImages");

            migrationBuilder.DropTable(
                name: "BoatSimilarityScores");

            migrationBuilder.DropTable(
                name: "BrokerInquiries");

            migrationBuilder.DropTable(
                name: "BrokerReviews");

            migrationBuilder.DropTable(
                name: "CacheConfigurations");

            migrationBuilder.DropTable(
                name: "CleaningRules");

            migrationBuilder.DropTable(
                name: "DailyMetrics");

            migrationBuilder.DropTable(
                name: "DataQualityAssessments");

            migrationBuilder.DropTable(
                name: "DataQualityIssues");

            migrationBuilder.DropTable(
                name: "DataQualityMetrics");

            migrationBuilder.DropTable(
                name: "DataQualityReports");

            migrationBuilder.DropTable(
                name: "DomainStrategyCaches");

            migrationBuilder.DropTable(
                name: "EnumMappings");

            migrationBuilder.DropTable(
                name: "ExperimentResults");

            migrationBuilder.DropTable(
                name: "ExternalServiceConfigurations");

            migrationBuilder.DropTable(
                name: "ExtractedElements");

            migrationBuilder.DropTable(
                name: "ExtractionFeedbacks");

            migrationBuilder.DropTable(
                name: "ExtractionPipelineConfigurations");

            migrationBuilder.DropTable(
                name: "ExtractionPipelineSteps");

            migrationBuilder.DropTable(
                name: "ExtractionRules");

            migrationBuilder.DropTable(
                name: "FieldSchemas");

            migrationBuilder.DropTable(
                name: "FinancingInquiries");

            migrationBuilder.DropTable(
                name: "FixturePipelineRuns");

            migrationBuilder.DropTable(
                name: "GeographicMarketIntelligence");

            migrationBuilder.DropTable(
                name: "ImageProcessingConfigurations");

            migrationBuilder.DropTable(
                name: "InsuranceRecords");

            migrationBuilder.DropTable(
                name: "JobExecutionConfigurations");

            migrationBuilder.DropTable(
                name: "LearningMetrics");

            migrationBuilder.DropTable(
                name: "LienRecords");

            migrationBuilder.DropTable(
                name: "ListingImages");

            migrationBuilder.DropTable(
                name: "ListingMetrics");

            migrationBuilder.DropTable(
                name: "LlmConfigurations");

            migrationBuilder.DropTable(
                name: "LlmProviderModels");

            migrationBuilder.DropTable(
                name: "LlmRequestLogs");

            migrationBuilder.DropTable(
                name: "LlmServerHealthLogs");

            migrationBuilder.DropTable(
                name: "LlmServerModelConfigs");

            migrationBuilder.DropTable(
                name: "LlmTemplateMetrics");

            migrationBuilder.DropTable(
                name: "LlmTemplateRefinements");

            migrationBuilder.DropTable(
                name: "LlmTemplateValidationResults");

            migrationBuilder.DropTable(
                name: "LoginLocations");

            migrationBuilder.DropTable(
                name: "LogIntegrityHashes");

            migrationBuilder.DropTable(
                name: "MaintenanceRecords");

            migrationBuilder.DropTable(
                name: "MaintenanceSchedules");

            migrationBuilder.DropTable(
                name: "ManagedGpuAllocations");

            migrationBuilder.DropTable(
                name: "MarketAnalysisConfigurations");

            migrationBuilder.DropTable(
                name: "MarketComparables");

            migrationBuilder.DropTable(
                name: "MarketSegmentResults");

            migrationBuilder.DropTable(
                name: "MarketTrends");

            migrationBuilder.DropTable(
                name: "ModelComparisonResults");

            migrationBuilder.DropTable(
                name: "ModelFileEnginePresences");

            migrationBuilder.DropTable(
                name: "ModelPredictions");

            migrationBuilder.DropTable(
                name: "ModelTypeRoutes");

            migrationBuilder.DropTable(
                name: "NotificationDeliveries");

            migrationBuilder.DropTable(
                name: "NotificationPreferences");

            migrationBuilder.DropTable(
                name: "NotificationSettings");

            migrationBuilder.DropTable(
                name: "NotificationTemplates");

            migrationBuilder.DropTable(
                name: "OAuthConfigurations");

            migrationBuilder.DropTable(
                name: "OptimizedTrips");

            migrationBuilder.DropTable(
                name: "OwnershipRecords");

            migrationBuilder.DropTable(
                name: "PatternRecognitionResults");

            migrationBuilder.DropTable(
                name: "PaymentRecords");

            migrationBuilder.DropTable(
                name: "PriceHistory");

            migrationBuilder.DropTable(
                name: "PromotedFixtures");

            migrationBuilder.DropTable(
                name: "PushNotificationConfigurations");

            migrationBuilder.DropTable(
                name: "PushSubscriptions");

            migrationBuilder.DropTable(
                name: "QualityThresholdsConfigurations");

            migrationBuilder.DropTable(
                name: "RegistrationRecords");

            migrationBuilder.DropTable(
                name: "ResilienceConfigurations");

            migrationBuilder.DropTable(
                name: "RevokedTokens");

            migrationBuilder.DropTable(
                name: "SafetyComplianceReports");

            migrationBuilder.DropTable(
                name: "SavedSearches");

            migrationBuilder.DropTable(
                name: "ScheduleAnalytics");

            migrationBuilder.DropTable(
                name: "ScheduleConflicts");

            migrationBuilder.DropTable(
                name: "ScheduledJobExecutions");

            migrationBuilder.DropTable(
                name: "ScraperActivityLogs");

            migrationBuilder.DropTable(
                name: "ScraperServiceConfigurations");

            migrationBuilder.DropTable(
                name: "ScraperStatistics");

            migrationBuilder.DropTable(
                name: "ScraperTemplateParameters");

            migrationBuilder.DropTable(
                name: "ScrapingBehaviorConfigurations");

            migrationBuilder.DropTable(
                name: "ScrapingJobs");

            migrationBuilder.DropTable(
                name: "SearchActivities");

            migrationBuilder.DropTable(
                name: "SearchAnalytics");

            migrationBuilder.DropTable(
                name: "SemanticClusterItems");

            migrationBuilder.DropTable(
                name: "SemanticSearchEvents");

            migrationBuilder.DropTable(
                name: "ServiceUrlConfigurations");

            migrationBuilder.DropTable(
                name: "ShowingRequests");

            migrationBuilder.DropTable(
                name: "SignalRConfigurations");

            migrationBuilder.DropTable(
                name: "SiteProfiles");

            migrationBuilder.DropTable(
                name: "SubscriptionHistories");

            migrationBuilder.DropTable(
                name: "SurveyReports");

            migrationBuilder.DropTable(
                name: "SurveyRequests");

            migrationBuilder.DropTable(
                name: "SystemSettings");

            migrationBuilder.DropTable(
                name: "SystemSettingsHistory");

            migrationBuilder.DropTable(
                name: "ToolCallingConfigurations");

            migrationBuilder.DropTable(
                name: "TravelAnalysis");

            migrationBuilder.DropTable(
                name: "TravelPlans");

            migrationBuilder.DropTable(
                name: "UrlClassificationPatterns");

            migrationBuilder.DropTable(
                name: "UrlExclusionRules");

            migrationBuilder.DropTable(
                name: "UserBoatViews");

            migrationBuilder.DropTable(
                name: "UserDevices");

            migrationBuilder.DropTable(
                name: "UserFavoriteBoats");

            migrationBuilder.DropTable(
                name: "UserFavorites");

            migrationBuilder.DropTable(
                name: "UserInteractionRecords");

            migrationBuilder.DropTable(
                name: "UserInteractions");

            migrationBuilder.DropTable(
                name: "UserLocationPreferences");

            migrationBuilder.DropTable(
                name: "UserPaymentMethods");

            migrationBuilder.DropTable(
                name: "UserPreferences");

            migrationBuilder.DropTable(
                name: "UserPreferencesEntity");

            migrationBuilder.DropTable(
                name: "UserRejections");

            migrationBuilder.DropTable(
                name: "UserSimilarityScores");

            migrationBuilder.DropTable(
                name: "VoyageSnapshots");

            migrationBuilder.DropTable(
                name: "WebsiteAnalysisLlmTemplates");

            migrationBuilder.DropTable(
                name: "WebsiteFieldMappings");

            migrationBuilder.DropTable(
                name: "ScraperAlerts");

            migrationBuilder.DropTable(
                name: "Atlas_Quizzes");

            migrationBuilder.DropTable(
                name: "Atlas_GlossaryTerms");

            migrationBuilder.DropTable(
                name: "Atlas_HistoricalPorts");

            migrationBuilder.DropTable(
                name: "Atlas_FamousVoyages");

            migrationBuilder.DropTable(
                name: "ProxyProviderConfigurations");

            migrationBuilder.DropTable(
                name: "ExperimentAssignments");

            migrationBuilder.DropTable(
                name: "AdaptiveLearningResults");

            migrationBuilder.DropTable(
                name: "ExtractionReviews");

            migrationBuilder.DropTable(
                name: "EnumMappingGroups");

            migrationBuilder.DropTable(
                name: "ManagedLlmInstances");

            migrationBuilder.DropTable(
                name: "MarketIntelligenceResults");

            migrationBuilder.DropTable(
                name: "LlmUsageRecords");

            migrationBuilder.DropTable(
                name: "ModelComparisonRuns");

            migrationBuilder.DropTable(
                name: "DigestBatches");

            migrationBuilder.DropTable(
                name: "NotificationEvents");

            migrationBuilder.DropTable(
                name: "OwnershipHistories");

            migrationBuilder.DropTable(
                name: "ScheduledJobs");

            migrationBuilder.DropTable(
                name: "UserSessions");

            migrationBuilder.DropTable(
                name: "SemanticClusters");

            migrationBuilder.DropTable(
                name: "ExtractionTemplates");

            migrationBuilder.DropTable(
                name: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "SemanticRecommendationItems");

            migrationBuilder.DropTable(
                name: "WebsiteAnalyses");

            migrationBuilder.DropTable(
                name: "Atlas_CodexEntries");

            migrationBuilder.DropTable(
                name: "ExperimentVariants");

            migrationBuilder.DropTable(
                name: "DockerEngines");

            migrationBuilder.DropTable(
                name: "LlmModelFiles");

            migrationBuilder.DropTable(
                name: "LlmServers");

            migrationBuilder.DropTable(
                name: "DomReplayCaptures");

            migrationBuilder.DropTable(
                name: "AlertSubscriptions");

            migrationBuilder.DropTable(
                name: "CatalogDomainEvents");

            migrationBuilder.DropTable(
                name: "ScheduleTemplates");

            migrationBuilder.DropTable(
                name: "PromptTemplates");

            migrationBuilder.DropTable(
                name: "TruncationPolicies");

            migrationBuilder.DropTable(
                name: "SemanticRecommendationResults");

            migrationBuilder.DropTable(
                name: "Atlas_InteractiveLabs");

            migrationBuilder.DropTable(
                name: "Atlas_Topics");

            migrationBuilder.DropTable(
                name: "ExperimentConfigurations");

            migrationBuilder.DropTable(
                name: "LlmProviders");

            migrationBuilder.DropTable(
                name: "ContentTypes");

            migrationBuilder.DropTable(
                name: "SemanticAnalysisResults");

            migrationBuilder.DropTable(
                name: "Atlas_Pillars");

            migrationBuilder.DropTable(
                name: "ScraperConfigurations");

            migrationBuilder.DropTable(
                name: "LlmGeneratedTemplates");

            migrationBuilder.DropTable(
                name: "ScraperTemplates");

            migrationBuilder.DropTable(
                name: "ScraperRuns");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "BoatEnrichmentJobs");

            migrationBuilder.DropTable(
                name: "BoatListings");

            migrationBuilder.DropTable(
                name: "Boats");

            migrationBuilder.DropTable(
                name: "Brokers");

            migrationBuilder.DropTable(
                name: "ExtractionPipelineCaptures");

            migrationBuilder.DropTable(
                name: "Marinas");

            migrationBuilder.DropTable(
                name: "SailboatDataMatches");

            migrationBuilder.DropTable(
                name: "GeographicRegions");

            migrationBuilder.DropTable(
                name: "SailboatDataDomCaptures");
        }
    }
}
