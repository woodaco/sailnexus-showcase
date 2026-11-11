using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

public static partial class ConfigurationSeeder
{

    public static async Task SeedLlmConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        // Operator-pinned wire model names (config = source of truth). The
        // active LlmConfiguration drives the `model` field Python sends on
        // every chat/embedding request. External multi-model llama-servers
        // advertise BARE STEMS on /v1/models and reject the managed ".gguf"
        // defaults, so dev/e2e pin these to the stems the server actually
        // serves (e.g. embeddings: "nomic-embed-text-v1.5.Q8_0", not the
        // "nomic-embed-text:latest" default). Applied to BOTH a fresh seed and
        // an existing row so a topology flip takes effect without a DB wipe.
        // Unset keys (prod/BFG) leave the canonical defaults untouched.
        var pinnedTextModel = _configuration?["Llm:LocalServer:Model"];
        // Vision model decoupled from text: gpt-oss (text main) has no mmproj, so
        // image requests must route to a multimodal model (e.g. InternVL3-8B).
        // Falls back to the text model when unset so prod/BFG is unchanged.
        var pinnedVisionModel = _configuration?["Llm:LocalServer:VisionModel"];
        // Text-model fallback for a missing vision pin applies to the FRESH
        // seed only (see below). On the update path a missing/whitespace pin
        // means "leave the stored vision model alone" — folding it into the
        // text model here would clobber an operator's decoupled vision model
        // every time the app restarts without a vision pin configured.
        var pinnedEmbedModel = _configuration?["Llm:EmbeddingServer:Model"];

        var existingConfig = await context.LlmConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
        if (existingConfig != null)
        {
            var changed = false;
            if (!string.IsNullOrWhiteSpace(pinnedEmbedModel) && existingConfig.EmbeddingModelName != pinnedEmbedModel)
            {
                logger?.LogInformation("Realigned LlmConfiguration.EmbeddingModelName '{Old}' → '{New}' (Llm:EmbeddingServer:Model)",
                    existingConfig.EmbeddingModelName, pinnedEmbedModel);
                existingConfig.EmbeddingModelName = pinnedEmbedModel;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(pinnedTextModel) && existingConfig.ModelName != pinnedTextModel)
            {
                logger?.LogInformation("Realigned LlmConfiguration.ModelName '{Old}' → '{New}' (Llm:LocalServer:Model)",
                    existingConfig.ModelName, pinnedTextModel);
                existingConfig.ModelName = pinnedTextModel;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(pinnedVisionModel) && existingConfig.VisionModelName != pinnedVisionModel)
            {
                logger?.LogInformation("Realigned LlmConfiguration.VisionModelName '{Old}' → '{New}' (Llm:LocalServer:VisionModel)",
                    existingConfig.VisionModelName, pinnedVisionModel);
                existingConfig.VisionModelName = pinnedVisionModel;
                changed = true;
            }
            if (changed)
            {
                existingConfig.UpdatedAt = DateTime.UtcNow;
                await context.SaveChangesAsync();
            }
            else
            {
                logger?.LogInformation("LLM configuration already exists (Model={Model}), preserving user settings",
                    existingConfig.ModelName);
            }
            return;
        }

        // Create new configuration using canonical defaults
        // Note: Server URLs are managed via LlmServers table for load balancing
        var llmConfig = LlmDefaults.CreateDefault();
        if (!string.IsNullOrWhiteSpace(pinnedTextModel)) { llmConfig.ModelName = pinnedTextModel; }
        // Fresh seed with no vision pin: fall back to the text model (same as
        // the pre-decoupling behavior, so prod/BFG stays unchanged).
        if (string.IsNullOrWhiteSpace(pinnedVisionModel)) pinnedVisionModel = pinnedTextModel;
        if (!string.IsNullOrWhiteSpace(pinnedVisionModel)) { llmConfig.VisionModelName = pinnedVisionModel; }
        if (!string.IsNullOrWhiteSpace(pinnedEmbedModel)) { llmConfig.EmbeddingModelName = pinnedEmbedModel; }

        await context.LlmConfigurations.AddAsync(llmConfig);
        await context.SaveChangesAsync();

