using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;

namespace SailNexus.Services.Semantic;

public sealed class AdaptiveLearningConfigurationService : IAdaptiveLearningConfigurationService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<AdaptiveLearningConfigurationService> _logger;

    public AdaptiveLearningConfigurationService(SailboatNexusContext context, ILogger<AdaptiveLearningConfigurationService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<AdaptiveLearningConfigurationDto?> GetAdaptiveLearningConfigurationAsync()
    {
        try
        {
            var config = await _context.AdaptiveLearningConfigurations
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();

            if (config == null)
            {
                return null;
            }

            return SemanticDtoMappers.MapToAdaptiveLearningConfigurationDto(config);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting adaptive learning configuration");
            throw;
        }
    }

    public async Task<AdaptiveLearningConfigurationDto> CreateAdaptiveLearningConfigurationAsync(AdaptiveLearningConfigurationDto dto)
    {
        try
        {
            var config = new SailNexus.Models.Configuration.AdaptiveLearningConfiguration
            {
                AdaptationStrategy = dto.AdaptationStrategy,
                LearningRate = dto.LearningRate,
                ConfidenceThreshold = dto.ConfidenceThreshold,
                MaxRulesPerScraper = dto.MaxRulesPerScraper,
                OptimizationFrequency = dto.OptimizationFrequency,
                PerformanceThreshold = dto.PerformanceThreshold,
                AutoOptimization = dto.AutoOptimization,
                FeedbackIncorporation = dto.FeedbackIncorporation,
                ExperimentalFeatures = dto.ExperimentalFeatures,
                RuleCacheTtlMinutes = dto.RuleCacheTtlMinutes,
                OptimizerWindowDays = dto.OptimizerWindowDays,
                OrphanRuleArchiveDays = dto.OrphanRuleArchiveDays,
                DismissalTtlDays = dto.DismissalTtlDays,
                MinApplicationsBeforeDeactivation = dto.MinApplicationsBeforeDeactivation,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = dto.UpdatedBy
            };

            _context.AdaptiveLearningConfigurations.Add(config);
            await _context.SaveChangesAsync();

            return SemanticDtoMappers.MapToAdaptiveLearningConfigurationDto(config);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating adaptive learning configuration");
            throw;
        }
    }

    public async Task<AdaptiveLearningConfigurationDto> UpdateAdaptiveLearningConfigurationAsync(AdaptiveLearningConfigurationDto dto)
    {
        try
        {
            var config = await _context.AdaptiveLearningConfigurations
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();

            if (config == null)
            {
                return await CreateAdaptiveLearningConfigurationAsync(dto);
            }

            config.AdaptationStrategy = dto.AdaptationStrategy;
            config.LearningRate = dto.LearningRate;
            config.ConfidenceThreshold = dto.ConfidenceThreshold;
            config.MaxRulesPerScraper = dto.MaxRulesPerScraper;
            config.OptimizationFrequency = dto.OptimizationFrequency;
            config.PerformanceThreshold = dto.PerformanceThreshold;
            config.AutoOptimization = dto.AutoOptimization;
            config.FeedbackIncorporation = dto.FeedbackIncorporation;
            config.ExperimentalFeatures = dto.ExperimentalFeatures;
            config.RuleCacheTtlMinutes = dto.RuleCacheTtlMinutes;
            config.OptimizerWindowDays = dto.OptimizerWindowDays;
            config.OrphanRuleArchiveDays = dto.OrphanRuleArchiveDays;
            config.DismissalTtlDays = dto.DismissalTtlDays;
            config.MinApplicationsBeforeDeactivation = dto.MinApplicationsBeforeDeactivation;
            config.UpdatedAt = DateTime.UtcNow;
            config.UpdatedBy = dto.UpdatedBy;

            await _context.SaveChangesAsync();

            return SemanticDtoMappers.MapToAdaptiveLearningConfigurationDto(config);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating adaptive learning configuration");
            throw;
        }
    }
}
