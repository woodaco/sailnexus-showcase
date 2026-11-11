using System.Text.Json;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.LlmTemplates;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Integration;
using SailNexus.Services.Scrapers;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Adaptive (failure-driven) template refinement implementation. Was the
/// Adaptive partial of the old LlmTemplateGenerationService god-class
/// (T-0688). Pulls a persisted template, prompts the LLM for refinements
/// based on the supplied failure reports, and writes back a new
/// <see cref="LlmTemplateRefinement"/> revision.
/// </summary>
public class LlmTemplateAdaptiveService : ILlmTemplateAdaptiveService
{
    private readonly ILlmGenerationClient _llmClient;
    private readonly ILlmTemplateRepository _llmTemplateRepository;
    private readonly ILogger<LlmTemplateAdaptiveService> _logger;

    public LlmTemplateAdaptiveService(
        ILlmGenerationClient llmClient,
        ILlmTemplateRepository llmTemplateRepository,
        ILogger<LlmTemplateAdaptiveService> logger)
    {
        _llmClient = llmClient;
        _llmTemplateRepository = llmTemplateRepository;
        _logger = logger;
    }

    public async Task<GeneratedScraperTemplate?> AdaptiveTemplateUpdateAsync(int templateId, List<ScrapingFailureReport> failures)
    {
        try
        {
            _logger.LogInformation("Starting adaptive template update for template {TemplateId} with {FailureCount} failures",
                templateId, failures?.Count ?? 0);

            if (failures == null || !failures.Any())
            {
                _logger.LogWarning("No failures provided for adaptive template update");
                return null;
            }

            var existingTemplate = await _llmTemplateRepository.GetByIdAsync(templateId);
            if (existingTemplate == null)
            {
                _logger.LogError("Template {TemplateId} not found for adaptive update", templateId);
                return null;
            }

            // Analyze failure patterns
            var failureAnalysis = LlmTemplateAdaptiveHelper.AnalyzeFailurePatterns(failures);
            var commonIssues = LlmTemplateAdaptiveHelper.IdentifyCommonIssues(failures);

            // Generate refinement suggestions based on failures
            var refinementPrompt = LlmTemplatePromptBuilder.CreateRefinementPromptFromFailures(existingTemplate, failures, failureAnalysis);

            // Get LLM suggestions for improvements with retry logic
            var llmResult = await LlmTemplateRetry.ExecuteWithRetryAsync(
                _logger,
                () => _llmClient.GenerateTextAsync(refinementPrompt, maxTokens: 1500, temperature: 0.2f),
                "LLM refinement suggestion generation",
                maxRetries: 3);

            var refinedTemplate = await LlmTemplateAdaptiveHelper.ApplyAdaptiveImprovements(_logger, existingTemplate, llmResult.Text, commonIssues);

            if (refinedTemplate == null)
            {
                return null;
            }

            // Record the refinement in database
            var refinementIteration = await _llmTemplateRepository.GetNextRefinementIterationAsync(templateId);
            var refinement = new LlmTemplateRefinement
            {
                LlmTemplateId = templateId,
                RefinementIteration = refinementIteration,
                PreviousTemplateJson = existingTemplate.GeneratedTemplateJson,
                RefinedTemplateJson = JsonSerializer.Serialize(refinedTemplate),
                RefinementReason = $"Adaptive update based on {failures.Count} scraping failures",
                FailurePatterns = JsonSerializer.Serialize(failureAnalysis),
                ImprovementsSummary = $"Addressed common issues: {string.Join(", ", commonIssues)}",
                PreviousConfidenceScore = existingTemplate.ConfidenceScore,
                NewConfidenceScore = LlmTemplateAdaptiveHelper.CalculateNewConfidenceScore(existingTemplate.ConfidenceScore, failures.Count),
                RefinementMethod = "adaptive_learning",
                RefinedBy = "LLM System"
            };

            await _llmTemplateRepository.AddRefinementAsync(refinement);

            existingTemplate.GeneratedTemplateJson = refinement.RefinedTemplateJson;
            existingTemplate.ConfidenceScore = refinement.NewConfidenceScore;
            existingTemplate.Status = LlmTemplateStatus.RequiresRefinement;
            existingTemplate.UpdatedBy = "Adaptive Learning System";

            await _llmTemplateRepository.UpdateAsync(existingTemplate);

            _logger.LogInformation("Successfully completed adaptive template update for {TemplateId}, new confidence: {Confidence}",
                templateId, refinement.NewConfidenceScore);

            return refinedTemplate;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during adaptive template update for template {TemplateId}", templateId);
            return null;
        }
    }
}
