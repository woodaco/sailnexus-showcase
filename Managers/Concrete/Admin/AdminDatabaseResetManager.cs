using System.Text.Json;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Admin;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models;
using SailNexus.Models.Auth;
using SailNexus.Services.Configuration;
using SailNexus.Services.Integration;

namespace SailNexus.Managers.Concrete.Admin;

/// <summary>
/// Destructive reset / reseed manager. Drops databases, reseeds boat data,
/// updates scraper configurations, and orchestrates the full post-reset
/// configuration roll-forward (LLM auto-config, templates, system jobs,
/// Python config reload).
/// </summary>
public class AdminDatabaseResetManager : IAdminDatabaseResetManager
{
    private readonly SailboatNexusContext _context;
    private readonly IdentityContext _identityContext;
    private readonly BoatSeeder _boatSeeder;
    private readonly ScraperDataSeeder _scraperSeeder;
    private readonly ICacheService _cacheService;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IConfiguration _configuration;
    private readonly IAdminAuditWriter _adminAuditWriter;
    private readonly IHealthManager _healthManager;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ILlmServerRegistrationService _llmServerRegistration;
    private readonly ILlmModelAutoConfigurator _llmAutoConfigurator;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly SystemJobSeeder _systemJobSeeder;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AdminDatabaseResetManager> _logger;

    public AdminDatabaseResetManager(
        SailboatNexusContext context,
        IdentityContext identityContext,
        BoatSeeder boatSeeder,
        ScraperDataSeeder scraperSeeder,
        ICacheService cacheService,
        IPythonScraperHttpClient pythonClient,
        IConfiguration configuration,
        IAdminAuditWriter adminAuditWriter,
        IHealthManager healthManager,
        IDatabaseConfigurationProvider configProvider,
        ILlmServerRegistrationService llmServerRegistration,
        ILlmModelAutoConfigurator llmAutoConfigurator,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        SystemJobSeeder systemJobSeeder,
        IHttpClientFactory httpClientFactory,
        ILogger<AdminDatabaseResetManager> logger)
    {
        _context = context;
        _identityContext = identityContext;
        _boatSeeder = boatSeeder;
        _scraperSeeder = scraperSeeder;
        _cacheService = cacheService;
        _pythonClient = pythonClient;
        _configuration = configuration;
        _adminAuditWriter = adminAuditWriter;
        _healthManager = healthManager;
        _configProvider = configProvider;
        _llmServerRegistration = llmServerRegistration;
        _llmAutoConfigurator = llmAutoConfigurator;
        _userManager = userManager;
        _roleManager = roleManager;
        _systemJobSeeder = systemJobSeeder;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>
    /// Drops a database using a direct connection to master, avoiding deadlocks.
    /// </summary>
    private async Task ForceDropDatabaseAsync(DbContext context)
    {
        var connectionString = context.Database.GetConnectionString();
        if (string.IsNullOrEmpty(connectionString))
        {
            await context.Database.EnsureDeletedAsync();
            return;
        }

        var builder = new SqlConnectionStringBuilder(connectionString);
        var dbName = builder.InitialCatalog;

        if (string.IsNullOrEmpty(dbName))
        {
            await context.Database.EnsureDeletedAsync();
            return;
        }

        SqlConnection.ClearAllPools();
        builder.InitialCatalog = "master";

        await using var masterConnection = new SqlConnection(builder.ConnectionString);
        await masterConnection.OpenAsync();

        await using var cmd = masterConnection.CreateCommand();
        cmd.CommandTimeout = 60;
        var escapedName = dbName.Replace("'", "''");
        cmd.CommandText = $@"
            IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'{escapedName}')
            BEGIN
                DECLARE @kill varchar(max) = '';
                SELECT @kill = @kill + 'KILL ' + CONVERT(varchar(5), session_id) + ';'
                FROM sys.dm_exec_sessions
                WHERE database_id = DB_ID(N'{escapedName}')
                  AND session_id <> @@SPID;
                EXEC(@kill);

                ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{dbName}];
            END";
        await cmd.ExecuteNonQueryAsync();

