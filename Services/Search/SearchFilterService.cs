using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.DTOs.Boats;
using SailNexus.Extensions;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Search;

public class SearchFilterService : ISearchFilterService
{
    // Bluewater overall-score cutoff applied when callers opt into "blue water only" filtering.
    private const decimal BluewaterOnlyMinScore = 7.0m;

    // "Recently reduced" window — listings whose price dropped within the last N days.
    private const int RecentlyReducedDays = 30;

    // Sort-direction literals accepted on the wire.
    private const string SortDirectionAscending = "asc";
    private const string SortDirectionDescending = "desc";

    // Sort-key literals accepted on the wire.
    private const string SortKeyPrice = "price";
    private const string SortKeyLength = "length";
    private const string SortKeyYear = "year";
    private const string SortKeyUpdated = "updated";
    private const string SortKeyBluewaterRating = "bluewaterrating";
    private const string SortKeyRating = "rating";
    private const string SortKeyDealScore = "dealscore";
    private const string SortKeyDeal = "deal";
    private const string SortKeyNewest = "newest";
    private const string SortKeyCreated = "created";
    private const string SortKeyPricePerFoot = "priceperfoot";
    private const string SortKeyValue = "value";
    private const string SortKeyRecentPriceDrop = "recentpricereduction";
    private const string SortKeyMake = "make";
    private const string SortKeyModel = "model";

    // Fallbacks used inside ORDER BY expressions so EF can translate to SQL.
    private const decimal LengthSortFallback = 0m;
    private const decimal RatingSortFallback = 0m;
    private static readonly string MakeModelSortFallback = string.Empty;

    // Sentinel for the "recent price drop" sort: a listing with no recorded price
    // history (or whose price never fell) carries this so it sorts to the bottom
    // under the deals page's default desc direction. Matches the reduction
    // convention in BoatListingDetailsManager (max historical price - current Price).
    private static readonly decimal PriceDropNoReduction = decimal.MinValue;

    public IQueryable<BoatListing> ApplyAllFilters(IQueryable<BoatListing> query, BoatListingSearchRequest searchRequest)
    {
        query = query.Include(b => b.Boat);

        var searchTerm = searchRequest.Query;
        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(b =>
                b.Title.Contains(searchTerm) ||
                (b.Make != null && b.Make.Contains(searchTerm)) ||
                (b.Model != null && b.Model.Contains(searchTerm)) ||
                (b.Boat != null && b.Boat.Make.Contains(searchTerm)) ||
                (b.Boat != null && b.Boat.Model.Contains(searchTerm)) ||
                (b.Description != null && b.Description.Contains(searchTerm)) ||
                (b.City != null && b.City.Contains(searchTerm)) ||
                (b.Boat != null && b.Boat.Designer != null && b.Boat.Designer.Contains(searchTerm)) ||
                (b.Boat != null && b.Boat.Builder != null && b.Boat.Builder.Contains(searchTerm)));
        }

        // Listing-only ranges (translate cleanly via the new helper)
        query = query.WhereInRange(b => b.Price, searchRequest.MinPrice, searchRequest.MaxPrice);
        query = query.WhereInRange(b => b.Year, searchRequest.MinYear, searchRequest.MaxYear);
        query = query.WhereInRange(b => b.EngineHours, searchRequest.MinEngineHours, searchRequest.MaxEngineHours);
        query = query.WhereInRange(b => b.EngineHorsepower, searchRequest.MinEngineHP, searchRequest.MaxEngineHP);
        query = query.WhereInRange(b => b.Berths, searchRequest.MinBerths, null);
        query = query.WhereInRange(b => b.Cabins, searchRequest.MinCabins, null);
        query = query.WhereInRange(b => b.Heads, searchRequest.MinHeads, null);
        query = query.WhereInRange(b => b.DealScore, searchRequest.MinDealScore, null);
        query = query.WhereInRange(b => b.FuelCapacity, searchRequest.MinFuelCapacity, searchRequest.MaxFuelCapacity);
        query = query.WhereInRange(b => b.WaterCapacity, searchRequest.MinWaterCapacity, searchRequest.MaxWaterCapacity);

        // Boat-model-only ranges (technical analysis)
        query = query.WhereInRange(b => b.Boat != null ? b.Boat.HullSpeed : null, searchRequest.MinHullSpeed, searchRequest.MaxHullSpeed);
        query = query.WhereInRange(b => b.Boat != null ? b.Boat.CapsizeScreeningFormula : null, searchRequest.MinCapsizeScreening, searchRequest.MaxCapsizeScreening);
        query = query.WhereInRange(b => b.Boat != null ? b.Boat.DisplacementLengthRatio : null, searchRequest.MinDisplacementLengthRatio, searchRequest.MaxDisplacementLengthRatio);
        query = query.WhereInRange(b => b.Boat != null ? b.Boat.ComfortRatio : null, searchRequest.MinComfortRating, searchRequest.MaxComfortRating);

