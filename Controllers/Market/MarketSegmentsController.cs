using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Market;

namespace SailNexus.Controllers.Market;

/// <summary>
/// Lists known market segments (from the rolling-trend aggregation) so the
/// MarketWatch subscription UI can show a typeahead of real segments instead
/// of asking users to type a SegmentKey blindly.
/// </summary>
[ApiController]
[Route("api/market/segments")]
[Authorize]
public class MarketSegmentsController : ControllerBase
{
    private const int MaxTake = 100;
    private const int DefaultTake = 25;
    private static readonly TimeSpan FreshnessWindow = TimeSpan.FromDays(30);

    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketSegmentsController> _logger;

    public MarketSegmentsController(SailboatNexusContext context, ILogger<MarketSegmentsController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MarketSegmentDto>>>> List(
        [FromQuery] string? search = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = DefaultTake,
        CancellationToken ct = default)
    {
        var cappedTake = Math.Clamp(take, 1, MaxTake);
        var cutoff = DateTime.UtcNow - FreshnessWindow;

        // Latest trend row per SegmentKey within the freshness window. Filters
        // by the search term against Make/Model so the typeahead is fast.
        var query = _context.MarketTrends
            .AsNoTracking()
            .Where(t => t.TrendDate >= cutoff && t.SegmentKey != null);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var like = search.Trim();
            query = query.Where(t => EF.Functions.Like(t.Make, $"%{like}%")
                                  || EF.Functions.Like(t.Model, $"%{like}%"));
        }

        // "Latest row per SegmentKey" as a correlated NOT EXISTS: EF Core
        // cannot translate GroupBy + First() over the whole entity followed
        // by a projection (it fails at runtime with an 'EmptyProjectionMember'
        // KeyNotFoundException → 500), but "no newer row for the same key"
        // is plain SQL.
        var rows = await query
            .Where(t => !query.Any(x => x.SegmentKey == t.SegmentKey && x.TrendDate > t.TrendDate))
            .OrderByDescending(t => t.TrendDate)
            .ThenBy(t => t.SegmentKey)
            .Skip(Math.Max(0, skip))
            .Take(cappedTake)
            .Select(t => new MarketSegmentDto(
                t.SegmentKey!,
                t.Make,
                t.Model,
                t.LengthRange,
                t.Region,
                t.ActiveListingCount,
                t.TrendDate))
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<MarketSegmentDto>>.Ok(rows));
    }
}
