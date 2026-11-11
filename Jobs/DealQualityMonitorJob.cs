using System.Text.Json;
using Hangfire;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Prometheus;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Models.Catalog;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Monitoring;
using SailNexus.Services.Analytics;
using SailNexus.Services.DomainEvents;

namespace SailNexus.Jobs;

/// <summary>
/// Background job for monitoring deal quality changes and price movements.
/// Handles:
/// - Price reduction alerts
/// - Deal quality score updates
/// - Hot deal notifications
/// - Market position changes
/// </summary>
public class DealQualityMonitorJob
{
    private readonly SailboatNexusContext _dbContext;
    // T-0688: deal-quality monitor only calls AnalyzeDealQualityAsync — takes
    // the IDealQualityAnalyzer narrow surface from the recommendation family.
    private readonly IDealQualityAnalyzer _dealQuality;
    private readonly IHubContext<RecommendationHub> _hubContext;
    private readonly IAnalyticsCacheInvalidator _cacheInvalidator;
    private readonly ICatalogDomainEventPublisher _domainEvents;
    private readonly IOutboxNotifier _outboxNotifier;
    private readonly ILogger<DealQualityMonitorJob> _logger;

    private const decimal SIGNIFICANT_PRICE_DROP_PERCENT = 5m;
    private const decimal HOT_DEAL_THRESHOLD = 85m;
    private const decimal SCORE_CHANGE_FLOOR = 0.5m;

    public DealQualityMonitorJob(
        SailboatNexusContext dbContext,
        IDealQualityAnalyzer dealQuality,
        IHubContext<RecommendationHub> hubContext,
        IAnalyticsCacheInvalidator cacheInvalidator,
        ICatalogDomainEventPublisher domainEvents,
        IOutboxNotifier outboxNotifier,
        ILogger<DealQualityMonitorJob> logger)
    {
        _dbContext = dbContext;
        _dealQuality = dealQuality;
        _hubContext = hubContext;
        _cacheInvalidator = cacheInvalidator;
        _domainEvents = domainEvents;
        _outboxNotifier = outboxNotifier;
        _logger = logger;
    }

    /// <summary>
    /// Stages a <see cref="CatalogEventType.DealScoreChanged"/> outbox row if
    /// the score change exceeds the idempotency floor. No-op when oldScore and
    /// newScore are within <see cref="SCORE_CHANGE_FLOOR"/> to avoid event
    /// spam from re-runs with stable scores.
    /// </summary>
    private void StageDealScoreChanged(int boatListingId, decimal? oldScore, decimal newScore)
    {
        if (oldScore.HasValue && Math.Abs(oldScore.Value - newScore) < SCORE_CHANGE_FLOOR) return;

        var payload = JsonSerializer.Serialize(new
        {
            from = oldScore ?? 0m,
            to = newScore,
            crossedUp = (oldScore ?? 0m) < HOT_DEAL_THRESHOLD && newScore >= HOT_DEAL_THRESHOLD,
            threshold = HOT_DEAL_THRESHOLD,
        });

        _domainEvents.Stage(CatalogEventType.DealScoreChanged, boatListingId, payload);
    }