        // Length / Draft / Beam / Displacement: listing column with boat-model fallback (disjunctive — preserves existing semantics)
        if (searchRequest.MinLength.HasValue)
        {
            var v = searchRequest.MinLength.Value;
            query = query.Where(b =>
                (b.LengthOverall.HasValue && b.LengthOverall.Value >= v) ||
                (b.Boat != null && b.Boat.LengthOverall.HasValue && b.Boat.LengthOverall.Value >= v));
        }
        if (searchRequest.MaxLength.HasValue)
        {
            var v = searchRequest.MaxLength.Value;
            query = query.Where(b =>
                (b.LengthOverall.HasValue && b.LengthOverall.Value <= v) ||
                (b.Boat != null && b.Boat.LengthOverall.HasValue && b.Boat.LengthOverall.Value <= v));
        }
        if (searchRequest.MinDraft.HasValue)
        {
            var v = searchRequest.MinDraft.Value;
            query = query.Where(b =>
                (b.Draft.HasValue && b.Draft.Value >= v) ||
                (b.Boat != null && b.Boat.Draft.HasValue && b.Boat.Draft.Value >= v));
        }
        if (searchRequest.MaxDraft.HasValue)
        {
            var v = searchRequest.MaxDraft.Value;
            query = query.Where(b =>
                (b.Draft.HasValue && b.Draft.Value <= v) ||
                (b.Boat != null && b.Boat.Draft.HasValue && b.Boat.Draft.Value <= v));
        }
        if (searchRequest.MinBeam.HasValue)
        {
            var v = searchRequest.MinBeam.Value;
            query = query.Where(b =>
                (b.Beam.HasValue && b.Beam.Value >= v) ||
                (b.Boat != null && b.Boat.Beam.HasValue && b.Boat.Beam.Value >= v));
        }
        if (searchRequest.MaxBeam.HasValue)
        {
            var v = searchRequest.MaxBeam.Value;
            query = query.Where(b =>
                (b.Beam.HasValue && b.Beam.Value <= v) ||
                (b.Boat != null && b.Boat.Beam.HasValue && b.Boat.Beam.Value <= v));
        }
        if (searchRequest.MinDisplacement.HasValue)
        {
            var v = searchRequest.MinDisplacement.Value;
            query = query.Where(b =>
                (b.Displacement.HasValue && b.Displacement.Value >= v) ||
                (b.Boat != null && b.Boat.Displacement.HasValue && b.Boat.Displacement.Value >= v));
        }
        if (searchRequest.MaxDisplacement.HasValue)
        {
            var v = searchRequest.MaxDisplacement.Value;
            query = query.Where(b =>
                (b.Displacement.HasValue && b.Displacement.Value <= v) ||
                (b.Boat != null && b.Boat.Displacement.HasValue && b.Boat.Displacement.Value <= v));
        }

        // String contains — single-value path (Model + Country/State/City stay; everything else is plural-only)
        if (!string.IsNullOrEmpty(searchRequest.Model))
        {
            var v = searchRequest.Model.ToLower();
            query = query.Where(b =>
                (b.Model != null && b.Model.ToLower().Contains(v)) ||
                (b.Boat != null && b.Boat.Model.ToLower().Contains(v)));
        }
        if (!string.IsNullOrEmpty(searchRequest.Country))
        {
            var v = searchRequest.Country.ToLower();
            query = query.Where(b => b.Country != null && b.Country.ToLower().Contains(v));
        }
        if (!string.IsNullOrEmpty(searchRequest.State))
        {
            var v = searchRequest.State.ToLower();
            query = query.Where(b => b.State != null && b.State.ToLower().Contains(v));
        }
        if (!string.IsNullOrEmpty(searchRequest.City))
        {
            var v = searchRequest.City.ToLower();
            query = query.Where(b => b.City != null && b.City.ToLower().Contains(v));
        }

