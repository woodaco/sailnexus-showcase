using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Market;
using SailNexus.Models.Listings;
using SailNexus.Services;
using SailNexus.Services.Integration;

namespace SailNexus.Services.Market;

public sealed class MarketNarrativeClient : IMarketNarrativeClient
{
    private const int AnchorListingsTop = 10;

    private readonly ILlmMarketAndValueClient _python;
    private readonly SailboatNexusContext _context;

    public MarketNarrativeClient(ILlmMarketAndValueClient python, SailboatNexusContext context)
    {
        _python = python;
        _context = context;
    }

    public async Task<MarketNarrative> GenerateAsync(
        MarketStatistics statistics,
        MarketQuery filters,
        CancellationToken cancellationToken)
    {
        var anchors = await FetchAnchorListings(statistics, filters, cancellationToken);

        var narrative = await _python.GenerateMarketContextNarrativeAsync(
            statistics,
            filters,
            anchors,
            cancellationToken);

        // Python signals unavailability with null. Callers translate that
        // into MarketContextStatus.StatsOnlyNarrativeUnavailable.
        return narrative ?? MarketNarrative.InsufficientData(
            "Narrative unavailable — AI service did not respond.");
    }

    private async Task<IReadOnlyList<BoatListing>> FetchAnchorListings(
        MarketStatistics stats,
        MarketQuery filters,
        CancellationToken ct)
    {
        var query = _context.BoatListings.AsNoTracking().Where(b => b.IsActive);
        if (filters.MinPrice.HasValue) query = query.Where(b => b.Price >= filters.MinPrice.Value);
        if (filters.MaxPrice.HasValue) query = query.Where(b => b.Price <= filters.MaxPrice.Value);
        if (filters.MinLengthFt.HasValue) query = query.Where(b => b.LengthOverall >= filters.MinLengthFt.Value);
        if (filters.MaxLengthFt.HasValue) query = query.Where(b => b.LengthOverall <= filters.MaxLengthFt.Value);
        if (!string.IsNullOrWhiteSpace(filters.Make)) query = query.Where(b => b.Make == filters.Make);
        if (!string.IsNullOrWhiteSpace(filters.Model)) query = query.Where(b => b.Model == filters.Model);

        return await query
            .OrderByDescending(b => b.FirstSeenDate)
            .Take(AnchorListingsTop)
            .ToListAsync(ct);
    }
}
