using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.DTOs.Search;
using SailNexus.Infrastructure;
using SailNexus.Models.Alerts;
using SailNexus.Models.Analytics;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Location;
using SailNexus.Services.Search;

namespace SailNexus.Repositories.Concrete;

public partial class DashboardRepository
{

    // PRIVATE HELPER METHODS

    private FavoriteBoatDto MapToFavoriteDto(UserFavorite favorite, IReadOnlyDictionary<int, int> subIdByBoatListingId)
    {
        var boat = favorite.BoatListing;
        // Keyed on BoatListingId (the FK on UserFavorite), valid even when the
        // listing itself was removed.
        var hasAlert = subIdByBoatListingId.TryGetValue(favorite.BoatListingId, out var alertSubId);
        if (boat == null)
        {
            // Optionally log this as a data integrity issue
            return new FavoriteBoatDto
            {
                Id = favorite.Id,
                BoatId = 0,
                Status = favorite.Status,
                StatusChangedAt = favorite.StatusChangedAt,
                Title = "[Listing Missing]",
                Make = null,
                Model = null,
                Year = null,
                Price = 0,
                LengthOverall = null,
                Location = null,
                MainImageUrl = null,
                BlueWaterRating = null,
                Source = null,
                SourceUrl = null,
                CreatedAt = favorite.CreatedDate,
                Notes = favorite.Notes,
                HasRecentPriceChange = false,
                HasAlert = hasAlert,
                AlertId = hasAlert ? alertSubId : (int?)null
            };
        }

        var primaryImage = boat.Images?.FirstOrDefault(i => i.IsPrimary) ?? boat.Images?.FirstOrDefault();
        var allHistory = boat.PriceHistories?
            .OrderBy(p => p.RecordedDate)
            .ToList() ?? new List<PriceHistory>();
        var recentPriceHistories = allHistory
            .OrderByDescending(p => p.RecordedDate)
            .Take(5)
            .ToList();

        // Baseline price for the "dropped since favorited" chip: latest
        // PriceHistory row on or before the favorite's CreatedDate, falling
        // back to the earliest row after (for boats that were favorited
        // before we started recording price history), and finally to the
        // current boat price (delta = 0). Done per-row in the in-memory
        // priceHistories collection since the caller already eager-loaded
        // boat.PriceHistories via Include/ThenInclude.
        decimal? priceWhenFavorited = null;
        if (allHistory.Count > 0)
        {
            var baselineRow = allHistory
                .Where(p => p.RecordedDate <= favorite.CreatedDate)
                .OrderByDescending(p => p.RecordedDate)
                .FirstOrDefault();
            if (baselineRow != null && baselineRow.Price > 0)
            {
                priceWhenFavorited = baselineRow.Price;
            }
            else
            {
                var firstAfter = allHistory
                    .Where(p => p.RecordedDate > favorite.CreatedDate)
                    .OrderBy(p => p.RecordedDate)
                    .FirstOrDefault();
                if (firstAfter != null && firstAfter.Price > 0)
                    priceWhenFavorited = firstAfter.Price;
            }
        }
        if (priceWhenFavorited == null && boat.Price > 0)
            priceWhenFavorited = boat.Price;

        decimal? priceDelta = null;
        decimal? percentDelta = null;
        if (boat.Price > 0
            && priceWhenFavorited.HasValue && priceWhenFavorited.Value > 0
            && boat.Price != priceWhenFavorited.Value)
        {
            priceDelta = boat.Price - priceWhenFavorited.Value;
            percentDelta = Math.Round(
                (priceDelta.Value / priceWhenFavorited.Value) * 100m, 2);
        }

        return new FavoriteBoatDto
        {
            Id = favorite.Id,
            BoatId = boat.Id,
            Status = favorite.Status,
            StatusChangedAt = favorite.StatusChangedAt,
            UserId = favorite.UserId.ToString(),
            Title = boat.Title,
            Make = boat.Make,
            Model = boat.Model,
            Year = boat.Year,
            Price = boat.Price,
            LengthOverall = boat.LengthOverall,
            Location = BoatLocationFormatter.Format(boat),
            MainImageUrl = primaryImage?.ContentUrl ?? primaryImage?.Url ?? boat.MainImageUrl,
            BlueWaterRating = boat.BlueWaterRating?.OverallScore ?? 0,
            Source = boat.Source,
            SourceUrl = boat.SourceUrl,
            CreatedAt = favorite.CreatedDate,
            Notes = favorite.Notes,
            HasRecentPriceChange = recentPriceHistories.Any(p => p.RecordedDate > DateTime.UtcNow.AddDays(-7)),
            PriceWhenFavorited = priceWhenFavorited,
            PriceChangeSinceFavorited = priceDelta,
            PriceChangePercent = percentDelta,
            HasAlert = hasAlert,
            AlertId = hasAlert ? alertSubId : (int?)null
        };
    }

    private SavedSearchSummaryDto MapToSavedSearchSummaryDto(SavedSearch savedSearch, AlertSubscription? linkedSub)
    {
        return new SavedSearchSummaryDto
        {
            Id = savedSearch.Id,
            Name = savedSearch.Name,
            SearchType = savedSearch.SearchType ?? SearchType.Listings.ToLowerString(),
            SearchCriteria = string.IsNullOrEmpty(savedSearch.SearchCriteria) ? null : savedSearch.SearchCriteria,
            CreatedDate = savedSearch.CreatedDate,
            LastRunDate = savedSearch.LastRunDate,
            // Match the canonical SavedSearchController projection: ResultCount
            // from s.ResultCount (the field the /run endpoint writes — LastResultCount
            // is never written by the run path), AlertEnabled/AlertId from the live
            // linked subscription (the toggle flips the subscription, not the
            // NotificationEnabled column), and frequency lives in NotificationPreferences.
            ResultCount = savedSearch.ResultCount,
            AlertEnabled = linkedSub != null && linkedSub.IsActive,
            AlertFrequency = null,
            AlertId = linkedSub?.Id,
            Make = savedSearch.Make,
            Model = savedSearch.Model,
            MinLength = savedSearch.MinLength,
            MaxLength = savedSearch.MaxLength,
            MinYear = savedSearch.MinYear,
            MaxYear = savedSearch.MaxYear,
            MinPrice = savedSearch.MinPrice,
            MaxPrice = savedSearch.MaxPrice,
            Location = savedSearch.Location
        };
    }

    // ADMIN DASHBOARD STATS

}