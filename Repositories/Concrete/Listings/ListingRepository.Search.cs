using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Models.Catalog;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.DomainEvents;
using SailNexus.Services.Listings;
using SailNexus.Utilities;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class ListingRepository
{

    public async Task<List<BoatListing>> GetAllActiveAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(l => l.Images.Where(i => i.IsPrimary))
            .Where(l => l.IsActive && !l.IsDeleted)
            .OrderByDescending(l => l.LastSeenDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<BoatListing>> GetByCriteriaAsync(
        decimal? minPrice = null,
        decimal? maxPrice = null,
        int? minYear = null,
        int? maxYear = null,
        decimal? minLength = null,
        decimal? maxLength = null,
        string? make = null,
        string? location = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(l => l.Images.Where(i => i.IsPrimary))
            .Where(l => l.IsActive && !l.IsDeleted)
            .PubliclyVisible(); // S22 (FIND-085): public catalogue only

        // Apply filters
        if (minPrice.HasValue)
            query = query.Where(l => l.Price >= minPrice.Value);

        if (maxPrice.HasValue)
            query = query.Where(l => l.Price <= maxPrice.Value);

        if (minYear.HasValue)
            query = query.Where(l => l.Year >= minYear.Value);

        if (maxYear.HasValue)
            query = query.Where(l => l.Year <= maxYear.Value);

        if (minLength.HasValue)
            query = query.Where(l => l.LengthOverall >= minLength.Value);

        if (maxLength.HasValue)
            query = query.Where(l => l.LengthOverall <= maxLength.Value);

        if (!string.IsNullOrEmpty(make))
            query = query.Where(l => l.Make.Contains(make));

        if (!string.IsNullOrEmpty(location))
            query = query.Where(l => l.City != null && l.City.Contains(location) ||
                                     l.State != null && l.State.Contains(location) ||
                                     l.Country != null && l.Country.Contains(location));

        return await query
            .OrderByDescending(l => l.LastSeenDate)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task AddPriceHistoryAsync(int listingId, decimal newPrice, string? notes = null)
    {
        var priceHistory = new PriceHistory
        {
            BoatListingId = listingId,
            Price = newPrice,
            RecordedDate = DateTime.UtcNow,
            Notes = notes
        };

        _context.PriceHistories.Add(priceHistory);
        await SaveChangesAsync();

        _logger.LogDebug("Added price history for listing {ListingId}: {Price}", listingId, newPrice);
    }

    public async Task<List<BoatListing>> GetByScraperRunAsync(int scraperRunId, CancellationToken cancellationToken = default)
    {
        // Look up the scraper run to get its time window and configuration
        var scraperRun = await _context.ScraperRuns
            .Include(r => r.ScraperConfiguration)
            .FirstOrDefaultAsync(r => r.Id == scraperRunId, cancellationToken);

        if (scraperRun == null)
        {
            _logger.LogWarning("ScraperRun {RunId} not found, returning empty list", scraperRunId);
            return new List<BoatListing>();
        }

        // Use the run's actual time window to find listings updated during this run
        var runStart = scraperRun.StartTime;
        var runEnd = scraperRun.EndTime ?? DateTime.UtcNow;

        // Filter by the scraper configuration's target URL domain to match the source
        var query = _dbSet
            .Include(l => l.Images.Where(i => i.IsPrimary))
            .Where(l => l.LastUpdatedDate >= runStart &&
                        l.LastUpdatedDate <= runEnd &&
                        !l.IsDeleted);

        // If the scraper run has a configuration with a target URL, match listings by source URL domain
        if (scraperRun.ScraperConfiguration != null &&
            !string.IsNullOrEmpty(scraperRun.ScraperConfiguration.TargetUrl))
        {
            try
            {
                var targetUri = new Uri(scraperRun.ScraperConfiguration.TargetUrl);
                var targetHost = targetUri.Host.Replace("www.", "");
                query = query.Where(l => l.SourceUrl.Contains(targetHost));
            }
            catch (UriFormatException)
            {
                _logger.LogWarning("Invalid TargetUrl for ScraperConfiguration {ConfigId}: {Url}",
                    scraperRun.ScraperConfigurationId, scraperRun.ScraperConfiguration.TargetUrl);
            }
        }

        return await query
            .OrderByDescending(l => l.LastUpdatedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task MarkStaleListingsInactiveAsync(DateTime cutoffDate, CancellationToken cancellationToken = default)
    {
        var staleListings = await _dbSet
            .Where(l => l.IsActive &&
                        l.LastSeenDate < cutoffDate &&
                        !l.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var listing in staleListings)
        {
            listing.IsActive = false;
            listing.LastUpdatedDate = DateTime.UtcNow;

            // V2 alert pipeline: emit ListingRemoved per listing. Flag-gated
            // via CatalogDomainEventsEnabled (no-op when off).
            _domainEvents.Stage(
                CatalogEventType.ListingRemoved,
                boatListingId: listing.Id,
                payloadJson: JsonSerializer.Serialize(new
                {
                    reason = "stale_listing_sweep",
                    source = listing.Source,
                    lastSeenDate = listing.LastSeenDate,
                    cutoffDate
                }));
        }

        if (staleListings.Any())
        {
            await SaveChangesAsync();
            _outboxNotifier.KickDrain();
            _logger.LogInformation("Marked {Count} stale listings as inactive", staleListings.Count);

            await EnqueueFixtureInvalidationsAsync(
                staleListings.Select(l => l.Id),
                "stale_listing_sweep");
        }
    }

    public async Task<List<BoatListing>> GetRecentListingsAsync(int days = 7, int take = 50, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-days);

        return await _dbSet
            .Include(l => l.Images.Where(i => i.IsPrimary))
            .Where(l => l.FirstSeenDate >= cutoffDate &&
                        l.IsActive &&
                        !l.IsDeleted)
            .OrderByDescending(l => l.FirstSeenDate)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<BoatListing>> GetBySourceAsync(string source, int skip = 0, int take = 100, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(l => l.Images.Where(i => i.IsPrimary))
            .Where(l => l.Source == source && l.IsActive && !l.IsDeleted)
            .OrderByDescending(l => l.LastSeenDate)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<BoatListing>> SearchAsync(ListingSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(l => l.Images.Where(i => i.IsPrimary))
            .Where(l => !l.IsDeleted);

        if (criteria.ActiveOnly)
            query = query.Where(l => l.IsActive);

        if (!string.IsNullOrEmpty(criteria.Source))
            query = query.Where(l => l.Source == criteria.Source);

        if (!string.IsNullOrEmpty(criteria.Make))
            query = query.Where(l => l.Make.Contains(criteria.Make));

        if (!string.IsNullOrEmpty(criteria.Model))
            query = query.Where(l => l.Model.Contains(criteria.Model));

        if (criteria.MinYear.HasValue)
            query = query.Where(l => l.Year >= criteria.MinYear.Value);

        if (criteria.MaxYear.HasValue)
            query = query.Where(l => l.Year <= criteria.MaxYear.Value);

        if (criteria.MinPrice.HasValue)
            query = query.Where(l => l.Price >= criteria.MinPrice.Value);

        if (criteria.MaxPrice.HasValue)
            query = query.Where(l => l.Price <= criteria.MaxPrice.Value);

        if (criteria.MinLength.HasValue)
            query = query.Where(l => l.LengthOverall >= criteria.MinLength.Value);

        if (criteria.MaxLength.HasValue)
            query = query.Where(l => l.LengthOverall <= criteria.MaxLength.Value);

        if (!string.IsNullOrEmpty(criteria.Location))
            query = query.Where(l => (l.City != null && l.City.Contains(criteria.Location)) ||
                                     (l.State != null && l.State.Contains(criteria.Location)) ||
                                     (l.Country != null && l.Country.Contains(criteria.Location)));

        // Apply sorting
        if (!string.IsNullOrEmpty(criteria.SortBy))
        {
            var sortField = EnumExtensions.TryParseInsensitive<SortField>(criteria.SortBy, out var parsed)
                ? parsed
                : SortField.DateListed;

            query = sortField switch
            {
                SortField.Price => criteria.SortDescending ? query.OrderByDescending(l => l.Price) : query.OrderBy(l => l.Price),
                SortField.Year => criteria.SortDescending ? query.OrderByDescending(l => l.Year) : query.OrderBy(l => l.Year),
                SortField.Length => criteria.SortDescending ? query.OrderByDescending(l => l.LengthOverall) : query.OrderBy(l => l.LengthOverall),
                _ => criteria.SortDescending ? query.OrderByDescending(l => l.LastSeenDate) : query.OrderBy(l => l.LastSeenDate),
            };
        }
        else
        {
            query = criteria.SortDescending ? query.OrderByDescending(l => l.LastSeenDate) : query.OrderBy(l => l.LastSeenDate);
        }

        return await query
            .Skip(criteria.Skip)
            .Take(criteria.Take)
            .ToListAsync(cancellationToken);
    }

}
