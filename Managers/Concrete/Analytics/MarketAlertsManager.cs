using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Services.Analytics;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Detects significant price changes, inventory surges, and long-listed
/// boats for the alerts feed. Split out of the old god
/// <c>AnalyticsManager.Alerts</c> partial (T-0688 Wave C).
/// </summary>
public sealed class MarketAlertsManager : IMarketAlertsManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketAlertsManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public MarketAlertsManager(
        SailboatNexusContext context,
        ILogger<MarketAlertsManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public Task<List<MarketAlertDto>> GetMarketAlertsAsync(int limit = 10, CancellationToken cancellationToken = default)
        => GetMarketAlertsCoreAsync(limit, _context, CancellationToken.None);

    public Task<List<MarketAlertDto>> GetMarketAlertsAsync(
        int limit,
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken)
        => GetMarketAlertsCoreAsync(limit, dbContext, cancellationToken);

    private async Task<List<MarketAlertDto>> GetMarketAlertsCoreAsync(
        int limit,
        SailboatNexusContext ctx,
        CancellationToken ct)
    {
        try
        {
            _logger.LogDebug("Fetching market alerts with limit {Limit}", limit);

            return await _cacheService.GetOrSetAsync(
                $"analytics:alerts:{limit}",
                async () =>
                {
                    var alerts = new List<MarketAlertDto>();
                    var alertId = 1;

                    // 1. Detect significant price drops (>10% in last 7 days)
                    var sevenDaysAgo = DateTime.UtcNow.AddDays(-7);
                    var significantPriceDrops = await ctx.PriceHistories
                        .Include(ph => ph.BoatListing)
                        .Where(ph => ph.RecordedDate >= sevenDaysAgo && ph.BoatListing != null && ph.BoatListing.IsActive)
                        .GroupBy(ph => ph.BoatListingId)
                        .Select(g => new
                        {
                            BoatListingId = g.Key,
                            OldPrice = g.OrderBy(x => x.RecordedDate).First().Price,
                            NewPrice = g.OrderByDescending(x => x.RecordedDate).First().Price,
                            Make = g.First().BoatListing!.Make,
                            Model = g.First().BoatListing!.Model,
                            Title = g.First().BoatListing!.Title
                        })
                        .Where(x => x.OldPrice > 0 && (x.OldPrice - x.NewPrice) / x.OldPrice > 0.10m)
                        .Take(limit / 3)
                        .ToListAsync(ct);

                    foreach (var drop in significantPriceDrops)
                    {
                        var percentDrop = (drop.OldPrice - drop.NewPrice) / drop.OldPrice * 100;
                        alerts.Add(new MarketAlertDto
                        {
                            Id = alertId++,
                            Title = $"Price Drop Alert: {drop.Make} {drop.Model}",
                            Description = $"{drop.Title} dropped {percentDrop:F1}% from ${drop.OldPrice:N0} to ${drop.NewPrice:N0}",
                            Type = "opportunity",
                            Severity = percentDrop > 20 ? "high" : "medium",
                            Category = "price",
                            RelatedValue = percentDrop,
                            RelatedEntityType = "boat",
                            RelatedEntityId = drop.BoatListingId,
                            IsActive = true
                        });
                    }

                    // 2. Detect new listings surge (unusual volume for a make)
                    var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
                    var newListingsByMake = await ctx.BoatListings
                        .Where(bl => bl.IsActive && !bl.IsDeleted && bl.FirstSeenDate >= thirtyDaysAgo && bl.Make != null)
                        .GroupBy(bl => bl.Make)
                        .Select(g => new
                        {
                            Make = g.Key,
                            Count = g.Count()
                        })
                        .OrderByDescending(x => x.Count)
                        .Take(3)
                        .ToListAsync(ct);

                    foreach (var surge in newListingsByMake.Where(x => x.Count >= 5))
                    {
                        alerts.Add(new MarketAlertDto
                        {
                            Id = alertId++,
                            Title = $"Inventory Surge: {surge.Make}",
                            Description = $"{surge.Count} new {surge.Make} listings added in the last 30 days",
                            Type = "alert",
                            Severity = surge.Count > 10 ? "high" : "medium",
                            Category = "inventory",
                            RelatedValue = surge.Count,
                            RelatedEntityType = "make",
                            IsActive = true
                        });
                    }

                    // 3. Detect price increases (potential market heat)
                    var priceIncreases = await ctx.PriceHistories
                        .Include(ph => ph.BoatListing)
                        .Where(ph => ph.RecordedDate >= sevenDaysAgo && ph.BoatListing != null && ph.BoatListing.IsActive)
                        .GroupBy(ph => ph.BoatListingId)
                        .Select(g => new
                        {
                            BoatListingId = g.Key,
                            OldPrice = g.OrderBy(x => x.RecordedDate).First().Price,
                            NewPrice = g.OrderByDescending(x => x.RecordedDate).First().Price,
                            Make = g.First().BoatListing!.Make,
                            Model = g.First().BoatListing!.Model
                        })
                        .Where(x => x.OldPrice > 0 && (x.NewPrice - x.OldPrice) / x.OldPrice > 0.05m)
                        .Take(limit / 3)
                        .ToListAsync(ct);

                    foreach (var increase in priceIncreases)
                    {
                        var percentIncrease = (increase.NewPrice - increase.OldPrice) / increase.OldPrice * 100;
                        alerts.Add(new MarketAlertDto
                        {
                            Id = alertId++,
                            Title = $"Price Increase: {increase.Make} {increase.Model}",
                            Description = $"Price increased {percentIncrease:F1}% - consider acting quickly if interested",
                            Type = "alert",
                            Severity = "low",
                            Category = "price",
                            RelatedValue = percentIncrease,
                            RelatedEntityType = "boat",
                            RelatedEntityId = increase.BoatListingId,
                            IsActive = true
                        });
                    }

                    // 4. Long-listed boats (potential negotiation opportunities)
                    var sixtyDaysAgo = DateTime.UtcNow.AddDays(-60);
                    var longListedBoats = await ctx.BoatListings
                        .Where(bl => bl.IsActive && !bl.IsDeleted && bl.FirstSeenDate <= sixtyDaysAgo && !bl.SoldDate.HasValue)
                        .OrderBy(bl => bl.FirstSeenDate)
                        .Take(limit / 3)
                        .Select(bl => new
                        {
                            bl.Id,
                            bl.Make,
                            bl.Model,
                            bl.Price,
                            DaysOnMarket = EF.Functions.DateDiffDay(bl.FirstSeenDate, DateTime.UtcNow)
                        })
                        .ToListAsync(ct);

                    foreach (var boat in longListedBoats)
                    {
                        alerts.Add(new MarketAlertDto
                        {
                            Id = alertId++,
                            Title = $"Negotiation Opportunity: {boat.Make} {boat.Model}",
                            Description = $"Listed for {boat.DaysOnMarket} days at ${boat.Price:N0} - seller may be motivated",
                            Type = "opportunity",
                            Severity = boat.DaysOnMarket > 90 ? "high" : "medium",
                            Category = "inventory",
                            RelatedValue = boat.DaysOnMarket,
                            RelatedEntityType = "boat",
                            RelatedEntityId = boat.Id,
                            IsActive = true
                        });
                    }

                    _logger.LogInformation("Generated {Count} market alerts", alerts.Count);
                    return alerts.Take(limit).ToList();
                },
                AnalyticsCachePolicy.MarketAlerts);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching market alerts");
            return new List<MarketAlertDto>();
        }
    }
}