    /// <summary>
    /// Monitor price changes and update deal quality scores.
    /// Runs every 2 hours to catch price movements.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("recommendations")]
    public async Task MonitorPriceChangesAsync()
    {
        // W7-10: LLM wait removed — DealQualityAnalyzer no longer calls the LLM
        // (SwotBuilder is fully heuristic since T-0688), so the wait was
        // vestigial and forced a 2-minute startup stall for no reason.
        _logger.LogInformation("Starting deal quality monitoring - checking for price changes");

        using var timer = AnalyticsMetrics.JobDurationSeconds.WithLabels("DealQualityMonitor.PriceChanges").NewTimer();
        try
        {
            var cutoffTime = DateTime.UtcNow.AddHours(-2);

            // Get boats with recent price changes
            var recentPriceChanges = await _dbContext.PriceHistories
                .Where(ph => ph.RecordedDate >= cutoffTime)
                .GroupBy(ph => ph.BoatListingId)
                .Select(g => new
                {
                    BoatListingId = g.Key,
                    LatestPrice = g.OrderByDescending(ph => ph.RecordedDate).First().Price,
                    LatestRecordedDate = g.Max(ph => ph.RecordedDate)
                })
                .ToListAsync();

            if (!recentPriceChanges.Any())
            {
                _logger.LogDebug("No recent price changes to process");
                return;
            }

            _logger.LogInformation("Processing {Count} boats with recent price changes", recentPriceChanges.Count);

            // Batch-load all boat listings and previous price records upfront to avoid N+1 queries
            var boatIds = recentPriceChanges.Select(c => c.BoatListingId).ToList();

            var boatListingsDict = await _dbContext.BoatListings
                .Where(bl => boatIds.Contains(bl.Id))
                .ToDictionaryAsync(bl => bl.Id);

            // For each boat, get the most recent price record BEFORE the latest change
            // We need the previous price for comparison, so load all price histories for these boats
            var allPriceHistories = await _dbContext.PriceHistories
                .Where(ph => boatIds.Contains(ph.BoatListingId))
                .OrderByDescending(ph => ph.RecordedDate)
                .ToListAsync();

            var previousPricesByBoat = new Dictionary<int, decimal?>();
            foreach (var change in recentPriceChanges)
            {
                var previousRecord = allPriceHistories
                    .Where(ph => ph.BoatListingId == change.BoatListingId && ph.RecordedDate < change.LatestRecordedDate)
                    .OrderByDescending(ph => ph.RecordedDate)
                    .FirstOrDefault();
                previousPricesByBoat[change.BoatListingId] = previousRecord?.Price;
            }

            var priceDropCount = 0;
            var hotDealsFound = 0;

            foreach (var change in recentPriceChanges)
            {
                try
                {
                    if (!previousPricesByBoat.TryGetValue(change.BoatListingId, out var previousPrice) || !previousPrice.HasValue)
                        continue;

                    var priceChange = change.LatestPrice - previousPrice.Value;
                    var percentChange = previousPrice.Value > 0
                        ? (priceChange / previousPrice.Value) * 100
                        : 0;

                    if (!boatListingsDict.TryGetValue(change.BoatListingId, out var boatListing))
                        continue;

                    if (!boatListing.IsActive)
                        continue;

                    // Check for significant price drop
                    if (percentChange <= -SIGNIFICANT_PRICE_DROP_PERCENT)
                    {
                        priceDropCount++;

                        // Recalculate deal quality
                        var dealQuality = await _dealQuality.AnalyzeDealQualityAsync(
                            change.BoatListingId,
                            new UserPreferences());

                        // Stage outbox event BEFORE mutating the score so we
                        // can capture the from/to delta. Commits in the same
                        // SaveChangesAsync at the bottom of the loop.
                        var oldDealScore = boatListing.DealScore;
                        StageDealScoreChanged(boatListing.Id, oldDealScore, dealQuality.OverallScore);

                        // Update the boat's deal score
                        boatListing.DealScore = dealQuality.OverallScore;
                        boatListing.LastUpdatedDate = DateTime.UtcNow;
                        await _cacheInvalidator.InvalidateListingScopedAsync(boatListing.Id, false);

                        // Broadcast price drop alert
                        await BroadcastPriceDropAlertAsync(
                            boatListing,
                            previousPrice.Value,
                            change.LatestPrice,
                            percentChange,
                            dealQuality);

                        // Check if this is now a hot deal
                        if (dealQuality.OverallScore >= HOT_DEAL_THRESHOLD)
                        {
                            hotDealsFound++;
                            await BroadcastHotDealAlertAsync(boatListing, dealQuality);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to process price change for boat {BoatId}", change.BoatListingId);
                }
            }

            if (priceDropCount > 0 || hotDealsFound > 0)
            {
                await _dbContext.SaveChangesAsync();
                _outboxNotifier.KickDrain();
            }

            _logger.LogInformation(
                "Deal quality monitoring complete: {PriceDrops} price drops, {HotDeals} hot deals found",
                priceDropCount, hotDealsFound);
        }
        catch (Exception ex)
        {
            AnalyticsMetrics.JobErrorsTotal.WithLabels("DealQualityMonitor.PriceChanges").Inc();
            _logger.LogError(ex, "Failed to monitor price changes");
            throw;
        }
    }

    /// <summary>
    /// Identify and notify about hot deals in the market.
    /// Runs every 4 hours to surface exceptional opportunities.
    /// </summary>
    [AutomaticRetry(Attempts = 2)]
    [Queue("recommendations")]
    public async Task IdentifyHotDealsAsync()
    {
        // W7-10: see MonitorPriceChangesAsync — LLM dependency removed.
        _logger.LogInformation("Starting hot deals identification");

        using var timer = AnalyticsMetrics.JobDurationSeconds.WithLabels("DealQualityMonitor.HotDeals").NewTimer();
        try
        {
            // Get active boats with high deal scores
            var potentialHotDeals = await _dbContext.BoatListings
                .Where(bl => bl.IsActive)
                .Where(bl => bl.DealScore >= HOT_DEAL_THRESHOLD)
                .OrderByDescending(bl => bl.DealScore)
                .Take(10)
                .ToListAsync();

            if (!potentialHotDeals.Any())
            {
                _logger.LogDebug("No hot deals found in current listings");
                return;
            }

            var hotDeals = new List<object>();
            var scoresUpdated = false;

            foreach (var boat in potentialHotDeals)
            {
                try
                {
                    var dealQuality = await _dealQuality.AnalyzeDealQualityAsync(
                        boat.Id,
                        new UserPreferences());

                    // Stage outbox event before mutating; commits with SaveChangesAsync below.
                    var oldDealScore = boat.DealScore;
                    StageDealScoreChanged(boat.Id, oldDealScore, dealQuality.OverallScore);

                    // Persist the deal score to the database
                    boat.DealScore = dealQuality.OverallScore;
                    boat.LastUpdatedDate = DateTime.UtcNow;
                    scoresUpdated = true;

                    if (dealQuality.OverallScore >= HOT_DEAL_THRESHOLD)
                    {
                        hotDeals.Add(new
                        {
                            boatId = boat.Id,
                            title = boat.Title,
                            price = boat.Price,
                            dealScore = dealQuality.OverallScore,
                            priceScore = dealQuality.PriceScore,
                            recommendation = dealQuality.Recommendation,
                            marketScore = dealQuality.MarketScore
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to analyze deal quality for boat {BoatId}", boat.Id);
                }
            }

            // Save all updated deal scores
            if (scoresUpdated)
            {
                await _dbContext.SaveChangesAsync();
                _outboxNotifier.KickDrain();
                _logger.LogDebug("Persisted deal scores for {Count} boats", potentialHotDeals.Count);
            }

            if (hotDeals.Any())
            {
                // Broadcast hot deals to all subscribers
                try
                {
                    await _hubContext.Clients.Group("recommendations")
                        .SendAsync(SignalRMethods.Recommendation.HotDealsUpdate, new
                        {
                            deals = hotDeals,
                            count = hotDeals.Count,
                            message = $"Found {hotDeals.Count} exceptional deals!",
                            timestamp = DateTime.UtcNow
                        });

                    _logger.LogInformation("Broadcast {Count} hot deals to subscribers", hotDeals.Count);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to broadcast hot deals update");
                    // Don't rethrow - don't fail the job for a broadcast failure
                }
            }
        }
        catch (Exception ex)
        {
            AnalyticsMetrics.JobErrorsTotal.WithLabels("DealQualityMonitor.HotDeals").Inc();
            _logger.LogError(ex, "Failed to identify hot deals");
            throw;
        }
    }

    /// <summary>
    /// Update deal scores for all active listings.
    /// Runs daily to keep deal quality scores current.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 300, 900 })]
    [DisableConcurrentExecution(timeoutInSeconds: 3600)]
    [Queue("maintenance")]
    public async Task UpdateAllDealScoresAsync(CancellationToken cancellationToken = default)
    {
        // W7-10: see MonitorPriceChangesAsync — LLM dependency removed.
        // Plain CancellationToken (not IJobCancellationToken): Hangfire 1.8
        // substitutes a real shutdown-linked token at execution time, and it
        // can be invoked directly (e.g. from AnalyticsWarmupJob) without the
        // JobCancellationToken.Null placeholder, whose ShutdownToken NREs.
        _logger.LogInformation("Starting daily deal score update for all active listings");

        try
        {
            // Get active listings, capped at 1000 per run to bound execution time
            const int maxListingsPerRun = 1000;
            var activeListings = await _dbContext.BoatListings
                .Where(bl => bl.IsActive)
                .OrderBy(bl => bl.LastUpdatedDate) // Prioritize least recently updated
                .Select(bl => bl.Id)
                .Take(maxListingsPerRun)
                .ToListAsync(cancellationToken);

            _logger.LogInformation("Updating deal scores for {Count} active listings (max {Max} per run)",
                activeListings.Count, maxListingsPerRun);

            var updatedCount = 0;
            var errorCount = 0;
            var batchSize = 50;

            for (var i = 0; i < activeListings.Count; i += batchSize)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var batch = activeListings.Skip(i).Take(batchSize).ToList();
                var nowUtc = DateTime.UtcNow;

                foreach (var boatId in batch)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        var dealQuality = await _dealQuality.AnalyzeDealQualityAsync(
                            boatId,
                            new UserPreferences());

                        // Targeted ExecuteUpdateAsync sidesteps BoatListing.RowVersion
                        // concurrency token so concurrent writers (BoatSeeder,
                        // WatchedBoatRescrapeManager, etc.) don't crash this save.
                        // The DealScoreChanged outbox event is staged via the publisher
                        // (change-tracker) and committed by the per-iteration
                        // SaveChangesAsync below; ExecuteUpdateAsync writes the boat
                        // directly in its own statement.
                        var score = dealQuality.OverallScore;
                        var oldScore = await _dbContext.BoatListings
                            .Where(b => b.Id == boatId)
                            .Select(b => b.DealScore)
                            .FirstOrDefaultAsync(cancellationToken);

                        StageDealScoreChanged(boatId, oldScore, score);

                        if (_dbContext.Database.IsInMemory())
                        {
                            var tracked = await _dbContext.BoatListings
                                .FirstOrDefaultAsync(b => b.Id == boatId, cancellationToken);
                            if (tracked is not null)
                            {
                                tracked.DealScore = score;
                                tracked.LastUpdatedDate = nowUtc;
                            }
                            await _dbContext.SaveChangesAsync(cancellationToken);
                        }
                        else
                        {
                            await _dbContext.BoatListings
                                .Where(b => b.Id == boatId)
                                .ExecuteUpdateAsync(s => s
                                    .SetProperty(b => b.DealScore, score)
                                    .SetProperty(b => b.LastUpdatedDate, nowUtc),
                                    cancellationToken);
                            // Commit the staged outbox event (ExecuteUpdateAsync above
                            // bypasses the change tracker).
                            await _dbContext.SaveChangesAsync(cancellationToken);
                        }
                        updatedCount++;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogDebug(ex, "Failed to update deal score for boat {BoatId}", boatId);
                        errorCount++;
                    }
                }

                // Small delay between batches
                await Task.Delay(100, cancellationToken);
            }

            if (updatedCount > 0)
            {
                _outboxNotifier.KickDrain();
            }

            _logger.LogInformation(
                "Completed deal score update: {Updated} updated, {Errors} errors",
                updatedCount, errorCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update all deal scores");
            throw;
        }
    }

    /// <summary>
    /// Monitor for listings that have been on market too long and may need price adjustments.
    /// Runs daily to identify stale listings.
    /// </summary>
    [AutomaticRetry(Attempts = 2)]
    [Queue("recommendations")]
    public async Task MonitorStaleListingsAsync()
    {
        _logger.LogInformation("Monitoring for stale listings");

        using var timer = AnalyticsMetrics.JobDurationSeconds.WithLabels("DealQualityMonitor.StaleListings").NewTimer();
        try
        {
            var staleThreshold = DateTime.UtcNow.AddDays(-90);
            var recentPriceChangeCutoff = DateTime.UtcNow.AddDays(-30);

            // Find listings that have been active for over 90 days without price changes
            // NOTE: Use FirstSeenDate (the actual DB column) instead of CreatedAt (which is [NotMapped])
            var staleListings = await _dbContext.BoatListings
                .Where(bl => bl.IsActive)
                .Where(bl => bl.FirstSeenDate <= staleThreshold)
                .Select(bl => new
                {
                    bl.Id,
                    bl.Title,
                    bl.Price,
                    FirstSeenDate = bl.FirstSeenDate,
                    bl.DealScore,
                    HasRecentPriceChange = _dbContext.PriceHistories
                        .Any(ph => ph.BoatListingId == bl.Id &&
                                   ph.RecordedDate >= recentPriceChangeCutoff)
                })
                .Where(x => !x.HasRecentPriceChange)
                .Take(50)
                .ToListAsync();

            if (!staleListings.Any())
            {
                _logger.LogDebug("No stale listings found");
                return;
            }

            _logger.LogInformation("Found {Count} potentially stale listings", staleListings.Count);

            // Broadcast stale listings to recommendation group for potential deals
            var staleDeals = staleListings.Select(sl => new
            {
                boatId = sl.Id,
                title = sl.Title,
                price = sl.Price,
                daysOnMarket = (DateTime.UtcNow - sl.FirstSeenDate).Days,
                dealScore = sl.DealScore ?? 0,
                potentialNegotiation = true
            }).ToList();

            try
            {
                await _hubContext.Clients.Group("recommendations")
                    .SendAsync(SignalRMethods.Scraper.StaleListingsUpdate, new
                    {
                        listings = staleDeals,
                        count = staleDeals.Count,
                        message = "These boats have been on the market for a while - good negotiation potential!",
                        timestamp = DateTime.UtcNow
                    });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to broadcast stale listings update");
                // Don't rethrow - don't fail the job for a broadcast failure
            }
        }
        catch (Exception ex)
        {
            AnalyticsMetrics.JobErrorsTotal.WithLabels("DealQualityMonitor.StaleListings").Inc();
            _logger.LogError(ex, "Failed to monitor stale listings");
            throw;
        }
    }

    /// <summary>
    /// Notify users watching specific boats about deal quality changes.
    /// </summary>
    [Queue("notifications")]
    public async Task NotifyWatchersOfDealChangeAsync(int boatId, DealQualityScore dealQuality)
    {
        try
        {
            // Get users who have favorited or are watching this boat
            var watchingUsers = await _dbContext.UserInteractions
                .Where(ui => ui.BoatListingId == boatId)
                .Where(ui => ui.InteractionType == "favorite" || ui.InteractionType == "watch")
                .Select(ui => ui.User!.AspNetUserId)
                .Distinct()
                .ToListAsync();

            if (!watchingUsers.Any())
            {
                _logger.LogDebug("No users watching boat {BoatId}", boatId);
                return;
            }

            var boat = await _dbContext.BoatListings.FindAsync(boatId);
            if (boat == null)
                return;

            foreach (var userId in watchingUsers)
            {
                try
                {
                    await _hubContext.Clients.Group($"user-{userId}")
                        .SendAsync(SignalRMethods.Notification.WatchedBoatDealUpdate, new
                        {
                            boatId,
                            title = boat.Title,
                            newDealScore = dealQuality.OverallScore,
                            recommendation = dealQuality.Recommendation,
                            marketScore = dealQuality.MarketScore,
                            isHotDeal = dealQuality.OverallScore >= HOT_DEAL_THRESHOLD,
                            timestamp = DateTime.UtcNow
                        });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to broadcast deal update to user {UserId} for boat {BoatId}", userId, boatId);
                    // Don't rethrow - don't fail the job for a broadcast failure
                }
            }

            _logger.LogDebug("Notified {Count} users watching boat {BoatId}", watchingUsers.Count, boatId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to notify watchers of deal change for boat {BoatId}", boatId);
        }
    }

    private async Task BroadcastPriceDropAlertAsync(
        BoatListing boat,
        decimal previousPrice,
        decimal newPrice,
        decimal percentChange,
        DealQualityScore dealQuality)
    {
        try
        {
            await _hubContext.Clients.Group("recommendations")
                .SendAsync(SignalRMethods.Notification.PriceDropAlert, new
                {
                    boatId = boat.Id,
                    title = boat.Title,
                    previousPrice,
                    newPrice,
                    percentChange = Math.Round(percentChange, 1),
                    savings = previousPrice - newPrice,
                    newDealScore = dealQuality.OverallScore,
                    recommendation = dealQuality.Recommendation,
                    timestamp = DateTime.UtcNow
                });

            _logger.LogInformation(
                "Price drop alert: Boat {BoatId} dropped {Percent:F1}% from {OldPrice:C} to {NewPrice:C}",
                boat.Id, Math.Abs(percentChange), previousPrice, newPrice);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast price drop alert for boat {BoatId}", boat.Id);
            // Don't rethrow - don't fail the job for a broadcast failure
        }
    }

    private async Task BroadcastHotDealAlertAsync(
        BoatListing boat,
        DealQualityScore dealQuality)
    {
        try
        {
            await _hubContext.Clients.Group("recommendations")
                .SendAsync(SignalRMethods.Notification.HotDealAlert, new
                {
                    boatId = boat.Id,
                    title = boat.Title,
                    price = boat.Price,
                    dealScore = dealQuality.OverallScore,
                    priceScore = dealQuality.PriceScore,
                    recommendation = dealQuality.Recommendation,
                    marketScore = dealQuality.MarketScore,
                    urgency = "high",
                    message = $"Hot Deal Alert: {boat.Title} is priced exceptionally well!",
                    timestamp = DateTime.UtcNow
                });

            _logger.LogInformation("Hot deal found: Boat {BoatId} ({Title}) with deal score {Score}",
                boat.Id, boat.Title, dealQuality.OverallScore);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast hot deal alert for boat {BoatId}", boat.Id);
            // Don't rethrow - don't fail the job for a broadcast failure
        }
    }

}
