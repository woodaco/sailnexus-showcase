using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

public sealed class AdaptiveLearningRuleService : IAdaptiveLearningRuleService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<AdaptiveLearningRuleService> _logger;

    public AdaptiveLearningRuleService(SailboatNexusContext context, ILogger<AdaptiveLearningRuleService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<AdaptiveLearningRuleDto>> GetLearningRulesAsync(int learningResultId)
    {
        var rules = await _context.AdaptiveLearningRules
            .Where(r => r.AdaptiveLearningResultId == learningResultId)
            .OrderByDescending(r => r.Priority)
            .ThenByDescending(r => r.ConfidenceScore)
            .ToListAsync();

        return rules.Select(r => SemanticDtoMappers.MapToLearningRuleDto(r, _logger)).ToList();
    }

    public async Task<List<AdaptiveLearningRuleDto>> GetActiveLearningRulesAsync()
    {
        var rules = await _context.AdaptiveLearningRules
            .Where(r => r.IsActive && (r.ExpiresAt == null || r.ExpiresAt > DateTime.UtcNow))
            .OrderByDescending(r => r.Priority)
            .ThenByDescending(r => r.ConfidenceScore)
            .ToListAsync();

        return rules.Select(r => SemanticDtoMappers.MapToLearningRuleDto(r, _logger)).ToList();
    }

    public async Task<AdaptiveLearningRuleDto?> GetAdaptiveLearningRuleAsync(int ruleId)
    {
        try
        {
            var rule = await _context.AdaptiveLearningRules
                .FirstOrDefaultAsync(r => r.Id == ruleId);

            return rule == null ? null : SemanticDtoMappers.MapToLearningRuleDto(rule, _logger);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting adaptive learning rule {RuleId}", ruleId);
            throw;
        }
    }

    public async Task<bool> UpdateLearningRuleAsync(UpdateLearningRuleRequest request)
    {
        var rule = await _context.AdaptiveLearningRules.FindAsync(request.RuleId);
        if (rule == null) return false;

        if (request.IsActive.HasValue) rule.IsActive = request.IsActive.Value;
        if (request.Priority.HasValue) rule.Priority = request.Priority.Value;
        if (request.ExpiresAt.HasValue) rule.ExpiresAt = request.ExpiresAt.Value;

        await _context.SaveChangesAsync();

        _logger.LogDebug("Updated learning rule {RuleId}: Active={IsActive}, Priority={Priority}",
            request.RuleId, rule.IsActive, rule.Priority);
        return true;
    }

    public async Task<AdaptiveLearningRuleDto> CreateAdaptiveLearningRuleAsync(AdaptiveLearningRule rule)
    {
        _context.AdaptiveLearningRules.Add(rule);
        await _context.SaveChangesAsync();

        return SemanticDtoMappers.MapToLearningRuleDtoCompact(rule);
    }

    public async Task<bool> UpdateAdaptiveLearningRuleAsync(AdaptiveLearningRule rule)
    {
        try
        {
            _context.AdaptiveLearningRules.Update(rule);
            await _context.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update adaptive learning rule {RuleId}", rule.Id);
            return false;
        }
    }
}
