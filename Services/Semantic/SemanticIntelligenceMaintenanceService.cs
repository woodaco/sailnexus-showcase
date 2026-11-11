using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

public sealed class SemanticIntelligenceMaintenanceService : ISemanticIntelligenceMaintenanceService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<SemanticIntelligenceMaintenanceService> _logger;

    public SemanticIntelligenceMaintenanceService(SailboatNexusContext context, ILogger<SemanticIntelligenceMaintenanceService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<int> CleanupExpiredAnalysisResultsAsync(DateTime beforeDate)
    {
        int deletedCount;
        try
        {
            deletedCount = await _context.SemanticAnalysisResults
                .Where(r => r.CreatedAt < beforeDate)
                .ExecuteDeleteAsync();
        }
        catch (InvalidOperationException)
        {
            var expiredResults = await _context.SemanticAnalysisResults
                .Where(r => r.CreatedAt < beforeDate)
                .ToListAsync();
            deletedCount = expiredResults.Count;
            _context.SemanticAnalysisResults.RemoveRange(expiredResults);
            await _context.SaveChangesAsync();
        }

        _logger.LogInformation("Cleaned up {Count} expired analysis results before {Date}",
            deletedCount, beforeDate);

        return deletedCount;
    }

    public async Task<int> ArchiveOldAnalysisResultsAsync(DateTime beforeDate)
    {
        var resultsToArchive = await _context.SemanticAnalysisResults
            .Where(r => r.CreatedAt < beforeDate)
            .ToListAsync();

        if (!resultsToArchive.Any())
        {
            _logger.LogInformation("No analysis results found to archive before {Date}", beforeDate);
            return 0;
        }

        var permanentDeletionDate = DateTime.UtcNow.AddYears(1);

        var archivedResults = resultsToArchive.Select(r => new ArchivedSemanticAnalysisResult
        {
            OriginalId = r.Id,
            ScraperRunId = r.ScraperRunId,
            ScraperId = r.ScraperId,
            AnalysisId = r.AnalysisId,
            AnalysisType = r.AnalysisType,
            BoatListingId = r.BoatListingId,
            UserId = r.UserId,
            ConfidenceScore = r.ConfidenceScore,
            SimilarityScore = r.SimilarityScore,
            ResultData = r.ResultData,
            Category = r.Category,
            Tags = r.Tags,
            ProcessingTimeMs = r.ProcessingTimeMs,
            ComponentsUsed = r.ComponentsUsed,
            InsightsSummary = r.InsightsSummary,
            ErrorMessage = r.ErrorMessage,
            Success = r.Success,
            OriginalCreatedAt = r.CreatedAt,
            ArchivedAt = DateTime.UtcNow,
            ArchiveReason = "age_retention_policy",
            PermanentDeletionDate = permanentDeletionDate,
            MetadataJson = null
        }).ToList();

        _context.ArchivedSemanticAnalysisResults.AddRange(archivedResults);
        _context.SemanticAnalysisResults.RemoveRange(resultsToArchive);

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Archived {Count} analysis results before {Date}. Permanent deletion scheduled for {DeletionDate}",
            archivedResults.Count, beforeDate, permanentDeletionDate);

        return archivedResults.Count;
    }

    public async Task<int> CleanupExpiredArchivesAsync()
    {
        int deletedCount;
        try
        {
            deletedCount = await _context.ArchivedSemanticAnalysisResults
                .Where(a => a.PermanentDeletionDate.HasValue && a.PermanentDeletionDate.Value < DateTime.UtcNow)
                .ExecuteDeleteAsync();
        }
        catch (InvalidOperationException)
        {
            var expiredArchives = await _context.ArchivedSemanticAnalysisResults
                .Where(a => a.PermanentDeletionDate.HasValue && a.PermanentDeletionDate.Value < DateTime.UtcNow)
                .ToListAsync();
            deletedCount = expiredArchives.Count;
            _context.ArchivedSemanticAnalysisResults.RemoveRange(expiredArchives);
            await _context.SaveChangesAsync();
        }

        if (deletedCount == 0)
        {
            _logger.LogDebug("No expired archives found for permanent deletion");
            return 0;
        }

        _logger.LogInformation("Permanently deleted {Count} expired archived analysis results", deletedCount);
        return deletedCount;
    }

    public async Task<bool> BulkUpdateAnalysisStatusAsync(List<int> analysisIds, bool success, string? errorMessage = null)
    {
        var analyses = await _context.SemanticAnalysisResults
            .Where(r => analysisIds.Contains(r.Id))
            .ToListAsync();

        foreach (var analysis in analyses)
        {
            analysis.Success = success;
            if (!string.IsNullOrWhiteSpace(errorMessage))
                analysis.ErrorMessage = errorMessage;
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation("Bulk updated {Count} analysis results to Success={Success}",
            analyses.Count, success);

        return true;
    }
}
