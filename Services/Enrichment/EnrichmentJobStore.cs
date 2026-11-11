#nullable enable
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment;

public sealed class EnrichmentJobStore : IEnrichmentJobStore
{
    private readonly SailboatNexusContext _db;

    public EnrichmentJobStore(SailboatNexusContext db)
    {
        _db = db;
    }

    public async Task<BoatEnrichmentJob?> LoadAsync(int jobId, CancellationToken ct) =>
        await _db.BoatEnrichmentJobs
            .Include(j => j.Matches)
            .Include(j => j.Boat)
            .Include(j => j.BoatListing)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct);

    public async Task<BoatEnrichmentJob?> LoadByCorrelationIdAsync(string correlationId, CancellationToken ct) =>
        await _db.BoatEnrichmentJobs
            .Include(j => j.Matches)
            .FirstOrDefaultAsync(j => j.CorrelationId == correlationId, ct);

    public async Task SaveAsync(BoatEnrichmentJob job, CancellationToken ct)
    {
        _db.BoatEnrichmentJobs.Update(job);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<BoatEnrichmentJob> CreateAsync(BoatEnrichmentJob job, CancellationToken ct)
    {
        _db.BoatEnrichmentJobs.Add(job);
        await _db.SaveChangesAsync(ct);
        return job;
    }

    public async Task<BoatEnrichmentJob?> FindDuplicateAsync(StartEnrichmentRunRequest req, CancellationToken ct)
    {
        var activeStates = new[]
        {
            EnrichmentStatus.Pending,
            EnrichmentStatus.Queued,
            EnrichmentStatus.Running,
            EnrichmentStatus.AwaitingCallback,
            EnrichmentStatus.AwaitingModeration,
        };

        return await _db.BoatEnrichmentJobs
            .Where(j => activeStates.Contains(j.Status))
            .Where(j => j.Scope == req.Scope)
            .Where(j => j.BoatId == req.BoatId)
            .Where(j => j.BoatListingId == req.BoatListingId)
            .Where(j => j.Make == req.Make)
            .Where(j => j.Model == req.Model)
            .Where(j => j.Year == req.Year)
            .OrderByDescending(j => j.CreatedUtc)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<(IReadOnlyList<BoatEnrichmentJob> Items, int Total)> QueryAsync(
        EnrichmentJobFilter filter, CancellationToken ct)
    {
        var query = _db.BoatEnrichmentJobs.AsNoTracking().AsQueryable();

        if (filter.Scope is { } scope) query = query.Where(j => j.Scope == scope);
        if (filter.Status is { } status) query = query.Where(j => j.Status == status);
        if (filter.Moderation is { } mod) query = query.Where(j => j.Moderation == mod);
        if (filter.BoatId is { } boatId) query = query.Where(j => j.BoatId == boatId);
        if (filter.BoatListingId is { } listingId) query = query.Where(j => j.BoatListingId == listingId);
        if (filter.From is { } from) query = query.Where(j => j.CreatedUtc >= from);
        if (filter.To is { } to) query = query.Where(j => j.CreatedUtc <= to);

        var total = await query.CountAsync(ct);

        var page = Math.Max(1, filter.Page);
        var size = Math.Clamp(filter.PageSize, 1, 200);

        var items = await query
            .OrderByDescending(j => j.CreatedUtc)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return (items, total);
    }
}
