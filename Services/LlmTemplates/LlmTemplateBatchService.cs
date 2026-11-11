using System.Text.Json;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.LlmTemplates;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Batch generation of scraper templates over a URL list. Was the Batch
/// partial of the old LlmTemplateGenerationService god-class (T-0688).
/// Delegates per-URL work to <see cref="ILlmTemplateAnalysisService"/>
/// and handles concurrency, dedup, and DB persistence.
/// </summary>
public class LlmTemplateBatchService : ILlmTemplateBatchService
{
    private readonly ILlmTemplateAnalysisService _analysisService;
    private readonly ILlmTemplateRepository _llmTemplateRepository;
    private readonly ILlmTemplateMetricsService _metricsService;
    private readonly ILogger<LlmTemplateBatchService> _logger;

    public LlmTemplateBatchService(
        ILlmTemplateAnalysisService analysisService,
        ILlmTemplateRepository llmTemplateRepository,
        ILlmTemplateMetricsService metricsService,
        ILogger<LlmTemplateBatchService> logger)
    {
        _analysisService = analysisService;
        _llmTemplateRepository = llmTemplateRepository;
        _metricsService = metricsService;
        _logger = logger;
    }

    public async Task<List<GeneratedScraperTemplate>> BatchGenerateTemplatesAsync(List<string> urls, string baseScraperName)
    {
        if (urls == null || !urls.Any())
        {
            _logger.LogWarning("No URLs provided for batch template generation");
            return new List<GeneratedScraperTemplate>();
        }

        _logger.LogInformation("Starting batch template generation for {UrlCount} URLs with base name '{BaseName}'",
            urls.Count, baseScraperName);

        var templates = new List<GeneratedScraperTemplate>();
        var semaphore = new SemaphoreSlim(3); // Limit concurrent requests
        var successCount = 0;
        var failureCount = 0;

        var tasks = urls.Select(async (url, index) =>
        {
            await semaphore.WaitAsync();
            try
            {
                var domain = new Uri(url).Host.Replace("www.", "");
                var scraperName = $"{baseScraperName}_{domain}_{index + 1}";

                _logger.LogDebug("Generating template {Index}/{Total} for {Url}",
                    index + 1, urls.Count, url);

                var template = await LlmTemplateRetry.ExecuteWithRetryAsync(
                    _logger,
                    () => _analysisService.GenerateScraperTemplateAsync(url, scraperName),
                    $"Template generation for {domain}",
                    maxRetries: 2);

                if (template != null)
                {
                    Interlocked.Increment(ref successCount);
                    _logger.LogDebug("Successfully generated template for {Domain}", domain);
                }
                else
                {
                    Interlocked.Increment(ref failureCount);
                    _logger.LogWarning("Failed to generate template for {Domain}", domain);
                }

                return template;
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref failureCount);
                _logger.LogError(ex, "Error generating template for URL {Url}", url);
                return null;
            }
            finally
            {
                semaphore.Release();
            }
        });

        templates.AddRange(await Task.WhenAll(tasks));
        var validTemplates = templates.Where(t => t != null).ToList();

        _logger.LogInformation("Batch template generation completed: {SuccessCount} successful, {FailureCount} failed, {TotalCount} total",
            successCount, failureCount, urls.Count);

