using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class AdaptiveLearningRuleRepository
{

    public async Task<List<AdaptiveLearningRule>> GetByLearningResultAsync(int learningResultId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching adaptive learning rules for learning result ID: {LearningResultId}", learningResultId);

            var rules = await _context.AdaptiveLearningRules
                .AsNoTracking()
                .Include(alr => alr.AdaptiveLearningResult)
                .Include(alr => alr.ScraperConfiguration)
                .Where(alr => alr.AdaptiveLearningResultId == learningResultId)
                .OrderByDescending(alr => alr.PerformanceScore)
                .ThenByDescending(alr => alr.ConfidenceScore)
                .ThenByDescending(alr => alr.CreatedAt)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} learning rules for learning result {LearningResultId}",
                rules.Count, learningResultId);

            return rules;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching learning rules for learning result {LearningResultId}", learningResultId);
            throw;
        }
    }

    public async Task<List<AdaptiveLearningRule>> GetByScraperAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching adaptive learning rules for scraper ID: {ScraperId}", scraperId);

            var rules = await _context.AdaptiveLearningRules
                .AsNoTracking()
                .Include(alr => alr.AdaptiveLearningResult)
                .Include(alr => alr.ScraperConfiguration)
                .Where(alr => alr.ScraperId == scraperId)
                .OrderByDescending(alr => alr.IsActive)
                .ThenByDescending(alr => alr.PerformanceScore)
                .ThenByDescending(alr => alr.LastAppliedAt)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} learning rules for scraper {ScraperId}", rules.Count, scraperId);

            return rules;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching learning rules for scraper {ScraperId}", scraperId);
            throw;
        }
    }

    public async Task<List<AdaptiveLearningRule>> GetActiveRulesForScraperAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching active learning rules for scraper ID: {ScraperId}", scraperId);

            var activeRules = await _context.AdaptiveLearningRules
                .AsNoTracking()
                .Include(alr => alr.AdaptiveLearningResult)
                .Include(alr => alr.ScraperConfiguration)
                .Where(alr => alr.ScraperId == scraperId && alr.IsActive)
                .OrderByDescending(alr => alr.PerformanceScore)
                .ThenByDescending(alr => alr.ConfidenceScore)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} active learning rules for scraper {ScraperId}",
                activeRules.Count, scraperId);

            return activeRules;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching active learning rules for scraper {ScraperId}", scraperId);
            throw;
        }
    }

    public async Task<List<AdaptiveLearningRule>> GetByRuleTypeAsync(string ruleType, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ruleType))
            {
                throw new ArgumentException("Rule type cannot be null or empty", nameof(ruleType));
            }

            _logger.LogDebug("Fetching learning rules by rule type: {RuleType}", ruleType);

            var rules = await _context.AdaptiveLearningRules
                .AsNoTracking()
                .Include(alr => alr.AdaptiveLearningResult)
                .Include(alr => alr.ScraperConfiguration)
                .Where(alr => alr.RuleType == ruleType)
                .OrderByDescending(alr => alr.PerformanceScore)
                .ThenByDescending(alr => alr.IsActive)
                .ThenByDescending(alr => alr.CreatedAt)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} learning rules for rule type {RuleType}", rules.Count, ruleType);

            return rules;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching learning rules for rule type {RuleType}", ruleType);
            throw;
        }
    }

    public async Task<List<AdaptiveLearningRule>> GetByConfidenceRangeAsync(decimal minConfidence, decimal maxConfidence, CancellationToken cancellationToken = default)
    {
        try
        {
            if (minConfidence > maxConfidence)
            {
                throw new ArgumentException("Minimum confidence cannot be greater than maximum confidence");
            }

            _logger.LogDebug("Fetching learning rules with confidence between {MinConfidence} and {MaxConfidence}",
                minConfidence, maxConfidence);

            var rules = await _context.AdaptiveLearningRules
                .AsNoTracking()
                .Include(alr => alr.AdaptiveLearningResult)
                .Include(alr => alr.ScraperConfiguration)
                .Where(alr => alr.ConfidenceScore >= minConfidence && alr.ConfidenceScore <= maxConfidence)
                .OrderByDescending(alr => alr.ConfidenceScore)
                .ThenByDescending(alr => alr.PerformanceScore)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} learning rules with confidence between {MinConfidence} and {MaxConfidence}",
                rules.Count, minConfidence, maxConfidence);

            return rules;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching learning rules by confidence range {MinConfidence}-{MaxConfidence}",
                minConfidence, maxConfidence);
            throw;
        }
    }

    public async Task<List<AdaptiveLearningRule>> GetByPerformanceScoreRangeAsync(decimal minPerformance, decimal maxPerformance, CancellationToken cancellationToken = default)
    {
        try
        {
            if (minPerformance > maxPerformance)
            {
                throw new ArgumentException("Minimum performance cannot be greater than maximum performance");
            }

            _logger.LogDebug("Fetching learning rules with performance between {MinPerformance} and {MaxPerformance}",
                minPerformance, maxPerformance);

            var rules = await _context.AdaptiveLearningRules
                .AsNoTracking()
                .Include(alr => alr.AdaptiveLearningResult)
                .Include(alr => alr.ScraperConfiguration)
                .Where(alr => alr.PerformanceScore >= minPerformance && alr.PerformanceScore <= maxPerformance)
                .OrderByDescending(alr => alr.PerformanceScore)
                .ThenByDescending(alr => alr.ConfidenceScore)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} learning rules with performance between {MinPerformance} and {MaxPerformance}",
                rules.Count, minPerformance, maxPerformance);

            return rules;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching learning rules by performance range {MinPerformance}-{MaxPerformance}",
                minPerformance, maxPerformance);
            throw;
        }
    }

    public async Task<List<AdaptiveLearningRule>> GetTopPerformingRulesAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching top {Limit} performing learning rules", limit);

            var rules = await _context.AdaptiveLearningRules
                .AsNoTracking()
                .Include(alr => alr.AdaptiveLearningResult)
                .Include(alr => alr.ScraperConfiguration)
                .Where(alr => alr.IsActive) // Only active rules
                .OrderByDescending(alr => alr.PerformanceScore)
                .ThenByDescending(alr => alr.ConfidenceScore)
                .ThenByDescending(alr => alr.ApplicationCount)
                .Take(limit)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} top performing learning rules", rules.Count);

            return rules;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching top performing learning rules");
            throw;
        }
    }

}
