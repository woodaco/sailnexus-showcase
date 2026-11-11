using Hangfire;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Configuration;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class AdaptiveLearningConfigurationManager : IAdaptiveLearningConfigurationManager
{
    private readonly IAdaptiveLearningConfigurationService _learningConfig;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AdaptiveLearningConfigurationManager> _logger;

    public AdaptiveLearningConfigurationManager(
        IAdaptiveLearningConfigurationService learningConfig,
        IServiceProvider serviceProvider,
        ILogger<AdaptiveLearningConfigurationManager> logger)
    {
        _learningConfig = learningConfig;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<AdaptiveLearningConfigurationDto> GetAdaptiveLearningConfigurationAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting adaptive learning configuration");

            var config = await _learningConfig.GetAdaptiveLearningConfigurationAsync();

            if (config == null)
            {
                config = new AdaptiveLearningConfigurationDto
                {
                    AdaptationStrategy = "balanced",
                    LearningRate = 0.1m,
                    ConfidenceThreshold = 0.7m,
                    MaxRulesPerScraper = 50,
                    OptimizationFrequency = "weekly",
                    PerformanceThreshold = 0.6m,
                    AutoOptimization = true,
                    FeedbackIncorporation = true,
                    ExperimentalFeatures = false,
                    RuleCacheTtlMinutes = 15,
                    OptimizerWindowDays = 14,
                    OrphanRuleArchiveDays = 90,
                    DismissalTtlDays = 30,
                    MinApplicationsBeforeDeactivation = 5,
                    UpdatedAt = DateTime.UtcNow
                };

                await _learningConfig.CreateAdaptiveLearningConfigurationAsync(config);
            }

            return config;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting adaptive learning configuration");
            throw;
        }
    }

    public async Task<AdaptiveLearningConfigurationDto> UpdateAdaptiveLearningConfigurationAsync(
        AdaptiveLearningConfigurationDto dto, string? userId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Updating adaptive learning configuration");

            dto.UpdatedAt = DateTime.UtcNow;
            dto.UpdatedBy = userId;

            var updatedConfig = await _learningConfig.UpdateAdaptiveLearningConfigurationAsync(dto);

            // Re-register the recurring optimizer with the new frequency.
            // The job id is stable, so AddOrUpdate cleanly replaces the
            // schedule without leaving orphans in the Hangfire DB.
            try
            {
                var recurring = _serviceProvider.GetService<IRecurringJobManager>();
                if (recurring != null)
                {
                    Jobs.AdaptiveLearningRecurringJobScheduler.Register(
                        recurring, updatedConfig.OptimizationFrequency);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Failed to re-register AdaptiveLearningOptimizerJob after config change; existing schedule retained.");
            }

            // Broadcast both the legacy Scraper-hub event (kept for backwards
            // compat until Phase 7 frontend rewires) and the new Semantic-hub
            // event the rebuilt admin UI listens for.
            var hubContext = _serviceProvider.GetService<IHubContext<SemanticIntelligenceHub>>();
            if (hubContext != null)
            {
                await hubContext.Clients.Group("SemanticIntelligence")
                    .SendAsync(SignalRMethods.Scraper.AdaptiveLearningConfigurationUpdated, updatedConfig, cancellationToken);
            }
            var broadcaster = _serviceProvider.GetService<ISemanticBroadcaster>();
            if (broadcaster != null)
            {
                await broadcaster.BroadcastLearningConfigurationChangedAsync(updatedConfig, cancellationToken);
                // Config knobs (AutoOptimization, PerformanceThreshold,
                // MaxRulesPerScraper, DismissalTtlDays) feed several
                // recommendation providers — refresh the board.
                await broadcaster.BroadcastRecommendationsChangedAsync("config-updated", cancellationToken);
            }

            return updatedConfig;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating adaptive learning configuration");
            throw;
        }
    }

    public async Task<AdaptiveLearningConfigurationDto> ResetAdaptiveLearningConfigurationAsync(string? userId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Resetting adaptive learning configuration to defaults");

            var defaultConfig = new AdaptiveLearningConfigurationDto
            {
                AdaptationStrategy = "balanced",
                LearningRate = 0.1m,
                ConfidenceThreshold = 0.7m,
                MaxRulesPerScraper = 50,
                OptimizationFrequency = "weekly",
                PerformanceThreshold = 0.6m,
                AutoOptimization = true,
                FeedbackIncorporation = true,
                ExperimentalFeatures = false,
                RuleCacheTtlMinutes = 15,
                OptimizerWindowDays = 14,
                OrphanRuleArchiveDays = 90,
                DismissalTtlDays = 30,
                MinApplicationsBeforeDeactivation = 5,
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = userId
            };

            var updatedConfig = await _learningConfig.UpdateAdaptiveLearningConfigurationAsync(defaultConfig);

            // Notify subscribers of configuration reset via SignalR
            var hubContext = _serviceProvider.GetService<IHubContext<SemanticIntelligenceHub>>();
            if (hubContext != null)
            {
                await hubContext.Clients.Group("SemanticIntelligence")
                    .SendAsync(SignalRMethods.Scraper.AdaptiveLearningConfigurationReset, updatedConfig);
            }

            return updatedConfig;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting adaptive learning configuration");
            throw;
        }
    }
}
