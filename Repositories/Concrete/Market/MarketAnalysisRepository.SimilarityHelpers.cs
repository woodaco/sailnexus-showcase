using Microsoft.EntityFrameworkCore;
using SailNexus.DTOs.Analytics;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Utilities;
using System.Globalization;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class MarketAnalysisRepository
{

    private (decimal SimilarityScore, List<string> Factors, Dictionary<string, decimal> FactorScores, List<string> Reasons)
        CalculateAdvancedSimilarity(BoatListing reference, BoatListing comparable)
    {
        var factors = new List<string>();
        var factorScores = new Dictionary<string, decimal>();
        var reasons = new List<string>();
        var weights = new Dictionary<string, decimal>
        {
            ["MakeModel"] = 0.25m,
            ["Length"] = 0.20m,
            ["Year"] = 0.15m,
            ["Price"] = 0.15m,
            ["BoatType"] = 0.10m,
            ["Engine"] = 0.08m,
            ["Location"] = 0.07m
        };

        // Make/Model similarity (exact match = 100, similar = 75, different = 0)
        var makeModelScore = 0m;
        if (string.Equals(reference.Make, comparable.Make, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(reference.Model, comparable.Model, StringComparison.OrdinalIgnoreCase))
        {
            makeModelScore = 1.0m;
            reasons.Add("Same make and model");
        }
        else if (string.Equals(reference.Make, comparable.Make, StringComparison.OrdinalIgnoreCase))
        {
            makeModelScore = 0.7m;
            reasons.Add("Same manufacturer");
        }
        else if (!string.IsNullOrEmpty(reference.Model) && !string.IsNullOrEmpty(comparable.Model) &&
                 BoatDataNormalizer.CalculateStringSimilarity(reference.Model, comparable.Model) > 0.8m)
        {
            makeModelScore = 0.5m;
            reasons.Add("Similar model name");
        }

        factorScores["MakeModel"] = makeModelScore;
        factors.Add($"Make/Model: {makeModelScore:P0}");

        // Length similarity (within 10% = 100, within 20% = 80, etc.)
        var lengthScore = 0m;
        if (reference.LengthOverall.HasValue && comparable.LengthOverall.HasValue)
        {
            var lengthDiff = Math.Abs(reference.LengthOverall.Value - comparable.LengthOverall.Value);
            var lengthPercent = lengthDiff / reference.LengthOverall.Value;

            lengthScore = lengthPercent switch
            {
                <= 0.05m => 1.0m,    // Within 5%
                <= 0.10m => 0.9m,    // Within 10%
                <= 0.15m => 0.8m,    // Within 15%
                <= 0.20m => 0.6m,    // Within 20%
                <= 0.30m => 0.4m,    // Within 30%
                _ => 0.1m
            };

            if (lengthScore > 0.8m)
                reasons.Add($"Very similar length ({reference.LengthOverall:F1}' vs {comparable.LengthOverall:F1}')");
        }

        factorScores["Length"] = lengthScore;
        factors.Add($"Length: {lengthScore:P0}");

        // Year similarity (same decade = 80, within 5 years = 90, exact = 100)
        var yearScore = 0m;
        if (reference.Year.HasValue && comparable.Year.HasValue)
        {
            var yearDiff = Math.Abs(reference.Year.Value - comparable.Year.Value);

            yearScore = yearDiff switch
            {
                0 => 1.0m,
                <= 2 => 0.95m,
                <= 5 => 0.85m,
                <= 10 => 0.65m,
                <= 15 => 0.45m,
                _ => 0.2m
            };

            if (yearScore > 0.8m)
                reasons.Add($"Similar vintage ({reference.Year} vs {comparable.Year})");
        }

        factorScores["Year"] = yearScore;
        factors.Add($"Year: {yearScore:P0}");

        // Price similarity (within same market segment)
        var priceScore = 0m;
        var priceDiff = Math.Abs(reference.Price - comparable.Price);
        var pricePercent = priceDiff / reference.Price;

        priceScore = pricePercent switch
        {
            <= 0.10m => 1.0m,    // Within 10%
            <= 0.20m => 0.8m,    // Within 20%
            <= 0.30m => 0.6m,    // Within 30%
            <= 0.50m => 0.4m,    // Within 50%
            _ => 0.2m
        };

        factorScores["Price"] = priceScore;
        factors.Add($"Price Range: {priceScore:P0}");

        // Boat type similarity
        var boatTypeScore = 0m;
        if (!string.IsNullOrEmpty(reference.BoatType) && !string.IsNullOrEmpty(comparable.BoatType))
        {
            if (string.Equals(reference.BoatType, comparable.BoatType, StringComparison.OrdinalIgnoreCase))
            {
                boatTypeScore = 1.0m;
                reasons.Add("Same boat type");
            }
            else if (AreSimilarBoatTypes(reference.BoatType, comparable.BoatType))
            {
                boatTypeScore = 0.7m;
                reasons.Add("Similar boat category");
            }
        }

        factorScores["BoatType"] = boatTypeScore;
        factors.Add($"Boat Type: {boatTypeScore:P0}");

        // Engine similarity
        var engineScore = 0m;
        if (!string.IsNullOrEmpty(reference.EngineType) && !string.IsNullOrEmpty(comparable.EngineType))
        {
            if (string.Equals(reference.EngineType, comparable.EngineType, StringComparison.OrdinalIgnoreCase))
            {
                engineScore = 1.0m;
            }
            else if (AreSimilarEngines(reference.EngineType, comparable.EngineType))
            {
                engineScore = 0.6m;
            }
        }

        factorScores["Engine"] = engineScore;
        factors.Add($"Engine: {engineScore:P0}");

        // Geographic proximity
        var locationScore = 0m;
        if (!string.IsNullOrEmpty(reference.State) && !string.IsNullOrEmpty(comparable.State))
        {
            if (string.Equals(reference.State, comparable.State, StringComparison.OrdinalIgnoreCase))
            {
                locationScore = 1.0m;
                reasons.Add("Same state");
            }
            else if (AreAdjacentStates(reference.State, comparable.State))
            {
                locationScore = 0.7m;
                reasons.Add("Nearby state");
            }
            else if (AreSameRegion(reference.State, comparable.State))
            {
                locationScore = 0.5m;
                reasons.Add("Same region");
            }
        }

        factorScores["Location"] = locationScore;
        factors.Add($"Location: {locationScore:P0}");

        // Calculate weighted overall similarity
        var overallSimilarity = weights.Sum(w => w.Value * factorScores.GetValueOrDefault(w.Key, 0m));

        return (overallSimilarity, factors, factorScores, reasons);
    }

    private decimal CalculatePricePerFootDifference(BoatListing reference, BoatListing comparable)
    {
        if (!reference.LengthOverall.HasValue || !comparable.LengthOverall.HasValue ||
            reference.LengthOverall <= 0 || comparable.LengthOverall <= 0)
            return 0m;

        var referencePricePerFoot = reference.Price / reference.LengthOverall.Value;
        var comparablePricePerFoot = comparable.Price / comparable.LengthOverall.Value;

        return comparablePricePerFoot - referencePricePerFoot;
    }

    private string SerializeComparisonFactors(Dictionary<string, decimal> factorScores)
    {
        try
        {
            return JsonSerializer.Serialize(factorScores, new JsonSerializerOptions
            {
                WriteIndented = false
            });
        }
        catch
        {
            return "{}";
        }
    }

    private bool AreSimilarBoatTypes(string type1, string type2)
    {
        var sailboatTypes = new[] { "sailboat", "sloop", "ketch", "yawl", "catamaran", "trimaran", "cutter" };
        var motorboatTypes = new[] { "motor yacht", "cruiser", "express", "sportfish", "trawler", "cabin cruiser" };
        var centerConsoleTypes = new[] { "center console", "bay boat", "flats boat", "skiff" };

        var type1Lower = type1.ToLowerInvariant();
        var type2Lower = type2.ToLowerInvariant();

        return (sailboatTypes.Any(t => type1Lower.Contains(t)) && sailboatTypes.Any(t => type2Lower.Contains(t))) ||
               (motorboatTypes.Any(t => type1Lower.Contains(t)) && motorboatTypes.Any(t => type2Lower.Contains(t))) ||
               (centerConsoleTypes.Any(t => type1Lower.Contains(t)) && centerConsoleTypes.Any(t => type2Lower.Contains(t)));
    }

    private bool AreSimilarEngines(string engine1, string engine2)
    {
        var engine1Lower = engine1.ToLowerInvariant();
        var engine2Lower = engine2.ToLowerInvariant();

        // Extract engine types and manufacturers
        var dieselKeywords = new[] { "diesel", "yanmar", "caterpillar", "cummins", "perkins", "volvo penta diesel" };
        var gasKeywords = new[] { "gas", "gasoline", "mercruiser", "volvo penta gas", "yamaha", "honda", "suzuki" };
        var outboardKeywords = new[] { "outboard", "ob", "yamaha", "mercury", "honda", "suzuki", "evinrude" };

        var isDiesel1 = dieselKeywords.Any(k => engine1Lower.Contains(k));
        var isDiesel2 = dieselKeywords.Any(k => engine2Lower.Contains(k));
        var isGas1 = gasKeywords.Any(k => engine1Lower.Contains(k));
        var isGas2 = gasKeywords.Any(k => engine2Lower.Contains(k));
        var isOutboard1 = outboardKeywords.Any(k => engine1Lower.Contains(k));
        var isOutboard2 = outboardKeywords.Any(k => engine2Lower.Contains(k));

        return (isDiesel1 && isDiesel2) || (isGas1 && isGas2) || (isOutboard1 && isOutboard2);
    }

    private bool AreAdjacentStates(string state1, string state2)
    {
        var adjacencyMap = new Dictionary<string, string[]>
        {
            ["FL"] = new[] { "GA", "AL" },
            ["GA"] = new[] { "FL", "AL", "TN", "NC", "SC" },
            ["SC"] = new[] { "NC", "GA" },
            ["NC"] = new[] { "SC", "GA", "TN", "VA" },
            ["VA"] = new[] { "NC", "TN", "KY", "WV", "MD", "DC" },
            ["MD"] = new[] { "VA", "WV", "PA", "DE", "DC" },
            ["DE"] = new[] { "MD", "PA", "NJ" },
            ["NJ"] = new[] { "DE", "PA", "NY" },
            ["NY"] = new[] { "NJ", "PA", "CT", "MA", "VT" },
            ["CT"] = new[] { "NY", "MA", "RI" },
            ["RI"] = new[] { "CT", "MA" },
            ["MA"] = new[] { "RI", "CT", "NY", "VT", "NH" },
            ["NH"] = new[] { "MA", "VT", "ME" },
            ["ME"] = new[] { "NH" },
            ["CA"] = new[] { "NV", "AZ", "OR" },
            ["OR"] = new[] { "CA", "NV", "ID", "WA" },
            ["WA"] = new[] { "OR", "ID" },
            ["TX"] = new[] { "NM", "OK", "AR", "LA" },
            ["LA"] = new[] { "TX", "AR", "MS" },
            ["MS"] = new[] { "LA", "AR", "TN", "AL" },
            ["AL"] = new[] { "MS", "TN", "GA", "FL" }
        };

        return adjacencyMap.ContainsKey(state1) && adjacencyMap[state1].Contains(state2);
    }

    private bool AreSameRegion(string state1, string state2)
    {
        var regions = new Dictionary<string, string[]>
        {
            ["Northeast"] = new[] { "ME", "NH", "VT", "MA", "RI", "CT", "NY", "NJ", "PA" },
            ["Southeast"] = new[] { "DE", "MD", "VA", "WV", "KY", "TN", "NC", "SC", "GA", "FL", "AL", "MS", "AR", "LA" },
            ["Midwest"] = new[] { "OH", "MI", "IN", "WI", "IL", "MN", "IA", "MO", "ND", "SD", "NE", "KS" },
            ["Southwest"] = new[] { "TX", "OK", "NM", "AZ" },
            ["West"] = new[] { "CO", "WY", "MT", "ID", "WA", "OR", "UT", "NV", "CA", "AK", "HI" }
        };

        foreach (var region in regions.Values)
        {
            if (region.Contains(state1) && region.Contains(state2))
                return true;
        }

        return false;
    }

}
