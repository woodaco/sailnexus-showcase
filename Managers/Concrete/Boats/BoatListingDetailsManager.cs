using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Listings;
using BlueWaterRatingDto = SailNexus.DTOs.Boats.BlueWaterRatingDto;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Detail-side reads: by-id projection, modal/detail DTO, price history,
/// nearby-boats geo lookup, and the PDF-generation projection.
/// Behavior-preserving lift from <c>BoatListingsManager.Details.cs</c>
/// as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingDetailsManager : IBoatListingDetailsManager
{
    private readonly IBoatRepository _boatRepository;
    private readonly IListingRepository _listingRepository;
    private readonly IPriceHistoryRepository _priceHistoryRepository;
    private readonly IGeoSpatialEngine _geoSpatialEngine;
    private readonly IDealAnalysisEngine _dealAnalysisEngine;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatListingDetailsManager> _logger;

    public BoatListingDetailsManager(
        IBoatRepository boatRepository,
        IListingRepository listingRepository,
        IPriceHistoryRepository priceHistoryRepository,
        IGeoSpatialEngine geoSpatialEngine,
        IDealAnalysisEngine dealAnalysisEngine,
        SailboatNexusContext context,
        ILogger<BoatListingDetailsManager> logger)
    {
        _boatRepository = boatRepository;
        _listingRepository = listingRepository;
        _priceHistoryRepository = priceHistoryRepository;
        _geoSpatialEngine = geoSpatialEngine;
        _dealAnalysisEngine = dealAnalysisEngine;
        _context = context;
        _logger = logger;
    }

    public async Task<BoatListingDetailDto?> GetBoatByIdAsync(int id, string? userLocation, ListingViewer viewer, CancellationToken ct = default)
    {
        var boat = await _listingRepository.GetByIdAsync(id);
        // S22 (FIND-085): a listing the viewer may not see is indistinguishable from a missing one.
        if (boat == null || !ListingVisibility.IsVisibleTo(boat, viewer))
        {
            return null;
        }

        var detailDto = BoatListingMappingHelpers.MapToDetailDto(boat, userLocation);
        return detailDto;
    }

    public async Task<List<PriceHistoryDto>> GetPriceHistoryAsync(int boatListingId, CancellationToken ct = default)
    {
        try
        {
            var priceHistory = await _priceHistoryRepository.GetByBoatIdAsync(boatListingId);
            return priceHistory.Select(ph => new PriceHistoryDto
            {
                Id = ph.Id,
                ListingId = ph.BoatListingId,
                Price = ph.Price,
                Date = ph.RecordedDate,
                Source = "Historical",
                Currency = "USD",
                Notes = ph.Notes
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting price history for boat {BoatListingId}", boatListingId);
            throw;
        }
    }

    public async Task<List<BoatListingDto>> GetNearbyBoatsAsync(double latitude, double longitude, int radiusKm, int maxResults, CancellationToken ct = default)
    {
        var radiusMiles = radiusKm * 0.621371; // Convert km to miles

        // Manager handles I/O: fetch data from repository within bounds
        var bounds = _geoSpatialEngine.GetBounds(latitude, longitude, radiusMiles);
        var listingsInBounds = await _listingRepository.GetListingsInBoundsAsync(
            (decimal)bounds.SouthLat,
            (decimal)bounds.NorthLat,
            (decimal)bounds.WestLon,
            (decimal)bounds.EastLon);

        // Engine handles pure business logic: filter by exact distance
        var nearbyBoats = _geoSpatialEngine.FilterNearbyBoats(listingsInBounds, latitude, longitude, radiusMiles);

        var searchRequest = new BoatListingSearchRequest();

        var boatDtos = new List<BoatListingDto>();
        foreach (var boat in nearbyBoats.Take(maxResults))
        {
            try
            {
                boatDtos.Add(await BoatListingMappingHelpers.MapToDtoAsync(
                    boat, searchRequest, _dealAnalysisEngine, _geoSpatialEngine, _logger));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to map listing {ListingId} to DTO in GetNearbyBoatsAsync - skipping", boat.Id);
            }
        }

        return boatDtos;
    }

    /// <summary>
    /// Get detailed boat information for modal display
    /// </summary>
    public async Task<BoatListingDto?> GetBoatDetailsAsync(int id, ListingViewer viewer, CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("GetBoatDetailsAsync called for boat ID: {BoatId}", id);

            var boat = await _boatRepository.GetQueryableBoatListings()
                .Where(b => b.Id == id && b.IsActive)
                .VisibleTo(viewer)
                .Include(b => b.Images)
                .Include(b => b.Boat)
                .Include(b => b.PriceHistories)
                .FirstOrDefaultAsync(ct);

            if (boat == null)
            {
                return null;
            }

            // Compute price reduction from PriceHistories: earliest recorded
            // price acts as the baseline; any positive delta vs current Price
            // is the reduction.
            var orderedHistory = boat.PriceHistories?
                .OrderBy(p => p.RecordedDate)
                .ToList();
            decimal? originalPrice = orderedHistory?.FirstOrDefault()?.Price;
            decimal? priceReduction = (originalPrice.HasValue && originalPrice.Value > boat.Price)
                ? originalPrice.Value - boat.Price
                : null;
            bool hasPriceReduction = orderedHistory?
                .Any(p => p.Notes?.Contains("reduced", StringComparison.OrdinalIgnoreCase) == true) == true
                || priceReduction.HasValue;

            var result = new BoatListingDto
            {
                Id = boat.Id,
                Title = boat.Title,
                Make = boat.Make ?? boat.Boat?.Make ?? "",
                Model = boat.Model ?? boat.Boat?.Model ?? "",
                Year = boat.Year,
                Price = boat.Price,
                OriginalPrice = originalPrice,
                PriceReduction = priceReduction,
                Currency = "USD",
                City = boat.City,
                State = boat.State,
                Country = boat.Country,
                Source = boat.Source,
                SourceUrl = boat.SourceUrl,
                Description = boat.Description,
                Condition = boat.Condition,
                LengthOverall = boat.LengthOverall,
                Beam = boat.Beam,
                Draft = boat.Draft,
                Displacement = boat.Displacement,
                EngineMake = boat.EngineMake,
                EngineModel = boat.EngineModel,
                EngineHours = boat.EngineHours,
                FuelCapacity = boat.FuelCapacity,
                WaterCapacity = boat.WaterCapacity,
                Cabins = boat.Cabins,
                Berths = boat.Berths,
                Heads = boat.Heads,
                Showers = boat.Boat?.Showers,
                GalleyType = boat.Boat?.GalleyType,
                Electronics = boat.Electronics,
                Images = boat.Images.Where(img => string.IsNullOrEmpty(img.StorageError)).OrderBy(img => img.DisplayOrder).ThenByDescending(img => img.IsPrimary).Select(img => new BoatImageDto
                {
                    Id = img.Id,
                    Url = img.ContentUrl ?? img.Url,
                    ThumbnailUrl = img.ThumbnailUrl ?? img.Url,
                    Caption = img.AltText,
                    IsPrimary = img.IsPrimary,
                    Width = img.Width,
                    Height = img.Height,
                    DisplayOrder = img.DisplayOrder,
                    FocalPointX = img.FocalPointX,
                    FocalPointY = img.FocalPointY
                }).ToList(),
                Videos = new(),
                Documents = new(),
                DateAdded = boat.FirstSeenDate,
                DateUpdated = boat.LastUpdatedDate,
                IsActive = boat.IsActive,
                PricePerFoot = boat.PricePerFoot,
                AgeInYears = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : null,
                IsNewListing = boat.FirstSeenDate >= DateTime.UtcNow.AddDays(-3),
                IsPriceReduced = hasPriceReduction,
                HasPriceReduction = hasPriceReduction,
                IsBlueWaterCapable = BoatListingMappingHelpers.CalculateIsBlueWaterCapable(boat),

                BlueWaterRating = boat.BlueWaterRating != null ? new BlueWaterRatingDto
                {
                    OverallScore = boat.BlueWaterRating.OverallScore,
                    SeaworthinessScore = boat.BlueWaterRating.SeaworthinessScore,
                    SelfSufficiencyScore = boat.BlueWaterRating.SelfSufficiencyScore,
                    HandlingScore = boat.BlueWaterRating.HandlingScore,
                    SafetyScore = boat.BlueWaterRating.SafetyScore,
                    ComfortScore = boat.BlueWaterRating.ComfortScore,
                    ReliabilityScore = boat.BlueWaterRating.ReliabilityScore,
                    AnalysisNotes = boat.BlueWaterRating.AnalysisNotes,
                    UpgradeRecommendations = boat.BlueWaterRating.UpgradeRecommendations,
                    HasWatermaker = boat.BlueWaterRating.HasWatermaker,
                    HasSSBRadio = boat.BlueWaterRating.HasSSBRadio,
                    HasSolarPanels = boat.BlueWaterRating.HasSolarPanels,
                    HasWindVane = boat.BlueWaterRating.HasWindVane,
                    HasLiferaft = boat.BlueWaterRating.HasLiferaft,
                    HasEPIRB = boat.BlueWaterRating.HasEPIRB
                } : null,
                ComfortRating = BoatListingMappingHelpers.CalculateComfortRating(boat),
                MarketAnalysis = await CalculateMarketAnalysisAsync(boat, ct),
                ConditionAnalysis = BoatListingMappingHelpers.CalculateConditionAnalysis(boat)
            };

            _logger.LogDebug("GetBoatDetailsAsync returning boat: {Make} {Model} ({Year})",
                boat.Make, boat.Model, boat.Year);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetBoatDetailsAsync for boat ID: {BoatId}", id);
            throw;
        }
    }

    /// <summary>
    /// Gets a boat listing with its price history for PDF generation
    /// </summary>
    public async Task<BoatListing?> GetBoatWithPriceHistoryAsync(int id, int maxPriceHistoryItems = 5, CancellationToken ct = default)
    {
        return await _context.BoatListings
            .Include(b => b.PriceHistories.OrderByDescending(p => p.RecordedDate).Take(maxPriceHistoryItems))
            .FirstOrDefaultAsync(b => b.Id == id, ct);
    }

    // Per-listing market analysis (embedded in the detail DTO) — extracted
    // intact from BoatListingsManager.Market.cs. Lives here because the only
    // caller is GetBoatDetailsAsync.

    private async Task<MarketAnalysisDto> CalculateMarketAnalysisAsync(BoatListing boat, CancellationToken ct = default)
    {
        var analysis = new MarketAnalysisDto();

        try
        {
            var similarBoats = await _context.BoatListings
                .Where(b => b.Make == boat.Make &&
                           b.LengthOverall >= boat.LengthOverall - 3 &&
                           b.LengthOverall <= boat.LengthOverall + 3 &&
                           b.IsActive &&
                           !b.IsDeleted &&
                           b.Id != boat.Id)
                .ToListAsync(ct);

            analysis.SimilarListings = similarBoats.Count;
            if (similarBoats.Count > 0)
            {
                analysis.AverageMarketPrice = similarBoats.Average(b => b.Price);
            }
            analysis.TimeOnMarket = (int)(DateTime.UtcNow - boat.FirstSeenDate).TotalDays;

            var segment = await LoadMarketSegmentAsync(boat, ct);

            (analysis.PriceScore, analysis.PriceScoreBasis) =
                ComputePriceScore(boat, segment, similarBoats);

            analysis.MarketPosition = DetermineMarketPosition(boat, segment, analysis.AverageMarketPrice);

            analysis.DemandLevel = DetermineDemandLevel(segment, similarBoats.Count, analysis.TimeOnMarket);

            (analysis.LiquidityScore, analysis.LiquidityScoreBasis) =
                await ComputeLiquidityScoreAsync(boat, segment, analysis.MarketPosition, ct);

            if (analysis.PriceScore.HasValue)
            {
                var multiplier = analysis.DemandLevel switch
                {
                    "high" => 1.2m,
                    "low" => 0.8m,
                    _ => 1.0m,
                };
                analysis.InvestmentPotential = Math.Min(10m, Math.Max(1m, analysis.PriceScore.Value * multiplier));
            }
            else
            {
                analysis.InvestmentPotential = null;
            }

            var priceHistory = await _priceHistoryRepository.GetByBoatIdAsync(boat.Id);
            analysis.PriceHistory = priceHistory.Select(ph => new PriceHistoryEntryDto
            {
                Date = ph.RecordedDate.ToString("O"),
                Price = ph.Price,
                Source = "Historical"
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error calculating market analysis for boat {BoatId}; surfacing InsufficientData scores", boat.Id);
            analysis.MarketPosition = "at";
            analysis.PriceScore = null;
            analysis.PriceScoreBasis = new ScoreBasis
            {
                Status = "InsufficientData",
                StatusReason = "computation_failed",
                AsOfUtc = DateTime.UtcNow,
            };
            analysis.LiquidityScore = null;
            analysis.LiquidityScoreBasis = new ScoreBasis
            {
                Status = "InsufficientData",
                StatusReason = "computation_failed",
                AsOfUtc = DateTime.UtcNow,
            };
            analysis.InvestmentPotential = null;
            analysis.DemandLevel = "medium";
        }

        return analysis;
    }

    private async Task<MarketTrend?> LoadMarketSegmentAsync(BoatListing boat, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(boat.Make) || string.IsNullOrWhiteSpace(boat.Model)) return null;

        var locations = !string.IsNullOrWhiteSpace(boat.State)
            ? new[] { boat.State! }
            : Array.Empty<string>();
        var query = new DTOs.Market.MarketQuery(
            MinPrice: null,
            MaxPrice: null,
            MinLengthFt: null,
            MaxLengthFt: null,
            Make: boat.Make,
            Model: boat.Model,
            Locations: locations,
            TopCount: 5);
        var segmentKey = Services.Market.MarketSegmentKey.Compute(query);

        try
        {
            return await _context.MarketTrends
                .Where(t => t.SegmentKey == segmentKey && t.PeriodType == "Rolling90d")
                .OrderByDescending(t => t.TrendDate)
                .FirstOrDefaultAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to load market segment {SegmentKey} for boat {BoatId}; market analysis will use live comparables",
                segmentKey, boat.Id);
            return null;
        }
    }

    private static (decimal? Score, ScoreBasis Basis) ComputePriceScore(
        BoatListing boat,
        MarketTrend? segment,
        List<BoatListing> similarBoats)
    {
        if (boat.Price <= 0)
        {
            return (null, new ScoreBasis
            {
                Status = "InsufficientData",
                StatusReason = "no_price_on_listing",
                AsOfUtc = DateTime.UtcNow,
            });
        }

        if (segment is not null && segment.MedianPrice > 0)
        {
            var basis = new ScoreBasis
            {
                SegmentKey = segment.SegmentKey,
                SampleSize = segment.ActiveListingCount,
                AsOfUtc = segment.TrendDate,
                AvailableInputs = new List<string> { "segment", "segmentMedian" },
            };

            decimal score;
            var thisPrice = boat.Price;
            var p25 = segment.MinPrice + (segment.MedianPrice - segment.MinPrice) * 0.2m;
            var p75Anchor = segment.MaxPrice - (segment.MaxPrice - segment.MedianPrice) * 0.2m;

            if (thisPrice < p25) score = 9m;
            else if (thisPrice < segment.MedianPrice) score = 7m;
            else if (thisPrice < segment.MedianPrice * 1.1m) score = 6m;
            else if (thisPrice < p75Anchor) score = 4m;
            else score = 2m;

            // Falling market => active listings represent a better deal.
            if (segment.PriceChangePercent < -3m)
            {
                score += 1m;
                basis.AvailableInputs.Add("segmentTrend");
            }

            return (Math.Max(1m, Math.Min(10m, score)), basis);
        }

        // Live fallback: percentile within top-50 active comparables.
        if (similarBoats.Count < 5)
        {
            return (null, new ScoreBasis
            {
                SampleSize = similarBoats.Count,
                Status = "InsufficientData",
                StatusReason = "insufficient_comparables",
                AsOfUtc = DateTime.UtcNow,
                AvailableInputs = new List<string> { "comparables" },
            });
        }

        var top50 = similarBoats
            .OrderByDescending(b => b.LastUpdatedDate)
            .Take(50)
            .Where(b => b.Price > 0)
            .Select(b => b.Price)
            .OrderBy(p => p)
            .ToList();

        if (top50.Count < 5)
        {
            return (null, new ScoreBasis
            {
                SampleSize = top50.Count,
                Status = "InsufficientData",
                StatusReason = "insufficient_comparables",
                AsOfUtc = DateTime.UtcNow,
                AvailableInputs = new List<string> { "comparables" },
            });
        }

        var minP = top50.First();
        var maxP = top50.Last();
        var medianP = top50[top50.Count / 2];
        var p25Live = minP + (medianP - minP) * 0.2m;
        var p75Live = maxP - (maxP - medianP) * 0.2m;

        decimal liveScore;
        if (boat.Price < p25Live) liveScore = 9m;
        else if (boat.Price < medianP) liveScore = 7m;
        else if (boat.Price < medianP * 1.1m) liveScore = 6m;
        else if (boat.Price < p75Live) liveScore = 4m;
        else liveScore = 2m;

        return (liveScore, new ScoreBasis
        {
            SampleSize = top50.Count,
            AsOfUtc = DateTime.UtcNow,
            AvailableInputs = new List<string> { "comparables" },
        });
    }

    private static string DetermineMarketPosition(
        BoatListing boat,
        MarketTrend? segment,
        decimal? avgComparablePrice)
    {
        decimal? reference = segment?.AveragePrice > 0 ? segment.AveragePrice : avgComparablePrice;
        if (!reference.HasValue || reference.Value <= 0 || boat.Price <= 0) return "at";

        var pct = (boat.Price - reference.Value) / reference.Value * 100m;
        if (pct < -10m) return "below";
        if (pct > 10m) return "above";
        return "at";
    }

    private static string DetermineDemandLevel(
        MarketTrend? segment,
        int similarBoatsCount,
        int? timeOnMarket)
    {
        // Prefer the durable segment demand score when we have it.
        if (segment is not null)
        {
            if (segment.DemandScore >= 75m) return "high";
            if (segment.DemandScore >= 50m) return "medium";
            return "low";
        }

        if (similarBoatsCount > 10 && timeOnMarket.GetValueOrDefault(int.MaxValue) < 30) return "high";
        if (similarBoatsCount < 3 || timeOnMarket.GetValueOrDefault(0) > 90) return "low";
        return "medium";
    }

    private async Task<(decimal? Score, ScoreBasis Basis)> ComputeLiquidityScoreAsync(
        BoatListing boat,
        MarketTrend? segment,
        string marketPosition,
        CancellationToken ct = default)
    {
        var basis = new ScoreBasis { AsOfUtc = DateTime.UtcNow };
        var inputs = basis.AvailableInputs;

        decimal score = 0m;
        var anyInput = false;

        // 1) Market position
        score += marketPosition switch
        {
            "below" => 3.5m,
            "at" => 2m,
            _ => 0.5m,
        };
        inputs.Add("marketPosition");
        anyInput = true;

        // 2) Segment demand
        if (segment is not null)
        {
            if (segment.DemandScore >= 75m) score += 3m;
            else if (segment.DemandScore >= 50m) score += 1.5m;
            else score += 0.5m;
            basis.SegmentKey = segment.SegmentKey;
            basis.SampleSize = segment.ActiveListingCount;
            basis.AsOfUtc = segment.TrendDate;
            inputs.Add("segmentDemand");
        }

        // 3) Days on market
        var dom = (DateTime.UtcNow - boat.FirstSeenDate).Days;
        if (dom < 14) score += 2m;
        else if (dom < 30) score += 1.5m;
        else if (dom < 90) score += 0.5m;
        else if (dom > 180) score -= 1m;
        inputs.Add("daysOnMarket");

        // 4) Image richness
        var images = boat.Images?.Count ?? 0;
        if (images >= 15) score += 1m;
        else if (images >= 8) score += 0.5m;
        if (images > 0) inputs.Add("imageCount");

        // 5) Inquiry velocity vs segment average
        try
        {
            var since = DateTime.UtcNow.AddDays(-30);
            var inquiries30d = await _context.BrokerInquiries
                .CountAsync(i => i.BoatListingId == boat.Id && i.SentDate >= since, ct);
            if (segment is not null && segment.ActiveListingCount > 0)
            {
                var totalSegmentInquiries = await _context.BrokerInquiries
                    .Where(i => i.SentDate >= since
                                && i.BoatListing != null
                                && i.BoatListing.Make == boat.Make
                                && i.BoatListing.Model == boat.Model)
                    .CountAsync(ct);
                var segAvgInquiries = (decimal)totalSegmentInquiries / segment.ActiveListingCount;
                if (segAvgInquiries > 0m && inquiries30d > segAvgInquiries * 2m)
                {
                    score += 1m;
                    inputs.Add("inquiryVelocity");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to compute inquiry velocity for boat {BoatId} liquidity score; skipping that input",
                boat.Id);
        }

        // 6) Price stability — tight segment volatility => predictable, liquid.
        if (segment is not null && segment.AveragePrice > 0
            && segment.PriceVolatility / segment.AveragePrice < 0.05m)
        {
            score += 0.5m;
            inputs.Add("priceStability");
        }

        if (!anyInput)
        {
            return (null, new ScoreBasis
            {
                Status = "InsufficientData",
                StatusReason = "no_inputs_available",
                AsOfUtc = DateTime.UtcNow,
            });
        }

        return (Math.Max(1m, Math.Min(10m, score)), basis);
    }
}