        _logger.LogInformation("Database {DatabaseName} dropped via master connection", dbName);
    }

    /// <inheritdoc />
    public async Task<DatabaseResetResultDto> ResetAllDatabasesAsync(
        string userId,
        string userEmail,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct = default)
    {
        var resetDetails = new Dictionary<string, ResetComponentResultDto>();

        _logger.LogWarning("RESETTING ENTIRE SYSTEM - All data will be lost!");

        var pythonResetResult = await ResetPythonServiceDataAsync();
        resetDetails["pythonService"] = new ResetComponentResultDto
        {
            Success = pythonResetResult.GetValueOrDefault("success", false) is bool success && success,
            Message = pythonResetResult.GetValueOrDefault("details")?.ToString(),
            Error = pythonResetResult.GetValueOrDefault("error")?.ToString()
        };
        _logger.LogInformation("Python service data reset: {Result}", resetDetails["pythonService"].Success);

        try
        {
            await _cacheService.FlushDatabaseAsync();
            resetDetails["redisCache"] = new ResetComponentResultDto { Success = true };
            _logger.LogInformation("Redis cache cleared");
        }
        catch (Exception ex)
        {
            resetDetails["redisCache"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
            _logger.LogWarning(ex, "Failed to clear Redis cache");
        }

        await ForceDropDatabaseAsync(_context);
        await _context.Database.MigrateAsync(ct);
        resetDetails["mainDatabase"] = new ResetComponentResultDto { Success = true };
        _logger.LogInformation("Main database reset complete");

        await ForceDropDatabaseAsync(_identityContext);
        await _identityContext.Database.MigrateAsync(ct);
        resetDetails["identityDatabase"] = new ResetComponentResultDto { Success = true };
        _logger.LogInformation("Identity database reset complete");

        try
        {
            await SeedIdentityDataAsync();
            resetDetails["identitySeeding"] = new ResetComponentResultDto { Success = true };
            _logger.LogInformation("Identity data re-seeded (roles + admin user)");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to re-seed identity data - login will not work until app restart");
            resetDetails["identitySeeding"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            if (!string.IsNullOrEmpty(connectionString))
            {
                var storage = new SqlServerStorage(connectionString, new SqlServerStorageOptions
                {
                    PrepareSchemaIfNecessary = true,
                    SchemaName = "HangFire"
                });
                using var connection = storage.GetConnection();
                _logger.LogInformation("Hangfire schema recreated successfully");
            }
            resetDetails["hangfireSchema"] = new ResetComponentResultDto { Success = true };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not recreate Hangfire schema - it will be created on next job scheduling");
            resetDetails["hangfireSchema"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            await ConfigurationSeeder.SeedAllConfigurationAsync(_context, _configuration, _logger);
            _configProvider.InvalidateCache();
            resetDetails["configuration"] = new ResetComponentResultDto { Success = true };
            _logger.LogInformation("Configuration seeded and cache invalidated (LLM servers, service URLs, etc.)");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to seed configuration - LLM features may not work");
            resetDetails["configuration"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            var registrationResult = await _llmServerRegistration.TestServersAndRegisterModelsAsync();
            _logger.LogInformation(
                "LLM server testing after reset: {Reachable}/{Total} server(s) reachable, {Models} model(s) registered",
                registrationResult.ReachableServers, registrationResult.TotalServers, registrationResult.ModelsRegistered);

            var autoConfigResult = await _llmAutoConfigurator.AutoConfigureAsync(forceUpdate: true);
            _logger.LogInformation(
                "LLM auto-configured after reset: Text={TextModel}, Embedding={EmbeddingModel}",
                autoConfigResult.SelectedTextModel ?? "none", autoConfigResult.SelectedEmbeddingModel ?? "none");

            resetDetails["llmAutoConfig"] = new ResetComponentResultDto { Success = true, Message = $"{registrationResult.ModelsRegistered} models registered" };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LLM auto-configuration failed after reset - LLM features may not work correctly");
            resetDetails["llmAutoConfig"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            await DbSeeder.SeedScraperTemplatesAsync(_context);
            await DbSeeder.SeedLlmTemplatesAsync(_context);
            resetDetails["templates"] = new ResetComponentResultDto { Success = true };
            _logger.LogInformation("Built-in scraper and LLM templates seeded");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to seed templates");
            resetDetails["templates"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            await _scraperSeeder.SeedAsync();
            await _boatSeeder.SeedBoatsAsync();
            await _systemJobSeeder.SeedSystemJobsAsync();
            resetDetails["seeding"] = new ResetComponentResultDto { Success = true, Message = "Scrapers, boats, system jobs seeded" };
            _logger.LogInformation("Fresh data seeded (scrapers, boats, system jobs)");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to seed scrapers/boats/system jobs after reset");
            resetDetails["seeding"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            var reloadResult = await ReloadPythonServiceConfigAsync();
            var reloadSuccess = reloadResult.GetValueOrDefault("success", false) is true;
            resetDetails["pythonConfigReload"] = new ResetComponentResultDto
            {
                Success = reloadSuccess,
                Message = "Python service configuration reloaded"
            };
            _logger.LogInformation("Python service configuration reloaded");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not reload Python service config - it will reload on next request");
            resetDetails["pythonConfigReload"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        await _adminAuditWriter.LogAdminActionAsync(
            userId,
            userEmail,
            "DatabaseResetAll",
            "Database",
            null,
            "Complete system reset: SQL databases, Redis cache, and Python service data",
            ipAddress: ipAddress,
            userAgent: userAgent,
            isSuccessful: true);

        return new DatabaseResetResultDto
        {
            Success = true,
            Message = "System reset complete (SQL, Redis, Qdrant, patterns, seed data).",
            Timestamp = DateTime.UtcNow,
            Details = resetDetails
        };
    }

    /// <inheritdoc />
    public async Task<DatabaseResetResultDto> ResetMainDatabaseAsync(CancellationToken ct = default)
    {
        var resetDetails = new Dictionary<string, ResetComponentResultDto>();

        _logger.LogWarning("RESETTING MAIN DATABASE - All application data will be lost (users preserved)!");

        var pythonResetResult = await ResetPythonServiceDataAsync();
        resetDetails["pythonService"] = new ResetComponentResultDto
        {
            Success = pythonResetResult.GetValueOrDefault("success", false) is bool success && success,
            Message = pythonResetResult.GetValueOrDefault("details")?.ToString(),
            Error = pythonResetResult.GetValueOrDefault("error")?.ToString()
        };

        try
        {
            await _cacheService.FlushDatabaseAsync();
            resetDetails["redisCache"] = new ResetComponentResultDto { Success = true };
            _logger.LogInformation("Redis cache cleared");
        }
        catch (Exception ex)
        {
            resetDetails["redisCache"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
            _logger.LogWarning(ex, "Failed to clear Redis cache");
        }

        await ForceDropDatabaseAsync(_context);
        await _context.Database.MigrateAsync(ct);
        resetDetails["mainDatabase"] = new ResetComponentResultDto { Success = true };
        _logger.LogInformation("Main database reset complete");

        try
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            if (!string.IsNullOrEmpty(connectionString))
            {
                var storage = new SqlServerStorage(connectionString, new SqlServerStorageOptions
                {
                    PrepareSchemaIfNecessary = true,
                    SchemaName = "HangFire"
                });
                using var connection = storage.GetConnection();
                _logger.LogInformation("Hangfire schema recreated successfully");
            }
            resetDetails["hangfireSchema"] = new ResetComponentResultDto { Success = true };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not recreate Hangfire schema - it will be created on next job scheduling");
            resetDetails["hangfireSchema"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            await ConfigurationSeeder.SeedAllConfigurationAsync(_context, _configuration, _logger);
            _configProvider.InvalidateCache();
            resetDetails["configuration"] = new ResetComponentResultDto { Success = true };
            _logger.LogInformation("Configuration seeded and cache invalidated (LLM servers, service URLs, etc.)");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to seed configuration - LLM features may not work");
            resetDetails["configuration"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            var registrationResult = await _llmServerRegistration.TestServersAndRegisterModelsAsync();
            _logger.LogInformation(
                "LLM server testing after reset: {Reachable}/{Total} server(s) reachable, {Models} model(s) registered",
                registrationResult.ReachableServers, registrationResult.TotalServers, registrationResult.ModelsRegistered);

            var autoConfigResult = await _llmAutoConfigurator.AutoConfigureAsync(forceUpdate: true);
            _logger.LogInformation(
                "LLM auto-configured after reset: Text={TextModel}, Embedding={EmbeddingModel}",
                autoConfigResult.SelectedTextModel ?? "none", autoConfigResult.SelectedEmbeddingModel ?? "none");

            resetDetails["llmAutoConfig"] = new ResetComponentResultDto { Success = true, Message = $"{registrationResult.ModelsRegistered} models registered" };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LLM auto-configuration failed after reset - LLM features may not work correctly");
            resetDetails["llmAutoConfig"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            await DbSeeder.SeedScraperTemplatesAsync(_context);
            await DbSeeder.SeedLlmTemplatesAsync(_context);
            resetDetails["templates"] = new ResetComponentResultDto { Success = true };
            _logger.LogInformation("Built-in scraper and LLM templates seeded");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to seed templates");
            resetDetails["templates"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            await _scraperSeeder.SeedAsync();
            await _boatSeeder.SeedBoatsAsync();
            await _systemJobSeeder.SeedSystemJobsAsync();
            resetDetails["seeding"] = new ResetComponentResultDto { Success = true, Message = "Scrapers, boats, system jobs seeded" };
            _logger.LogInformation("Fresh data seeded (scrapers, boats, system jobs)");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to seed scrapers/boats/system jobs after reset");
            resetDetails["seeding"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            var reloadResult = await ReloadPythonServiceConfigAsync();
            var reloadSuccess = reloadResult.GetValueOrDefault("success", false) is true;
            resetDetails["pythonConfigReload"] = new ResetComponentResultDto
            {
                Success = reloadSuccess,
                Message = "Python service configuration reloaded"
            };
            _logger.LogInformation("Python service configuration reloaded");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not reload Python service config - it will reload on next request");
            resetDetails["pythonConfigReload"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        try
        {
            // W2-2: refresh tokens live in RefreshTokenRecords. Reset
            // invalidates every active row (kept rows are needed for audit
            // forensics; only ConsumedAt+RevokedAt+ReplacedById are nulls).
            var now = DateTime.UtcNow;
            var revoked = await _identityContext.RefreshTokenRecords
                .Where(r => r.ConsumedAt == null && r.RevokedAt == null)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(r => r.RevokedAt, now)
                    .SetProperty(r => r.RevokedReason, "admin_database_reset"), ct);
            resetDetails["sessionInvalidation"] = new ResetComponentResultDto { Success = true, Message = $"Revoked {revoked} active refresh tokens — all sessions invalidated" };
            _logger.LogInformation("All user refresh tokens revoked - {Count} sessions invalidated", revoked);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to invalidate user sessions");
            resetDetails["sessionInvalidation"] = new ResetComponentResultDto { Success = false, Error = ex.Message };
        }

        return new DatabaseResetResultDto
        {
            Success = true,
            Message = "Main database reset with fresh data (SQL, Redis, Qdrant cleared; users preserved)",
            Timestamp = DateTime.UtcNow,
            Details = resetDetails
        };
    }

    /// <inheritdoc />
    public async Task<BoatReseedResultDto> ReseedBoatsAsync(CancellationToken ct = default)
    {
        var clearedCounts = new Dictionary<string, int>();

        _logger.LogInformation("Clearing and reseeding boat data...");

        // PHASE 1: Restrict FK to BoatListings
        _logger.LogInformation("Phase 1: Clearing tables with Restrict FK to BoatListings...");

        clearedCounts["UserFavorites"] = await _context.UserFavorites.CountAsync(ct);
        _context.UserFavorites.RemoveRange(_context.UserFavorites);

        clearedCounts["UserFavoriteBoats"] = await _context.UserFavoriteBoats.CountAsync(ct);
        _context.UserFavoriteBoats.RemoveRange(_context.UserFavoriteBoats);

        clearedCounts["TravelAnalysis"] = await _context.TravelAnalysis.CountAsync(ct);
        _context.TravelAnalysis.RemoveRange(_context.TravelAnalysis);

        clearedCounts["BoatSimilarityScores"] = await _context.BoatSimilarityScores.CountAsync(ct);
        _context.BoatSimilarityScores.RemoveRange(_context.BoatSimilarityScores);

        clearedCounts["MarketComparables"] = await _context.MarketComparables.CountAsync(ct);
        _context.MarketComparables.RemoveRange(_context.MarketComparables);

        clearedCounts["SemanticRecommendationItems"] = await _context.SemanticRecommendationItems.CountAsync(ct);
        _context.SemanticRecommendationItems.RemoveRange(_context.SemanticRecommendationItems);

        clearedCounts["SemanticClusterItems"] = await _context.SemanticClusterItems.CountAsync(ct);
        _context.SemanticClusterItems.RemoveRange(_context.SemanticClusterItems);

        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Phase 1 complete: Cleared {Count} Restrict FK records", clearedCounts.Values.Sum());

        // PHASE 2: SemanticAnalysisResults + relatives
        _logger.LogInformation("Phase 2: Clearing semantic intelligence tables...");

        clearedCounts["PatternRecognitionResults"] = await _context.PatternRecognitionResults.CountAsync(ct);
        _context.PatternRecognitionResults.RemoveRange(_context.PatternRecognitionResults);

        clearedCounts["SemanticClusters"] = await _context.SemanticClusters.CountAsync(ct);
        _context.SemanticClusters.RemoveRange(_context.SemanticClusters);

        clearedCounts["ArchivedSemanticAnalysisResults"] = await _context.ArchivedSemanticAnalysisResults.CountAsync(ct);
        _context.ArchivedSemanticAnalysisResults.RemoveRange(_context.ArchivedSemanticAnalysisResults);

        clearedCounts["SemanticAnalysisResults"] = await _context.SemanticAnalysisResults.CountAsync(ct);
        _context.SemanticAnalysisResults.RemoveRange(_context.SemanticAnalysisResults);

        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Phase 2 complete: Cleared semantic intelligence records");

        // PHASE 3: SemanticRecommendationResults (parent of items)
        _logger.LogInformation("Phase 3: Clearing recommendation results...");

        clearedCounts["SemanticRecommendationResults"] = await _context.SemanticRecommendationResults.CountAsync(ct);
        _context.SemanticRecommendationResults.RemoveRange(_context.SemanticRecommendationResults);

        clearedCounts["MarketIntelligenceResults"] = await _context.MarketIntelligenceResults.CountAsync(ct);
        _context.MarketIntelligenceResults.RemoveRange(_context.MarketIntelligenceResults);

        clearedCounts["MarketSegmentResults"] = await _context.MarketSegmentResults.CountAsync(ct);
        _context.MarketSegmentResults.RemoveRange(_context.MarketSegmentResults);

        clearedCounts["MarketTrends"] = await _context.MarketTrends.CountAsync(ct);
        _context.MarketTrends.RemoveRange(_context.MarketTrends);

        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Phase 3 complete: Cleared recommendation/market records");

        // PHASE 4: Additional boat-related tables
        _logger.LogInformation("Phase 4: Clearing additional boat-related tables...");

        clearedCounts["BoatHistoryEntries"] = await _context.BoatHistoryEntries.CountAsync(ct);
        _context.BoatHistoryEntries.RemoveRange(_context.BoatHistoryEntries);

        clearedCounts["DataQualityIssues"] = await _context.DataQualityIssues.CountAsync(ct);
        _context.DataQualityIssues.RemoveRange(_context.DataQualityIssues);

        clearedCounts["ExtractionFeedbacks"] = await _context.ExtractionFeedbacks.CountAsync(ct);
        _context.ExtractionFeedbacks.RemoveRange(_context.ExtractionFeedbacks);

        clearedCounts["AdaptiveLearningResults"] = await _context.AdaptiveLearningResults.CountAsync(ct);
        _context.AdaptiveLearningResults.RemoveRange(_context.AdaptiveLearningResults);

        clearedCounts["GeographicMarketIntelligence"] = await _context.GeographicMarketIntelligence.CountAsync(ct);
        _context.GeographicMarketIntelligence.RemoveRange(_context.GeographicMarketIntelligence);

        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Phase 4 complete: Cleared additional boat-related records");

        // PHASE 5: Delete BoatListings (Cascade handles the rest)
        _logger.LogInformation("Phase 5: Deleting boat listings (cascade will handle related tables)...");

        var boatCount = await _context.BoatListings.CountAsync(ct);
        _context.BoatListings.RemoveRange(_context.BoatListings);
        clearedCounts["BoatListings"] = boatCount;

        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Phase 5 complete: Deleted {Count} boat listings", boatCount);

        // PHASE 6: Reseed
        _logger.LogInformation("Phase 6: Reseeding boat data from extracted seed data...");
        await _boatSeeder.SeedBoatsAsync();

        var newBoatCount = await _context.BoatListings.CountAsync(ct);
        _logger.LogInformation("Phase 6 complete: Seeded {Count} new boat listings", newBoatCount);

        var totalCleared = clearedCounts.Values.Sum();
        return new BoatReseedResultDto
        {
            Success = true,
            Message = $"Boat data cleared ({totalCleared} records) and reseeded ({newBoatCount} boats)",
            ClearedCounts = clearedCounts,
            NewBoatCount = newBoatCount,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <inheritdoc />
    public async Task<int> UpdateScraperConfigsAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Updating existing scraper configurations with complete settings...");

        await _scraperSeeder.UpdateExistingScrapersWithFullConfigAsync();

        var scrapersCount = await _context.ScraperConfigurations.CountAsync(ct);
        _logger.LogInformation("Updated {Count} scrapers with complete configuration", scrapersCount);

        return scrapersCount;
    }

    /// <summary>
    /// Tells the Python service to reload its configuration. CRITICAL after a
    /// database reset so it picks up new LlmServer IDs.
    /// </summary>
    private async Task<Dictionary<string, object>> ReloadPythonServiceConfigAsync()
    {
        var result = new Dictionary<string, object>();

        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(30));

            var reloadUrl = _pythonClient.BuildUrl("/api/v1/admin/config/reload");
            _logger.LogInformation("Sending config reload request to Python service at {Url}", reloadUrl);

            var response = await client.PostAsync(reloadUrl, null);

            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync();
                result["success"] = true;
                result["details"] = responseBody;
                _logger.LogInformation("Python service config reload successful");
            }
            else
            {
                result["success"] = false;
                result["error"] = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}";
                result["responseBody"] = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Python service config reload returned {StatusCode}", response.StatusCode);
            }
        }
        catch (HttpRequestException ex)
        {
            result["success"] = false;
            result["error"] = $"Could not connect to Python service: {ex.Message}";
            _logger.LogWarning(ex, "Python service not available for config reload");
        }
        catch (TaskCanceledException ex)
        {
            result["success"] = false;
            result["error"] = "Request timed out";
            _logger.LogWarning(ex, "Python service config reload timed out");
        }
        catch (Exception ex)
        {
            result["success"] = false;
            result["error"] = ex.Message;
            _logger.LogError(ex, "Error reloading Python service config");
        }

        return result;
    }

    /// <summary>
    /// Re-seeds identity data after a database reset: roles and default admin user.
    /// Mirrors the logic in Program.cs SeedDefaultAdminUser().
    /// </summary>
    private async Task SeedIdentityDataAsync(CancellationToken cancellationToken = default)
    {
        string[] roles = { "SuperAdmin", "Admin", "Moderator", "User" };
        foreach (var role in roles)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                await _roleManager.CreateAsync(new IdentityRole(role));
                _logger.LogInformation("Created role: {Role}", role);
            }
        }

        var adminEmail = Environment.GetEnvironmentVariable("ADMIN_EMAIL")
            ?? _configuration["DefaultAdmin:Email"]
            ?? _configuration["ADMIN_EMAIL"];
        var adminPassword = Environment.GetEnvironmentVariable("ADMIN_PASSWORD")
            ?? _configuration["DefaultAdmin:Password"]
            ?? _configuration["ADMIN_PASSWORD"];

        if (string.IsNullOrEmpty(adminEmail) || string.IsNullOrEmpty(adminPassword))
        {
            _logger.LogWarning("Admin seeding skipped: ADMIN_EMAIL and ADMIN_PASSWORD environment variables are required");
            return;
        }

        var existingAdmin = await _userManager.FindByEmailAsync(adminEmail);
        if (existingAdmin == null)
        {
            var adminUser = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
            };
            var result = await _userManager.CreateAsync(adminUser, adminPassword);

            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(adminUser, "SuperAdmin");

                var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == adminUser.Id, cancellationToken);
                if (existingUser == null)
                {
                    var user = new User
                    {
                        AspNetUserId = adminUser.Id,
                        Email = adminEmail,
                        FirstName = "Admin",
                        LastName = "User",
                        IsActive = true,
                        CreatedDate = DateTime.UtcNow,
                        LastSyncedDate = DateTime.UtcNow
                    };
                    _context.Users.Add(user);
                    await _context.SaveChangesAsync(cancellationToken);
                    _logger.LogInformation("User record created in main database for: {Email}", adminEmail);
                }

                _logger.LogInformation("Admin user created: {Email}", adminEmail);
            }
            else
            {
                _logger.LogError("Failed to create default admin user: {Errors}",
                    string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    /// <summary>
    /// Reset Python service data (Qdrant, Redis, patterns). Falls back to
    /// clearing Qdrant directly when python-scraper is unreachable.
    /// </summary>
    private async Task<Dictionary<string, object>> ResetPythonServiceDataAsync()
    {
        var result = new Dictionary<string, object>();

        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(60));

            var requestBody = new
            {
                clear_qdrant = true,
                clear_redis = true,
                clear_patterns = true,
                clear_visited_urls = true
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var resetUrl = _pythonClient.BuildUrl("/api/v1/admin/reset");
            _logger.LogInformation("Sending reset request to Python service at {Url}", resetUrl);

            var response = await client.PostAsync(resetUrl, content);

            if (response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync();
                result["success"] = true;
                result["details"] = responseBody;
                _logger.LogInformation("Python service reset successful");
            }
            else
            {
                result["success"] = false;
                result["error"] = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}";
                result["responseBody"] = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Python service reset returned {StatusCode}", response.StatusCode);
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Python service not available for reset — falling back to direct Qdrant clear");
            await FillPythonResetFallbackAsync(result, $"Python unreachable ({ex.Message})");
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Python service reset timed out — falling back to direct Qdrant clear");
            await FillPythonResetFallbackAsync(result, "Python request timed out");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting Python service data — falling back to direct Qdrant clear");
            await FillPythonResetFallbackAsync(result, ex.Message);
        }

        return result;
    }

    private async Task FillPythonResetFallbackAsync(Dictionary<string, object> result, string pythonError)
    {
        var (ok, deleted, qdrantError) = await AdminDatabaseHelpers.ClearQdrantDirectAsync(_healthManager, _httpClientFactory, _logger);
        result["success"] = ok;
        result["pythonError"] = pythonError;
        result["qdrantDirect"] = new { ok, deletedCollections = deleted, error = qdrantError };
        if (!ok)
        {
            result["error"] = $"Python unavailable and direct Qdrant clear failed: {qdrantError ?? "unknown"}";
        }
        else
        {
            result["details"] = $"Python unavailable; {deleted} Qdrant collections cleared directly. Python-side Redis/patterns/visited-URLs NOT cleared.";
        }
    }
}
