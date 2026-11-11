using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Owns the four cross-cutting reliability config singletons —
/// behavior-preserving lift from <c>ConfigurationManager.Reliability.cs</c>
/// as part of T-0688 (Wave F sub-slice 2 — Config family).
/// QualityThresholds + Resilience have full CRUD; Startup/Qdrant/Polling
/// are read-only seeders.
/// </summary>
public sealed class ReliabilityConfigurationManager : IReliabilityConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<ReliabilityConfigurationManager> _logger;

    public ReliabilityConfigurationManager(
        SailboatNexusContext context,
        IDatabaseConfigurationProvider configProvider,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<ReliabilityConfigurationManager> logger)
    {
        _context = context;
        _configProvider = configProvider;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<QualityThresholdsConfiguration> GetQualityThresholdsConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.QualityThresholdsConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = CreateDefaultQualityThresholdsConfiguration();
            _context.QualityThresholdsConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }

    public async Task<QualityThresholdsConfiguration> UpdateQualityThresholdsConfigurationAsync(UpdateQualityThresholdsConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        var config = await _context.QualityThresholdsConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new QualityThresholdsConfiguration { CreatedAt = DateTime.UtcNow };
            _context.QualityThresholdsConfigurations.Add(config);
        }

        // Update only provided fields - Quality Thresholds
        if (request.SailboatQualityThreshold.HasValue) config.SailboatQualityThreshold = request.SailboatQualityThreshold.Value;
        if (request.GeneralQualityThreshold.HasValue) config.GeneralQualityThreshold = request.GeneralQualityThreshold.Value;
        if (request.BoatListingThreshold.HasValue) config.BoatListingThreshold = request.BoatListingThreshold.Value;
        if (request.YachtListingThreshold.HasValue) config.YachtListingThreshold = request.YachtListingThreshold.Value;

        // Confidence Thresholds
        if (request.MinConfidenceScore.HasValue) config.MinConfidenceScore = request.MinConfidenceScore.Value;
        if (request.ConfidenceValidityThreshold.HasValue) config.ConfidenceValidityThreshold = request.ConfidenceValidityThreshold.Value;

        // Success Rate Thresholds
        if (request.SuccessRateThreshold.HasValue) config.SuccessRateThreshold = request.SuccessRateThreshold.Value;
        if (request.FieldSuccessRateThreshold.HasValue) config.FieldSuccessRateThreshold = request.FieldSuccessRateThreshold.Value;

        // Extraction Review Thresholds
        if (request.ExtractionAutoApprovalThreshold.HasValue) config.ExtractionAutoApprovalThreshold = request.ExtractionAutoApprovalThreshold.Value;
        if (request.ExtractionReviewThreshold.HasValue) config.ExtractionReviewThreshold = request.ExtractionReviewThreshold.Value;
        if (request.ExtractionRejectionThreshold.HasValue) config.ExtractionRejectionThreshold = request.ExtractionRejectionThreshold.Value;

        // Year Validation
        if (request.MinimumYear.HasValue) config.MinimumYear = request.MinimumYear.Value;
        if (request.MaximumYear.HasValue) config.MaximumYear = request.MaximumYear.Value;

        // Price Validation
        if (request.MinPrice.HasValue) config.MinPrice = request.MinPrice.Value;
        if (request.MaxPrice.HasValue) config.MaxPrice = request.MaxPrice.Value;

        // Length Validation
        if (request.MinLength.HasValue) config.MinLength = request.MinLength.Value;
        if (request.MaxLength.HasValue) config.MaxLength = request.MaxLength.Value;

        // Required Fields
        if (request.RequiredFields != null) config.RequiredFields = request.RequiredFields;

        config.UpdatedAt = DateTime.UtcNow;

        await ConfigurationSaveHelpers.SaveWithFallbackAsync(_context, _logger, config, "QualityThresholdsConfigurations", cancellationToken);
        _configProvider.InvalidateCache();

        _logger.LogInformation("Quality thresholds configuration updated: SailboatThreshold={SailboatThreshold}, GeneralThreshold={GeneralThreshold}",
            config.SailboatQualityThreshold, config.GeneralQualityThreshold);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<QualityThresholdsConfiguration> ResetQualityThresholdsToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _context.QualityThresholdsConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        if (existing != null)
        {
            _context.QualityThresholdsConfigurations.Remove(existing);
        }

        var config = CreateDefaultQualityThresholdsConfiguration();
        _context.QualityThresholdsConfigurations.Add(config);
        await _context.SaveChangesAsync(cancellationToken);

        _configProvider.InvalidateCache();
        _logger.LogInformation("Quality thresholds configuration reset to defaults");

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    private static QualityThresholdsConfiguration CreateDefaultQualityThresholdsConfiguration()
    {
        return new QualityThresholdsConfiguration
        {
            SailboatQualityThreshold = 25.0f,
            GeneralQualityThreshold = 35.0f,
            BoatListingThreshold = 25.0f,
            YachtListingThreshold = 25.0f,
            MinConfidenceScore = 0.5f,
            ConfidenceValidityThreshold = 0.2f,
            SuccessRateThreshold = 0.8f,
            FieldSuccessRateThreshold = 0.6f,
            ExtractionAutoApprovalThreshold = 0.9f,
            ExtractionReviewThreshold = 0.7f,
            ExtractionRejectionThreshold = 0.3f,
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
    }

    public async Task<ResilienceConfiguration> GetResilienceConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.ResilienceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = CreateDefaultResilienceConfiguration();
            _context.ResilienceConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }

    public async Task<ResilienceConfiguration> UpdateResilienceConfigurationAsync(UpdateResilienceConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        var config = await _context.ResilienceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new ResilienceConfiguration { CreatedAt = DateTime.UtcNow };
            _context.ResilienceConfigurations.Add(config);
        }

        // Update only provided fields - General Retry Settings
        if (request.MaxRetries.HasValue) config.MaxRetries = request.MaxRetries.Value;
        if (request.BaseDelaySeconds.HasValue) config.BaseDelaySeconds = request.BaseDelaySeconds.Value;
        if (request.MaxDelaySeconds.HasValue) config.MaxDelaySeconds = request.MaxDelaySeconds.Value;
        if (request.TimeoutSeconds.HasValue) config.TimeoutSeconds = request.TimeoutSeconds.Value;

        // Circuit Breaker Settings
        if (request.CircuitBreakerFailureThreshold.HasValue) config.CircuitBreakerFailureThreshold = request.CircuitBreakerFailureThreshold.Value;
        if (request.CircuitBreakerDurationSeconds.HasValue) config.CircuitBreakerDurationSeconds = request.CircuitBreakerDurationSeconds.Value;
        if (request.EnableCircuitBreaker.HasValue) config.EnableCircuitBreaker = request.EnableCircuitBreaker.Value;

        // Bulkhead Settings
        if (request.BulkheadMaxParallelization.HasValue) config.BulkheadMaxParallelization = request.BulkheadMaxParallelization.Value;
        if (request.BulkheadMaxQueuingActions.HasValue) config.BulkheadMaxQueuingActions = request.BulkheadMaxQueuingActions.Value;

        // Python Scraper Service Settings
        if (request.PythonScraperMaxRetries.HasValue) config.PythonScraperMaxRetries = request.PythonScraperMaxRetries.Value;
        if (request.PythonScraperBaseDelay.HasValue) config.PythonScraperBaseDelay = request.PythonScraperBaseDelay.Value;
        if (request.PythonScraperMaxDelay.HasValue) config.PythonScraperMaxDelay = request.PythonScraperMaxDelay.Value;
        if (request.PythonScraperTimeout.HasValue) config.PythonScraperTimeout = request.PythonScraperTimeout.Value;
        if (request.PythonScraperCBDuration.HasValue) config.PythonScraperCBDuration = request.PythonScraperCBDuration.Value;

        config.UpdatedAt = DateTime.UtcNow;

        await ConfigurationSaveHelpers.SaveWithFallbackAsync(_context, _logger, config, "ResilienceConfigurations", cancellationToken);
        _configProvider.InvalidateCache();

        _logger.LogInformation("Resilience configuration updated: MaxRetries={MaxRetries}, CircuitBreakerEnabled={CBEnabled}, Timeout={Timeout}s",
            config.MaxRetries, config.EnableCircuitBreaker, config.TimeoutSeconds);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<ResilienceConfiguration> ResetResilienceToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _context.ResilienceConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        if (existing != null)
        {
            _context.ResilienceConfigurations.Remove(existing);
        }

        var config = CreateDefaultResilienceConfiguration();
        _context.ResilienceConfigurations.Add(config);
        await _context.SaveChangesAsync(cancellationToken);

        _configProvider.InvalidateCache();
        _logger.LogInformation("Resilience configuration reset to defaults");

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    private static ResilienceConfiguration CreateDefaultResilienceConfiguration()
    {
        return new ResilienceConfiguration
        {
            MaxRetries = 3,
            BaseDelaySeconds = 1,
            MaxDelaySeconds = 30,
            TimeoutSeconds = 30,
            CircuitBreakerFailureThreshold = 5,
            CircuitBreakerDurationSeconds = 60,
            EnableCircuitBreaker = true,
            BulkheadMaxParallelization = 10,
            BulkheadMaxQueuingActions = 20,
            PythonScraperMaxRetries = 10,
            PythonScraperBaseDelay = 2,
            PythonScraperMaxDelay = 60,
            PythonScraperTimeout = 300,
            PythonScraperCBDuration = 120,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public async Task<StartupRetryConfiguration> GetStartupRetryConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.StartupRetryConfigurations
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new StartupRetryConfiguration
            {
                MaxRetries = 3,
                RetryDelaySeconds = 2.0,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            _context.StartupRetryConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }

    public async Task<QdrantConfiguration> GetQdrantConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.QdrantConfigurations
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new QdrantConfiguration
            {
                FailureThreshold = 5,
                RecoveryTimeout = 60.0,
                OperationTimeout = 30.0,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            _context.QdrantConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }

    public async Task<ConfigPollingConfiguration> GetConfigPollingConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.ConfigPollingConfigurations
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new ConfigPollingConfiguration
            {
                HttpTimeoutSeconds = 5.0,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            _context.ConfigPollingConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }
}
