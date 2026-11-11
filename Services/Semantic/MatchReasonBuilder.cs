using SailNexus.DTOs.Boats;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Produces short human-readable tags explaining why each hybrid search result matched
/// the query — "Under budget", "Catamaran", "Has solar", "Liveaboard-ready", etc.
///
/// Intentionally deterministic and rules-based (never calls the LLM per-boat) so the cost
/// of a search stays bounded regardless of result count. LLM-generated per-result reasoning
/// is a future phase gated on budget.
/// </summary>
public interface IMatchReasonBuilder
{
    void Annotate(
        IReadOnlyList<HybridSearchResultItem> results,
        BoatListingSearchRequest mergedFilters,
        ExtractedSearchFilters? llmFilters);
}

public class MatchReasonBuilder : IMatchReasonBuilder
{
    private const int MaxReasonsPerResult = 5;

    // A boat is "Under budget" when its price is at most 85% of the requested ceiling;
    // anything between 85% and 100% is "Matches budget".
    private const decimal UnderBudgetFraction = 0.85m;

    // Minimum semantic similarity (cosine, 0..1) to surface a vague-match tag when
    // no structured filter fired. Tuned to roughly match the search relevance cutoff.
    private const decimal StrongSemanticSimilarityThreshold = 0.75m;

    // Conversion factor from a 0..1 cosine similarity into a 0..100 percentage display.
    private const int SimilarityPercentMultiplier = 100;

    // Prefix used to tag results whose location matches a requested state / city / country.
    private const string LocationReasonPrefix = "In ";

    public void Annotate(
        IReadOnlyList<HybridSearchResultItem> results,
        BoatListingSearchRequest mergedFilters,
        ExtractedSearchFilters? llmFilters)
    {
        if (results == null || results.Count == 0) return;

        foreach (var result in results)
        {
            var reasons = new List<string>();

            // Budget reasons — most important signal for buyers
            if (mergedFilters.MaxPrice.HasValue && result.Price > 0)
            {
                if (result.Price <= mergedFilters.MaxPrice.Value * UnderBudgetFraction)
                {
                    reasons.Add("Under budget");
                }
                else if (result.Price <= mergedFilters.MaxPrice.Value)
                {
                    reasons.Add("Matches budget");
                }
            }

            // Length reasons
            if (mergedFilters.MinLength.HasValue && mergedFilters.MaxLength.HasValue
                && result.LengthOverall.HasValue
                && result.LengthOverall.Value >= mergedFilters.MinLength.Value
                && result.LengthOverall.Value <= mergedFilters.MaxLength.Value)
            {
                reasons.Add($"{(int)result.LengthOverall.Value} ft — in range");
            }
            else if (mergedFilters.MaxLength.HasValue && result.LengthOverall.HasValue
                     && result.LengthOverall.Value <= mergedFilters.MaxLength.Value)
            {
                reasons.Add($"Under {(int)mergedFilters.MaxLength.Value} ft");
            }

            // Make reasons
            if (!string.IsNullOrWhiteSpace(result.Make))
            {
                var makes = mergedFilters.Makes;
                if (makes != null && makes.Count > 0
                    && makes.Any(m => string.Equals(m, result.Make, StringComparison.OrdinalIgnoreCase)))
                {
                    reasons.Add(result.Make!);
                }
            }

            // Year reasons
            if (result.Year.HasValue && mergedFilters.MinYear.HasValue
                && result.Year.Value >= mergedFilters.MinYear.Value)
            {
                if (mergedFilters.MaxYear.HasValue && result.Year.Value <= mergedFilters.MaxYear.Value)
                {
                    reasons.Add($"{result.Year.Value}");
                }
            }

            // Condition reasons
            if (!string.IsNullOrWhiteSpace(result.Condition))
            {
                var conditions = mergedFilters.Conditions;
                if (conditions != null && conditions.Count > 0
                    && conditions.Any(c => string.Equals(c, result.Condition, StringComparison.OrdinalIgnoreCase)))
                {
                    reasons.Add($"Condition: {result.Condition}");
                }
            }

            // Location reasons — "Near X" when a location was requested and the card shows matching state/city
            if (!string.IsNullOrWhiteSpace(result.Location))
            {
                if (!string.IsNullOrWhiteSpace(mergedFilters.State)
                    && result.Location!.Contains(mergedFilters.State, StringComparison.OrdinalIgnoreCase))
                {
                    reasons.Add($"{LocationReasonPrefix}{mergedFilters.State}");
                }
                else if (!string.IsNullOrWhiteSpace(mergedFilters.City)
                         && result.Location!.Contains(mergedFilters.City, StringComparison.OrdinalIgnoreCase))
                {
                    reasons.Add($"{LocationReasonPrefix}{mergedFilters.City}");
                }
                else if (!string.IsNullOrWhiteSpace(mergedFilters.Country)
                         && result.Location!.Contains(mergedFilters.Country, StringComparison.OrdinalIgnoreCase))
                {
                    reasons.Add($"{LocationReasonPrefix}{mergedFilters.Country}");
                }
            }

            // LLM-specific feature flags — these don't appear in BoatListingSearchRequest so we read
            // from the raw LLM extraction. The absence of the feature on the result card is OK; we
            // still tag it because the semantic search ranked the boat highly against the feature text.
            if (llmFilters != null)
            {
                foreach (var feature in llmFilters.Features)
                {
                    if (string.IsNullOrWhiteSpace(feature.Feature)) continue;
                    if (reasons.Count >= MaxReasonsPerResult) break;
                    reasons.Add($"Feature: {feature.Feature}");
                }

                if (!string.IsNullOrWhiteSpace(llmFilters.IntendedUse)
                    && reasons.Count < MaxReasonsPerResult)
                {
                    reasons.Add(llmFilters.IntendedUse);
                }
            }

            // High semantic similarity as a reason when nothing else fired — the LLM thought the
            // description matched even if no structured filter was extracted.
            if (reasons.Count == 0
                && result.SemanticSimilarity.HasValue
                && result.SemanticSimilarity.Value >= StrongSemanticSimilarityThreshold)
            {
                reasons.Add($"Strong semantic match ({(int)(result.SemanticSimilarity.Value * SimilarityPercentMultiplier)}%)");
            }

            // Deduplicate while preserving order; cap to MaxReasonsPerResult.
            result.MatchReasons = reasons
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxReasonsPerResult)
                .ToList();
        }
    }
}
