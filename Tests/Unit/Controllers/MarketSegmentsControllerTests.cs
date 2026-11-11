using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Controllers.Market;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Market;
using SailNexus.Models.Analytics;
using SailNexus.Tests.Unit.Enrichment;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Runs the segments query against a real relational provider (SQLite
/// in-memory) so the "latest row per SegmentKey" shape is actually
/// translated to SQL. The previous GroupBy+First() formulation only failed
/// at translation time, which the InMemory provider never exercises.
/// </summary>
[Trait("Category", "Unit")]
public sealed class MarketSegmentsControllerTests : IDisposable
{
    private readonly SailboatNexusContext _db = EnrichmentTestFactory.NewSqliteDb();

    private MarketSegmentsController CreateController()
        => new(_db, Mock.Of<Microsoft.Extensions.Logging.ILogger<MarketSegmentsController>>());

    private static MarketTrend Trend(string key, string make, string model, DateTime date, int active)
        => new()
        {
            Make = make,
            Model = model,
            SegmentKey = key,
            TrendDate = date,
            ActiveListingCount = active,
            PeriodStart = date.AddMonths(-1),
            PeriodEnd = date,
        };

    private static IReadOnlyList<MarketSegmentDto> Unwrap(ActionResult<ApiResponse<IReadOnlyList<MarketSegmentDto>>> result)
    {
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var envelope = Assert.IsType<ApiResponse<IReadOnlyList<MarketSegmentDto>>>(ok.Value);
        Assert.True(envelope.Success);
        Assert.NotNull(envelope.Data);
        return envelope.Data!;
    }

    [Fact]
    public async Task List_ReturnsOnlyTheNewestRowPerSegment_NewestFirst()
    {
        var now = DateTime.UtcNow;
        _db.MarketTrends.AddRange(
            Trend("catalina-34", "Catalina", "34", now.AddDays(-10), 3),
            Trend("catalina-34", "Catalina", "34", now.AddDays(-1), 7),
            Trend("beneteau-40", "Beneteau", "Oceanis 40", now.AddDays(-5), 2),
            Trend("beneteau-40", "Beneteau", "Oceanis 40", now.AddDays(-20), 9),
            Trend("hunter-30", "Hunter", "30", now.AddDays(-3), 1),
            // Outside the 30-day freshness window: must not surface.
            Trend("stale-key", "Old", "Boat", now.AddDays(-45), 4));
        await _db.SaveChangesAsync();

        var rows = Unwrap(await CreateController().List());

        Assert.Equal(new[] { "catalina-34", "hunter-30", "beneteau-40" }, rows.Select(r => r.SegmentKey));
        Assert.Equal(7, rows.Single(r => r.SegmentKey == "catalina-34").ActiveListingCount);
        Assert.Equal(2, rows.Single(r => r.SegmentKey == "beneteau-40").ActiveListingCount);
    }

    [Fact]
    public async Task List_FiltersBySearch_AndHonoursSkipTake()
    {
        var now = DateTime.UtcNow;
        _db.MarketTrends.AddRange(
            Trend("catalina-34", "Catalina", "34", now.AddDays(-1), 3),
            Trend("catalina-30", "Catalina", "30", now.AddDays(-2), 3),
            Trend("beneteau-40", "Beneteau", "Oceanis 40", now.AddDays(-3), 2));
        await _db.SaveChangesAsync();

        var controller = CreateController();

        var filtered = Unwrap(await controller.List(search: "catal"));
        Assert.Equal(new[] { "catalina-34", "catalina-30" }, filtered.Select(r => r.SegmentKey));

        var paged = Unwrap(await controller.List(skip: 1, take: 1));
        Assert.Equal(new[] { "catalina-30" }, paged.Select(r => r.SegmentKey));
    }

    [Fact]
    public async Task List_WithNoTrends_ReturnsEmptyList()
    {
        var rows = Unwrap(await CreateController().List());
        Assert.Empty(rows);
    }

    public void Dispose() => _db.Dispose();
}