        // Multi-value contains (uses the new helper — generates equivalent expression trees)
        query = query.WhereAnyContainsCiWithBoat(searchRequest.Makes?.ToList(), b => b.Make, boat => boat.Make);
        query = query.WhereAnyContainsCiWithBoat(searchRequest.HullMaterials?.ToList(), b => b.HullMaterial, boat => boat.HullMaterial);
        query = query.WhereAnyContainsCiWithBoat(searchRequest.RigTypes?.ToList(), b => b.RigType, boat => boat.RiggingTypeDetailed);
        query = query.WhereAnyContainsCiWithBoat(searchRequest.KeelTypes?.ToList(), b => b.KeelType, boat => boat.KeelType);
        query = query.WhereAnyContainsCiWithBoat(searchRequest.FuelTypes?.ToList(), b => b.EngineType, boat => boat.EngineFuelType);
        query = query.WhereAnyContainsCiBoatOnly(searchRequest.Designers?.ToList(), boat => boat.Designer);
        query = query.WhereAnyContainsCiBoatOnly(searchRequest.Builders?.ToList(), boat => boat.Builder);
        query = query.WhereAnyContainsCiBoatOnly(searchRequest.Categories?.ToList(), boat => boat.Category);

        // Condition (plural array only)
        if (searchRequest.Conditions is { Count: > 0 })
        {
            var normalised = searchRequest.Conditions.Select(c => c.ToLower()).ToList();
            query = query.Where(b => b.Condition != null && normalised.Contains(b.Condition.ToLower()));
        }

        if (searchRequest.Features is { Count: > 0 })
        {
            foreach (var feature in searchRequest.Features)
            {
                query = query.Where(b => (b.Description != null && b.Description.Contains(feature)) || b.Title.Contains(feature));
            }
        }

