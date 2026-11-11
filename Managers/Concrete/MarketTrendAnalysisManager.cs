using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Market;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Analytics;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Services.Analytics;
using SailNexus.Services.Integration;
using SailNexus.Services.Market;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Market trends + price-prediction impl. Split out of the old god
/// <c>MarketAnalysisManager.Trends</c> partial (T-0688 Wave F slice).
/// </summary>
public sealed class MarketTrendAnalysisManager : IMarketTrendAnalysisManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketTrendAnalysisManager> _logger;
    private readonly IAnalyticsCache _cacheService;
    private readonly IPriceModelClient _priceModelClient;

    public MarketTrendAnalysisManager(
        SailboatNexusContext context,
        ILogger<MarketTrendAnalysisManager> logger,
        IAnalyticsCache cacheService,
        IPriceModelClient priceModelClient)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
        _priceModelClient = priceModelClient ?? throw new ArgumentNullException(nameof(priceModelClient));
    }

    public async Task<MarketTrendsDto> GetMarketTrendsAsync(int days, string? segment = null, string? location = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting market trends for {Days} days, segment: {Segment}, location: {Location}", days, segment, location);

        try
        {
            var cacheKey = $"market:trends:{days}:{segment ?? "all"}:{location ?? "all"}";
            return await _cacheService.GetOrSetAsync(
                cacheKey,
                async () =>
                {
                    var startDate = DateTime.UtcNow.AddDays(-days);

                    // Build base query for active listings
                    var query = _context.BoatListings
                        .AsNoTracking()
                        .Where(b => b.IsActive && !b.IsDeleted && b.FirstSeenDate >= startDate);

                    // Apply segment filter (could be make, model, or boat type)
                    if (!string.IsNullOrEmpty(segment))
                    {
                        query = query.Where(b =>
                            b.Make != null && b.Make.Contains(segment) ||
                            b.Model != null && b.Model.Contains(segment) ||
                            b.BoatType != null && b.BoatType.Contains(segment));
                    }

                    // Apply location filter
                    if (!string.IsNullOrEmpty(location))
                    {
                        query = query.Where(b =>
                            b.State != null && b.State.Contains(location) ||
                            b.City != null && b.City.Contains(location));
                    }

                    var listings = await query.ToListAsync(cancellationToken);

                    // Calculate overall metrics
                    var averagePrice = listings.Any() ? listings.Average(b => b.Price) : 0m;
                    var totalListings = listings.Count;
                    var soldListings = listings.Count(b => b.SoldDate.HasValue);

                    // Calculate price change by comparing first half vs second half of period
                    var midPoint = startDate.AddDays(days / 2.0);
                    var firstHalfAvg = listings.Any(b => b.FirstSeenDate < midPoint)
                        ? listings.Where(b => b.FirstSeenDate < midPoint).Average(b => b.Price)
                        : averagePrice;
                    var secondHalfAvg = listings.Any(b => b.FirstSeenDate >= midPoint)
                        ? listings.Where(b => b.FirstSeenDate >= midPoint).Average(b => b.Price)
                        : averagePrice;

                    var priceChange = firstHalfAvg > 0 ? (secondHalfAvg - firstHalfAvg) / firstHalfAvg * 100 : 0m;

                    // Calculate price by category
                    var priceByCategory = listings
                        .Where(b => !string.IsNullOrEmpty(b.BoatType))
                        .GroupBy(b => b.BoatType!)
                        .ToDictionary(g => g.Key, g => g.Average(b => b.Price));

                    // Generate trend data points (weekly intervals)
                    var trendData = new List<TrendDataPoint>();
                    var weeksCount = Math.Max(1, days / 7);
                    for (int i = 0; i <= weeksCount; i++)
                    {
                        var pointDate = startDate.AddDays(i * 7.0);
                        var pointEndDate = pointDate.AddDays(7);

                        var weekListings = listings.Where(b => b.FirstSeenDate >= pointDate && b.FirstSeenDate < pointEndDate).ToList();
                        if (weekListings.Any())
                        {
                            trendData.Add(new TrendDataPoint
                            {
                                Date = pointDate,
                                Value = weekListings.Average(b => b.Price),
                                Category = "Overall"
                            });
                        }
                    }

                    return new MarketTrendsDto
                    {
                        Period = $"Last {days} days",
                        AveragePrice = averagePrice,
                        PriceChange = priceChange,
                        TotalListings = totalListings,
                        SoldListings = soldListings,
                        PriceByCategory = priceByCategory,
                        TrendData = trendData
                    };
                },
                AnalyticsCachePolicy.MarketTrends);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market trends");
            throw;
        }
    }

    public async Task<PricePredictionDto> GetPricePredictionsAsync(PricePredictionRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Getting price predictions for listing {BoatListingId} / spec {Make} {Model} {Length}ft {Year}",
            request.BoatListingId, request.Make, request.Model, request.LengthFeet, request.Year);

        try
        {
            BoatListing? targetListing = null;

            if (request.BoatListingId > 0)
            {
                targetListing = await _context.BoatListings
                    .AsNoTracking()
                    .FirstOrDefaultAsync(b => b.Id == request.BoatListingId, cancellationToken);

                if (targetListing == null)
                {
                    throw new ArgumentException($"Boat listing {request.BoatListingId} not found");
                }
            }
            else
            {
                // Spec-based path (Fair-Price Calculator): synthesize a
                // minimal BoatListing from the request so the cascade can
                // resolve segment + comparables. Make is required; the
                // heuristic also needs at least one of (length, year, model).
                if (string.IsNullOrWhiteSpace(request.Make))
                {
                    throw new ArgumentException(
                        "Provide either a boat listing id or at least a make plus one of (length, year, model) to estimate fair price.");
                }
                var anchorLength = request.LengthFeet;
                if (anchorLength == null && request.Year == null && string.IsNullOrWhiteSpace(request.Model))
                {
                    // Make-only request (the market page's manufacturer forecast):
                    // anchor on the make's median active-listing length so we
                    // forecast a representative boat for that builder instead of
                    // rejecting the request.
                    var lengths = await _context.BoatListings
                        .AsNoTracking()
                        .Where(b => b.IsActive && b.Make == request.Make && b.LengthOverall > 0)
                        .Select(b => b.LengthOverall!.Value)
                        .OrderBy(l => l)
                        .ToListAsync(cancellationToken);

                    if (lengths.Count == 0)
                    {
                        throw new ArgumentException(
                            $"Not enough active {request.Make} listings to anchor a forecast — specify a length, year, or model.");
                    }

                    anchorLength = lengths[lengths.Count / 2];
                }

                targetListing = new BoatListing
                {
                    Id = 0,
                    Title = $"{request.Make} {request.Model ?? string.Empty}".Trim(),
                    Make = request.Make!,
                    Model = request.Model ?? string.Empty,
                    Year = request.Year,
                    LengthOverall = anchorLength,
                    Price = 0m,
                    Source = string.Empty,
                    SourceUrl = string.Empty,
                    FirstSeenDate = DateTime.UtcNow,
                    LastUpdatedDate = DateTime.UtcNow,
                    IsActive = false,
                };
            }

            var featureHash = BuildPricePredictionFeatureHash(targetListing, request);
            var cacheKey = AnalyticsCacheKeys.PricePrediction(featureHash);

            return await _cacheService.GetOrSetAsync(
                cacheKey,
                async () =>
                {
                    // ---- Tier 1: persisted model prediction ----
                    if (request.BoatListingId > 0)
                    {
                        var now = DateTime.UtcNow;
                        var persisted = await _context.ModelPredictions
                            .AsNoTracking()
                            .Where(p => p.ListingId == request.BoatListingId
                                     && p.PredictionKind == "price"
                                     && (p.ExpiresAt == null || p.ExpiresAt > now))
                            .OrderByDescending(p => p.PredictedAt)
                            .FirstOrDefaultAsync(cancellationToken);

                        if (persisted != null)
                        {
                            return new PricePredictionDto
                            {
                                Status = PredictionStatus.Ok,
                                PredictedPrice = persisted.PredictedValue,
                                ConfidenceScore = persisted.ConfidenceScore,
                                MinPrice = persisted.ConfidenceLower,
                                MaxPrice = persisted.ConfidenceUpper,
                                Factors = new List<string>
                                {
                                    $"Model version {persisted.ModelVersion}",
                                    $"Predicted at {persisted.PredictedAt:yyyy-MM-dd HH:mm}Z",
                                },
                                TimeHorizon = request.TimeHorizon,
                                Source = PricePredictionSource.ModelPersisted,
                                ModelVersion = persisted.ModelVersion,
                            };
                        }
                    }

                    // ---- Tier 2: Python ML model ----
                    var features = BuildPythonFeatures(targetListing);
                    var pythonResult = await _priceModelClient.PredictAsync(features, CancellationToken.None);
                    if (pythonResult != null)
                    {
                        // Persist so tier-1 catches it next time.
                        if (request.BoatListingId > 0)
                        {
                            try
                            {
                                _context.ModelPredictions.Add(new ModelPrediction
                                {
                                    ListingId = request.BoatListingId,
                                    PredictionKind = "price",
                                    PredictedValue = pythonResult.PredictedPrice,
                                    ConfidenceLower = pythonResult.ConfidenceLower,
                                    ConfidenceUpper = pythonResult.ConfidenceUpper,
                                    ConfidenceScore = pythonResult.ConfidenceScore,
                                    ModelVersion = pythonResult.ModelVersion,
                                    FeaturesJson = JsonSerializer.Serialize(features),
                                    PredictedAt = DateTime.UtcNow,
                                    ExpiresAt = DateTime.UtcNow.AddHours(24),
                                });
                                await _context.SaveChangesAsync(cancellationToken);
                            }
                            catch (Exception persistEx)
                            {
                                _logger.LogWarning(persistEx, "Failed to persist ModelPrediction row for listing {ListingId}", request.BoatListingId);
                            }
                        }

                        return new PricePredictionDto
                        {
                            Status = PredictionStatus.Ok,
                            PredictedPrice = pythonResult.PredictedPrice,
                            ConfidenceScore = pythonResult.ConfidenceScore,
                            MinPrice = pythonResult.ConfidenceLower,
                            MaxPrice = pythonResult.ConfidenceUpper,
                            Factors = new List<string>
                            {
                                $"ML model {pythonResult.ModelVersion}",
                                pythonResult.RSquared.HasValue
                                    ? $"Model R² = {pythonResult.RSquared.Value:F3}"
                                    : "R² unavailable",
                                $"Trained on {pythonResult.ComparableCount} comparable listings",
                            },
                            TimeHorizon = request.TimeHorizon,
                            Source = PricePredictionSource.PythonMl,
                            RSquared = pythonResult.RSquared,
                            ModelVersion = pythonResult.ModelVersion,
                        };
                    }

                    // ---- Tier 3: heuristic (comparables + segment trend) ----
                    return await BuildHeuristicPricePredictionAsync(targetListing, request, cancellationToken);
                },
                AnalyticsCachePolicy.PricePrediction);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting price predictions");
            throw;
        }
    }

    private static string BuildPricePredictionFeatureHash(BoatListing listing, PricePredictionRequest request)
    {
        var payload = new
        {
            id = listing.Id,
            make = listing.Make,
            model = listing.Model,
            year = listing.Year,
            length = listing.LengthOverall,
            state = listing.State,
            horizon = request.TimeHorizon,
        };
        var json = JsonSerializer.Serialize(payload);
        var bytes = SHA1.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes, 0, 8).ToLowerInvariant();
    }

    private static PythonPricePredictionFeatures BuildPythonFeatures(BoatListing listing)
    {
        var location = string.Join(", ", new[] { listing.City, listing.State, listing.Country }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
        var daysOnMarket = (int)Math.Max(0, (DateTime.UtcNow - listing.FirstSeenDate).TotalDays);
        return new PythonPricePredictionFeatures(
            Make: listing.Make ?? string.Empty,
            Model: listing.Model ?? string.Empty,
            Year: listing.Year ?? 0,
            LengthFt: (double)(listing.LengthOverall ?? 0m),
            HullMaterial: listing.HullMaterial,
            EngineHours: listing.EngineHours,
            LocationRegion: string.IsNullOrWhiteSpace(location) ? null : location,
            DaysOnMarket: daysOnMarket,
            Condition: listing.Condition,
            EquipmentFlags: Array.Empty<string>());
    }

    private async Task<PricePredictionDto> BuildHeuristicPricePredictionAsync(
        BoatListing targetListing,
        PricePredictionRequest request, CancellationToken cancellationToken = default)
    {
        // Resolve the canonical market segment for this listing so we can
        // anchor the prediction on the pre-aggregated MarketTrend rolling-90d
        // row (populated by MarketTrendAggregationJob) before consulting
        // live comparables.
        var locations = string.IsNullOrWhiteSpace(targetListing.State)
            ? Array.Empty<string>()
            : new[] { targetListing.State };
        var segmentKey = MarketSegmentKey.Compute(new MarketQuery(
            MinPrice: null,
            MaxPrice: null,
            MinLengthFt: null,
            MaxLengthFt: null,
            Make: targetListing.Make,
            Model: targetListing.Model,
            Locations: locations,
            TopCount: 5));

        var segment = await _context.MarketTrends
            .AsNoTracking()
            .Where(t => t.SegmentKey == segmentKey && t.PeriodType == "Rolling90d")
            .OrderByDescending(t => t.TrendDate)
            .FirstOrDefaultAsync(cancellationToken);

        var targetLength = targetListing.LengthOverall ?? 0m;
        List<BoatListing> comparables;
        if (targetListing.LengthOverall.HasValue)
        {
            comparables = await _context.BoatListings
                .AsNoTracking()
                .Where(bl => bl.IsActive && !bl.IsDeleted
                          && bl.Make == targetListing.Make
                          && bl.Model == targetListing.Model
                          && bl.LengthOverall != null
                          && bl.LengthOverall >= targetLength - 5m
                          && bl.LengthOverall <= targetLength + 5m
                          && bl.Id != targetListing.Id)
                .OrderByDescending(bl => bl.LastUpdatedDate)
                .Take(100)
                .ToListAsync(cancellationToken);
        }
        else
        {
            comparables = await _context.BoatListings
                .AsNoTracking()
                .Where(bl => bl.IsActive && !bl.IsDeleted
                          && bl.Make == targetListing.Make
                          && bl.Model == targetListing.Model
                          && bl.Id != targetListing.Id)
                .OrderByDescending(bl => bl.LastUpdatedDate)
                .Take(100)
                .ToListAsync(cancellationToken);
        }

        if (comparables.Count == 0 && segment == null)
        {
            return new PricePredictionDto
            {
                Status = PredictionStatus.InsufficientData,
                StatusReason = "No comparable listings or segment data available",
                PredictedPrice = null,
                ConfidenceScore = null,
                MinPrice = null,
                MaxPrice = null,
                Factors = new List<string>(),
                TimeHorizon = request.TimeHorizon
            };
        }

        // Baseline from pre-aggregated segment trend (always preferred when present).
        decimal baselineConfidence = 0.3m;
        decimal? baselinePrice = null;
        if (segment != null)
        {
            baselinePrice = segment.MedianPrice;
            // DemandScore is 0..100; map to a 0..0.6 confidence boost on top of the 0.3 floor.
            var demandBoost = Math.Clamp((segment.DemandScore / 100m) * 0.6m, 0m, 0.6m);
            baselineConfidence = 0.3m + demandBoost;
        }

        decimal predictedPrice;
        decimal confidence;
        decimal sigma;

        if (comparables.Count >= 5)
        {
            // Recency-weighted mean of comparable listings.
            var weights = comparables
                .Select(c => Math.Max(0.1, 1.0 - (DateTime.UtcNow - c.LastUpdatedDate).TotalDays / 365.0))
                .ToArray();
            var prices = comparables.Select(c => (double)c.Price).ToArray();
            var weightedMean = prices.Zip(weights, (p, w) => p * w).Sum() / weights.Sum();
            predictedPrice = (decimal)weightedMean;

            var sigmaDouble = Math.Sqrt(prices.Average(p => Math.Pow(p - weightedMean, 2)));
            sigma = (decimal)sigmaDouble;

            var sampleFactor = Math.Min(1m, comparables.Count / 30m);
            var volatilityFactor = predictedPrice > 0
                ? Math.Max(0.3m, 1m - sigma / predictedPrice)
                : 0.3m;
            confidence = sampleFactor * volatilityFactor;
        }
        else if (segment != null)
        {
            // Thin comparables — fall back to segment median with a penalty.
            predictedPrice = baselinePrice ?? segment.MedianPrice;
            confidence = baselineConfidence * 0.8m;
            sigma = segment.PriceVolatility;
        }
        else
        {
            // 1..4 comparables, no segment — use the unweighted mean and
            // a conservative confidence floor.
            predictedPrice = comparables.Average(c => c.Price);
            var pricesD = comparables.Select(c => (double)c.Price).ToArray();
            sigma = (decimal)Math.Sqrt(Variance(pricesD));
            confidence = 0.3m;
        }

        // Time-horizon decay: the further out we forecast, the less confident.
        var timeAdjust = request.TimeHorizon switch
        {
            "6months" => 0.85m,
            "1year" => 0.75m,
            "3years" => 0.6m,
            _ => 1.0m
        };
        confidence = Math.Clamp(confidence * timeAdjust, 0m, 1m);

        // Percentile-based bands instead of an arbitrary ±15%.
        decimal minPrice;
        decimal maxPrice;
        if (comparables.Count >= 4)
        {
            var sortedPrices = comparables.Select(c => c.Price).OrderBy(p => p).ToList();
            var p25 = sortedPrices[sortedPrices.Count / 4];
            var p75 = sortedPrices[sortedPrices.Count * 3 / 4];
            var iqr = p75 - p25;
            minPrice = Math.Max(p25 - iqr / 2m, predictedPrice * 0.80m);
            maxPrice = Math.Min(p75 + iqr / 2m, predictedPrice * 1.25m);
        }
        else if (segment != null)
        {
            minPrice = segment.MinPrice;
            maxPrice = segment.MaxPrice;
        }
        else
        {
            // 1..3 comparables, no segment — degenerate band derived from σ.
            var spread = sigma > 0m ? sigma : predictedPrice * 0.15m;
            minPrice = Math.Max(0m, predictedPrice - spread);
            maxPrice = predictedPrice + spread;
        }

        var factors = new List<string>
        {
            $"Based on {comparables.Count} comparable listings"
        };
        if (segment != null)
        {
            factors.Add($"Segment median {segment.MedianPrice:C0}");
            factors.Add($"Inventory velocity: {segment.InventoryVelocity:F2} sold/active");
            factors.Add($"As-of {segment.TrendDate:yyyy-MM-dd}");
        }
        if (sigma > 0m)
        {
            factors.Add($"Price σ = {sigma:C0}");
        }
        factors.Add($"Time-horizon adjustment ×{timeAdjust:0.00}");

        // Heuristic tier always reports confidence ≤ 0.6 so UI can surface
        // the difference against the Python ML tier.
        var heuristicConfidence = Math.Min(confidence, 0.6m);

        var comparableDtos = comparables
            .Take(20)
            .Select(c => new ComparableListingDto
            {
                ListingId = c.Id,
                Make = c.Make,
                Model = c.Model,
                Year = c.Year,
                Price = c.Price,
                LengthFt = c.LengthOverall,
                Location = string.Join(", ", new[] { c.City, c.State, c.Country }
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
                LastUpdatedDate = c.LastUpdatedDate,
            })
            .ToList();

        return new PricePredictionDto
        {
            Status = PredictionStatus.Ok,
            PredictedPrice = predictedPrice,
            ConfidenceScore = heuristicConfidence,
            MinPrice = minPrice,
            MaxPrice = maxPrice,
            Factors = factors,
            TimeHorizon = request.TimeHorizon,
            Source = PricePredictionSource.Heuristic,
            Comparables = comparableDtos,
        };
    }

    /// <summary>
    /// Population variance over a price sample. Was an instance method on the
    /// deleted <c>EnumerableExtensions</c> helper; only the 1..4-comparables
    /// branch of the heuristic price predictor needed it, so it now lives as
    /// a private static on this manager. Behavior preserved byte-for-byte.
    /// </summary>
    private static double Variance(double[] source)
    {
        if (source.Length == 0) return 0;
        var avg = source.Average();
        return source.Sum(d => Math.Pow(d - avg, 2)) / source.Length;
    }
}
