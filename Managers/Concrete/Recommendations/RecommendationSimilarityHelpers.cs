// Boat-to-boat similarity helpers extracted from
// RecommendationManager.Similarity.cs as part of T-0688. Pure-math / pure-
// dictionary logic: dimension-weighted similarity, equipment categorization,
// semantic equivalence patterns, embedding-query builder, similarity-reason
// generator. No DI dependencies — every helper is callable from any of the
// narrow recommendation managers that need it.

using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Recommendations;

internal static class RecommendationSimilarityHelpers
{
    /// <summary>
    /// Weight applied to cluster-membership match on top of dimension-weighted
    /// similarity. Same-cluster gets the full weight, sibling-cluster (same
    /// ParentClusterKey) gets half. Slice 9 of the clustering refactor.
    /// </summary>
    public const decimal ClusterMembershipWeight = 0.15m;

    public static decimal CalculateTotalSimilarityScore(
        dynamic boat,
        BoatListing targetBoat,
        IReadOnlyDictionary<int, ClusterMembership>? clusterMembership = null)
    {
        var priceScore = CalculatePriceSimilarity(boat.Price, targetBoat.Price);
        var sizeScore = CalculateSizeSimilarity(boat.LengthOverall, targetBoat.LengthOverall);
        var ageScore = CalculateAgeSimilarity(boat.Year, targetBoat.Year);
        var makeScore = CalculateMakeSimilarity(boat.Make, boat.Model, targetBoat.Make, targetBoat.Model);
        var locationScore = CalculateLocationSimilarity(boat.Country ?? "", boat.State ?? "",
            targetBoat.Country ?? "", targetBoat.State ?? "");
        var featureScore = CalculateFeatureSimilarity(boat.Equipment, targetBoat.Equipment);

        // Rebalanced weights so cluster bonus sums to 1.0 with the existing
        // dimensions: price 0.22, size 0.17, age 0.13, make 0.17, location 0.08,
        // features 0.08, cluster 0.15.
        var baseScore = priceScore * 0.22m + sizeScore * 0.17m + ageScore * 0.13m +
                        makeScore * 0.17m + locationScore * 0.08m + featureScore * 0.08m;

        var clusterScore = CalculateClusterMembershipSimilarity(
            candidateBoatId: (int)boat.BoatListing.Id,
            targetBoatId: targetBoat.Id,
            membership: clusterMembership);

        return (baseScore + clusterScore * ClusterMembershipWeight) * 100;
    }

    /// <summary>
    /// 1.0 if the candidate and target boat share the same active-analysis
    /// cluster key, 0.5 if they share a parent cluster (siblings from the
    /// previous analysis), 0 otherwise. Falls through to 0 when membership
    /// data is unavailable rather than blocking the recommendation.
    /// </summary>
    public static decimal CalculateClusterMembershipSimilarity(
        int candidateBoatId,
        int targetBoatId,
        IReadOnlyDictionary<int, ClusterMembership>? membership)
    {
        if (membership is null) return 0m;
        if (!membership.TryGetValue(candidateBoatId, out var candidate)) return 0m;
        if (!membership.TryGetValue(targetBoatId, out var target)) return 0m;

        if (string.Equals(candidate.ClusterKey, target.ClusterKey, StringComparison.Ordinal))
        {
            return 1.0m;
        }

        var sameParent = !string.IsNullOrEmpty(candidate.ParentClusterKey)
            && string.Equals(candidate.ParentClusterKey, target.ParentClusterKey, StringComparison.Ordinal);
        return sameParent ? 0.5m : 0m;
    }

    public static decimal CalculatePriceSimilarity(decimal price1, decimal price2) =>
        Math.Max(0, 1 - Math.Abs(price1 - price2) / Math.Max(price1, price2));

    public static decimal CalculateSizeSimilarity(decimal? size1, decimal? size2) =>
        size1.HasValue && size2.HasValue
            ? Math.Max(0, 1 - Math.Abs(size1.Value - size2.Value) / Math.Max(size1.Value, size2.Value))
            : 0;