        // BlueWater
        if (searchRequest.MinBlueWaterRating.HasValue)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.OverallScore >= searchRequest.MinBlueWaterRating.Value);
        if (searchRequest.BluewaterOnly == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.OverallScore >= BluewaterOnlyMinScore);
        if (searchRequest.MinSeaworthinessScore.HasValue)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.SeaworthinessScore >= (int)searchRequest.MinSeaworthinessScore.Value);
        if (searchRequest.MinSelfSufficiencyScore.HasValue)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.SelfSufficiencyScore >= (int)searchRequest.MinSelfSufficiencyScore.Value);
        if (searchRequest.MinHandlingScore.HasValue)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HandlingScore >= (int)searchRequest.MinHandlingScore.Value);
        if (searchRequest.MinSafetyScore.HasValue)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.SafetyScore >= (int)searchRequest.MinSafetyScore.Value);

        if (searchRequest.HasWatermaker == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HasWatermaker);
        if (searchRequest.HasSSBRadio == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HasSSBRadio);
        if (searchRequest.HasSolarPanels == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HasSolarPanels);
        if (searchRequest.HasWindVane == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HasWindVane);
        if (searchRequest.HasLiferaft == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HasLiferaft);
        if (searchRequest.HasEPIRB == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HasEPIRB);
        if (searchRequest.HasRadar == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HasRadar);
        if (searchRequest.HasAIS == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HasAIS);
        if (searchRequest.HasAutopilot == true)
            query = query.Where(b => b.BlueWaterRating != null && b.BlueWaterRating.HasAutopilot);

        // Geo
        query = query.WhereWithinRadiusMiles(searchRequest.Latitude, searchRequest.Longitude, searchRequest.MaxDistance);
        query = query.WhereInBoundingBox(searchRequest.NorthLat, searchRequest.SouthLat, searchRequest.EastLon, searchRequest.WestLon);

        // Listing-side scalar filters
        if (searchRequest.HasImages == true)
            query = query.Where(b => b.Images.Any());
        if (searchRequest.RecentlyReduced == true)
            query = query.Where(b => b.PriceHistories.Any(p => p.RecordedDate >= DateTime.UtcNow.AddDays(-RecentlyReducedDays) && p.Price < b.Price));
        if (searchRequest.DaysOnMarket.HasValue)
            query = query.Where(b => EF.Functions.DateDiffDay(b.FirstSeenDate, DateTime.UtcNow) <= searchRequest.DaysOnMarket.Value);
        if (searchRequest.Sources is { Count: > 0 })
            query = query.Where(b => searchRequest.Sources.Contains(b.Source));
        if (searchRequest.DealsOnly == true)
            query = query.Where(b => b.DealScore >= DealScoreThresholds.GreatDealMin);

        // Seller type (typed enum equality via the new helper)
        if (searchRequest.SellerTypes is { Count: > 0 })
        {
            var typed = searchRequest.SellerTypes
                .Select(s => Infrastructure.EnumExtensions.TryParseInsensitive<Models.Enums.SellerType>(s, out var t) ? (Models.Enums.SellerType?)t : null)
                .Where(t => t.HasValue)
                .Select(t => t!.Value)
                .ToList();
            query = query.WhereAnyMatches(typed, b => b.SellerType);
        }

        return query;
    }

    public IQueryable<BoatListing> ApplySorting(IQueryable<BoatListing> query, string? sortBy, string? sortDirection)
    {
        var desc = string.Equals(sortDirection, SortDirectionDescending, StringComparison.OrdinalIgnoreCase);
        // "Recent Price Drops" treats an omitted direction as the deals page's default
        // (descending, biggest drop first) — the deals page sends 'desc' for every
        // non-price option — and only an explicit 'asc' reverses it.
        var recentPriceDropAscending = sortDirection is not null
            && string.Equals(sortDirection, SortDirectionAscending, StringComparison.OrdinalIgnoreCase);

        return sortBy?.ToLowerInvariant() switch
        {
            SortKeyPrice => desc ? query.OrderByDescending(b => b.Price) : query.OrderBy(b => b.Price),
            SortKeyLength => desc
                ? query.OrderByDescending(b => b.LengthOverall ?? (b.Boat != null ? b.Boat.LengthOverall : null) ?? LengthSortFallback)
                : query.OrderBy(b => b.LengthOverall ?? (b.Boat != null ? b.Boat.LengthOverall : null) ?? LengthSortFallback),
            SortKeyYear => desc ? query.OrderByDescending(b => b.Year) : query.OrderBy(b => b.Year),
            SortKeyUpdated => desc ? query.OrderByDescending(b => b.LastUpdatedDate) : query.OrderBy(b => b.LastUpdatedDate),
            SortKeyBluewaterRating or SortKeyRating => desc
                ? query.OrderByDescending(b => b.BlueWaterRating != null ? b.BlueWaterRating.OverallScore : RatingSortFallback)
                : query.OrderBy(b => b.BlueWaterRating != null ? b.BlueWaterRating.OverallScore : RatingSortFallback),
            SortKeyDealScore or SortKeyDeal => desc ? query.OrderByDescending(b => b.DealScore) : query.OrderBy(b => b.DealScore),
            SortKeyNewest or SortKeyCreated => desc ? query.OrderByDescending(b => b.FirstSeenDate) : query.OrderBy(b => b.FirstSeenDate),
            SortKeyPricePerFoot or SortKeyValue => desc
                ? query.OrderByDescending(b => b.LengthOverall.HasValue && b.LengthOverall.Value > 0
                    ? b.Price / b.LengthOverall.Value
                    : (b.Boat != null && b.Boat.LengthOverall.HasValue && b.Boat.LengthOverall.Value > 0
                        ? b.Price / b.Boat.LengthOverall.Value
                        : decimal.MaxValue))
                : query.OrderBy(b => b.LengthOverall.HasValue && b.LengthOverall.Value > 0
                    ? b.Price / b.LengthOverall.Value
                    : (b.Boat != null && b.Boat.LengthOverall.HasValue && b.Boat.LengthOverall.Value > 0
                        ? b.Price / b.Boat.LengthOverall.Value
                        : decimal.MaxValue)),
            // "Recent Price Drops" (deals page). Reduction = max recorded price in
            // PriceHistories minus the current Price (same convention as
            // BoatListingDetailsManager). Listings with no history, or whose price
            // never fell below the highest recorded, carry the MinValue sentinel so
            // they sink to the bottom under the default (desc) direction. An omitted
            // direction defaults to that descending reading (biggest drop first); only
            // an explicit 'asc' reverses it — see recentPriceDropAscending.
            SortKeyRecentPriceDrop => recentPriceDropAscending
                ? query.OrderBy(b => b.PriceHistories.Count > 0
                    ? b.PriceHistories.Max(p => p.Price) - b.Price
                    : PriceDropNoReduction)
                : query.OrderByDescending(b => b.PriceHistories.Count > 0
                    ? b.PriceHistories.Max(p => p.Price) - b.Price
                    : PriceDropNoReduction),
            SortKeyMake => desc
                ? query.OrderByDescending(b => b.Make ?? (b.Boat != null ? b.Boat.Make : null) ?? MakeModelSortFallback)
                : query.OrderBy(b => b.Make ?? (b.Boat != null ? b.Boat.Make : null) ?? MakeModelSortFallback),
            SortKeyModel => desc
                ? query.OrderByDescending(b => b.Model ?? (b.Boat != null ? b.Boat.Model : null) ?? MakeModelSortFallback)
                : query.OrderBy(b => b.Model ?? (b.Boat != null ? b.Boat.Model : null) ?? MakeModelSortFallback),
            _ => query.OrderByDescending(b => b.LastUpdatedDate)
        };
    }
}
