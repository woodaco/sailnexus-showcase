using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

public sealed class MarketSegmentService : IMarketSegmentService
{
    private readonly SailboatNexusContext _context;

    public MarketSegmentService(SailboatNexusContext context)
    {
        _context = context;
    }

    public async Task<List<MarketSegmentDto>> GetMarketSegmentsAsync(int marketIntelligenceId)
    {
        var segments = await _context.MarketSegmentResults
            .Where(s => s.MarketIntelligenceResultId == marketIntelligenceId)
            .OrderByDescending(s => s.MarketSharePercentage)
            .ToListAsync();

        return segments.Select(SemanticDtoMappers.MapToMarketSegmentDto).ToList();
    }

    public async Task<List<MarketSegmentDto>> GetTopMarketSegmentsAsync(int limit = 10)
    {
        var segments = await _context.MarketSegmentResults
            .OrderByDescending(s => s.MarketSharePercentage)
            .ThenByDescending(s => s.GrowthRate)
            .Take(limit)
            .ToListAsync();

        return segments.Select(SemanticDtoMappers.MapToMarketSegmentDto).ToList();
    }

    public async Task<List<MarketSegmentDto>> SearchMarketSegmentsAsync(
        string? searchTerm = null,
        string? segmentType = null,
        decimal? minGrowthRate = null,
        int skip = 0,
        int take = 50)
    {
        var query = _context.MarketSegmentResults.AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(s =>
                s.SegmentName.Contains(searchTerm) ||
                s.Description!.Contains(searchTerm));
        }

        if (!string.IsNullOrWhiteSpace(segmentType))
            query = query.Where(s => s.SegmentType == segmentType);

        if (minGrowthRate.HasValue)
            query = query.Where(s => s.GrowthRate >= minGrowthRate.Value);

        var segments = await query
            .OrderByDescending(s => s.MarketSharePercentage)
            .Skip(skip)
            .Take(take)
            .ToListAsync();

        return segments.Select(SemanticDtoMappers.MapToMarketSegmentDto).ToList();
    }
}
