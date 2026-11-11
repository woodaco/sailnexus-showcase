using SailNexus.Engines.Abstract;
using SailNexus.Models.Listings;
using SailNexus.Utilities;

namespace SailNexus.Engines.Concrete;

public class BoatMatchingEngine : IBoatMatchingEngine
{
    private readonly ILogger<BoatMatchingEngine> _logger;

    // Confidence thresholds for different matching decisions
    private const decimal ExactMatchThreshold = 0.95m;
    private const decimal HighConfidenceThreshold = 0.80m;
    private const decimal MediumConfidenceThreshold = 0.60m;
    private const decimal MinimumMatchThreshold = 0.30m;

    public BoatMatchingEngine(ILogger<BoatMatchingEngine> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public BoatMatchingResult FindBestMatch(BoatMatchingInput input, BoatMatchingCandidateData candidateData)
    {
        _logger.LogDebug("Starting boat matching for {Make} {Model} ({Length}ft)",
            input.Make, input.Model, input.LengthOverall);

        // Step 1: Normalize input data
        var normalizedInput = NormalizeBoatData(input);

        _logger.LogDebug("Normalized: {Make} {Model} -> {NormMake} {NormModel}",
            input.Make, input.Model, normalizedInput.Make, normalizedInput.Model);

        // Step 2: Apply matching strategies in order of precision
        var allCandidates = new List<BoatMatchCandidate>();

        // Stage 1: Exact matches (highest confidence)
        var exactMatches = FindExactMatches(normalizedInput, candidateData.ExactMatchBoats);
        allCandidates.AddRange(exactMatches);

        // Stage 2: Fuzzy matches (good for typos)
        if (!exactMatches.Any() || exactMatches.Max(c => c.ConfidenceScore) < ExactMatchThreshold)
        {
            var fuzzyMatches = FindFuzzyMatches(normalizedInput, candidateData.FuzzyMatchBoats);
            allCandidates.AddRange(fuzzyMatches);
        }

        // Stage 3: Designer matches (important for custom builds)
        if (!allCandidates.Any(c => c.ConfidenceScore >= HighConfidenceThreshold) &&
            !string.IsNullOrWhiteSpace(normalizedInput.Designer))
        {
            var designerMatches = FindDesignerMatches(normalizedInput, candidateData.DesignerMatchBoats);
            allCandidates.AddRange(designerMatches);
        }

        // Stage 4: Specification matches (fallback for poor text data)
        if (!allCandidates.Any(c => c.ConfidenceScore >= MediumConfidenceThreshold) &&
            normalizedInput.LengthOverall.HasValue)
        {
            var specMatches = FindSpecificationMatches(normalizedInput, candidateData.SpecificationMatchBoats);
            allCandidates.AddRange(specMatches);
        }

        // Step 3: Remove duplicates and sort by confidence
        var uniqueCandidates = allCandidates
            .GroupBy(c => c.Boat.Id)
            .Select(g => g.MaxBy(c => c.ConfidenceScore)!)
            .OrderByDescending(c => c.ConfidenceScore)
            .ToList();

        // Step 4: Determine the best result
        var bestMatch = uniqueCandidates.FirstOrDefault();

        if (bestMatch != null && bestMatch.ConfidenceScore >= MinimumMatchThreshold)
        {
            // Debug level: the caller decides whether the confidence is good enough to act on.
            // Promoted to Info by the manager layer when a match is actually accepted.
            _logger.LogDebug("Found match: {Make} {Model} (confidence: {Confidence:F2}, method: {Method})",
                bestMatch.Boat.Make, bestMatch.Boat.Model, bestMatch.ConfidenceScore, bestMatch.MatchMethod);

            return new BoatMatchingResult
            {
                MatchedBoat = bestMatch.Boat,
                ConfidenceScore = bestMatch.ConfidenceScore,
                MatchMethod = bestMatch.MatchMethod,
                MatchReason = bestMatch.MatchReason,
                AlternativeCandidates = uniqueCandidates.Skip(1).Take(5).ToList(),
                RequiresManualReview = bestMatch.ConfidenceScore < HighConfidenceThreshold,
                Notes = GenerateMatchNotes(normalizedInput, bestMatch),
                IsCustomBoat = IsLikelyCustomBoat(normalizedInput)
            };
        }

        // Step 5: No match found - boat creation is handled by the CALLER (manager layer)
        var isCustom = IsLikelyCustomBoat(normalizedInput);

        // Debug level: non-matches are a normal outcome of batch fuzzy matching.
        // Systemic match quality is surfaced via summary logs at the caller, not per-call here.
        _logger.LogDebug("No suitable match found for {Make} {Model}", input.Make, input.Model);

        return new BoatMatchingResult
        {
            MatchedBoat = null,
            ConfidenceScore = 0.0m,
            MatchMethod = BoatMatchingMethod.NoMatch,
            MatchReason = isCustom ? "Appears to be custom boat" : "No matching boat model found",
            AlternativeCandidates = uniqueCandidates.Take(3).ToList(),
            RequiresManualReview = true,
            Notes = isCustom ? "Boat appears to be custom-built - consider manual classification" : null,
            IsCustomBoat = isCustom
        };
    }

    /// <summary>
    /// Normalize and clean scraped boat data for consistent matching
    /// </summary>
    public BoatMatchingInput NormalizeBoatData(BoatMatchingInput input)
    {
        var normalized = new BoatMatchingInput
        {
            Make = BoatDataNormalizer.NormalizeMake(input.Make),
            Model = BoatDataNormalizer.NormalizeModel(input.Model),
            Year = input.Year,
            LengthOverall = input.LengthOverall ?? BoatDataNormalizer.NormalizeLength(input.Description),
            Beam = input.Beam,
            Draft = input.Draft,
            Displacement = input.Displacement,
            Designer = input.Designer ?? BoatDataNormalizer.ExtractDesignerName(input.Description),
            Builder = input.Builder,
            HullMaterial = BoatDataNormalizer.NormalizeHullMaterial(input.HullMaterial),
            RigType = BoatDataNormalizer.NormalizeRigType(input.RigType),
            KeelType = input.KeelType,
            Description = input.Description,
            SourceUrl = input.SourceUrl,
            Source = input.Source,
            OriginalMake = input.Make,
            OriginalModel = input.Model
        };

        return normalized;
    }

    /// <summary>
    /// Find exact matches based on Make/Model/LOA with known aliases.
    /// Pure logic: operates on pre-fetched boats.
    /// </summary>
    public List<BoatMatchCandidate> FindExactMatches(BoatMatchingInput input, IReadOnlyList<Boat> boats)
    {
        var candidates = new List<BoatMatchCandidate>();

        if (string.IsNullOrWhiteSpace(input.Make) || string.IsNullOrWhiteSpace(input.Model))
            return candidates;

        foreach (var boat in boats)
        {
            var confidence = CalculateConfidenceScore(input, boat, BoatMatchingMethod.ExactMatch);

            if (confidence >= MinimumMatchThreshold)
            {
                candidates.Add(new BoatMatchCandidate
                {
                    Boat = boat,
                    ConfidenceScore = confidence,
                    MatchMethod = BoatMatchingMethod.ExactMatch,
                    MatchReason = $"Exact match on Make/Model: {boat.Make} {boat.Model}",
                    ScoreBreakdown = new Dictionary<string, decimal>
                    {
                        ["MakeMatch"] = 1.0m,
                        ["ModelMatch"] = 1.0m,
                        ["LengthMatch"] = input.LengthOverall.HasValue && boat.LengthOverall.HasValue ?
                            FuzzyMatchingEngine.CalculateSpecificationSimilarity(input.LengthOverall, boat.LengthOverall) : 0.5m
                    }
                });
            }
        }

        return candidates.OrderByDescending(c => c.ConfidenceScore).ToList();
    }

    /// <summary>
    /// Find fuzzy matches handling typos, abbreviations, and variations.
    /// Pure logic: operates on pre-fetched boats.
    /// </summary>
    public List<BoatMatchCandidate> FindFuzzyMatches(BoatMatchingInput input, IReadOnlyList<Boat> boats)
    {
        var candidates = new List<BoatMatchCandidate>();

        if (string.IsNullOrWhiteSpace(input.Make) || string.IsNullOrWhiteSpace(input.Model))
            return candidates;

        foreach (var boat in boats)
        {
            var makeScore = FuzzyMatchingEngine.CalculateNameSimilarity(input.Make, boat.Make);
            var modelScore = FuzzyMatchingEngine.CalculateNameSimilarity(input.Model, boat.Model);
            var lengthScore = FuzzyMatchingEngine.CalculateSpecificationSimilarity(input.LengthOverall, boat.LengthOverall);

            // Require reasonable similarity in at least make or model
            if (makeScore >= 0.6m || modelScore >= 0.6m)
            {
                var overallScore = FuzzyMatchingEngine.CalculateOverallMatchScore(
                    input.Make, input.Model, input.LengthOverall,
                    boat.Make, boat.Model, boat.LengthOverall);

                if (overallScore >= MinimumMatchThreshold)
                {
                    candidates.Add(new BoatMatchCandidate
                    {
                        Boat = boat,
                        ConfidenceScore = overallScore,
                        MatchMethod = BoatMatchingMethod.FuzzyMatch,
                        MatchReason = $"Fuzzy match: {makeScore:F2} make, {modelScore:F2} model, {lengthScore:F2} length similarity",
                        ScoreBreakdown = new Dictionary<string, decimal>
                        {
                            ["MakeMatch"] = makeScore,
                            ["ModelMatch"] = modelScore,
                            ["LengthMatch"] = lengthScore
                        }
                    });
                }
            }
        }

        return candidates.OrderByDescending(c => c.ConfidenceScore).ToList();
    }

    /// <summary>
    /// Find matches based on naval architect/designer.
    /// Pure logic: operates on pre-fetched boats.
    /// </summary>
    public List<BoatMatchCandidate> FindDesignerMatches(BoatMatchingInput input, IReadOnlyList<Boat> boats)
    {
        var candidates = new List<BoatMatchCandidate>();

        if (string.IsNullOrWhiteSpace(input.Designer))
            return candidates;

        foreach (var boat in boats)
        {
            var designerScore = FuzzyMatchingEngine.CalculateNameSimilarity(input.Designer, boat.Designer ?? "");
            var lengthScore = FuzzyMatchingEngine.CalculateSpecificationSimilarity(input.LengthOverall, boat.LengthOverall);

            if (designerScore >= 0.8m && lengthScore >= 0.9m) // High standards for designer matches
            {
                var confidence = (designerScore * 0.6m) + (lengthScore * 0.4m);

                candidates.Add(new BoatMatchCandidate
                {
                    Boat = boat,
                    ConfidenceScore = confidence,
                    MatchMethod = BoatMatchingMethod.DesignerMatch,
                    MatchReason = $"Designer match: {boat.Designer} with similar specifications",
                    ScoreBreakdown = new Dictionary<string, decimal>
                    {
                        ["DesignerMatch"] = designerScore,
                        ["LengthMatch"] = lengthScore
                    }
                });
            }
        }

        return candidates.OrderByDescending(c => c.ConfidenceScore).ToList();
    }

    /// <summary>
    /// Find matches based on key specifications.
    /// Pure logic: operates on pre-fetched boats.
    /// </summary>
    public List<BoatMatchCandidate> FindSpecificationMatches(BoatMatchingInput input, IReadOnlyList<Boat> boats)
    {
        var candidates = new List<BoatMatchCandidate>();

        if (!input.LengthOverall.HasValue)
            return candidates;

        foreach (var boat in boats)
        {
            var lengthScore = FuzzyMatchingEngine.CalculateSpecificationSimilarity(input.LengthOverall, boat.LengthOverall);
            var beamScore = FuzzyMatchingEngine.CalculateSpecificationSimilarity(input.Beam, boat.Beam);
            var yearScore = FuzzyMatchingEngine.CalculateYearCompatibility(input.Year, boat.YearIntroduced, boat.YearDiscontinued);

            var additionalFactors = new Dictionary<string, decimal>
            {
                ["BeamMatch"] = beamScore,
                ["YearCompatibility"] = yearScore
            };

            if (input.Displacement.HasValue && boat.Displacement.HasValue)
            {
                var displacementScore = FuzzyMatchingEngine.CalculateSpecificationSimilarity(input.Displacement, boat.Displacement, 0.15m);
                additionalFactors["DisplacementMatch"] = displacementScore;
            }

            var overallScore = FuzzyMatchingEngine.CalculateOverallMatchScore(
                input.Make, input.Model, input.LengthOverall,
                boat.Make, boat.Model, boat.LengthOverall,
                additionalFactors);

            if (overallScore >= MinimumMatchThreshold)
            {
                candidates.Add(new BoatMatchCandidate
                {
                    Boat = boat,
                    ConfidenceScore = overallScore,
                    MatchMethod = BoatMatchingMethod.SpecificationMatch,
                    MatchReason = $"Specification match: {lengthScore:F2} length, {beamScore:F2} beam similarity",
                    ScoreBreakdown = additionalFactors.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
                });
            }
        }

        return candidates.OrderByDescending(c => c.ConfidenceScore).ToList();
    }

    /// <summary>
    /// Calculate confidence score for a potential match
    /// </summary>
    public decimal CalculateConfidenceScore(BoatMatchingInput input, Boat candidate, BoatMatchingMethod matchMethod)
    {
        var factors = new Dictionary<string, decimal>();

        // Core matching factors
        factors["MakeMatch"] = FuzzyMatchingEngine.CalculateNameSimilarity(input.Make, candidate.Make);
        factors["ModelMatch"] = FuzzyMatchingEngine.CalculateNameSimilarity(input.Model, candidate.Model);

        if (input.LengthOverall.HasValue && candidate.LengthOverall.HasValue)
            factors["LengthMatch"] = FuzzyMatchingEngine.CalculateSpecificationSimilarity(input.LengthOverall, candidate.LengthOverall);

        // Additional factors based on available data
        if (input.Beam.HasValue && candidate.Beam.HasValue)
            factors["BeamMatch"] = FuzzyMatchingEngine.CalculateSpecificationSimilarity(input.Beam, candidate.Beam);

        if (!string.IsNullOrWhiteSpace(input.Designer) && !string.IsNullOrWhiteSpace(candidate.Designer))
            factors["DesignerMatch"] = FuzzyMatchingEngine.CalculateNameSimilarity(input.Designer, candidate.Designer);

        if (input.Year.HasValue)
            factors["YearCompatibility"] = FuzzyMatchingEngine.CalculateYearCompatibility(input.Year, candidate.YearIntroduced, candidate.YearDiscontinued);

        // Weight factors based on match method
        var weights = GetMatchMethodWeights(matchMethod);
        var weightedScore = 0.0m;
        var totalWeight = 0.0m;

        foreach (var factor in factors)
        {
            if (weights.TryGetValue(factor.Key, out var weight))
            {
                weightedScore += weight * factor.Value;
                totalWeight += weight;
            }
        }

        return totalWeight > 0 ? weightedScore / totalWeight : 0.0m;
    }

    /// <summary>
    /// Build a new Boat entity from input data. Pure construction logic - no DB write.
    /// The caller (manager layer) is responsible for checking duplicates and persisting.
    /// </summary>
    public Boat BuildNewBoat(BoatMatchingInput input, decimal qualityScore = 0.6m)
    {
        return new Boat
        {
            Make = input.Make,
            Model = input.Model,
            LengthOverall = input.LengthOverall,
            Beam = input.Beam,
            Draft = input.Draft,
            Displacement = input.Displacement,
            Designer = input.Designer,
            Builder = input.Builder ?? input.Make,
            HullType = null,
            HullMaterial = input.HullMaterial,
            RigType = input.RigType,
            KeelType = input.KeelType,
            YearIntroduced = input.Year,
            DataQualityScore = qualityScore,
            Notes = $"Auto-created from scraped data: {input.Source} - {input.SourceUrl}",
            CreatedDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Detect if a boat is likely custom-built vs production
    /// </summary>
    public bool IsLikelyCustomBoat(BoatMatchingInput input)
    {
        // Check for obvious custom indicators
        if (BoatDataNormalizer.SuggestsCustomBuild(input.Make, input.Model, input.Description))
            return true;

        // Additional heuristics
        var allText = $"{input.Make} {input.Model} {input.Description}".ToLowerInvariant();

        var customIndicators = new[]
        {
            "one of a kind", "prototype", "semi-custom", "owner's design",
            "modified design", "custom interior", "special build"
        };

        var productionIndicators = new[]
        {
            "production", "factory", "standard", "model year", "hull number"
        };

        var customScore = customIndicators.Count(indicator => allText.Contains(indicator, StringComparison.OrdinalIgnoreCase));
        var productionScore = productionIndicators.Count(indicator => allText.Contains(indicator, StringComparison.OrdinalIgnoreCase));

        return customScore > productionScore;
    }

    /// <summary>
    /// Get factor weights for different match methods
    /// </summary>
    private static Dictionary<string, decimal> GetMatchMethodWeights(BoatMatchingMethod method)
    {
        return method switch
        {
            BoatMatchingMethod.ExactMatch => new Dictionary<string, decimal>
            {
                ["MakeMatch"] = 0.4m,
                ["ModelMatch"] = 0.4m,
                ["LengthMatch"] = 0.2m
            },
            BoatMatchingMethod.FuzzyMatch => new Dictionary<string, decimal>
            {
                ["MakeMatch"] = 0.35m,
                ["ModelMatch"] = 0.35m,
                ["LengthMatch"] = 0.20m,
                ["BeamMatch"] = 0.05m,
                ["YearCompatibility"] = 0.05m
            },
            BoatMatchingMethod.DesignerMatch => new Dictionary<string, decimal>
            {
                ["DesignerMatch"] = 0.6m,
                ["LengthMatch"] = 0.25m,
                ["BeamMatch"] = 0.15m
            },
            BoatMatchingMethod.SpecificationMatch => new Dictionary<string, decimal>
            {
                ["LengthMatch"] = 0.4m,
                ["BeamMatch"] = 0.3m,
                ["YearCompatibility"] = 0.2m,
                ["MakeMatch"] = 0.05m,
                ["ModelMatch"] = 0.05m
            },
            _ => new Dictionary<string, decimal>
            {
                ["MakeMatch"] = 0.3m,
                ["ModelMatch"] = 0.3m,
                ["LengthMatch"] = 0.25m,
                ["BeamMatch"] = 0.15m
            }
        };
    }

    /// <summary>
    /// Generate helpful notes about the matching process
    /// </summary>
    private static string? GenerateMatchNotes(BoatMatchingInput input, BoatMatchCandidate match)
    {
        var notes = new List<string>();

        if (match.ConfidenceScore < HighConfidenceThreshold)
            notes.Add("Low confidence match - manual review recommended");

        if (!string.IsNullOrWhiteSpace(input.OriginalMake) && input.OriginalMake != input.Make)
            notes.Add($"Make normalized from '{input.OriginalMake}' to '{input.Make}'");

        if (!string.IsNullOrWhiteSpace(input.OriginalModel) && input.OriginalModel != input.Model)
            notes.Add($"Model normalized from '{input.OriginalModel}' to '{input.Model}'");

        if (match.MatchMethod == BoatMatchingMethod.DesignerMatch)
            notes.Add("Matched primarily on designer rather than make/model");

        return notes.Any() ? string.Join("; ", notes) : null;
    }
}
