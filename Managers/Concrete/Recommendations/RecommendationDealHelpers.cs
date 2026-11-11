// Deal-quality narrative + investment helpers extracted from
// RecommendationManager.DealAndInvestment.cs as part of T-0688. Internal
// scoped service that owns action-item generation, deal summary/recommendation
// copy, batched similar-boat avg-price lookups, the investment ladder
// (depreciation, appreciation, ROI, liquidity, grade, pros/cons, exits),
// and the per-favorite preference learning. Used by IDealQualityAnalyzer,
// IInvestmentAnalyzer, IPersonalizedRecommendationManager, and
// IUserPreferencesManager.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Services;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class RecommendationDealHelpers
{
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly ILogger<RecommendationDealHelpers> _logger;

    public RecommendationDealHelpers(
        SailboatNexusContext context,
        IUserService userService,
        ILogger<RecommendationDealHelpers> logger)
    {
        _context = context;
        _userService = userService;
        _logger = logger;
    }

    public List<ActionItem> GenerateActionItems(BoatListing boat, decimal score, SwotAnalysis swot)
    {
        var actionItems = new List<ActionItem>();
        var priority = score >= 80 ? "High" : score >= 60 ? "Medium" : "Low";

        actionItems.Add(new ActionItem
        {
            Category = "Due Diligence",
            Action = "Schedule comprehensive marine survey",
            Priority = priority,
            EstimatedCost = 800m,
            TimeFrame = "Before purchase",
            Description = "Professional survey to assess condition and identify issues"
        });

        if (boat.EngineHours > 2000 || boat.Year.HasValue && DateTime.UtcNow.Year - boat.Year.Value > 15)
        {
            actionItems.Add(new ActionItem
            {
                Category = "Mechanical",
                Action = "Engine compression test and service history review",
                Priority = "High",
                EstimatedCost = 300m,
                TimeFrame = "During survey",
                Description = "Verify engine condition given age/hours"
            });
        }

        var electronicsCount = boat.Electronics?.Count ?? 0;
        if (electronicsCount < 3)
        {
            actionItems.Add(new ActionItem
            {
                Category = "Electronics",
                Action = "Budget for electronics upgrades",
                Priority = "Medium",
                EstimatedCost = 5000m,
                TimeFrame = "First year",
                Description = "Modern navigation and communication equipment"
            });
        }

        var daysOnMarket = (DateTime.UtcNow - boat.FirstSeenDate).Days;
        if (daysOnMarket > 90)
        {
            actionItems.Add(new ActionItem
            {
                Category = "Negotiation",
                Action = "Leverage extended market time in price negotiations",
                Priority = "High",
                EstimatedCost = 0m,
                TimeFrame = "During offer",
                Description = $"Boat has been on market {daysOnMarket} days - seller may be motivated"
            });
        }

        actionItems.Add(new ActionItem
        {
            Category = "Legal",
            Action = "Obtain marine insurance quotes",
            Priority = "High",
            EstimatedCost = 2000m,
            TimeFrame = "Before closing",
            Description = "Secure financing and insurance approval"
        });

        var safetyCount = boat.Safety?.Count ?? 0;
        if (safetyCount < 4)
        {
            actionItems.Add(new ActionItem
            {
                Category = "Safety",
                Action = "Upgrade safety equipment to current standards",
                Priority = "High",
                EstimatedCost = 1500m,
                TimeFrame = "Before first cruise",
                Description = "Ensure USCG compliance and modern safety gear"
            });
        }

        return actionItems;
    }

    public string GenerateDealSummary(decimal score, BoatListing boat)
    {
        var age = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : 0;
        var pricePerFoot = boat.LengthOverall.HasValue ? boat.Price / boat.LengthOverall.Value : 0;
        var daysOnMarket = (DateTime.UtcNow - boat.FirstSeenDate).Days;

        var scoreDescription = score switch
        {
            >= 85 => "Excellent opportunity",
            >= 75 => "Very good deal",
            >= 65 => "Good value",
            >= 50 => "Fair opportunity",
            _ => "Consider alternatives"
        };

        var summary = $"{scoreDescription} - {boat.Year} {boat.Make} {boat.Model} ({boat.LengthOverall}ft) priced at ${boat.Price:N0}";

        if (pricePerFoot > 0)
        {
            summary += $" (${pricePerFoot:N0}/ft)";
        }

        if (daysOnMarket > 90)
        {
            summary += $". On market {daysOnMarket} days - negotiation opportunity.";
        }
        else if (age <= 10)
        {
            summary += ". Modern vessel with current systems.";
        }
        else if (age > 25)
        {
            summary += ". Classic boat requiring careful assessment.";
        }

        return summary;
    }

    public string GenerateDealRecommendation(decimal score, SwotAnalysis swot)
    {
        var strengths = swot.Strengths;
        var weaknesses = swot.Weaknesses;
        var threats = swot.Threats;

        if (score >= 85)
        {
            return $"STRONG BUY: Excellent opportunity with {strengths.Count} key strengths. " +
                   $"Consider making competitive offer soon.";
        }
        else if (score >= 75)
        {
            return $"BUY: Very good option with {strengths.Count} strengths vs {weaknesses.Count} concerns. " +
                   $"Proceed with due diligence and survey.";
        }
        else if (score >= 65)
        {
            return $"CONDITIONAL BUY: Good potential but address {weaknesses.Count} key concerns. " +
                   $"Negotiate price based on identified issues.";
        }
        else if (score >= 50)
        {
            return $"CAUTIOUS: Fair option but {weaknesses.Count} concerns and {threats.Count} risks. " +
                   $"Consider alternatives unless price reflects issues.";
        }
        else
        {
            return $"AVOID: Too many concerns ({weaknesses.Count} weaknesses, {threats.Count} threats). " +
                   $"Better opportunities available in the market.";
        }
    }

    public async Task UpdatePreferencesFromInteractionAsync(string userId, Models.Analytics.UserInteraction interaction, CancellationToken cancellationToken = default)
    {
        try
        {
            var internalUserId = await _userService.GetUserIdAsync(userId);
            var preferences = await _context.UserPreferences.FirstOrDefaultAsync(up => up.UserId == internalUserId, cancellationToken);
            if (preferences == null) return;

            if (interaction.InteractionType == "favorite" && interaction.BoatListingId.HasValue)
            {
                var boat = await _context.BoatListings.FindAsync(interaction.BoatListingId.Value, cancellationToken);
                if (boat != null)
                {
                    var preferredMakes = preferences.PreferredMakes.ToList();
                    if (!string.IsNullOrEmpty(boat.Make) && !preferredMakes.Contains(boat.Make))
                    {
                        preferredMakes.Add(boat.Make);
                        preferences.PreferredMakes = preferredMakes;
                    }

                    if (preferences.PreferredMinPrice == null || boat.Price < preferences.PreferredMinPrice)
                        preferences.PreferredMinPrice = boat.Price * 0.8m;
                    if (preferences.PreferredMaxPrice == null || boat.Price > preferences.PreferredMaxPrice)
                        preferences.PreferredMaxPrice = boat.Price * 1.2m;

                    if (boat.LengthOverall.HasValue)
                    {
                        if (preferences.PreferredMinLength == null || boat.LengthOverall < preferences.PreferredMinLength)
                            preferences.PreferredMinLength = (int)(boat.LengthOverall.Value * 0.9m);
                        if (preferences.PreferredMaxLength == null || boat.LengthOverall > preferences.PreferredMaxLength)
                            preferences.PreferredMaxLength = (int)(boat.LengthOverall.Value * 1.1m);
                    }

                    preferences.LastUpdated = DateTime.UtcNow;
                    await _context.SaveChangesAsync(cancellationToken);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating preferences from interaction for user {UserId}", userId);
        }
    }

    // Equipment keywords that materially add value / capability — used to surface
    // a concrete "well-equipped" pro instead of a generic platitude.
    private static readonly string[] NotableEquipment =
        { "radar", "autopilot", "solar", "watermaker", "generator", "chartplotter", "bow thruster", "windlass", "ais" };

    /// <summary>
    /// Real strengths derived from the listing's own data + its comparable-price
    /// context. Replaces the prior hardcoded {"Well maintained","Good value"}
    /// that rendered identically on every card.
    /// </summary>
    public static List<string> GeneratePros(BoatListing boat, decimal? comparableAvgPrice)
    {
        var pros = new List<string>();

        if (comparableAvgPrice is > 0 && boat.Price > 0 && boat.Price <= comparableAvgPrice.Value * 0.92m)
            pros.Add($"Priced below comparable listings (avg ${comparableAvgPrice.Value:N0})");

        if (boat.Year is int year && DateTime.UtcNow.Year - year <= 8)
            pros.Add($"Relatively modern ({year}) — newer systems, less deferred maintenance");

        if (boat.EngineHours is > 0 and < 1000)
            pros.Add($"Low engine hours ({boat.EngineHours:N0})");

        if (boat.LastSurveyDate is DateTime survey && (DateTime.UtcNow - survey).TotalDays < 365 * 3)
            pros.Add("Recently surveyed");

        if (boat.BlueWaterRating is { OverallScore: > 0 } bwr)
        {
            var normalized = bwr.OverallScore > 10m ? bwr.OverallScore / 10m : bwr.OverallScore;
            if (normalized >= 8m) pros.Add("Strong blue-water capability rating");
        }

        if (boat.Equipment is { Count: > 0 })
        {
            var notable = boat.Equipment
                .Where(e => !string.IsNullOrWhiteSpace(e)
                            && NotableEquipment.Any(k => e.Contains(k, StringComparison.OrdinalIgnoreCase)))
                .Take(3)
                .ToList();
            if (notable.Count > 0) pros.Add($"Well-equipped: {string.Join(", ", notable)}");
        }

        if (!string.IsNullOrWhiteSpace(boat.Condition)
            && (boat.Condition.Contains("excellent", StringComparison.OrdinalIgnoreCase)
                || boat.Condition.Contains("bristol", StringComparison.OrdinalIgnoreCase)))
            pros.Add($"Listed in {boat.Condition.Trim().ToLowerInvariant()} condition");

        if (pros.Count == 0) pros.Add("Matches your search criteria");
        return pros;
    }

    /// <summary>
    /// Real concerns derived from the listing's data + comparable-price context.
    /// Replaces the prior hardcoded {"Older electronics","Some wear"}.
    /// </summary>
    public static List<string> GenerateCons(BoatListing boat, decimal? comparableAvgPrice)
    {
        var cons = new List<string>();

        if (comparableAvgPrice is > 0 && boat.Price > comparableAvgPrice.Value * 1.08m)
            cons.Add($"Priced above comparable listings (avg ${comparableAvgPrice.Value:N0})");

        if (boat.Year is int year && DateTime.UtcNow.Year - year >= 25)
            cons.Add($"Older hull ({year}) — budget for a thorough systems survey");

        if (boat.EngineHours is >= 3000)
            cons.Add($"High engine hours ({boat.EngineHours:N0})");

        if (boat.LastSurveyDate is null)
            cons.Add("No recent survey on record");

        if (!string.IsNullOrWhiteSpace(boat.Condition)
            && (boat.Condition.Contains("fair", StringComparison.OrdinalIgnoreCase)
                || boat.Condition.Contains("project", StringComparison.OrdinalIgnoreCase)))
            cons.Add($"Listed condition: {boat.Condition.Trim().ToLowerInvariant()}");

        var daysOnMarket = CalculateDaysOnMarket(boat);
        if (daysOnMarket > 180)
            cons.Add($"On the market {daysOnMarket} days — worth understanding why it hasn't sold");

        if (cons.Count == 0) cons.Add("Standard pre-purchase due diligence recommended");
        return cons;
    }

    /// <summary>
    /// Market position from this boat's price vs. the comparable-listing average
    /// (same make, ±3ft, ±5yr). Replaces the constant "fair".
    /// </summary>
    public static string DetermineMarketPosition(BoatListing boat, decimal? comparableAvgPrice)
    {
        if (comparableAvgPrice is null or <= 0 || boat.Price <= 0)
            return "fair";

        var ratio = boat.Price / comparableAvgPrice.Value;
        if (ratio <= 0.90m) return "undervalued";
        if (ratio >= 1.10m) return "overpriced";
        return "fair";
    }

    public async Task<decimal?> GetSimilarBoatsAveragePriceAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        try
        {
            var similarBoats = await _context.BoatListings
                .Where(bl => bl.IsActive &&
                           bl.Id != boat.Id &&
                           bl.Make == boat.Make &&
                           Math.Abs((bl.LengthOverall ?? 0) - (boat.LengthOverall ?? 0)) <= 3 &&
                           Math.Abs((bl.Year ?? 0) - (boat.Year ?? 0)) <= 5)
                .Select(bl => bl.Price)
                .ToListAsync(cancellationToken);

            return similarBoats.Any() ? similarBoats.Average() : boat.Price * 1.05m;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting similar boats average price for boat {BoatId}", boat.Id);
            return boat.Price * 1.05m;
        }
    }

    /// <summary>
    /// Batched variant of <see cref="GetSimilarBoatsAveragePriceAsync"/>. Loads
    /// every active listing that matches the make of any boat in the scored
    /// set in a single DB round-trip, then computes per-boat comp averages in
    /// memory using the same length/year tolerances as the single-boat path.
    /// Used by the personalized pipeline to eliminate N comp-lookup queries
    /// per recommendation request.
    /// </summary>
    public async Task<Dictionary<int, decimal?>> GetSimilarBoatsAveragePricesAsync(
        IReadOnlyCollection<BoatListing> boats,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<int, decimal?>(boats.Count);
        if (boats.Count == 0) return result;

        var makes = boats
            .Select(b => b.Make)
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Distinct()
            .ToList();

        if (makes.Count == 0)
        {
            foreach (var boat in boats) result[boat.Id] = boat.Price * 1.05m;
            return result;
        }

        try
        {
            var candidates = await _context.BoatListings
                .AsNoTracking()
                .Where(bl => bl.IsActive && makes.Contains(bl.Make))
                .Select(bl => new
                {
                    bl.Id,
                    bl.Make,
                    Length = bl.LengthOverall ?? 0m,
                    Year = bl.Year ?? 0,
                    bl.Price
                })
                .ToListAsync(cancellationToken);

            var byMake = candidates
                .GroupBy(c => c.Make!)
                .ToDictionary(g => g.Key!, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            foreach (var boat in boats)
            {
                if (string.IsNullOrWhiteSpace(boat.Make) || !byMake.TryGetValue(boat.Make, out var pool))
                {
                    result[boat.Id] = boat.Price * 1.05m;
                    continue;
                }

                var targetLen = boat.LengthOverall ?? 0m;
                var targetYear = boat.Year ?? 0;

                var matches = pool
                    .Where(c => c.Id != boat.Id
                                && Math.Abs(c.Length - targetLen) <= 3m
                                && Math.Abs(c.Year - targetYear) <= 5)
                    .Select(c => c.Price)
                    .ToList();

                result[boat.Id] = matches.Count > 0 ? matches.Average() : boat.Price * 1.05m;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Batch similar-boats average lookup failed; falling back to per-boat scaled price for {Count} boats", boats.Count);
            foreach (var boat in boats)
            {
                if (!result.ContainsKey(boat.Id)) result[boat.Id] = boat.Price * 1.05m;
            }
        }

        return result;
    }

    public static int CalculateDaysOnMarket(BoatListing boat) => (DateTime.UtcNow - boat.FirstSeenDate).Days;

    /// <summary>
    /// Urgency from real signals — strong match plus a fresh price cut or a short
    /// window on market means act soon; weak match with stale pricing is low.
    /// Previously only ever returned "high" or "medium".
    /// </summary>
    public static string DetermineUrgencyLevel(BoatListing boat, BoatRecommendationDto recommendation)
    {
        var daysOnMarket = recommendation.DaysOnMarket > 0 ? recommendation.DaysOnMarket : CalculateDaysOnMarket(boat);

        if (recommendation.RecommendationScore >= 85 && (recommendation.HasRecentPriceChange || daysOnMarket < 30))
            return "high";
        if (recommendation.RecommendationScore >= 70 || recommendation.HasRecentPriceChange)
            return "medium";
        return "low";
    }

    /// <summary>
    /// Timing advice keyed off real market signals (recent price change,
    /// days-on-market, match strength) instead of the constant
    /// "Good time to make an offer".
    /// </summary>
    public static string GenerateTimingAdvice(BoatListing boat, BoatRecommendationDto recommendation)
    {
        var daysOnMarket = recommendation.DaysOnMarket > 0 ? recommendation.DaysOnMarket : CalculateDaysOnMarket(boat);

        if (recommendation.HasRecentPriceChange)
            return "The seller recently adjusted the price — they may be motivated to negotiate.";
        if (daysOnMarket > 120)
            return $"Listed {daysOnMarket} days; an extended time on market often means room to negotiate.";
        if (daysOnMarket < 14)
            return "Freshly listed — act quickly if it fits, but expect less negotiating room.";
        if (recommendation.RecommendationScore >= 85)
            return "Strong match on your criteria — worth scheduling a viewing soon.";
        return "A reasonable time to make an offer if the boat fits your needs.";
    }

    public static bool IsSeasonalOpportunity(BoatListing boat) => DateTime.UtcNow.Month >= 10 || DateTime.UtcNow.Month <= 3;

    public static decimal CalculateDepreciationRate(BoatListing boat)
    {
        var currentYear = DateTime.UtcNow.Year;
        var boatAge = currentYear - (boat.Year ?? currentYear);

        decimal baseRate;
        if (boatAge <= 2)
            baseRate = 12m;
        else if (boatAge <= 5)
            baseRate = 8m;
        else if (boatAge <= 10)
            baseRate = 5m;
        else if (boatAge <= 20)
            baseRate = 3m;
        else if (boatAge <= 35)
            baseRate = 1.5m;
        else
            baseRate = 0.5m;

        var premiumMakes = new[] { "Hallberg-Rassy", "Oyster", "Swan", "Hinckley", "Morris", "Sabre", "Island Packet", "Pacific Seacraft" };
        var midTierMakes = new[] { "Beneteau", "Jeanneau", "Bavaria", "Catalina", "Hunter" };
        var make = boat.Make ?? "";

        if (premiumMakes.Any(m => make.Contains(m, StringComparison.OrdinalIgnoreCase)))
            baseRate *= 0.7m;
        else if (midTierMakes.Any(m => make.Contains(m, StringComparison.OrdinalIgnoreCase)))
            baseRate *= 0.9m;

        if (boat.BlueWaterRating?.OverallScore >= 8)
            baseRate *= 0.85m;
        else if (boat.BlueWaterRating?.OverallScore <= 5)
            baseRate *= 1.2m;

        if (boat.Price > 500000)
            baseRate *= 0.9m;
        else if (boat.Price < 30000)
            baseRate *= 1.1m;

        return Math.Max(0m, Math.Min(15m, baseRate));
    }

    public static decimal CalculateProjectedAppreciation(BoatListing boat, InvestmentCriteria criteria)
    {
        decimal baseAppreciation = 0m;
        var currentYear = DateTime.UtcNow.Year;
        var boatAge = currentYear - (boat.Year ?? currentYear);

        if (boatAge >= 35)
        {
            baseAppreciation = 2m;

            var classicMakes = new[] { "Hinckley", "Morris", "Concordia", "Herreshoff", "Alden" };
            if (classicMakes.Any(m => (boat.Make ?? "").Contains(m, StringComparison.OrdinalIgnoreCase)))
                baseAppreciation += 3m;

            if (boat.BlueWaterRating?.OverallScore >= 8)
                baseAppreciation += 2m;
        }

        var rareBoats = new[] { "Westsail 32", "Valiant 40", "Pacific Seacraft 37", "Amel" };
        if (rareBoats.Any(r => $"{boat.Make} {boat.Model}".Contains(r, StringComparison.OrdinalIgnoreCase)))
            baseAppreciation += 1.5m;

        var highDemandTypes = new[] { "sloop", "cutter", "ketch" };
        if (highDemandTypes.Any(t => (boat.HullConfiguration ?? "").Contains(t, StringComparison.OrdinalIgnoreCase)))
            baseAppreciation += 0.5m;

        var holdingYears = Math.Max(1, criteria.HoldingPeriod);
        var compoundedAppreciation = baseAppreciation * (1 + holdingYears * 0.1m);

        return Math.Max(0m, Math.Min(10m, compoundedAppreciation));
    }

    public static decimal CalculateROIProjection(BoatListing boat, InvestmentCriteria criteria)
    {
        var depreciationRate = CalculateDepreciationRate(boat);
        var appreciationRate = CalculateProjectedAppreciation(boat, criteria);
        var holdingYears = Math.Max(1, criteria.HoldingPeriod);

        var netValueChange = appreciationRate - depreciationRate;

        decimal charterIncome = 0m;
        if (criteria.ConsiderCharterPotential)
        {
            var charterScore = 0m;

            if (boat.LengthOverall >= 35 && boat.LengthOverall <= 50)
                charterScore = 5m;
            else if (boat.LengthOverall >= 30 && boat.LengthOverall < 35)
                charterScore = 3m;
            else if (boat.LengthOverall > 50 && boat.LengthOverall <= 60)
                charterScore = 4m;
            else
                charterScore = 2m;

            var charterLocations = new[] { "FL", "BVI", "USVI", "Caribbean", "Med", "Greece", "Croatia" };
            if (charterLocations.Any(l => (boat.State ?? "").Contains(l, StringComparison.OrdinalIgnoreCase) ||
                                          (boat.Country ?? "").Contains(l, StringComparison.OrdinalIgnoreCase)))
                charterScore *= 1.5m;

            if (boat.BlueWaterRating?.OverallScore >= 7)
                charterScore *= 1.2m;
            else if (boat.BlueWaterRating?.OverallScore <= 5)
                charterScore *= 0.5m;

            if (criteria.InvestmentGoal == "charter_income")
                charterIncome = charterScore;
            else
                charterIncome = charterScore * 0.5m;
        }

        var operatingCosts = -3.5m;

        var totalROI = netValueChange + charterIncome + operatingCosts;

        var compoundedROI = totalROI * holdingYears;

        if (criteria.RiskTolerance < 30)
            compoundedROI *= 0.8m;
        else if (criteria.RiskTolerance > 70)
            compoundedROI *= 1.1m;

        return Math.Round(compoundedROI, 2);
    }

    public decimal CalculateLiquidityScore(BoatListing boat)
    {
        var score = 50m;

        try
        {
            var popularMakes = new[] { "Catalina", "Beneteau", "Jeanneau", "Hunter", "Pearson", "Cal", "Island Packet" };
            if (!string.IsNullOrEmpty(boat.Make) && popularMakes.Contains(boat.Make, StringComparer.OrdinalIgnoreCase))
                score += 15m;

            if (boat.LengthOverall >= 30 && boat.LengthOverall <= 50)
                score += 15m;
            else if (boat.LengthOverall < 25 || boat.LengthOverall > 60)
                score -= 10m;

            if (boat.Price >= 50000 && boat.Price <= 300000)
                score += 10m;
            else if (boat.Price > 500000)
                score -= 15m;

            var currentYear = DateTime.UtcNow.Year;
            var age = currentYear - (boat.Year ?? currentYear);
            if (age >= 10 && age <= 30)
                score += 10m;
            else if (age > 40)
                score -= 10m;

            var liquidStates = new[] { "FL", "CA", "WA", "NY", "TX", "NC", "SC", "MD", "VA" };
            if (liquidStates.Contains(boat.State ?? "", StringComparer.OrdinalIgnoreCase))
                score += 10m;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating liquidity score for boat {BoatId}", boat.Id);
        }

        return Math.Max(0m, Math.Min(100m, score));
    }

    public static List<string> GenerateInvestmentPros(BoatListing boat, InvestmentCriteria criteria)
    {
        var pros = new List<string>();
        var age = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : 0;
        var pricePerFoot = boat.LengthOverall.HasValue ? boat.Price / boat.LengthOverall.Value : 0;

        if (pricePerFoot < 4000) pros.Add("Excellent price per foot creates immediate equity");
        if (new[] { "Catalina", "Pearson", "C&C", "Jeanneau", "Bavaria" }.Contains(boat.Make))
            pros.Add("Established brand with strong resale market");

        if (boat.LengthOverall >= 35 && boat.LengthOverall <= 45)
            pros.Add("Popular cruising size range with broad market appeal");

        if (age <= 15) pros.Add("Modern systems and construction reduce major refit costs");
        if (age >= 20 && age <= 35) pros.Add("Classic vintage with proven design and established market");

        var electronicsCount = boat.Electronics?.Count ?? 0;
        if (electronicsCount >= 5) pros.Add("Well-equipped with modern electronics adds value");

        if (new[] { "FL", "CA", "NC", "WA", "MD" }.Contains(boat.State))
            pros.Add("Prime boating location supports strong resale market");

        if (boat.BlueWaterRating?.OverallScore >= 8)
            pros.Add("High blue water rating indicates quality construction and equipment");

        var daysOnMarket = (DateTime.UtcNow - boat.FirstSeenDate).Days;
        if (daysOnMarket > 120) pros.Add("Extended market time provides negotiation leverage");

        if (!pros.Any())
        {
            pros.Add("Tangible asset with recreational utility");
            pros.Add("Potential for customization and value improvement");
        }

        return pros;
    }

    public static List<string> GenerateInvestmentCons(BoatListing boat, InvestmentCriteria criteria)
    {
        var cons = new List<string>();
        var age = boat.Year.HasValue ? DateTime.UtcNow.Year - boat.Year.Value : 0;
        var estimatedAnnualMaintenance = boat.Price * 0.10m;

        cons.Add($"Annual maintenance estimated at ${estimatedAnnualMaintenance:N0} (10% of value)");
        if (age > 25) cons.Add("Older systems require more frequent and expensive repairs");

        cons.Add("Marine market subject to economic cycles and seasonal fluctuations");
        if (boat.Price > 100000) cons.Add("Higher-value boats have smaller buyer pool affecting liquidity");

        if (age <= 10) cons.Add("Newer boats depreciate more rapidly in first decade");

        if (boat.State == "FL") cons.Add("Hurricane risk increases insurance costs and potential damage");
        if (!new[] { "FL", "CA", "NC", "WA", "MD", "TX" }.Contains(boat.State))
            cons.Add("Limited local market may reduce resale options");

        cons.Add("Ongoing slip fees, insurance, and winterization costs");

        if (boat.EngineHours > 2500) cons.Add("High engine hours indicate potential for major mechanical expenses");

        if (boat.LengthOverall < 30) cons.Add("Smaller boats have lower appreciation potential");
        if (boat.LengthOverall > 50) cons.Add("Larger boats have higher operational costs and smaller buyer market");

        cons.Add("Boats are illiquid assets requiring time and effort to sell");

        return cons;
    }

    public static string CalculateInvestmentGrade(decimal roi, decimal liquidity, decimal depreciation)
    {
        var score = 0;

        score += roi switch
        {
            >= 8 => 40,
            >= 6 => 35,
            >= 4 => 30,
            >= 2 => 25,
            >= 0 => 20,
            >= -2 => 15,
            >= -5 => 10,
            _ => 5
        };

        score += liquidity switch
        {
            >= 90 => 30,
            >= 80 => 25,
            >= 70 => 20,
            >= 60 => 15,
            >= 50 => 10,
            _ => 5
        };

        score += depreciation switch
        {
            <= 2 => 30,
            <= 3 => 25,
            <= 4 => 20,
            <= 5 => 15,
            <= 7 => 10,
            _ => 5
        };

        return score switch
        {
            >= 85 => "A+",
            >= 75 => "A",
            >= 65 => "A-",
            >= 55 => "B+",
            >= 45 => "B",
            >= 35 => "B-",
            >= 25 => "C+",
            >= 15 => "C",
            _ => "D"
        };
    }

    public static decimal CalculateOptimalHoldingPeriod(BoatListing boat, InvestmentCriteria criteria) => criteria.HoldingPeriod;

    public static List<string> GenerateExitStrategies(BoatListing boat, InvestmentCriteria criteria) =>
        new() { "Private sale", "Broker sale", "Trade-in" };
}
