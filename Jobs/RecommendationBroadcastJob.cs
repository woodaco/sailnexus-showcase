using Hangfire;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Recommendations;

namespace SailNexus.Jobs;

public class RecommendationBroadcastJob
{
    // T-0688: broadcasts market-trend + seasonal insight refreshes — takes
    // only the IMarketTrendsManager narrow surface from the recommendation
    // family.
    private readonly IMarketTrendsManager _marketTrends;
    private readonly IHubContext<RecommendationHub> _hubContext;
    private readonly SailboatNexusContext _dbContext;
    private readonly ILogger<RecommendationBroadcastJob> _logger;

    public RecommendationBroadcastJob(
        IMarketTrendsManager marketTrends,
        IHubContext<RecommendationHub> hubContext,
        SailboatNexusContext dbContext,
        ILogger<RecommendationBroadcastJob> logger)
    {
        _marketTrends = marketTrends;
        _hubContext = hubContext;
        _dbContext = dbContext;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("recommendations")]
    public async Task BroadcastMarketTrendsAsync()
    {
        _logger.LogInformation("Starting market trends broadcast");

        try
        {
            var trends = await _marketTrends.PredictMarketTrendsAsync(new DTOs.Boats.RecommendationRequest());

            if (trends != null)
            {
                await _hubContext.Clients.Group("recommendations")
                    .SendAsync(SignalRMethods.Recommendation.MarketTrendsUpdate, trends);

                _logger.LogInformation("Broadcast market trends to all recommendation subscribers");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to broadcast market trends");
            throw;
        }
    }

    [Queue("recommendations")]
    public async Task NotifyNewRecommendationsAsync(string userId, int count)
    {
        try
        {
            await _hubContext.Clients.Group($"user-{userId}")
                .SendAsync(SignalRMethods.Recommendation.NewRecommendationsAvailable, new
                {
                    count,
                    message = $"You have {count} new boat recommendations!",
                    timestamp = DateTime.UtcNow
                });

            _logger.LogDebug("Notified user {UserId} of {Count} new recommendations", userId, count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to notify user {UserId} of new recommendations", userId);
        }
    }

    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("recommendations")]
    public async Task RecalculateAndBroadcastScoresAsync()
    {
        _logger.LogInformation("Starting recommendation score recalculation broadcast");

        try
        {
            var cutoffTime = DateTime.UtcNow.AddHours(-2.5);

            var recentPriceHistories = await _dbContext.PriceHistories
                .Where(ph => ph.RecordedDate >= cutoffTime)
                .Select(ph => new { ph.BoatListingId, ph.Price, ph.RecordedDate })
                .OrderByDescending(ph => ph.RecordedDate)
                .ToListAsync();

            var boatsWithChanges = recentPriceHistories
                .GroupBy(ph => ph.BoatListingId)
                .Select(g => new
                {
                    BoatListingId = g.Key,
                    NewPrice = g.First().Price,
                    RecordedDate = g.First().RecordedDate
                })
                .Take(50)
                .ToList();

            if (!boatsWithChanges.Any())
            {
                _logger.LogDebug("No price changes to broadcast in the last 2 hours");
                return;
            }

            // Batch-load listings + price history to avoid N+1 queries inside the loop.
            var changeBoatIds = boatsWithChanges.Select(b => b.BoatListingId).ToList();

            var boatListingsDict = await _dbContext.BoatListings
                .Where(bl => changeBoatIds.Contains(bl.Id))
                .ToDictionaryAsync(bl => bl.Id);

            var allPriceHistories = await _dbContext.PriceHistories
                .Where(ph => changeBoatIds.Contains(ph.BoatListingId))
                .OrderByDescending(ph => ph.RecordedDate)
                .ToListAsync();

            foreach (var boat in boatsWithChanges)
            {
                if (!boatListingsDict.TryGetValue(boat.BoatListingId, out var boatListing))
                    continue;

                var previousPrice = allPriceHistories
                    .Where(ph => ph.BoatListingId == boat.BoatListingId && ph.RecordedDate < boat.RecordedDate)
                    .Select(ph => (decimal?)ph.Price)
                    .FirstOrDefault();

                var priceChange = previousPrice.HasValue
                    ? boat.NewPrice - previousPrice.Value
                    : 0m;

                var scoreUpdate = new
                {
                    boatId = boat.BoatListingId,
                    newScore = boatListing.DealScore ?? 0,
                    reason = priceChange < 0 ? "Price reduced" : priceChange > 0 ? "Price increased" : "Price updated",
                    priceChange = priceChange,
                    newPrice = boat.NewPrice,
                    timestamp = DateTime.UtcNow
                };

                await _hubContext.Clients.Group("recommendations")
                    .SendAsync(SignalRMethods.Recommendation.RecommendationScoreUpdate, scoreUpdate);
            }

            _logger.LogInformation("Broadcast {Count} score updates", boatsWithChanges.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to recalculate and broadcast scores");
            throw;
        }
    }

    [Queue("recommendations")]
    public async Task BroadcastDealQualityUpdateAsync(int boatId, DealQualityScore dealQuality)
    {
        try
        {
            await _hubContext.Clients.Group($"deal-monitor-{boatId}")
                .SendAsync(SignalRMethods.Recommendation.DealQualityUpdate, new
                {
                    boatId,
                    dealQuality,
                    timestamp = DateTime.UtcNow
                });

            await _hubContext.Clients.Group("recommendations")
                .SendAsync(SignalRMethods.Recommendation.DealQualityUpdate, new
                {
                    boatId,
                    dealQuality,
                    timestamp = DateTime.UtcNow
                });

            _logger.LogDebug("Broadcast deal quality update for boat {BoatId}", boatId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast deal quality update for boat {BoatId}", boatId);
        }
    }

    [AutomaticRetry(Attempts = 2)]
    [Queue("recommendations")]
    public async Task BroadcastSeasonalInsightsAsync()
    {
        _logger.LogInformation("Starting seasonal insights broadcast");

        try
        {
            var insights = await _marketTrends.GetSeasonalInsightsAsync(new DTOs.Boats.RecommendationRequest());

            if (insights != null)
            {
                await _hubContext.Clients.Group("recommendations")
                    .SendAsync(SignalRMethods.Recommendation.SeasonalInsightsUpdate, insights);

                _logger.LogInformation("Broadcast seasonal insights to all subscribers");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to broadcast seasonal insights");
            throw;
        }
    }

    [Queue("recommendations")]
    public async Task NotifySimilarBoatsFoundAsync(string userId, int originalBoatId, List<SimilarBoat> similarBoats)
    {
        try
        {
            await _hubContext.Clients.Group($"user-{userId}")
                .SendAsync(SignalRMethods.Recommendation.SimilarBoatsFound, new
                {
                    originalBoatId,
                    similarBoats,
                    count = similarBoats.Count,
                    timestamp = DateTime.UtcNow
                });

            _logger.LogDebug("Notified user {UserId} of {Count} similar boats to boat {BoatId}",
                userId, similarBoats.Count, originalBoatId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to notify user {UserId} of similar boats", userId);
        }
    }
}
