using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ExtractionPipelineCaptureRepository : IExtractionPipelineCaptureRepository
{
    private readonly SailboatNexusContext _context;

    public ExtractionPipelineCaptureRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<ExtractionPipelineCapture?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionPipelineCaptures
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<ExtractionPipelineCapture?> GetByIdWithStepsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionPipelineCaptures
            .Include(x => x.Steps.OrderBy(s => s.StepNumber))
            .Include(x => x.ScraperConfiguration)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<ExtractionPipelineCapture?> GetByScraperRunIdAndUrlAsync(int? scraperRunId, string sourceUrl, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionPipelineCaptures
            .Include(x => x.Steps)
            .FirstOrDefaultAsync(x => x.ScraperRunId == scraperRunId && x.SourceUrl == sourceUrl, cancellationToken);
    }

    public async Task<ExtractionPipelineCapture?> GetMostRecentBySourceUrlAsync(string sourceUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceUrl)) return null;
        return await _context.ExtractionPipelineCaptures
            .Where(x => x.SourceUrl == sourceUrl)
            .OrderByDescending(x => x.CapturedAt)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<ExtractionPipelineCapture>> GetByScraperRunIdAsync(int scraperRunId, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionPipelineCaptures
            .Where(x => x.ScraperRunId == scraperRunId)
            .OrderByDescending(x => x.CapturedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ExtractionPipelineCapture>> GetByScraperConfigurationIdAsync(int scraperConfigurationId, int limit = 100, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionPipelineCaptures
            .Where(x => x.ScraperConfigurationId == scraperConfigurationId)
            .OrderByDescending(x => x.CapturedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<(List<ExtractionPipelineCapture> Items, int TotalCount)> GetFilteredAsync(
        int? scraperRunId = null,
        int? scraperConfigurationId = null,
        string? domain = null,
        bool? extractionSuccess = null,
        string? qualityLevel = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = 20,
        string? sortBy = "CapturedAt",
        bool sortDescending = true, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionPipelineCaptures
            .Include(x => x.ScraperConfiguration)
            .Include(x => x.Steps)
            .Include(x => x.DomReplayCapture)
            .AsQueryable();

        // Apply filters
        if (scraperRunId.HasValue)
            query = query.Where(x => x.ScraperRunId == scraperRunId.Value);

        if (scraperConfigurationId.HasValue)
            query = query.Where(x => x.ScraperConfigurationId == scraperConfigurationId.Value);

        if (!string.IsNullOrWhiteSpace(domain))
            query = query.Where(x => x.Domain.Contains(domain));

        if (extractionSuccess.HasValue)
            query = query.Where(x => x.ExtractionSuccess == extractionSuccess.Value);

        if (!string.IsNullOrWhiteSpace(qualityLevel))
            query = query.Where(x => x.QualityLevel == qualityLevel);

        if (fromDate.HasValue)
            query = query.Where(x => x.CapturedAt >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(x => x.CapturedAt <= toDate.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        // Apply sorting
        query = sortBy?.ToLowerInvariant() switch
        {
            "capturedat" => sortDescending ? query.OrderByDescending(x => x.CapturedAt) : query.OrderBy(x => x.CapturedAt),
            "domain" => sortDescending ? query.OrderByDescending(x => x.Domain) : query.OrderBy(x => x.Domain),
            "qualityscore" => sortDescending ? query.OrderByDescending(x => x.QualityScore) : query.OrderBy(x => x.QualityScore),
            "totaldurationms" => sortDescending ? query.OrderByDescending(x => x.TotalDurationMs) : query.OrderBy(x => x.TotalDurationMs),
            "extractionsuccess" => sortDescending ? query.OrderByDescending(x => x.ExtractionSuccess) : query.OrderBy(x => x.ExtractionSuccess),
            _ => sortDescending ? query.OrderByDescending(x => x.CapturedAt) : query.OrderBy(x => x.CapturedAt)
        };

        // Apply pagination
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<ExtractionPipelineCapture> CreateAsync(ExtractionPipelineCapture capture, CancellationToken cancellationToken = default)
    {
        _context.ExtractionPipelineCaptures.Add(capture);
        await _context.SaveChangesAsync(cancellationToken);
        return capture;
    }

    public async Task<ExtractionPipelineCapture> UpdateAsync(ExtractionPipelineCapture capture, CancellationToken cancellationToken = default)
    {
        _context.ExtractionPipelineCaptures.Update(capture);
        await _context.SaveChangesAsync(cancellationToken);
        return capture;
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var capture = await GetByIdAsync(id);
        if (capture != null)
        {
            _context.ExtractionPipelineCaptures.Remove(capture);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<Dictionary<string, int>> GetCaptureCountByDomainAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionPipelineCaptures.AsQueryable();
        if (fromDate.HasValue)
            query = query.Where(x => x.CapturedAt >= fromDate.Value);

        return await query
            .GroupBy(x => x.Domain)
            .Select(g => new { Domain = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Domain, x => x.Count, cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetCaptureCountByQualityLevelAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionPipelineCaptures.AsQueryable();
        if (fromDate.HasValue)
            query = query.Where(x => x.CapturedAt >= fromDate.Value);

        return await query
            .GroupBy(x => x.QualityLevel)
            .Select(g => new { QualityLevel = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.QualityLevel, x => x.Count, cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetFailureCountByStageAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionPipelineCaptures
            .Where(x => !x.ExtractionSuccess);

        if (fromDate.HasValue)
            query = query.Where(x => x.CapturedAt >= fromDate.Value);

        return await query
            .GroupBy(x => x.FinalStage)
            .Select(g => new { Stage = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Stage, x => x.Count, cancellationToken);
    }

    public async Task<int> GetTotalCaptureCountAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionPipelineCaptures.AsQueryable();
        if (fromDate.HasValue)
            query = query.Where(x => x.CapturedAt >= fromDate.Value);
        return await query.CountAsync(cancellationToken);
    }

    public async Task<int> GetSuccessfulCaptureCountAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionPipelineCaptures.Where(x => x.ExtractionSuccess);
        if (fromDate.HasValue)
            query = query.Where(x => x.CapturedAt >= fromDate.Value);
        return await query.CountAsync(cancellationToken);
    }

    public async Task<double> GetAverageQualityScoreAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionPipelineCaptures.AsQueryable();
        if (fromDate.HasValue)
            query = query.Where(x => x.CapturedAt >= fromDate.Value);

        var count = await query.CountAsync(cancellationToken);
        if (count == 0) return 0;

        return await query.AverageAsync(x => x.QualityScore, cancellationToken);
    }

    public async Task<double> GetAverageDurationMsAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionPipelineCaptures.AsQueryable();
        if (fromDate.HasValue)
            query = query.Where(x => x.CapturedAt >= fromDate.Value);

        var count = await query.CountAsync(cancellationToken);
        if (count == 0) return 0;

        return await query.AverageAsync(x => x.TotalDurationMs, cancellationToken);
    }

    public async Task<int> GetCaptureCountLast24HoursAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow.AddHours(-24);
        return await _context.ExtractionPipelineCaptures
            .CountAsync(x => x.CapturedAt >= cutoff, cancellationToken);
    }

    public async Task<int> GetCaptureCountLastWeekAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-7);
        return await _context.ExtractionPipelineCaptures
            .CountAsync(x => x.CapturedAt >= cutoff, cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetRepairMethodsUsedCountAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionPipelineCaptures.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(x => x.CapturedAt >= fromDate.Value);

        // Query steps from captures that match the date filter, where RepairMethodUsed is not null
        return await query
            .SelectMany(c => c.Steps)
            .Where(s => s.RepairMethodUsed != null && s.RepairMethodUsed != "")
            .GroupBy(s => s.RepairMethodUsed!)
            .Select(g => new { RepairMethod = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RepairMethod, x => x.Count, cancellationToken);
    }

    public async Task<int> DeleteEmptyCapturesAsync(CancellationToken cancellationToken = default)
    {
        // Find and delete captures that have no steps
        var emptyCaptureIds = await _context.ExtractionPipelineCaptures
            .Where(c => !c.Steps.Any())
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        if (!emptyCaptureIds.Any())
            return 0;

        var deleted = await _context.ExtractionPipelineCaptures
            .Where(c => emptyCaptureIds.Contains(c.Id))
            .ExecuteDeleteAsync();

        return deleted;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkHasVisualCaptureAsync(int extractionCaptureId, CancellationToken cancellationToken = default)
    {
        var capture = await _context.ExtractionPipelineCaptures.FindAsync(extractionCaptureId, cancellationToken);
        if (capture != null)
        {
            capture.HasVisualCapture = true;
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<int> BulkDeleteByIdsAsync(List<int> ids, CancellationToken cancellationToken = default)
    {
        // Materialize + RemoveRange so this works with both SQL Server (prod)
        // and EF Core InMemory (integration tests). ExecuteDeleteAsync is not
        // implemented by the InMemory provider.
        var entities = await _context.ExtractionPipelineCaptures
            .Where(c => ids.Contains(c.Id))
            .ToListAsync(cancellationToken);

        if (entities.Count == 0) return 0;

        _context.ExtractionPipelineCaptures.RemoveRange(entities);
        await _context.SaveChangesAsync(cancellationToken);
        return entities.Count;
    }

    public async Task RemoveStepsAsync(ICollection<ExtractionPipelineStep> steps, CancellationToken cancellationToken = default)
    {
        if (steps.Any())
        {
            _context.ExtractionPipelineSteps.RemoveRange(steps);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
