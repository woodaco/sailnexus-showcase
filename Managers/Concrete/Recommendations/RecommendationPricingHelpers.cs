// Pricing & condition helpers extracted from
// RecommendationManager.Pricing.cs as part of T-0688. Internal scoped
// service that wraps the design-comparable pricing query, condition-adjusted
// pricing, equipment-value, market-position, depreciation and condition
// scoring. Shared by IPersonalizedRecommendationManager and
// IDealQualityAnalyzer.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Listings;
using SailNexus.Services.Integration;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class RecommendationPricingHelpers
{
    private readonly SailboatNexusContext _context;
    private readonly IPriceModelClient _priceModelClient;
    private readonly ILogger<RecommendationPricingHelpers> _logger;

    public RecommendationPricingHelpers(
        SailboatNexusContext context,
        IPriceModelClient priceModelClient,
        ILogger<RecommendationPricingHelpers> logger)
    {
        _context = context;
        _priceModelClient = priceModelClient;
        _logger = logger;
    }

    public async Task<decimal> CalculatePriceScoreAsync(BoatListing boat)
    {
        try
        {
            // W7-7: prefer the trained Python ML baseline when available — it
            // accounts for the same comparables-cluster the design + condition
            // heuristics emulate, but with a real regression instead of
            // hand-rolled weights. Falls through to the heuristic cascade only
            // when the model is offline (null) or refuses the row.
            var modelScore = await TryScoreFromModelAsync(boat);
            if (modelScore.HasValue)
            {
                return Math.Min(100m, Math.Max(0m, modelScore.Value));
            }

            var score = 50m;

            score += await CalculateDesignBasedPricingAsync(boat);
            score += await CalculateConditionAdjustedPricingAsync(boat);
            score += CalculateEquipmentValueScore(boat);
            score += await CalculateMarketPositionScoreAsync(boat);
            score += CalculateDepreciationScore(boat);

            return Math.Min(100m, Math.Max(0m, score));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating advanced price score for boat {BoatId}", boat.Id);
            return 75m;
        }
    }

    /// <summary>
    /// Calls the Python price-prediction model for the listing's features and
    /// converts the model's predicted price into a 0-100 deal score relative
    /// to the boat's actual ask. Returns null when the model is unreachable
    /// or the required features are missing — the caller then drops to the
    /// heuristic cascade (W7-7).
    /// </summary>
    private async Task<decimal?> TryScoreFromModelAsync(BoatListing boat)
    {
        // The model needs the structural features. Missing make/model/year/length
        // makes the prediction unreliable, so bail out.
        if (string.IsNullOrWhiteSpace(boat.Make) || string.IsNullOrWhiteSpace(boat.Model)
            || !boat.Year.HasValue || !boat.LengthOverall.HasValue || boat.LengthOverall.Value <= 0m)
        {
            return null;
        }

        try
        {
            var region = string.Join(" ", new[] { boat.State, boat.Country }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            var daysOnMarket = (int)Math.Max(0, (DateTime.UtcNow - boat.FirstSeenDate).TotalDays);

            var features = new PythonPricePredictionFeatures(
                Make: boat.Make!,
                Model: boat.Model!,
                Year: boat.Year!.Value,
                LengthFt: (double)boat.LengthOverall!.Value,
                HullMaterial: boat.HullMaterial,
                EngineHours: boat.EngineHours,
                LocationRegion: string.IsNullOrEmpty(region) ? null : region,
                DaysOnMarket: daysOnMarket,
                Condition: boat.Condition,
                EquipmentFlags: null);

            var prediction = await _priceModelClient.PredictAsync(features, CancellationToken.None);
            if (prediction is null || prediction.PredictedPrice <= 0m)
            {
                return null;
            }

            // priceRatio = ask / predicted. <1 means the boat is asking under
            // the model's fair-value baseline (a deal); >1 means above. Map
            // to the same 0-100 score band the heuristic produced, anchored
            // around 50 at parity.
            var priceRatio = boat.Price / prediction.PredictedPrice;
            var score = priceRatio switch
            {
                <= 0.70m => 95m,
                <= 0.80m => 88m,
                <= 0.90m => 78m,
                <= 0.95m => 68m,
                <= 1.00m => 58m,
                <= 1.05m => 50m,
                <= 1.10m => 42m,
                <= 1.20m => 32m,
                <= 1.30m => 22m,
                _ => 12m,
            };

            return score;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Price-model call failed for boat {BoatId}; falling back to heuristic", boat.Id);
            return null;
        }
    }

    public async Task<decimal> CalculateDesignBasedPricingAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        var score = 0m;

        try
        {
            var query = _context.BoatListings
                .Include(bl => bl.Boat)
                .Where(bl => bl.Id != boat.Id && bl.IsActive && bl.Boat != null);

            if (boat.Boat != null)
            {
                query = query.Where(bl =>
                    (string.IsNullOrEmpty(boat.Boat.HullType) || bl.Boat!.HullType == boat.Boat.HullType) &&
                    (string.IsNullOrEmpty(boat.Boat.KeelType) || bl.Boat!.KeelType == boat.Boat.KeelType) &&
                    (!boat.Boat.Displacement.HasValue || !bl.Boat!.Displacement.HasValue ||
                     Math.Abs(boat.Boat.Displacement.Value - bl.Boat!.Displacement!.Value) <= boat.Boat.Displacement.Value * 0.3m) &&
                    (!boat.LengthOverall.HasValue || !bl.LengthOverall.HasValue ||
                     Math.Abs((boat.Boat.Beam ?? 0) - (bl.Boat!.Beam ?? 0)) <= 3));
            }

            query = query.Where(bl =>
                bl.LengthOverall.HasValue && boat.LengthOverall.HasValue &&
                Math.Abs(bl.LengthOverall.Value - boat.LengthOverall.Value) <= 6 &&
                bl.Year.HasValue && boat.Year.HasValue &&
                Math.Abs(bl.Year.Value - boat.Year.Value) <= 5);

            var comparables = await query
                .Select(bl => new
                {
                    bl.Price,
                    bl.LengthOverall,
                    bl.Year,
                    bl.Boat!.Displacement,
                    bl.Boat!.SailArea,
                    bl.Boat!.HullType,
                    bl.Boat!.KeelType
                })
                .ToListAsync(cancellationToken);

            if (comparables.Any())
            {
                var weightedPrices = new List<(decimal price, decimal weight)>();

                foreach (var comp in comparables)
                {
                    var weight = 1.0m;

                    if (boat.Boat?.HullType == comp.HullType) weight += 0.5m;
                    if (boat.Boat?.KeelType == comp.KeelType) weight += 0.3m;

                    if (boat.Boat?.Displacement.HasValue == true && comp.Displacement.HasValue)
                    {
                        var dispDiff = Math.Abs(boat.Boat.Displacement.Value - comp.Displacement.Value) / boat.Boat.Displacement.Value;
                        if (dispDiff <= 0.1m) weight += 0.4m;
                        else if (dispDiff <= 0.2m) weight += 0.2m;
                    }

                    var lengthDiff = Math.Abs((boat.LengthOverall ?? 0) - (comp.LengthOverall ?? 0));
                    if (lengthDiff <= 2) weight += 0.3m;
                    else if (lengthDiff <= 4) weight += 0.1m;

                    var ageDiff = Math.Abs((boat.Year ?? 0) - (comp.Year ?? 0));
                    if (ageDiff <= 2) weight += 0.2m;
                    else if (ageDiff <= 3) weight += 0.1m;

                    weightedPrices.Add((comp.Price, weight));
                }

                var totalWeight = weightedPrices.Sum(wp => wp.weight);
                var weightedAvgPrice = weightedPrices.Sum(wp => wp.price * wp.weight) / totalWeight;

                var priceRatio = boat.Price / weightedAvgPrice;

                score = priceRatio switch
                {
                    <= 0.75m => 35m,
                    <= 0.85m => 30m,
                    <= 0.95m => 25m,
                    <= 1.05m => 20m,
                    <= 1.15m => 15m,
                    <= 1.25m => 10m,
                    <= 1.40m => 5m,
                    _ => 0m
                };

                if (boat.Boat?.SailArea.HasValue == true)
                {
                    var avgSailArea = comparables.Where(c => c.SailArea.HasValue).Average(c => c.SailArea!.Value);
                    if (boat.Boat.SailArea.Value > avgSailArea * 1.1m && priceRatio <= 1.05m)
                        score += 3m;
                }
            }
            else
            {
                var basicComparables = await _context.BoatListings
                    .Where(bl => bl.Make == boat.Make &&
                                bl.Id != boat.Id &&
                                bl.IsActive &&
                                Math.Abs((bl.LengthOverall ?? 0) - (boat.LengthOverall ?? 0)) <= 5 &&
                                Math.Abs((bl.Year ?? 0) - (boat.Year ?? 0)) <= 3)
                    .Select(bl => bl.Price)
                    .ToListAsync(cancellationToken);

                if (basicComparables.Any())
                {
                    var avgPrice = basicComparables.Average();
                    var priceRatio = boat.Price / avgPrice;

                    score = priceRatio switch
                    {
                        <= 0.85m => 25m,
                        <= 0.95m => 20m,
                        <= 1.05m => 15m,
                        <= 1.15m => 10m,
                        _ => 5m
                    };
                }
                else
                {
                    score = 15m;
                }
            }

            return score;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in design-based pricing calculation for boat {BoatId}", boat.Id);
            return 15m;
        }
    }

    public async Task<decimal> CalculateConditionAdjustedPricingAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        var score = 0m;

        try
        {
            var conditionScore = CalculateConditionScore(boat);

            var conditionBracket = conditionScore switch
            {
                >= 85m => "excellent",
                >= 70m => "good",
                >= 55m => "fair",
                _ => "poor"
            };

            var similarConditionBoats = await _context.BoatListings
                .Where(bl => bl.Id != boat.Id && bl.IsActive &&
                            bl.LengthOverall.HasValue && boat.LengthOverall.HasValue &&
                            Math.Abs(bl.LengthOverall.Value - boat.LengthOverall.Value) <= 6 &&
                            bl.Year.HasValue && boat.Year.HasValue &&
                            Math.Abs(bl.Year.Value - boat.Year.Value) <= 5)
                .ToListAsync(cancellationToken);

            if (similarConditionBoats.Any())
            {
                var conditionGroupPrices = new Dictionary<string, List<decimal>>();

                foreach (var comp in similarConditionBoats)
                {
                    var compConditionScore = CalculateConditionScore(comp);
                    var compBracket = compConditionScore switch
                    {
                        >= 85m => "excellent",
                        >= 70m => "good",
                        >= 55m => "fair",
                        _ => "poor"
                    };

                    if (!conditionGroupPrices.ContainsKey(compBracket))
                        conditionGroupPrices[compBracket] = new List<decimal>();
                    conditionGroupPrices[compBracket].Add(comp.Price);
                }

                if (conditionGroupPrices.ContainsKey(conditionBracket) && conditionGroupPrices[conditionBracket].Any())
                {
                    var expectedPrice = conditionGroupPrices[conditionBracket].Average();
                    var priceRatio = boat.Price / expectedPrice;

                    score = priceRatio switch
                    {
                        <= 0.80m => 25m,
                        <= 0.90m => 20m,
                        <= 1.00m => 15m,
                        <= 1.10m => 10m,
                        <= 1.20m => 5m,
                        _ => 0m
                    };
                }
                else
                {
                    var allPrices = conditionGroupPrices.Values.SelectMany(x => x);
                    if (allPrices.Any())
                    {
                        var avgPrice = allPrices.Average();
                        var conditionAdjustment = conditionBracket switch
                        {
                            "excellent" => 1.20m,
                            "good" => 1.05m,
                            "fair" => 0.85m,
                            "poor" => 0.65m,
                            _ => 1.0m
                        };

                        var expectedPrice = avgPrice * conditionAdjustment;
                        var priceRatio = boat.Price / expectedPrice;

                        score = priceRatio <= 1.00m ? 15m : priceRatio <= 1.15m ? 10m : 5m;
                    }
                }

                if (boat.LastSurveyDate.HasValue && (DateTime.UtcNow - boat.LastSurveyDate.Value).Days <= 365)
                    score += 3m;

                if (boat.BlueWaterRating?.ReliabilityScore >= 8)
                    score += 2m;

                if (boat.EngineHours.HasValue && boat.EngineYear.HasValue)
                {
                    var engineAge = DateTime.UtcNow.Year - boat.EngineYear.Value;
                    var avgHoursPerYear = boat.EngineHours.Value / Math.Max(engineAge, 1);
                    if (avgHoursPerYear < 100 && engineAge <= 10)
                        score += 2m;
                }
            }
            else
            {
                score = conditionScore >= 75m ? 15m : conditionScore >= 60m ? 10m : 5m;
            }

            return Math.Min(25m, score);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in condition-adjusted pricing for boat {BoatId}", boat.Id);
            return 10m;
        }
    }

    public decimal CalculateEquipmentValueScore(BoatListing boat)
    {
        var score = 0m;

        try
        {
            var equipmentList = boat.Equipment ?? new List<string>();
            var electronicsList = boat.Electronics ?? new List<string>();
            var safetyList = boat.Safety ?? new List<string>();
            var sailsList = ParseJsonStringArray(boat.Sails ?? "");

            var highValueElectronics = new Dictionary<string, decimal>
            {
                ["radar"] = 2.0m,
                ["chartplotter"] = 1.5m,
                ["autopilot"] = 1.5m,
                ["ais"] = 1.0m,
                ["wind instrument"] = 1.0m,
                ["gps"] = 0.8m,
                ["depth sounder"] = 0.5m,
                ["vhf radio"] = 0.5m
            };

            foreach (var kvp in highValueElectronics)
            {
                if (electronicsList.Any(e => e.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase)))
                    score += kvp.Value;
            }
            score = Math.Min(8m, score);

            var highValueSailing = new Dictionary<string, decimal>
            {
                ["furling"] = 2.0m,
                ["electric winch"] = 1.5m,
                ["self-tailing"] = 1.0m,
                ["spinnaker"] = 1.0m,
                ["genoa"] = 0.8m,
                ["main sail"] = 0.7m
            };

            var sailScore = 0m;
            foreach (var kvp in highValueSailing)
            {
                if (sailsList.Concat(equipmentList).Any(e => e.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase)))
                    sailScore += kvp.Value;
            }
            score += Math.Min(6m, sailScore);

            var comfortEquipment = new Dictionary<string, decimal>
            {
                ["air conditioning"] = 1.5m,
                ["generator"] = 1.0m,
                ["watermaker"] = 1.0m,
                ["washing machine"] = 0.8m,
                ["inverter"] = 0.5m,
                ["bow thruster"] = 1.0m
            };

            var comfortScore = 0m;
            foreach (var kvp in comfortEquipment)
            {
                if (equipmentList.Any(e => e.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase)))
                    comfortScore += kvp.Value;
            }
            score += Math.Min(4m, comfortScore);

            var safetyPremium = new[] { "liferaft", "epirb", "radar reflector" };
            var safetyCount = safetyList.Count(s => safetyPremium.Any(sp => s.Contains(sp, StringComparison.OrdinalIgnoreCase)));
            score += Math.Min(2m, safetyCount * 0.7m);

            var premiumBrands = new[] { "raymarine", "garmin", "furuno", "simrad", "icom", "yanmar", "volvo penta", "caterpillar" };
            var brandCount = equipmentList.Concat(electronicsList).Count(e =>
                premiumBrands.Any(pb => e.Contains(pb, StringComparison.OrdinalIgnoreCase)));

            if (brandCount >= 3)
                score *= 1.2m;
            else if (brandCount >= 2)
                score *= 1.1m;

            return Math.Min(20m, score);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating equipment value score for boat {BoatId}", boat.Id);
            return 8m;
        }
    }

    public async Task<decimal> CalculateMarketPositionScoreAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        var score = 0m;

        try
        {
            var daysOnMarket = (DateTime.UtcNow - boat.FirstSeenDate).Days;
            score += daysOnMarket switch
            {
                <= 30 => 5m,
                <= 90 => 4m,
                <= 180 => 3m,
                <= 365 => 2m,
                _ => 1m
            };

            var hasPriceReduction = await HasRecentPriceChangeAsync(boat.Id);
            if (hasPriceReduction)
            {
                score += 3m;
            }
            else if (daysOnMarket <= 60)
            {
                score += 2m;
            }

            var regionalCompetitors = await _context.BoatListings
                .Where(bl => bl.Id != boat.Id && bl.IsActive &&
                            (bl.State == boat.State || bl.Country == boat.Country) &&
                            bl.LengthOverall.HasValue && boat.LengthOverall.HasValue &&
                            Math.Abs(bl.LengthOverall.Value - boat.LengthOverall.Value) <= 8 &&
                            Math.Abs(bl.Price - boat.Price) <= boat.Price * 0.3m)
                .CountAsync(cancellationToken);

            score += regionalCompetitors switch
            {
                0 => 5m,
                1 => 4m,
                2 => 3m,
                <= 5 => 2m,
                _ => 1m
            };

            return Math.Min(15m, score);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating market position score for boat {BoatId}", boat.Id);
            return 7m;
        }
    }

    public decimal CalculateDepreciationScore(BoatListing boat)
    {
        try
        {
            if (!boat.Year.HasValue) return 2m;

            var age = DateTime.UtcNow.Year - boat.Year.Value;

            var expectedDepreciation = age switch
            {
                <= 5 => 0.15m,
                <= 10 => 0.25m,
                <= 15 => 0.35m,
                <= 20 => 0.45m,
                <= 30 => 0.55m,
                _ => 0.65m
            };

            var estimatedOriginalValue = boat.LengthOverall.HasValue && boat.LengthOverall.Value > 0
                ? boat.LengthOverall.Value * 15000m
                : expectedDepreciation < 1
                    ? boat.Price / (1 - expectedDepreciation)
                    : boat.Price * 2;

            var expectedCurrentValue = estimatedOriginalValue * (1 - expectedDepreciation);

            if (expectedCurrentValue <= 0)
            {
                return 2m;
            }

            var priceVsExpected = boat.Price / expectedCurrentValue;

            return priceVsExpected switch
            {
                <= 0.85m => 5m,
                <= 0.95m => 4m,
                <= 1.05m => 3m,
                <= 1.15m => 2m,
                _ => 1m
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating depreciation score for boat {BoatId}", boat.Id);
            return 2m;
        }
    }

    public decimal CalculateConditionScore(BoatListing boat)
    {
        var score = 40m;

        if (boat.EngineHours.HasValue && boat.EngineYear.HasValue)
        {
            var engineAge = DateTime.UtcNow.Year - boat.EngineYear.Value;
            var avgHoursPerYear = boat.EngineHours.Value / Math.Max(engineAge, 1);

            if (avgHoursPerYear < 50) score += 15m;
            else if (avgHoursPerYear < 100) score += 10m;
            else if (avgHoursPerYear < 200) score += 5m;
            else if (avgHoursPerYear > 500) score -= 10m;

            if (engineAge <= 5) score += 10m;
            else if (engineAge <= 10) score += 5m;
            else if (engineAge > 25) score -= 5m;
        }
        else if (!string.IsNullOrEmpty(boat.EngineType) && boat.EngineType.Contains("Diesel", StringComparison.OrdinalIgnoreCase))
        {
            score += 5m;
        }

        var equipmentScore = AnalyzeEquipmentCondition(boat);
        score += Math.Min(20m, equipmentScore);

        if (boat.LastSurveyDate.HasValue)
        {
            var daysSinceSurvey = (DateTime.UtcNow - boat.LastSurveyDate.Value).Days;

            if (daysSinceSurvey <= 365) score += 15m;
            else if (daysSinceSurvey <= 730) score += 10m;
            else if (daysSinceSurvey <= 1825) score += 5m;

            if (!string.IsNullOrEmpty(boat.Surveyor) &&
                (boat.Surveyor.Contains("Marine", StringComparison.OrdinalIgnoreCase) ||
                 boat.Surveyor.Contains("SAMS", StringComparison.OrdinalIgnoreCase) ||
                 boat.Surveyor.Contains("NAMS", StringComparison.OrdinalIgnoreCase)))
            {
                score += 5m;
            }
        }
        else if (boat.Year.HasValue && DateTime.UtcNow.Year - boat.Year.Value > 15)
        {
            score -= 10m;
        }

        if (boat.BlueWaterRating != null)
        {
            var bwScore = (boat.BlueWaterRating.ReliabilityScore +
                          boat.BlueWaterRating.SafetyScore +
                          boat.BlueWaterRating.SeaworthinessScore) / 3.0m;
            score += bwScore / 10m * 20m;

            if (boat.BlueWaterRating.HasReliableDieselEngine) score += 3m;
            if (boat.BlueWaterRating.HasSparePartsKit) score += 2m;
        }

        if (!string.IsNullOrEmpty(boat.Condition))
        {
            score += boat.Condition.ToLowerInvariant() switch
            {
                var c when c.Contains("excellent") => 10m,
                var c when c.Contains("very good") || c.Contains("great") => 8m,
                var c when c.Contains("good") => 6m,
                var c when c.Contains("fair") => 3m,
                var c when c.Contains("poor") || c.Contains("project") => -5m,
                _ => 4m
            };
        }

        var ageAdjustedValue = CalculateAgeAdjustedMarketValue(boat);
        if (ageAdjustedValue > 0)
        {
            var priceRatio = boat.Price / ageAdjustedValue;
            if (priceRatio > 1.2m) score += 8m;
            else if (priceRatio > 1.1m) score += 5m;
            else if (priceRatio < 0.8m) score -= 5m;
        }

        return Math.Min(100m, Math.Max(0m, score));
    }

    public decimal AnalyzeEquipmentCondition(BoatListing boat)
    {
        var equipmentScore = 0m;

        var equipmentList = boat.Equipment ?? new List<string>();
        var electronicsList = boat.Electronics ?? new List<string>();
        var safetyList = boat.Safety ?? new List<string>();

        var modernElectronics = new[] { "gps", "chartplotter", "radar", "ais", "vhf", "autopilot", "wind", "depth" };
        var modernCount = electronicsList.Count(e =>
            modernElectronics.Any(me => e.Contains(me, StringComparison.OrdinalIgnoreCase)));
        equipmentScore += Math.Min(8m, modernCount * 1.5m);

        var recentEquipment = new[] { "2020", "2021", "2022", "2023", "2024", "new", "upgraded", "rebuilt" };
        var recentCount = equipmentList.Concat(electronicsList).Count(e =>
            recentEquipment.Any(re => e.Contains(re, StringComparison.OrdinalIgnoreCase)));
        equipmentScore += Math.Min(6m, recentCount * 2m);

        var safetyEquipment = new[] { "liferaft", "epirb", "flares", "life jacket", "harness", "radar reflector" };
        var safetyCount = safetyList.Count(s =>
            safetyEquipment.Any(se => s.Contains(se, StringComparison.OrdinalIgnoreCase)));
        equipmentScore += Math.Min(4m, safetyCount * 1m);

        var qualityBrands = new[] { "raymarine", "garmin", "simrad", "furuno", "icom", "yanmar", "volvo", "caterpillar" };
        var qualityCount = equipmentList.Concat(electronicsList).Count(e =>
            qualityBrands.Any(qb => e.Contains(qb, StringComparison.OrdinalIgnoreCase)));
        equipmentScore += Math.Min(4m, qualityCount * 1m);

        return equipmentScore;
    }

    public static List<string> ParseJsonStringArray(string jsonString)
    {
        if (string.IsNullOrEmpty(jsonString)) return new List<string>();

        try
        {
            return JsonSerializer.Deserialize<List<string>>(jsonString) ?? new List<string>();
        }
        catch
        {
            return jsonString.Split(',', StringSplitOptions.RemoveEmptyEntries)
                           .Select(s => s.Trim())
                           .Where(s => !string.IsNullOrEmpty(s))
                           .ToList();
        }
    }

    public decimal CalculateAgeAdjustedMarketValue(BoatListing boat)
    {
        if (!boat.Year.HasValue || boat.Boat?.OriginalPrice == null) return 0;

        var age = DateTime.UtcNow.Year - boat.Year.Value;
        var depreciationRate = age <= 10 ? 0.05m : 0.03m;
        var depreciationFactor = (decimal)Math.Pow((double)(1 - depreciationRate), age);

        return boat.Boat.OriginalPrice.Value * Math.Max(0.15m, depreciationFactor);
    }

    public async Task<bool> HasRecentPriceChangeAsync(int boatId, CancellationToken cancellationToken = default)
    {
        try
        {
            var priceHistory = await _context.PriceHistories
                .Where(ph => ph.BoatListingId == boatId &&
                           ph.RecordedDate >= DateTime.UtcNow.AddMonths(-3))
                .OrderBy(ph => ph.RecordedDate)
                .ToListAsync(cancellationToken);

            if (priceHistory.Count < 2) return false;

            var originalPrice = priceHistory.First().Price;
            var currentPrice = priceHistory.Last().Price;
            var priceChangePercent = Math.Abs(currentPrice - originalPrice) / originalPrice;

            return priceChangePercent > 0.02m;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking price change history for boat {BoatId}", boatId);
            return false;
        }
    }
}
