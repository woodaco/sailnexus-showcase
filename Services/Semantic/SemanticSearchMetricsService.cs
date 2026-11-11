using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Analytics;

namespace SailNexus.Services.Semantic;

/// <summary>
/// EF-backed implementation. Writes are isolated in a try/catch so telemetry failures never
/// bubble up to the search caller — observability is always best-effort, not load-bearing.
/// </summary>
public class SemanticSearchMetricsService : ISemanticSearchMetricsService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<SemanticSearchMetricsService> _logger;

    public SemanticSearchMetricsService(
        SailboatNexusContext context,
        ILogger<SemanticSearchMetricsService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<long?> RecordSearchEventAsync(SemanticSearchEvent evt, CancellationToken ct = default)
    {
        try
        {
            evt.ZeroResults = evt.TotalResultCount == 0;
            if (evt.CreatedAt == default)
            {
                evt.CreatedAt = DateTime.UtcNow;
            }

            _context.SemanticSearchEvents.Add(evt);
            await _context.SaveChangesAsync(ct);
            return evt.Id;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogDebug(ex, "Failed to persist semantic search event (non-fatal)");
            return null;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            _logger.LogDebug(ex, "SQL error recording semantic search event (non-fatal)");
            return null;
        }
    }

    public async Task<bool> RecordClickAsync(long searchEventId, int boatId, CancellationToken ct = default)
    {
        try
        {
            var evt = await _context.SemanticSearchEvents
                .FirstOrDefaultAsync(e => e.Id == searchEventId, ct);
            if (evt == null) return false;

            evt.ClickedBoatId = boatId;
            evt.ClickedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogDebug(ex, "Failed to persist click on search event {EventId}", searchEventId);
            return false;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            _logger.LogDebug(ex, "SQL error recording click on search event {EventId}", searchEventId);
            return false;
        }
    }

    public async Task<SemanticSearchMetricsDto> GetMetricsAsync(int days = 7, CancellationToken ct = default)
    {
        var since = DateTime.UtcNow.AddDays(-Math.Max(1, days));

        var baseQuery = _context.SemanticSearchEvents.Where(e => e.CreatedAt >= since);

        var totalQueries = await baseQuery.CountAsync(ct);
        if (totalQueries == 0)
        {
            return new SemanticSearchMetricsDto();
        }

        var zeroResultQueries = await baseQuery.CountAsync(e => e.ZeroResults, ct);
        var clickedEvents = await baseQuery.CountAsync(e => e.ClickedBoatId != null, ct);
        var avgTime = await baseQuery.AverageAsync(e => (double)e.SearchTimeMs, ct);
        var uniqueUsers = await baseQuery
            .Where(e => e.UserId != null)
            .Select(e => e.UserId)
            .Distinct()
            .CountAsync(ct);

        var topQueries = await baseQuery
            .GroupBy(e => e.Query)
            .Select(g => new TopQueryDto
            {
                Query = g.Key,
                Count = g.Count(),
                AverageResultCount = g.Average(e => (double)e.TotalResultCount)
            })
            .OrderByDescending(q => q.Count)
            .Take(10)
            .ToListAsync(ct);

        return new SemanticSearchMetricsDto
        {
            TotalQueries = totalQueries,
            ZeroResultQueries = zeroResultQueries,
            ZeroResultRate = totalQueries > 0 ? (double)zeroResultQueries / totalQueries : 0,
            AverageSearchTimeMs = Math.Round(avgTime, 1),
            UniqueUsers = uniqueUsers,
            ClickedEvents = clickedEvents,
            ClickThroughRate = totalQueries > 0 ? (double)clickedEvents / totalQueries : 0,
            TopQueries = topQueries
        };
    }
}
