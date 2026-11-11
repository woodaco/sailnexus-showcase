using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Extractions;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for extraction review data access following IDesign methodology.
/// </summary>
public class ExtractionReviewRepository : IExtractionReviewRepository
{
    private readonly SailboatNexusContext _context;

    public ExtractionReviewRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<ExtractionReview?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionReviews
            .Include(r => r.ExtractionCapture)
            .Include(r => r.ReviewedByUser)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<ExtractionReview?> GetByIdWithRelationsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionReviews
            .AsTracking()
            .Include(r => r.BoatListing)
            .Include(r => r.ExtractionCapture)
            .Include(r => r.ReviewedByUser)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<ExtractionReview?> GetByCaptureIdAsync(int captureId, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionReviews
            .Include(r => r.ExtractionCapture)
            .Include(r => r.ReviewedByUser)
            .FirstOrDefaultAsync(r => r.ExtractionCaptureId == captureId, cancellationToken);
    }

    public async Task<(List<ExtractionReview> Items, int TotalCount)> GetFilteredAsync(
        ReviewStatus? status = null,
        string? qualityLevel = null,
        string? domain = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = 20,
        string? sortBy = "CreatedAt",
        bool sortDescending = true, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionReviews
            .Include(r => r.ExtractionCapture)
            .Include(r => r.ReviewedByUser)
            .AsQueryable();

        // Apply filters
        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        if (!string.IsNullOrEmpty(qualityLevel))
            query = query.Where(r => r.QualityLevel == qualityLevel);

        if (!string.IsNullOrEmpty(domain))
            query = query.Where(r => r.ExtractionCapture != null && r.ExtractionCapture.Domain.Contains(domain));

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        // Apply sorting
        query = sortBy?.ToLower() switch
        {
            "quality" => sortDescending
                ? query.OrderByDescending(r => r.QualityScore)
                : query.OrderBy(r => r.QualityScore),
            "reviewed" => sortDescending
                ? query.OrderByDescending(r => r.ReviewedAt)
                : query.OrderBy(r => r.ReviewedAt),
            _ => sortDescending
                ? query.OrderByDescending(r => r.CreatedAt)
                : query.OrderBy(r => r.CreatedAt)
        };

        // Apply pagination
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<List<ExtractionReview>> GetByIdsWithRelationsAsync(IEnumerable<int> ids, ReviewStatus? status = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionReviews
            .AsTracking()
            .Include(r => r.BoatListing)
            .Include(r => r.ExtractionCapture)
            .Where(r => ids.Contains(r.Id));

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<ExtractionReview> CreateAsync(ExtractionReview review, CancellationToken cancellationToken = default)
    {
        _context.ExtractionReviews.Add(review);
        await _context.SaveChangesAsync(cancellationToken);
        return review;
    }

    public async Task UpdateAsync(ExtractionReview review, CancellationToken cancellationToken = default)
    {
        _context.ExtractionReviews.Update(review);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<ExtractionPipelineCapture?> GetExtractionCaptureWithConfigAsync(int captureId, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionPipelineCaptures
            .Include(c => c.ScraperConfiguration)
            .FirstOrDefaultAsync(c => c.Id == captureId, cancellationToken);
    }

    public async Task<ExtractionReviewStatsDto> GetStatsAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionReviews.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);

        var stats = new ExtractionReviewStatsDto
        {
            TotalPending = await query.CountAsync(r => r.Status == ReviewStatus.Pending, cancellationToken),
            TotalApproved = await query.CountAsync(r => r.Status == ReviewStatus.Approved, cancellationToken),
            TotalRejected = await query.CountAsync(r => r.Status == ReviewStatus.Rejected, cancellationToken),
            TotalAutoApproved = await query.CountAsync(r => r.Status == ReviewStatus.AutoApproved, cancellationToken),
            TotalNeedsEdit = await query.CountAsync(r => r.Status == ReviewStatus.NeedsEdit, cancellationToken),
            AverageQualityScore = await query.AverageAsync(r => (double?)r.QualityScore, cancellationToken) ?? 0
        };

        // By quality level
        stats.ByQualityLevel = await query
            .GroupBy(r => r.QualityLevel)
            .Select(g => new { Level = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Level, x => x.Count, cancellationToken);

        // By domain (top 10)
        stats.ByDomain = await query
            .Where(r => r.ExtractionCapture != null)
            .GroupBy(r => r.ExtractionCapture!.Domain)
            .Select(g => new { Domain = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(10)
            .ToDictionaryAsync(x => x.Domain, x => x.Count, cancellationToken);

        // Today and this week
        var today = DateTime.UtcNow.Date;
        var weekAgo = today.AddDays(-7);

        stats.TodayReviewed = await query.CountAsync(r => r.ReviewedAt.HasValue && r.ReviewedAt.Value >= today, cancellationToken);

        stats.ThisWeekReviewed = await query.CountAsync(r => r.ReviewedAt.HasValue && r.ReviewedAt.Value >= weekAgo, cancellationToken);

        return stats;
    }

    public async Task<List<int>> GetUnprocessedRejectedReviewIdsAsync(int batchSize, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionReviews
            .Where(r => r.Status == ReviewStatus.Rejected && !r.FeedbackProcessed)
            .OrderBy(r => r.ReviewedAt)
            .Take(batchSize)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
}
