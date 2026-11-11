using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Adaptive (failure-driven) template refinement. Was part of the old
/// <c>ILlmTemplateGenerationService</c> god-interface (Adaptive partial).
/// One of three narrow interfaces produced by the T-0688 split.
/// </summary>
public interface ILlmTemplateAdaptiveService
{
    /// <summary>
    /// Refines an existing persisted template using a batch of failure reports.
    /// </summary>
    Task<GeneratedScraperTemplate?> AdaptiveTemplateUpdateAsync(int templateId, List<ScrapingFailureReport> failures);
}
