using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Batch generation of scraper templates over a URL list. Was part of the
/// old <c>ILlmTemplateGenerationService</c> god-interface (Batch partial).
/// One of three narrow interfaces produced by the T-0688 split.
/// </summary>
public interface ILlmTemplateBatchService
{
    /// <summary>
    /// Batch-generates templates for multiple URLs (fire-and-forget; no DB persistence).
    /// </summary>
    Task<List<GeneratedScraperTemplate>> BatchGenerateTemplatesAsync(List<string> urls, string baseScraperName);

    /// <summary>
    /// Enhanced batch generation with database persistence, deduplication,
    /// and per-URL progress reporting.
    /// </summary>
    Task<BatchGenerationResult> BatchGenerateTemplatesWithTrackingAsync(
        List<string> urls,
        string baseScraperName,
        bool persistToDatabase = true,
        int maxConcurrency = 3,
        IProgress<BatchGenerationProgress>? progress = null);
}
