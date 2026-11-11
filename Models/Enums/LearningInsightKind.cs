namespace SailNexus.Models.Enums;

/// <summary>
/// Distinguishes <see cref="SailNexus.Models.SemanticIntelligence.AdaptiveLearningInsightDismissal"/>
/// rows that target a recommendation card from those that target an insight
/// card. Used for filter scoping in
/// <c>IAdaptiveLearningInsightDismissalRepository.GetDismissedIdsAsync</c>
/// so a recommendation dismissal doesn't accidentally hide an insight with
/// the same stable id (shouldn't happen given the `rec:` / `insight:` id
/// prefixes, but the typed scope is the belt-and-suspenders guarantee).
/// </summary>
public enum LearningInsightKind
{
    Recommendation = 0,
    Insight = 1,
}
