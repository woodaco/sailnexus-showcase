using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Fixtures;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Concrete EF Core repository for <see cref="PromotedFixture"/>.
/// </summary>
public class PromotedFixtureRepository : IPromotedFixtureRepository
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<PromotedFixtureRepository> _logger;

    public PromotedFixtureRepository(
        SailboatNexusContext context,
        ILogger<PromotedFixtureRepository> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<PromotedFixture> CreatePendingAsync(
        int boatListingId,
        int extractionCaptureId,
        int? extractionReviewId,
        string site,
        string fixtureName,
        string sourceUrl,
        int? promotedByUserId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var entity = new PromotedFixture
        {
            BoatListingId = boatListingId,
            ExtractionCaptureId = extractionCaptureId,
            ExtractionReviewId = extractionReviewId,
            Site = site,
            FixtureName = fixtureName,
            SourceUrl = sourceUrl,
            Status = PromotedFixtureStatus.Pending,
            PromotedAt = now,
            PromotedByUserId = promotedByUserId,
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.PromotedFixtures.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created PromotedFixture {Id} for listing {ListingId} ({Site}/{Name})",
            entity.Id, boatListingId, site, fixtureName);

        return entity;
    }

    public async Task<PromotedFixture?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.PromotedFixtures
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<PromotedFixture?> GetActiveByListingIdAsync(int boatListingId, CancellationToken cancellationToken = default)
    {
        return await _context.PromotedFixtures
            .Where(x => x.BoatListingId == boatListingId
                        && (x.Status == PromotedFixtureStatus.Pending
                            || x.Status == PromotedFixtureStatus.Captured))
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<PromotedFixture>> GetActiveByListingIdsAsync(IEnumerable<int> boatListingIds, CancellationToken cancellationToken = default)
    {
        var ids = boatListingIds as int[] ?? boatListingIds.ToArray();
        if (ids.Length == 0)
            return new List<PromotedFixture>();

        return await _context.PromotedFixtures
            .Where(x => x.BoatListingId.HasValue
                        && ids.Contains(x.BoatListingId.Value)
                        && (x.Status == PromotedFixtureStatus.Pending
                            || x.Status == PromotedFixtureStatus.Captured))
            .ToListAsync(cancellationToken);
    }

    public async Task MarkCapturedAsync(int id, long htmlSizeBytes, CancellationToken cancellationToken = default)
    {
        var entity = await _context.PromotedFixtures.FindAsync(id, cancellationToken);
        if (entity == null)
        {
            _logger.LogWarning("MarkCapturedAsync: PromotedFixture {Id} not found", id);
            return;
        }

        entity.Status = PromotedFixtureStatus.Captured;
        entity.HtmlSizeBytes = htmlSizeBytes;
        entity.LastCaptureError = null;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "PromotedFixture {Id} marked Captured ({Bytes} bytes)", id, htmlSizeBytes);
    }

    public async Task MarkFailedAsync(int id, string error, CancellationToken cancellationToken = default)
    {
        var entity = await _context.PromotedFixtures.FindAsync(id, cancellationToken);
        if (entity == null)
        {
            _logger.LogWarning("MarkFailedAsync: PromotedFixture {Id} not found", id);
            return;
        }

        entity.Status = PromotedFixtureStatus.Failed;
        entity.LastCaptureError = error.Length > 2000 ? error[..2000] : error;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogWarning(
            "PromotedFixture {Id} marked Failed: {Error}", id, entity.LastCaptureError);
    }

    public async Task MarkInvalidatedAsync(int id, string reason, CancellationToken cancellationToken = default)
    {
        var entity = await _context.PromotedFixtures.FindAsync(id, cancellationToken);
        if (entity == null)
        {
            _logger.LogWarning("MarkInvalidatedAsync: PromotedFixture {Id} not found", id);
            return;
        }

        var now = DateTime.UtcNow;
        entity.Status = PromotedFixtureStatus.Invalidated;
        entity.InvalidatedAt = now;
        entity.InvalidationReason = reason.Length > 500 ? reason[..500] : reason;
        entity.UpdatedAt = now;

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "PromotedFixture {Id} marked Invalidated (reason: {Reason})", id, entity.InvalidationReason);
    }

    public async Task<(List<PromotedFixture> Items, int TotalCount)> GetPagedAsync(
        PromotedFixtureStatus? status,
        string? site,
        int page,
        int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 200) pageSize = 200;

        var query = _context.PromotedFixtures.AsNoTracking().AsQueryable();

        if (status.HasValue)
            query = query.Where(x => x.Status == status.Value);

        if (!string.IsNullOrEmpty(site))
            query = query.Where(x => x.Site == site);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.PromotedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