    public static decimal CalculateAgeSimilarity(int? year1, int? year2) =>
        year1.HasValue && year2.HasValue ? Math.Max(0, 1 - Math.Abs(year1.Value - year2.Value) / 20m) : 0;

    public static decimal CalculateMakeSimilarity(string make1, string model1, string make2, string model2) =>
        (make1 == make2 ? 0.7m : 0) + (model1 == model2 ? 0.3m : 0);

    public static decimal CalculateLocationSimilarity(string country1, string state1, string country2, string state2) =>
        (country1 == country2 ? 0.6m : 0) + (state1 == state2 ? 0.4m : 0);

    public static string BuildBoatEmbeddingQuery(BoatListing boat)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(boat.Make)) parts.Add($"Make: {boat.Make}");
        if (!string.IsNullOrEmpty(boat.Model)) parts.Add($"Model: {boat.Model}");
        if (boat.Year.HasValue && boat.Year > 0) parts.Add($"Year: {boat.Year}");
        if (!string.IsNullOrEmpty(boat.BoatType)) parts.Add($"Type: {boat.BoatType}");
        if (!string.IsNullOrEmpty(boat.Country) || !string.IsNullOrEmpty(boat.State))
            parts.Add($"Location: {boat.City} {boat.State} {boat.Country}");
        if (boat.LengthOverall.HasValue && boat.LengthOverall > 0) parts.Add($"Length: {boat.LengthOverall}ft");
        if (!string.IsNullOrEmpty(boat.HullMaterial)) parts.Add($"Hull: {boat.HullMaterial}");
        if (!string.IsNullOrEmpty(boat.RigType)) parts.Add($"Rig: {boat.RigType}");
        if (!string.IsNullOrEmpty(boat.Description))
            parts.Add($"Description: {boat.Description[..Math.Min(boat.Description.Length, 300)]}");
        return string.Join(" ", parts);
    }

    public static decimal CalculateFeatureSimilarity(List<string>? features1, List<string>? features2)
    {
        if (features1 is null || features2 is null || features1.Count == 0 || features2.Count == 0)
            return 0.2m;

        try
        {
            var equipment1 = features1.Select(f => f.Trim().ToLowerInvariant()).Where(f => f.Length > 0).ToList();
            var equipment2 = features2.Select(f => f.Trim().ToLowerInvariant()).Where(f => f.Length > 0).ToList();

            if (!equipment1.Any() || !equipment2.Any())
                return 0.3m;

            var categories1 = CategorizeEquipment(equipment1);
            var categories2 = CategorizeEquipment(equipment2);

            var similarityScore = 0m;
            var totalWeight = 0m;

            var categoryWeights = new Dictionary<string, decimal>
            {
                ["navigation"] = 0.25m,
                ["safety"] = 0.20m,
                ["sails"] = 0.15m,
                ["engine"] = 0.15m,
                ["electronics"] = 0.10m,
                ["comfort"] = 0.10m,
                ["deck"] = 0.05m
            };

            foreach (var category in categoryWeights.Keys)
            {
                var weight = categoryWeights[category];
                var cat1Items = categories1.GetValueOrDefault(category, new HashSet<string>());
                var cat2Items = categories2.GetValueOrDefault(category, new HashSet<string>());

                if (cat1Items.Any() || cat2Items.Any())
                {
                    var categoryScore = CalculateCategorySimilarity(cat1Items, cat2Items);
                    similarityScore += categoryScore * weight;
                    totalWeight += weight;
                }
            }

            return totalWeight > 0 ? similarityScore / totalWeight : 0.3m;
        }
        catch
        {
            return CalculateSimpleTextSimilarity(
                string.Join(" ", features1),
                string.Join(" ", features2));
        }
    }

    public static Dictionary<string, HashSet<string>> CategorizeEquipment(List<string> equipment)
    {
        var categories = new Dictionary<string, HashSet<string>>
        {
            ["navigation"] = new(),
            ["safety"] = new(),
            ["sails"] = new(),
            ["engine"] = new(),
            ["electronics"] = new(),
            ["comfort"] = new(),
            ["deck"] = new()
        };

        var navigationTerms = new[] { "gps", "chartplotter", "radar", "compass", "autopilot", "ais", "depth", "wind", "speed", "log" };
        var safetyTerms = new[] { "liferaft", "epirb", "flares", "life jacket", "harness", "safety", "emergency", "fire extinguisher" };
        var sailTerms = new[] { "main", "jib", "genoa", "spinnaker", "furling", "sail", "headsail", "mizzen" };
        var engineTerms = new[] { "engine", "diesel", "prop", "transmission", "fuel", "alternator", "starter", "cooling" };
        var electronicsTerms = new[] { "vhf", "radio", "stereo", "inverter", "battery", "solar", "wind generator", "tv" };
        var comfortTerms = new[] { "air conditioning", "heating", "fridge", "freezer", "water maker", "shower", "toilet", "cabin" };
        var deckTerms = new[] { "winch", "anchor", "windlass", "davits", "boom", "rigging", "block", "cleat" };

        foreach (var item in equipment)
        {
            var categorized = false;

            if (navigationTerms.Any(term => item.Contains(term))) { categories["navigation"].Add(item); categorized = true; }
            if (safetyTerms.Any(term => item.Contains(term))) { categories["safety"].Add(item); categorized = true; }
            if (sailTerms.Any(term => item.Contains(term))) { categories["sails"].Add(item); categorized = true; }
            if (engineTerms.Any(term => item.Contains(term))) { categories["engine"].Add(item); categorized = true; }
            if (electronicsTerms.Any(term => item.Contains(term))) { categories["electronics"].Add(item); categorized = true; }
            if (comfortTerms.Any(term => item.Contains(term))) { categories["comfort"].Add(item); categorized = true; }
            if (deckTerms.Any(term => item.Contains(term))) { categories["deck"].Add(item); categorized = true; }

            if (!categorized)
            {
                if (item.Contains("electric") || item.Contains("12v") || item.Contains("24v"))
                    categories["electronics"].Add(item);
                else
                    categories["deck"].Add(item);
            }
        }

        return categories;
    }

    public static decimal CalculateCategorySimilarity(HashSet<string> category1, HashSet<string> category2)
    {
        if (!category1.Any() && !category2.Any())
            return 1.0m;

        if (!category1.Any() || !category2.Any())
            return 0.1m;

        var exactMatches = category1.Intersect(category2).Count();
        var semanticMatches = 0;

        foreach (var item1 in category1)
        {
            foreach (var item2 in category2)
            {
                if (item1 != item2 && AreSemanticallySimilar(item1, item2))
                {
                    semanticMatches++;
                    break;
                }
            }
        }

        var totalMatches = exactMatches + semanticMatches * 0.7m;
        var totalItems = category1.Count + category2.Count - exactMatches;

        return totalItems > 0 ? totalMatches / totalItems : 0m;
    }

    public static bool AreSemanticallySimilar(string item1, string item2)
    {
        var similarityPatterns = new Dictionary<string[], string[]>
        {
            [new[] { "gps", "chartplotter", "plotter" }] = new[] { "navigation" },
            [new[] { "vhf", "radio", "ssb" }] = new[] { "communication" },
            [new[] { "autopilot", "auto pilot", "wheel pilot" }] = new[] { "steering" },
            [new[] { "liferaft", "life raft", "survival" }] = new[] { "safety" },
            [new[] { "windlass", "anchor winch", "electric windlass" }] = new[] { "anchor" },
            [new[] { "furling", "roller furling", "in-mast" }] = new[] { "sail_handling" },
            [new[] { "inverter", "converter", "shore power" }] = new[] { "power" }
        };

        foreach (var pattern in similarityPatterns)
        {
            var group = pattern.Key;
            if (group.Any(term => item1.Contains(term)) && group.Any(term => item2.Contains(term)))
                return true;
        }

        var brands = new[] { "raymarine", "garmin", "simrad", "furuno", "yanmar", "volvo", "perkins" };
        foreach (var brand in brands)
        {
            if (item1.Contains(brand) && item2.Contains(brand))
                return true;
        }

        var numbers1 = ExtractNumbers(item1);
        var numbers2 = ExtractNumbers(item2);
        if (numbers1.Any() && numbers2.Any() && numbers1.Intersect(numbers2).Any())
        {
            var baseTerms1 = GetBaseTerms(item1);
            var baseTerms2 = GetBaseTerms(item2);
            if (baseTerms1.Intersect(baseTerms2).Any())
                return true;
        }

        return false;
    }

    public static List<string> ExtractNumbers(string text)
    {
        return System.Text.RegularExpressions.Regex.Matches(text, @"\d+")
            .Cast<System.Text.RegularExpressions.Match>()
            .Select(m => m.Value)
            .ToList();
    }

    public static List<string> GetBaseTerms(string text)
    {
        var commonTerms = new[] { "hp", "kw", "amp", "volt", "foot", "ft", "inch", "in", "meter", "m" };
        return text.Split(' ', '-', '_')
            .Where(term => term.Length > 2 && !commonTerms.Contains(term.ToLower()))
            .Select(term => term.ToLowerInvariant())
            .ToList();
    }

    public static decimal CalculateSimpleTextSimilarity(string text1, string text2)
    {
        var words1 = text1.ToLowerInvariant().Split(new[] { ' ', ',', ';', '|', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var words2 = text2.ToLowerInvariant().Split(new[] { ' ', ',', ';', '|', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        if (!words1.Any() || !words2.Any()) return 0.2m;

        var intersection = words1.Intersect(words2).Count();
        var union = words1.Union(words2).Count();

        return union > 0 ? (decimal)intersection / union : 0m;
    }

    public static List<string> GenerateSimilarityReasons(
        dynamic x,
        BoatListing targetBoat,
        IReadOnlyDictionary<int, ClusterMembership>? membership = null)
    {
        var reasons = new List<string>();
        var boat = x.BoatListing as BoatListing;
        if (boat is not null && membership is not null
            && membership.TryGetValue(boat.Id, out var cand)
            && membership.TryGetValue(targetBoat.Id, out var tgt))
        {
            if (string.Equals(cand.ClusterKey, tgt.ClusterKey, StringComparison.Ordinal))
            {
                reasons.Add($"Same market segment ({cand.ClusterKey})");
            }
            else if (!string.IsNullOrEmpty(cand.ParentClusterKey)
                && string.Equals(cand.ParentClusterKey, tgt.ParentClusterKey, StringComparison.Ordinal))
            {
                reasons.Add($"Sibling segment of {cand.ParentClusterKey}");
            }
        }

        if (boat?.Make == targetBoat.Make)
            reasons.Add($"Same manufacturer: {boat!.Make}");

        if (boat?.Model == targetBoat.Model)
            reasons.Add($"Identical model: {boat!.Model}");

        if (boat?.Year.HasValue == true && targetBoat.Year.HasValue &&
            Math.Abs(boat.Year.Value - targetBoat.Year.Value) <= 3)
            reasons.Add($"Similar vintage ({boat.Year} vs {targetBoat.Year})");

        if (boat?.LengthOverall.HasValue == true && targetBoat.LengthOverall.HasValue)
        {
            var lengthDiff = Math.Abs(boat.LengthOverall.Value - targetBoat.LengthOverall.Value);
            if (lengthDiff <= 3)
                reasons.Add($"Similar size ({boat.LengthOverall}' vs {targetBoat.LengthOverall}')");
        }

        var priceDiff = Math.Abs(boat?.Price ?? 0 - targetBoat.Price);
        if (priceDiff <= targetBoat.Price * 0.2m)
            reasons.Add("Comparable price range");

        return reasons.Any() ? reasons : new List<string> { "Similar specifications and features" };
    }

    public static string GenerateSimilarityRecommendation(BoatListing boat, BoatListing targetBoat, decimal priceScore)
    {
        if (priceScore > 90)
            return "Excellent alternative - very similar specs and better value";
        if (priceScore > 75)
            return "Good alternative - similar features with competitive pricing";
        if (priceScore > 60)
            return "Consider as backup option - decent alternative";
        if (boat.Price < targetBoat.Price)
            return "Lower-priced alternative worth comparing";

        return "Alternative option - compare features carefully";
    }
}
