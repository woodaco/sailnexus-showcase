namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Records what triggered a semantic analysis run. Distinguishes scheduled,
/// scraper-driven, admin-driven, and (future) user-driven analyses so consumers
/// can filter or route by provenance without parsing free-form metadata.
/// </summary>
public enum AnalysisOrigin
{
    /// <summary>Triggered automatically when a scraper run completed.</summary>
    ScraperRunCompletion = 0,

    /// <summary>Triggered manually via /api/SemanticIntelligence/analyze-all-listings.</summary>
    AnalyzeAllManual = 1,

    /// <summary>Triggered by an admin via the Market Map advanced drawer.</summary>
    AdminRecluster = 2,

    /// <summary>Triggered by a recurring Hangfire job (e.g. weekly recluster).</summary>
    NightlyScheduled = 3,

    /// <summary>Triggered by a user request (future).</summary>
    UserRequest = 4,
}
