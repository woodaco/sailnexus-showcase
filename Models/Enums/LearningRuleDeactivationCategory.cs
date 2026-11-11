namespace SailNexus.Models.Enums;

/// <summary>
/// Why an <see cref="SailNexus.Models.SemanticIntelligence.AdaptiveLearningRule"/>
/// was deactivated. Required whenever <c>DeactivatedAt</c> is set; persisted
/// alongside the free-text <c>DeactivationReason</c>.
/// </summary>
public enum LearningRuleDeactivationCategory
{
    /// <summary>Admin deactivated via UI.</summary>
    Manual = 0,

    /// <summary>Optimizer deactivated because success rate fell below threshold.</summary>
    PoorPerformance = 1,

    /// <summary>Replaced by a newer rule covering the same condition.</summary>
    Superseded = 2,

    /// <summary>Rule's target field or domain no longer relevant.</summary>
    Obsolete = 3,

    /// <summary>Owning scraper was deleted; rule archived by optimizer sweep.</summary>
    OrphanedScraper = 4,
}
