using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

public sealed class PatternRecognitionService : IPatternRecognitionService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<PatternRecognitionService> _logger;

    public PatternRecognitionService(SailboatNexusContext context, ILogger<PatternRecognitionService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<PatternRecognitionResultDto?> GetPatternRecognitionResultAsync(int id)
    {
        try
        {
            var pattern = await _context.PatternRecognitionResults
                .FirstOrDefaultAsync(p => p.Id == id);

            return pattern == null ? null : SemanticDtoMappers.MapToPatternRecognitionResultDto(pattern);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting pattern recognition result {Id}", id);
            throw;
        }
    }

    public async Task<List<PatternRecognitionResultDto>> GetPatternsByAnalysisResultAsync(int analysisResultId)
    {
        try
        {
            var patterns = await _context.PatternRecognitionResults
                .Where(p => p.SemanticAnalysisResultId == analysisResultId)
                .OrderByDescending(p => p.ConfidenceScore)
                .ToListAsync();

            return patterns.Select(SemanticDtoMappers.MapToPatternRecognitionResultDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting patterns for analysis result {AnalysisResultId}", analysisResultId);
            throw;
        }
    }

    public async Task<List<PatternRecognitionResultDto>> GetActivePatternsByTypeAsync(string patternType)
    {
        try
        {
            var patterns = await _context.PatternRecognitionResults
                .Where(p => p.PatternType == patternType && p.IsActive)
                .OrderByDescending(p => p.PatternStrength)
                .ToListAsync();

            return patterns.Select(SemanticDtoMappers.MapToPatternRecognitionResultDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active patterns by type {PatternType}", patternType);
            throw;
        }
    }

    public async Task<List<PatternRecognitionResultDto>> SearchPatternsAsync(
        string? searchTerm = null,
        string? patternType = null,
        string? patternCategory = null,
        decimal? minConfidenceScore = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int skip = 0,
        int take = 50)
    {
        try
        {
            var query = _context.PatternRecognitionResults.AsQueryable();

            if (!string.IsNullOrEmpty(searchTerm))
            {
                query = query.Where(p => p.PatternName.Contains(searchTerm) ||
                                        p.PatternDescription!.Contains(searchTerm));
            }

            if (!string.IsNullOrEmpty(patternType))
            {
                query = query.Where(p => p.PatternType == patternType);
            }

            if (!string.IsNullOrEmpty(patternCategory))
            {
                query = query.Where(p => p.PatternCategory == patternCategory);
            }

            if (minConfidenceScore.HasValue)
            {
                query = query.Where(p => p.ConfidenceScore >= minConfidenceScore.Value);
            }

            if (fromDate.HasValue)
            {
                query = query.Where(p => p.DiscoveredAt >= fromDate.Value);
            }

            if (toDate.HasValue)
            {
                query = query.Where(p => p.DiscoveredAt <= toDate.Value);
            }

            var patterns = await query
                .OrderByDescending(p => p.ConfidenceScore)
                .Skip(skip)
                .Take(take)
                .ToListAsync();

            return patterns.Select(SemanticDtoMappers.MapToPatternRecognitionResultDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching patterns");
            throw;
        }
    }

    public async Task<PatternRecognitionResultDto> CreatePatternRecognitionResultAsync(PatternRecognitionResult pattern)
    {
        try
        {
            _context.PatternRecognitionResults.Add(pattern);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Created pattern recognition result {PatternName} with ID {Id}",
                pattern.PatternName, pattern.Id);

            return SemanticDtoMappers.MapToPatternRecognitionResultDto(pattern);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating pattern recognition result {PatternName}", pattern.PatternName);
            throw;
        }
    }

    public async Task<bool> UpdatePatternRecognitionResultAsync(int id, PatternRecognitionResult pattern)
    {
        try
        {
            var existingPattern = await _context.PatternRecognitionResults.FindAsync(id);
            if (existingPattern == null)
            {
                return false;
            }

            existingPattern.PatternName = pattern.PatternName;
            existingPattern.PatternDescription = pattern.PatternDescription;
            existingPattern.PatternType = pattern.PatternType;
            existingPattern.PatternCategory = pattern.PatternCategory;
            existingPattern.ConfidenceScore = pattern.ConfidenceScore;
            existingPattern.Frequency = pattern.Frequency;
            existingPattern.PatternStrength = pattern.PatternStrength;
            existingPattern.BusinessImpactScore = pattern.BusinessImpactScore;
            existingPattern.SuccessRate = pattern.SuccessRate;
            existingPattern.IsActive = pattern.IsActive;
            existingPattern.LastObservedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            _logger.LogInformation("Updated pattern recognition result {PatternName} with ID {Id}",
                pattern.PatternName, id);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating pattern recognition result {Id}", id);
            throw;
        }
    }

    public async Task<bool> DeletePatternRecognitionResultAsync(int id)
    {
        try
        {
            var pattern = await _context.PatternRecognitionResults.FindAsync(id);
            if (pattern == null)
            {
                return false;
            }

            _context.PatternRecognitionResults.Remove(pattern);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Deleted pattern recognition result {Id}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting pattern recognition result {Id}", id);
            throw;
        }
    }
}
