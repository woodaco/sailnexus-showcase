using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Single-page LLM-driven analysis + scaffolding for scraper templates.
/// Was part of the old <c>ILlmTemplateGenerationService</c> god-interface
/// (Generation partial). One of three narrow interfaces produced by the
/// T-0688 split.
/// </summary>
public interface ILlmTemplateAnalysisService
{
    /// <summary>
    /// Analyzes a website's HTML structure and generates an extraction schema.
    /// </summary>
    Task<LlmAnalysisResult> AnalyzeWebsiteStructureAsync(string url, string targetDomain);

    /// <summary>
    /// Generates a complete scraper template from URL analysis.
    /// </summary>
    Task<GeneratedScraperTemplate> GenerateScraperTemplateAsync(string url, string scraperName, string scraperType = "Auto");

    /// <summary>
    /// Tests and validates a generated extraction schema against live data.
    /// </summary>
    Task<TemplateValidationResult> ValidateGeneratedTemplateAsync(GeneratedScraperTemplate template, string testUrl);

    /// <summary>
    /// Refines and optimizes an extraction schema based on test results.
    /// </summary>
    Task<GeneratedScraperTemplate> RefineExtractionSchemaAsync(GeneratedScraperTemplate template, List<TemplateTestResult> testResults);

    /// <summary>
    /// Generates extraction schemas for specific data types (boats, cars, etc.).
    /// </summary>
    Task<ExtractionSchema> GenerateDataTypeSchemaAsync(string htmlSample, string dataType = "sailboat");
}