        return validTemplates;
    }

    /// <summary>
    /// Enhanced batch generation with database persistence and tracking
    /// </summary>
    public async Task<BatchGenerationResult> BatchGenerateTemplatesWithTrackingAsync(
        List<string> urls,
        string baseScraperName,
        bool persistToDatabase = true,
        int maxConcurrency = 3,
        IProgress<BatchGenerationProgress>? progress = null)
    {
        if (urls == null || !urls.Any())
        {
            return new BatchGenerationResult
            {
                TotalUrls = 0,
                SuccessfulTemplates = new List<GeneratedScraperTemplate>(),
                FailedUrls = new List<string>(),
                StartTime = DateTime.UtcNow,
                EndTime = DateTime.UtcNow,
                TotalDuration = TimeSpan.Zero
            };
        }

        var startTime = DateTime.UtcNow;
        var result = new BatchGenerationResult
        {
            TotalUrls = urls.Count,
            SuccessfulTemplates = new List<GeneratedScraperTemplate>(),
            FailedUrls = new List<string>(),
            StartTime = startTime
        };

        _logger.LogInformation("Starting enhanced batch template generation for {UrlCount} URLs with {MaxConcurrency} max concurrency",
            urls.Count, maxConcurrency);

        // Two-phase: parallel LLM/HTTP generation (no DbContext), then
        // sequential persistence. The previous design fanned out
        // _llmTemplateRepository.TemplateExistsAsync / AddAsync and
        // _metricsService.TrackGeneratedTemplateAsync (all bound to the
        // scoped SailboatNexusContext) across N tasks, racing the same
        // DbContext and tripping EF's ConcurrencyDetector. Doing the LLM
        // work in parallel preserves the bulk of the wall-clock win while
        // keeping DB writes single-threaded against the scoped context.

        // Phase 1: gate the existence checks sequentially so the parallel
        // LLM phase can skip duplicates without racing the DbContext.
        var domainsToGenerate = new List<(string Url, string Domain, string ScraperName)>(urls.Count);
        for (var index = 0; index < urls.Count; index++)
        {
            var url = urls[index];
            var domain = new Uri(url).Host.Replace("www.", "");
            var scraperName = $"{baseScraperName}_{domain}_{index + 1}";

            if (persistToDatabase && await _llmTemplateRepository.TemplateExistsAsync(domain))
            {
                _logger.LogInformation("Template already exists for domain {Domain}, skipping", domain);
                result.SkippedUrls.Add(url);
                continue;
            }
            domainsToGenerate.Add((url, domain, scraperName));
        }

        // Phase 2: parallel LLM generation — no DbContext access in this branch.
        var semaphore = new SemaphoreSlim(maxConcurrency);
        var completedCount = 0;

        var generationTasks = domainsToGenerate.Select(async entry =>
        {
            await semaphore.WaitAsync();
            try
            {
                _logger.LogDebug("Generating {Url} (domain {Domain})", entry.Url, entry.Domain);

                var template = await LlmTemplateRetry.ExecuteWithRetryAsync(
                    _logger,
                    () => _analysisService.GenerateScraperTemplateAsync(entry.Url, entry.ScraperName),
                    $"Enhanced template generation for {entry.Domain}",
                    maxRetries: 2);

                var completed = Interlocked.Increment(ref completedCount);
                progress?.Report(new BatchGenerationProgress
                {
                    Completed = completed,
                    Total = domainsToGenerate.Count,
                    CurrentUrl = entry.Url,
                    SuccessCount = template != null ? 1 : 0,
                    FailureCount = template == null ? 1 : 0
                });

                return (entry.Url, entry.Domain, Template: template);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in enhanced template generation for URL {Url}", entry.Url);

                var completed = Interlocked.Increment(ref completedCount);
                progress?.Report(new BatchGenerationProgress
                {
                    Completed = completed,
                    Total = domainsToGenerate.Count,
                    CurrentUrl = entry.Url,
                    FailureCount = 1
                });

                return (entry.Url, entry.Domain, Template: (GeneratedScraperTemplate?)null);
            }
            finally
            {
                semaphore.Release();
            }
        });

        var generationResults = await Task.WhenAll(generationTasks);

        // Phase 3: sequential persistence against the shared scoped DbContext.
        foreach (var (url, domain, template) in generationResults)
        {
            if (template == null)
            {
                result.FailedUrls.Add(url);
                continue;
            }

            if (persistToDatabase)
            {
                try
                {
                    var llmTemplate = new LlmGeneratedTemplate
                    {
                        TargetUrl = url,
                        Domain = domain,
                        WebsiteName = domain,
                        GeneratedTemplateJson = JsonSerializer.Serialize(template),
                        ConfidenceScore = template.Metadata?.ConfidenceScore ?? 0.5m,
                        Status = LlmTemplateStatus.Generated,
                        IsActive = true,
                        CreatedBy = "Batch Generation System",
                        GeneratedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };

                    var savedTemplate = await _llmTemplateRepository.AddAsync(llmTemplate);
                    await _metricsService.TrackGeneratedTemplateAsync(savedTemplate);

                    _logger.LogDebug("Persisted template for {Domain} with ID {TemplateId}", domain, savedTemplate.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to persist template for {Domain} to database", domain);
                    // Don't fail the whole operation, just log the error
                }
            }

            result.SuccessfulTemplates.Add(template);
        }

        result.EndTime = DateTime.UtcNow;
        result.TotalDuration = result.EndTime - result.StartTime;

        _logger.LogInformation("Enhanced batch generation completed: {SuccessCount} successful, {FailureCount} failed, {SkippedCount} skipped, {TotalCount} total in {Duration}",
            result.SuccessfulTemplates.Count, result.FailedUrls.Count, result.SkippedUrls.Count, result.TotalUrls, result.TotalDuration);

        return result;
    }
}