        logger?.LogInformation("Seeded initial LLM configuration: Model={Model}, EmbeddingModel={Embed}",
            llmConfig.ModelName, llmConfig.EmbeddingModelName);
    }

    /// <summary>
    /// Seeds or updates service URL configuration.
    /// Stores BOTH internal (Docker) and external (localhost) URLs.
    /// - Internal URLs: Used by Python service running in Docker
    /// - External URLs: Used by ASP.NET when running on host for health checks
    /// </summary>
    public static async Task SeedServiceUrlConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        // ==================== INTERNAL URLs (for Python/Docker) ====================
        // Python service ALWAYS runs in Docker, so these are Docker network hostnames
        const string qdrantUrlInternal = "http://qdrant:6333";
        const string flareSolverrUrlInternal = "http://flaresolverr:8191";
        const string redisUrlInternal = "redis://redis:6379";

        // Backend is always containerized — Python reaches it by container DNS.
        const string backendUrl = "http://backend:7107";

        // Internal == external now that every service runs in compose. Kept as
        // distinct fields only because older schema columns persist; they are
        // written with the same container-DNS values.
        const string qdrantUrlExternal = qdrantUrlInternal;
        const string flareSolverrUrlExternal = flareSolverrUrlInternal;
        const string redisUrlExternal = redisUrlInternal;

        // Check if configuration already exists
        var existingConfig = await context.ServiceUrlConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
        if (existingConfig != null)
        {
            // Check if internal URLs need updating
            var needsInternalUpdate = existingConfig.QdrantUrl != qdrantUrlInternal ||
                                      existingConfig.RedisUrl != redisUrlInternal ||
                                      existingConfig.FlareSolverrUrl != flareSolverrUrlInternal;

            // Check if external URLs need updating (for new fields or schema migration)
            // Also check for empty strings which indicate migration added columns with default ""
            var needsExternalUpdate = existingConfig.QdrantUrlExternal != qdrantUrlExternal ||
                                      existingConfig.FlareSolverrUrlExternal != flareSolverrUrlExternal ||
                                      existingConfig.RedisUrlExternal != redisUrlExternal ||
                                      string.IsNullOrWhiteSpace(existingConfig.QdrantUrlExternal) ||
                                      string.IsNullOrWhiteSpace(existingConfig.FlareSolverrUrlExternal) ||
                                      string.IsNullOrWhiteSpace(existingConfig.RedisUrlExternal);

            // Log current state for debugging
            logger?.LogDebug(
                "Current external URLs in DB - Qdrant='{QdrantExt}', FlareSolverr='{FSExt}', Redis='{RedisExt}'",
                existingConfig.QdrantUrlExternal ?? "(null)",
                existingConfig.FlareSolverrUrlExternal ?? "(null)",
                existingConfig.RedisUrlExternal ?? "(null)");

            if (needsInternalUpdate || needsExternalUpdate)
            {
                logger?.LogWarning(
                    "Service URL configuration needs updating. Internal update: {InternalUpdate}, External update: {ExternalUpdate}",
                    needsInternalUpdate, needsExternalUpdate);

                // Update internal URLs (for Python/Docker)
                existingConfig.QdrantUrl = qdrantUrlInternal;
                existingConfig.RedisUrl = redisUrlInternal;
                existingConfig.FlareSolverrUrl = flareSolverrUrlInternal;
                existingConfig.BackendUrl = backendUrl;

                // Update external URLs (for ASP.NET on host)
                existingConfig.QdrantUrlExternal = qdrantUrlExternal;
                existingConfig.FlareSolverrUrlExternal = flareSolverrUrlExternal;
                existingConfig.RedisUrlExternal = redisUrlExternal;

                existingConfig.UpdatedAt = DateTime.UtcNow;

                // Mark entity as modified to ensure EF tracks changes
                context.Entry(existingConfig).State = EntityState.Modified;

                await context.SaveChangesAsync();

                // Verify the save worked by re-querying
                var verifyConfig = await context.ServiceUrlConfigurations
                    .AsNoTracking()
                    .OrderBy(c => c.Id)
                    .FirstOrDefaultAsync();

                if (verifyConfig != null)
                {
                    logger?.LogInformation(
                        "Verified external URLs saved - Qdrant='{QdrantExt}', FlareSolverr='{FSExt}', Redis='{RedisExt}'",
                        verifyConfig.QdrantUrlExternal,
                        verifyConfig.FlareSolverrUrlExternal,
                        verifyConfig.RedisUrlExternal);

                    // Check if save actually worked
                    if (string.IsNullOrWhiteSpace(verifyConfig.QdrantUrlExternal) ||
                        string.IsNullOrWhiteSpace(verifyConfig.FlareSolverrUrlExternal))
                    {
                        logger?.LogError(
                            "⚠️ External URLs are STILL empty after save! This indicates a database or EF Core issue.");
                    }
                }

                logger?.LogInformation(
                    "Updated service URLs - Internal: Qdrant={QdrantInt}, FlareSolverr={FSInt} | External: Qdrant={QdrantExt}, FlareSolverr={FSExt}",
                    qdrantUrlInternal, flareSolverrUrlInternal, qdrantUrlExternal, flareSolverrUrlExternal);
            }
            else
            {
                logger?.LogInformation("Service URL configuration already exists and matches expected values, skipping");
            }
            return;
        }

        // Create new configuration with both internal and external URLs
        logger?.LogInformation(
            "Seeding service URLs - Internal: Qdrant={QdrantInt}, FlareSolverr={FSInt} | External: Qdrant={QdrantExt}, FlareSolverr={FSExt}",
            qdrantUrlInternal, flareSolverrUrlInternal, qdrantUrlExternal, flareSolverrUrlExternal);

        var serviceUrlConfig = new ServiceUrlConfiguration
        {
            // Internal URLs (for Python/Docker)
            QdrantUrl = qdrantUrlInternal,
            FlareSolverrUrl = flareSolverrUrlInternal,
            BackendUrl = backendUrl,
            RedisUrl = redisUrlInternal,

            // External URLs (for ASP.NET on host)
            QdrantUrlExternal = qdrantUrlExternal,
            FlareSolverrUrlExternal = flareSolverrUrlExternal,
            RedisUrlExternal = redisUrlExternal,

            // Feature flags
            QdrantEnabled = true,
            FlareSolverrEnabled = true,
            RedisEnabled = true,

            // Timeouts
            ConnectionTimeoutSeconds = 30,
            ReadTimeoutSeconds = 60,

            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.ServiceUrlConfigurations.AddAsync(serviceUrlConfig);
        await context.SaveChangesAsync();

        logger?.LogInformation("Seeded initial service URL configuration with both internal and external URLs");
    }

    /// <summary>
    /// Seeds or updates scraper service configuration.
    /// Uses environment-aware URLs for the Python scraper service.
    /// If configuration exists but URL doesn't match the current environment, it will be UPDATED.
    /// </summary>
    public static async Task SeedScraperServiceConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        // Backend is always containerized; reach Python scraper by container DNS.
        const string pythonServiceUrl = "http://python-scraper:8001";
        var isDocker = true;

        // Check if configuration already exists
        var existingConfig = await context.ScraperServiceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
        if (existingConfig != null)
        {
            // Check if URL needs updating for current environment
            if (existingConfig.PythonServiceUrl != pythonServiceUrl)
            {
                logger?.LogWarning(
                    "Scraper service configuration exists but Python URL doesn't match {Environment} environment. Updating...",
                    isDocker ? "Docker" : "Local Development");

                existingConfig.PythonServiceUrl = pythonServiceUrl;
                existingConfig.UpdatedAt = DateTime.UtcNow;

                await context.SaveChangesAsync();

                logger?.LogInformation("Updated scraper service configuration: URL={Url}", pythonServiceUrl);
            }
            else
            {
                logger?.LogInformation("Scraper service configuration already exists and matches {Environment} environment, skipping",
                    isDocker ? "Docker" : "Local Development");
            }
            return;
        }

        // Create new configuration
        var scraperServiceConfig = new ScraperServiceConfiguration
        {
            PythonServiceUrl = pythonServiceUrl,
            PythonServicePort = 8001,
            DelayBetweenRequests = 2000,
            RequestTimeout = 30000,
            RetryAttempts = 3,
            MaxPagesPerScraper = 25,
            MaxDepth = 3,
            MaxListingsToProcess = 100,
            ScoreThreshold = 0.3f,
            RelevanceThreshold = 0.4f,
            SimulateUser = true,
            Headless = true,
            RespectRobotsTxt = true,  // Default to respecting robots.txt for ethical scraping
            EnableSessionPersistence = true,
            UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36",
            EnableProxies = true,  // Enable proxies by default when configured
            ProxyProvider = "IPRoyal",
            ProxyEndpoint = "geo.iproyal.com:12321",  // IPRoyal geo-targeted endpoint
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.ScraperServiceConfigurations.AddAsync(scraperServiceConfig);
        await context.SaveChangesAsync();

        logger?.LogInformation("Seeded initial scraper service configuration: URL={Url}, Port={Port}",
            scraperServiceConfig.PythonServiceUrl, scraperServiceConfig.PythonServicePort);
    }

    /// <summary>
    /// Seeds initial image processing configuration if none exists.
    /// </summary>
    public static async Task SeedImageProcessingConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.ImageProcessingConfigurations.AnyAsync())
        {
            logger?.LogInformation("Image processing configuration already exists, skipping seed");
            return;
        }

        var imageProcessingConfig = ImageProcessingConfiguration.CreateDefault();

        await context.ImageProcessingConfigurations.AddAsync(imageProcessingConfig);
        await context.SaveChangesAsync();

        logger?.LogInformation("Seeded initial image processing configuration: StorageType={StorageType}, Quality={Quality}, Format={Format}",
            imageProcessingConfig.StorageType, imageProcessingConfig.ImageQuality, imageProcessingConfig.OutputFormat);
    }

    /// <summary>
    /// Seeds initial quality thresholds configuration if none exists.
    /// </summary>
    public static async Task SeedQualityThresholdsConfigurationAsync(SailboatNexusContext context, ILogger? logger = null)
    {
        if (await context.QualityThresholdsConfigurations.AnyAsync())
        {
            logger?.LogInformation("Quality thresholds configuration already exists, skipping seed");
            return;
        }

        var qualityThresholdsConfig = new QualityThresholdsConfiguration
        {
            SailboatQualityThreshold = 25.0f,
            GeneralQualityThreshold = 35.0f,
            BoatListingThreshold = 25.0f,
            YachtListingThreshold = 25.0f,
            MinConfidenceScore = 0.5f,
            ConfidenceValidityThreshold = 0.2f,
            SuccessRateThreshold = 0.8f,
            FieldSuccessRateThreshold = 0.6f,
            MinimumYear = 1950,
            MaximumYear = 2030,
            MinPrice = 0m,
            MaxPrice = 100000000m,
            MinLength = 10m,
            MaxLength = 200m,
            RequiredFields = "[\"title\", \"price\"]",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.QualityThresholdsConfigurations.AddAsync(qualityThresholdsConfig);
        await context.SaveChangesAsync();

        logger?.LogInformation("Seeded initial quality thresholds configuration: SailboatThreshold={SailboatThreshold}, GeneralThreshold={GeneralThreshold}",
            qualityThresholdsConfig.SailboatQualityThreshold, qualityThresholdsConfig.GeneralQualityThreshold);
    }

    /// <summary>
    /// Seeds system settings with explicit defaults if none exist.
    /// </summary>
    /// <summary>
    /// Probes every FieldEncryption-protected column via EF. If decryption
    /// throws — meaning the DataProtection keyring that produced the
    /// ciphertext is gone — the column is NULL-ed via raw SQL so downstream
    /// EF reads stop exploding. Runs once at seed time. Idempotent and cheap
    /// when the keyring is intact (one SELECT TOP 1 per protected table).
    ///
    /// This is the ONE place in the stack that tolerates "unrecoverable
    /// encrypted value" — everywhere else EF just throws. The admin loses
    /// whatever ciphertext was in there (BYO LlmServer ApiKey, DockerEngine
    /// TLS cert blobs) and must re-enter it. That's the correct tradeoff:
    /// the alternative is the entire backend refusing to boot.
    /// </summary>
    private static async Task HealUnreadableEncryptedColumnsAsync(
        SailboatNexusContext context, ILogger? logger)
    {
        // (table, columns_to_null, probe_sql) tuples. Probe query materializes
        // the encrypted column so EF's value converter fires — any ciphertext
        // encrypted with a dead key throws CryptographicException here.
        var probes = new (string Table, string NullUpdate, Func<SailboatNexusContext, Task> Probe)[]
        {
            (
                "LlmServers.ApiKey",
                "UPDATE LlmServers SET ApiKey = NULL WHERE ApiKey IS NOT NULL",
                async ctx => await ctx.LlmServers
                    .Where(s => s.ApiKey != null).Select(s => s.ApiKey)
                    .Take(1).ToListAsync()
            ),
            (
                "DockerEngines.Tls*",
                "UPDATE DockerEngines SET TlsCaCertPem = NULL, TlsClientCertPem = NULL, TlsClientKeyPem = NULL " +
                "WHERE TlsCaCertPem IS NOT NULL OR TlsClientCertPem IS NOT NULL OR TlsClientKeyPem IS NOT NULL",
                async ctx => await ctx.DockerEngines
                    .Select(e => new { e.TlsCaCertPem, e.TlsClientCertPem, e.TlsClientKeyPem })
                    .Take(1).ToListAsync()
            ),
        };

        foreach (var (label, nullUpdate, probe) in probes)
        {
            try
            {
                await probe(context);
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                logger?.LogWarning(
                    "Encrypted column {Label} has unreadable ciphertext (DataProtection keyring " +
                    "rotated or lost). Wiping so the backend can boot; operator must re-enter any " +
                    "affected secrets via the admin UI.", label);
                await context.Database.ExecuteSqlRawAsync(nullUpdate);
            }
            catch (Exception exc)
            {
                // Never let this pass block startup for an unrelated reason
                // (missing table during a half-applied migration, etc.).
                logger?.LogDebug(exc,
                    "Encrypted-column heal probe for {Label} failed with a non-crypto exception; " +
                    "skipping.", label);
            }
        }
    }

}
