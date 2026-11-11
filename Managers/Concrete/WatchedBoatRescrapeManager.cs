using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Configuration;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Scrapers;

namespace SailNexus.Managers.Concrete;

public class WatchedBoatRescrapeManager : IWatchedBoatRescrapeManager
{
    private readonly SailboatNexusContext _context;
    private readonly IWatchedBoatPriorityEngine _priorityEngine;
    private readonly IPythonScraperBoatScrapingService _pythonService;
    private readonly WatchedBoatRescrapeSettings _settings;
    private readonly ILogger<WatchedBoatRescrapeManager> _logger;

    private const string WatchRescrapeConfigName = "WatchedBoatRescrape";

    public WatchedBoatRescrapeManager(
        SailboatNexusContext context,
        IWatchedBoatPriorityEngine priorityEngine,
        IPythonScraperBoatScrapingService pythonService,
        IOptions<WatchedBoatRescrapeSettings> settings,
        ILogger<WatchedBoatRescrapeManager> logger)
    {
        _context = context;
        _priorityEngine = priorityEngine;
        _pythonService = pythonService;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<WatchRescrapeResult> ProcessWatchedBoatsAsync(CancellationToken cancellationToken = default)
    {
        var result = new WatchRescrapeResult();

        // 1. Get all distinct BoatListingIds from active BoatWatch subscriptions
        //  UNION UserFavorites. BoatWatch criteria stores boatListingId inside
        //  a JSON blob, so we load the projection and parse in memory.
        var boatWatchSubs = await _context.AlertSubscriptions
            .Where(s => s.Kind == AlertSubscriptionKind.BoatWatch
                && s.IsActive
                && s.DeletedAt == null
                && (s.PausedUntil == null || s.PausedUntil <= DateTime.UtcNow))
            .Select(s => new { s.Id, s.UserId, s.CriteriaJson, s.LastMatchedAt, s.CreatedAt })
            .ToListAsync(cancellationToken);

        var subBoatIdByUserList = new List<(int BoatListingId, int UserId, DateTime LastActivity)>();
        foreach (var sub in boatWatchSubs)
        {
            try
            {
                var criteria = Services.Alerts.CriteriaSerializer.DeserializeBoatWatch(sub.CriteriaJson);
                if (criteria?.BoatListingId is int id)
                {
                    subBoatIdByUserList.Add((id, sub.UserId, sub.LastMatchedAt ?? sub.CreatedAt));
                }
            }
            catch (JsonException)
            {
                // Malformed criteria — skip this subscription.
            }
        }

        var alertListingIds = subBoatIdByUserList.Select(t => t.BoatListingId).Distinct().ToList();

        var favoriteListingIds = await _context.UserFavorites
            .Select(uf => uf.BoatListingId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var allWatchedIds = alertListingIds.Union(favoriteListingIds).Distinct().ToList();

        // 2. Load those listings where IsActive && !IsDeleted with SourceUrl
        var listings = await _context.BoatListings
            .Where(bl => allWatchedIds.Contains(bl.Id) && bl.IsActive && !bl.IsDeleted)
            .Select(bl => new
            {
                bl.Id,
                bl.SourceUrl,
                bl.LastWatchScrapedAt,
                bl.NextWatchScrapeAt,
                bl.WatcherCount
            })
            .ToListAsync(cancellationToken);

        result.TotalWatchedListings = listings.Count;
        _logger.LogInformation("Found {Count} active watched listings", listings.Count);

        if (listings.Count == 0)
            return result;

        // 3. Compute watcher counts per listing (distinct users across alerts + favorites).
        //  Alert side comes from the pre-parsed BoatWatch subscription list.
        var alertWatchersByListing = subBoatIdByUserList
            .GroupBy(t => t.BoatListingId)
            .ToDictionary(g => g.Key, g => g.Select(t => t.UserId).ToHashSet());

        var favoriteWatchers = await _context.UserFavorites
            .Where(uf => allWatchedIds.Contains(uf.BoatListingId))
            .GroupBy(uf => uf.BoatListingId)
            .Select(g => new { BoatListingId = g.Key, UserIds = g.Select(uf => uf.UserId).Distinct().ToList() })
            .ToListAsync(cancellationToken);

        var watcherCounts = new Dictionary<int, int>();
        foreach (var id in allWatchedIds)
        {
            var alertUsers = alertWatchersByListing.TryGetValue(id, out var au) ? au : new HashSet<int>();
            var favUsers = favoriteWatchers.FirstOrDefault(f => f.BoatListingId == id)?.UserIds ?? new List<int>();
            watcherCounts[id] = alertUsers.Union(favUsers).Count();
        }

        // 4. Check for recent price changes (last 7 days)
        var sevenDaysAgo = DateTime.UtcNow.AddDays(-7);
        var recentPriceChangeIds = await _context.PriceHistories
            .Where(ph => allWatchedIds.Contains(ph.BoatListingId) && ph.RecordedDate >= sevenDaysAgo)
            .Select(ph => ph.BoatListingId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var recentPriceChangeSet = new HashSet<int>(recentPriceChangeIds);

        // 5. Get last activity dates (most recent subscription activity or favorite creation).
        //  Alert side: LastMatchedAt ?? CreatedAt from the in-memory BoatWatch subs list.
        var alertActivityByListing = subBoatIdByUserList
            .GroupBy(t => t.BoatListingId)
            .ToDictionary(g => g.Key, g => g.Max(t => t.LastActivity));

        var favoriteActivityDates = await _context.UserFavorites
            .Where(uf => allWatchedIds.Contains(uf.BoatListingId))
            .GroupBy(uf => uf.BoatListingId)
            .Select(g => new { BoatListingId = g.Key, LastActivity = g.Max(uf => uf.CreatedDate) })
            .ToListAsync(cancellationToken);

        var lastActivityDates = new Dictionary<int, DateTime>();
        foreach (var id in allWatchedIds)
        {
            DateTime? alertDate = alertActivityByListing.TryGetValue(id, out var ad) ? ad : null;
            var favDate = favoriteActivityDates.FirstOrDefault(f => f.BoatListingId == id)?.LastActivity;
            var maxDate = alertDate.HasValue && favDate.HasValue
                ? (alertDate.Value > favDate.Value ? alertDate.Value : favDate.Value)
                : alertDate ?? favDate;
            if (maxDate.HasValue)
                lastActivityDates[id] = maxDate.Value;
        }

        // 6. Build priority info and calculate tiers
        var thresholds = new WatchPriorityThresholds
        {
            HotWatcherThreshold = _settings.HotWatcherThreshold,
            ColdDaysWithoutActivity = _settings.ColdDaysWithoutActivity,
            HotIntervalMinutes = _settings.HotIntervalMinutes,
            StandardIntervalMinutes = _settings.StandardIntervalMinutes,
            ColdIntervalMinutes = _settings.ColdIntervalMinutes
        };

        var priorityInfos = new List<WatchedBoatPriorityInfo>();
        var bulkUpdates = new List<(int Id, int WatcherCount, DateTime NextScrapeAt)>();

        foreach (var listing in listings)
        {
            var wc = watcherCounts.GetValueOrDefault(listing.Id, 0);
            var hasRecentPrice = recentPriceChangeSet.Contains(listing.Id);
            lastActivityDates.TryGetValue(listing.Id, out var lastActivity);

            var tier = _priorityEngine.CalculatePriorityTier(wc, hasRecentPrice, lastActivity, thresholds);
            var nextScrape = _priorityEngine.CalculateNextScrapeTime(tier, listing.LastWatchScrapedAt, thresholds);

            var info = new WatchedBoatPriorityInfo
            {
                BoatListingId = listing.Id,
                SourceUrl = listing.SourceUrl,
                WatcherCount = wc,
                HasRecentPriceChange = hasRecentPrice,
                LastActivityDate = lastActivity,
                LastWatchScrapedAt = listing.LastWatchScrapedAt,
                NextWatchScrapeAt = nextScrape,
                Tier = tier
            };
            priorityInfos.Add(info);
            bulkUpdates.Add((listing.Id, wc, nextScrape));
        }

        // 7. Bulk update WatcherCount and NextWatchScrapeAt via targeted
        // ExecuteUpdateAsync calls to sidestep the RowVersion optimistic-
        // concurrency token on BoatListing. BoatSeeder and other writers
        // can touch these rows in parallel, which would otherwise produce
        // DbUpdateConcurrencyException on SaveChangesAsync.
        if (_context.Database.IsInMemory())
        {
            // The in-memory provider does not translate ExecuteUpdateAsync.
            // Fall back to a tracked update so unit tests exercise the same
            // observable outcome.
            foreach (var u in bulkUpdates)
            {
                var tracked = await _context.BoatListings
                    .FirstOrDefaultAsync(bl => bl.Id == u.Id, cancellationToken);
                if (tracked is null) continue;
                tracked.WatcherCount = u.WatcherCount;
                tracked.NextWatchScrapeAt = u.NextScrapeAt;
            }
            await _context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            foreach (var u in bulkUpdates)
            {
                await _context.BoatListings
                    .Where(bl => bl.Id == u.Id)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(b => b.WatcherCount, u.WatcherCount)
                        .SetProperty(b => b.NextWatchScrapeAt, u.NextScrapeAt),
                        cancellationToken);
            }
        }

        // 8. Filter to only those due now
        var utcNow = DateTime.UtcNow;
        var dueListings = priorityInfos
            .Where(p => _priorityEngine.IsDueForRescrape(p.NextWatchScrapeAt, utcNow))
            .ToList();

        result.DueForRescrape = dueListings.Count;
        _logger.LogInformation("{DueCount} of {TotalCount} watched listings are due for rescrape",
            dueListings.Count, listings.Count);

        if (dueListings.Count == 0)
            return result;

        // 9. Group by domain
        var domainGroups = _priorityEngine.GroupByDomain(dueListings, _settings.MaxBatchSize);

        // Limit to MaxConcurrentDomains
        var groupsToProcess = domainGroups.Take(_settings.MaxConcurrentDomains).ToList();

        // 10. Get or create the dedicated ScraperConfiguration
        var scraperConfig = await GetOrCreateWatchRescrapeConfigAsync(cancellationToken);

        // 10b. Skip this entire batch if there are already active (Running) ScraperRuns
        //  for this config — prevents overlapping scrapes from consecutive job executions.
        var activeRunCount = await _context.ScraperRuns
            .CountAsync(r => r.ScraperConfigurationId == scraperConfig.Id
                && r.Status == ScraperRunStatus.Running
                && r.StartTime > DateTime.UtcNow.AddHours(-1), cancellationToken);

        if (activeRunCount > 0)
        {
            _logger.LogInformation(
                "Skipping watch rescrape dispatch: {ActiveCount} run(s) still active for WatchedBoatRescrape config",
                activeRunCount);
            result.SkippedCount = dueListings.Count;
            return result;
        }

        foreach (var domainBatch in groupsToProcess)
        {
            if (domainBatch.Count == 0) continue;

            var domain = _priorityEngine.ExtractDomain(domainBatch[0].SourceUrl);
            result.DomainCounts[domain] = domainBatch.Count;

            // Create a ScraperRun for this batch
            var scraperRun = new ScraperRun
            {
                ScraperConfigurationId = scraperConfig.Id,
                StartTime = DateTime.UtcNow,
                Status = ScraperRunStatus.Running,
                ItemsFound = domainBatch.Count
            };
            _context.ScraperRuns.Add(scraperRun);
            await _context.SaveChangesAsync(cancellationToken);

            foreach (var boat in domainBatch)
            {
                if (cancellationToken.IsCancellationRequested)
                    break;

                try
                {
                    var request = new ScrapingRequestDto
                    {
                        Url = boat.SourceUrl,
                        Config = new CrawlerRunConfigDto(),
                        RunId = scraperRun.Id,
                        ScraperId = scraperConfig.Id,
                        DataType = "boat_listings",
                        ForceRescrape = true
                    };

                    var success = await _pythonService.ScrapeBoatListingsAsync(request);
                    if (success)
                    {
                        result.DispatchedCount++;
                        _logger.LogDebug("Dispatched watch rescrape for listing {ListingId} ({Url})",
                            boat.BoatListingId, boat.SourceUrl);
                    }
                    else
                    {
                        result.ErrorCount++;
                        _logger.LogWarning("Failed to dispatch watch rescrape for listing {ListingId}",
                            boat.BoatListingId);
                    }
                }
                catch (Exception ex)
                {
                    result.ErrorCount++;
                    _logger.LogError(ex, "Error dispatching watch rescrape for listing {ListingId}",
                        boat.BoatListingId);
                }

                // Apply domain delay between URLs to the same domain
                if (boat != domainBatch.Last() && _settings.DomainDelayMs > 0)
                {
                    await Task.Delay(_settings.DomainDelayMs, cancellationToken);
                }
            }
        }

        result.SkippedCount = dueListings.Count - result.DispatchedCount - result.ErrorCount;

        _logger.LogInformation(
            "Watch rescrape complete: {Dispatched} dispatched, {Errors} errors, {Skipped} skipped across {Domains} domains",
            result.DispatchedCount, result.ErrorCount, result.SkippedCount, result.DomainCounts.Count);

        return result;
    }

    public async Task<WatchScrapeStatusDto?> GetWatchStatusAsync(int boatListingId, CancellationToken cancellationToken = default)
    {
        var listing = await _context.BoatListings
            .Where(bl => bl.Id == boatListingId)
            .Select(bl => new
            {
                bl.Id,
                bl.LastWatchScrapedAt,
                bl.NextWatchScrapeAt,
                bl.WatcherCount
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (listing == null)
            return null;

        // Determine the priority tier
        var thresholds = new WatchPriorityThresholds
        {
            HotWatcherThreshold = _settings.HotWatcherThreshold,
            ColdDaysWithoutActivity = _settings.ColdDaysWithoutActivity,
            HotIntervalMinutes = _settings.HotIntervalMinutes,
            StandardIntervalMinutes = _settings.StandardIntervalMinutes,
            ColdIntervalMinutes = _settings.ColdIntervalMinutes
        };

        var sevenDaysAgo = DateTime.UtcNow.AddDays(-7);
        var hasRecentPriceChange = await _context.PriceHistories
            .AnyAsync(ph => ph.BoatListingId == boatListingId && ph.RecordedDate >= sevenDaysAgo, cancellationToken);

        var lastActivity = await GetLastActivityDateAsync(boatListingId);

        var tier = _priorityEngine.CalculatePriorityTier(
            listing.WatcherCount, hasRecentPriceChange, lastActivity, thresholds);

        return new WatchScrapeStatusDto
        {
            BoatListingId = listing.Id,
            LastScrapedAt = listing.LastWatchScrapedAt,
            NextScrapeAt = listing.NextWatchScrapeAt,
            WatcherCount = listing.WatcherCount,
            PriorityTier = tier.ToString()
        };
    }

    public async Task<bool> ForceRescrapeAsync(int boatListingId, CancellationToken cancellationToken = default)
    {
        var listing = await _context.BoatListings
            .FirstOrDefaultAsync(bl => bl.Id == boatListingId && bl.IsActive && !bl.IsDeleted, cancellationToken);

        if (listing == null)
            return false;

        // Rate limit: check if recently scraped
        if (listing.LastWatchScrapedAt.HasValue)
        {
            var minInterval = TimeSpan.FromMinutes(_settings.ForceRescrapeMinIntervalMinutes);
            if (DateTime.UtcNow - listing.LastWatchScrapedAt.Value < minInterval)
            {
                _logger.LogInformation(
                    "Force rescrape for listing {ListingId} rate-limited (last scraped {Ago} ago, min interval {Interval}min)",
                    boatListingId,
                    DateTime.UtcNow - listing.LastWatchScrapedAt.Value,
                    _settings.ForceRescrapeMinIntervalMinutes);
                return false;
            }
        }

        var scraperConfig = await GetOrCreateWatchRescrapeConfigAsync();

        var scraperRun = new ScraperRun
        {
            ScraperConfigurationId = scraperConfig.Id,
            StartTime = DateTime.UtcNow,
            Status = ScraperRunStatus.Running,
            ItemsFound = 1
        };
        _context.ScraperRuns.Add(scraperRun);
        await _context.SaveChangesAsync(cancellationToken);

        var request = new ScrapingRequestDto
        {
            Url = listing.SourceUrl,
            Config = new CrawlerRunConfigDto(),
            RunId = scraperRun.Id,
            ScraperId = scraperConfig.Id,
            DataType = "boat_listings",
            ForceRescrape = true
        };

        var success = await _pythonService.ScrapeBoatListingsAsync(request);

        if (success)
        {
            _logger.LogInformation("Force rescrape dispatched for listing {ListingId} ({Url})",
                boatListingId, listing.SourceUrl);
        }

        return success;
    }

    private async Task<ScraperConfiguration> GetOrCreateWatchRescrapeConfigAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.ScraperConfigurations
            .FirstOrDefaultAsync(sc => sc.Name == WatchRescrapeConfigName, cancellationToken);

        if (config != null)
            return config;

        config = new ScraperConfiguration
        {
            Name = WatchRescrapeConfigName,
            Description = "System-managed configuration for watched boat re-scraping. Do not activate manually.",
            TargetUrl = "https://system.internal/watch-rescrape",
            IsActive = false, // Inactive so regular poller ignores it
            Status = ScraperStatus.Idle
        };

        _context.ScraperConfigurations.Add(config);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created WatchedBoatRescrape ScraperConfiguration with Id {ConfigId}", config.Id);
        return config;
    }

    private async Task<DateTime?> GetLastActivityDateAsync(int boatListingId, CancellationToken cancellationToken = default)
    {
        // Alert side: take the max LastMatchedAt (or CreatedAt) across BoatWatch
        // subscriptions that target this listing. Because CriteriaJson is a
        // string we load candidate rows and parse in memory.
        var subsTouching = await _context.AlertSubscriptions
            .Where(s => s.Kind == AlertSubscriptionKind.BoatWatch
                && s.IsActive
                && s.DeletedAt == null
                && EF.Functions.Like(s.CriteriaJson, $"%\"boatListingId\":{boatListingId}%"))
            .Select(s => new { s.CriteriaJson, s.LastMatchedAt, s.CreatedAt })
            .ToListAsync(cancellationToken);

        DateTime? alertDate = null;
        foreach (var s in subsTouching)
        {
            try
            {
                // Camel-case JSON needs the writer's options, not the defaults.
                var criteria = Services.Alerts.CriteriaSerializer.DeserializeBoatWatch(s.CriteriaJson);
                if (criteria?.BoatListingId == boatListingId)
                {
                    var activity = s.LastMatchedAt ?? s.CreatedAt;
                    if (alertDate == null || activity > alertDate.Value) alertDate = activity;
                }
            }
            catch (JsonException)
            {
                // Stored criteria JSON is malformed for this subscription. Skip
                // it for the activity-date calculation; the broken row will
                // surface via the per-user list endpoint where it can be
                // healed individually.
            }
        }

        var favDate = await _context.UserFavorites
            .Where(uf => uf.BoatListingId == boatListingId)
            .Select(uf => uf.CreatedDate)
            .OrderByDescending(d => d)
            .FirstOrDefaultAsync(cancellationToken);

        if (alertDate.HasValue && favDate != default)
            return alertDate.Value > favDate ? alertDate.Value : favDate;
        if (alertDate.HasValue) return alertDate;
        if (favDate != default) return favDate;
        return null;
    }
}
