using SailNexus.DTOs.Scrapers;
using SailNexus.Services.Integration;
using SailNexus.Services.Scrapers;

namespace SailNexus.Services.LlmTemplates;

/// <summary>
/// Single-page LLM analysis + template scaffolding implementation. Was the
/// Generation/Validation partials of the old LlmTemplateGenerationService
/// god-class (T-0688). Talks to the Python LLM client for prompt+parse
/// cycles and to the Python scraper for live validation runs.
/// </summary>
public class LlmTemplateAnalysisService : ILlmTemplateAnalysisService
{
    private readonly ILlmGenerationClient _llmClient;
    private readonly IPythonScraperOpsService _pythonScraperService;
    private readonly HttpClient _httpClient;
    private readonly ILogger<LlmTemplateAnalysisService> _logger;

    public LlmTemplateAnalysisService(
        ILlmGenerationClient llmClient,
        IPythonScraperOpsService pythonScraperService,
        HttpClient httpClient,
        ILogger<LlmTemplateAnalysisService> logger)
    {
        _llmClient = llmClient;
        _pythonScraperService = pythonScraperService;
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<LlmAnalysisResult> AnalyzeWebsiteStructureAsync(string url, string targetDomain)
    {
        try
        {
            _logger.LogInformation("Analyzing website structure for {Url}", url);

            // Fetch HTML content
            var html = await FetchHtmlContentAsync(url);
            if (string.IsNullOrEmpty(html))
            {
                return new LlmAnalysisResult
                {
                    Success = false,
                    Url = url,
                    Domain = targetDomain,
                    ErrorMessage = "Failed to fetch HTML content"
                };
            }

            // Use LLM to analyze structure and generate extraction schema with retry logic
            var analysisPrompt = LlmTemplatePromptBuilder.CreateStructureAnalysisPrompt(html, url, targetDomain);
            var llmResult = await LlmTemplateRetry.ExecuteWithRetryAsync(
                _logger,
                () => _llmClient.GenerateTextAsync(analysisPrompt, 2000, 0.1f),
                "LLM website structure analysis",
                maxRetries: 3);

            // Parse LLM response and create structured result
            var analysisResult = LlmTemplateResponseParser.ParseLlmAnalysisResponse(_logger, llmResult.Text, url, targetDomain);

            analysisResult = await LlmTemplateBuilders.ValidateAndRefineAnalysisAsync(analysisResult, html);

            _logger.LogInformation("Website analysis completed for {Url} with confidence {Score}",
                url, analysisResult.ConfidenceScore);

            return analysisResult;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing website structure for {Url}", url);
            return new LlmAnalysisResult
            {
                Success = false,
                Url = url,
                Domain = targetDomain,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<GeneratedScraperTemplate> GenerateScraperTemplateAsync(string url, string scraperName, string scraperType = "Auto")
    {
        try
        {
            _logger.LogInformation("Generating scraper template for {Url}", url);

            var domain = new Uri(url).Host;

            // First analyze the website structure
            var analysisResult = await AnalyzeWebsiteStructureAsync(url, domain);
            if (!analysisResult.Success)
            {
                _logger.LogWarning("Failed to analyze website {Url}: {Error}", url, analysisResult.ErrorMessage);
                return null!; // Return null on failure - caller should check
            }

            // Generate template based on analysis
            var template = new GeneratedScraperTemplate
            {
                Name = scraperName,
                Description = $"Auto-generated scraper for {domain} sailboat listings",
                TargetUrl = url,
                TargetDomain = domain,
                ExtractionConfig = LlmTemplateBuilders.CreateExtractionConfig(analysisResult),
                Behavior = LlmTemplateBuilders.CreateScrapingBehavior(analysisResult, domain),
                Quality = LlmTemplateBuilders.CreateQualityRules(analysisResult),
                Metadata = new TemplateMetadata
                {
                    GeneratedAt = DateTime.UtcNow,
                    ConfidenceScore = (decimal)analysisResult.ConfidenceScore,
                    ModelUsed = "LLama3/CodeLlama",
                    Tags = LlmTemplateBuilders.GenerateTemplateTags(domain, scraperType),
                    AnalysisData = new Dictionary<string, object>
                    {
                        ["detectedPatterns"] = analysisResult.DetectedPatterns,
                        ["layoutType"] = analysisResult.Structure.LayoutType,
                        ["framework"] = analysisResult.Structure.Framework
                    }
                }
            };

            template = LlmTemplateBuilders.ApplyDomainSpecificOptimizations(template, domain);

            _logger.LogInformation("Scraper template generated for {Url} with {FieldCount} fields",
                url, template.ExtractionConfig.Fields.Count);

            return template;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error generating scraper template for {Url}", url);
            return null!; // Return null on failure - caller should check
        }
    }

    public async Task<TemplateValidationResult> ValidateGeneratedTemplateAsync(GeneratedScraperTemplate template, string testUrl)
    {
        try
        {
            _logger.LogInformation("Validating template for {TestUrl}", testUrl);

            var validation = new TemplateValidationResult();
            var errors = new List<TemplateValidationError>();
            var warnings = new List<TemplateValidationWarning>();

            // Test extraction on live data
            var testResults = await TestExtractionAsync(template, testUrl);
            validation.TestResults = testResults;

            foreach (var field in template.ExtractionConfig.Fields)
            {
                var fieldResult = new FieldTestResult
                {
                    FieldName = field.Key,
                    SuccessRate = testResults.FieldSuccessRates.GetValueOrDefault(field.Key, 0) / 100.0
                };

                if (fieldResult.SuccessRate < 0.5 && field.Value.IsRequired)
                {
                    errors.Add(new TemplateValidationError
                    {
                        Code = "LOW_SUCCESS_RATE",
                        Message = $"Required field '{field.Key}' has low success rate ({fieldResult.SuccessRate:P0})",
                        FieldName = field.Key,
                        Selector = field.Value.Selector,
                        Severity = ErrorSeverity.High
                    });
                }

                validation.FieldResults.Add(fieldResult);
            }

            validation.SuccessRate = testResults.SuccessfulItems / (double)Math.Max(1, testResults.TotalItems);

            // Generate recommendations
            validation.Recommendations = LlmTemplateTestAnalyzer.GenerateValidationRecommendations(template, validation);

            validation.IsValid = errors.Count == 0 && validation.SuccessRate >= 0.7;
            validation.Errors = errors;
            validation.Warnings = warnings;

            _logger.LogInformation("Template validation completed with {SuccessRate:P0} success rate",
                validation.SuccessRate);

            return validation;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error validating template for {TestUrl}", testUrl);
            return new TemplateValidationResult
            {
                IsValid = false,
                Errors = new List<TemplateValidationError>
                {
                    new TemplateValidationError
                    {
                        Code = "VALIDATION_ERROR",
                        Message = ex.Message,
                        Severity = ErrorSeverity.High
                    }
                }
            };
        }
    }

    public async Task<GeneratedScraperTemplate> RefineExtractionSchemaAsync(GeneratedScraperTemplate template, List<TemplateTestResult> testResults)
    {
        try
        {
            _logger.LogInformation("Refining extraction schema for {TemplateName}", template.Name);

            // Analyze failures and successful extractions
            var failureAnalysis = LlmTemplateTestAnalyzer.AnalyzeTestFailures(testResults);
            var successPatterns = LlmTemplateTestAnalyzer.AnalyzeSuccessPatterns(testResults);

            // Use LLM to suggest improvements with retry logic
            var refinementPrompt = LlmTemplatePromptBuilder.CreateRefinementPrompt(template, failureAnalysis, successPatterns);
            var llmResult = await LlmTemplateRetry.ExecuteWithRetryAsync(
                _logger,
                () => _llmClient.GenerateTextAsync(refinementPrompt, 1500, 0.1f),
                "LLM template refinement",
                maxRetries: 3);

            // Apply LLM suggestions
            template = LlmTemplateRefinementHelper.ApplyRefinementSuggestions(template, llmResult.Text);

            template.Metadata.Version = LlmTemplateRefinementHelper.IncrementVersion(template.Metadata.Version);
            template.Metadata.LearningNotes.Add($"Refined based on {testResults.Count} test results on {DateTime.UtcNow:yyyy-MM-dd}");

            _logger.LogInformation("Template refinement completed for {TemplateName}", template.Name);

            return template;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error refining template {TemplateName}", template.Name);
            return template; // Return original template on failure
        }
    }

    public async Task<ExtractionSchema> GenerateDataTypeSchemaAsync(string htmlSample, string dataType = "sailboat")
    {
        try
        {
            var prompt = LlmTemplatePromptBuilder.CreateDataTypeSchemaPrompt(htmlSample, dataType);
            var llmResult = await LlmTemplateRetry.ExecuteWithRetryAsync(
                _logger,
                () => _llmClient.GenerateTextAsync(prompt, 1000, 0.1f),
                "LLM data type schema generation",
                maxRetries: 3);
            return LlmTemplateResponseParser.ParseSchemaResponse(_logger, llmResult.Text);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error generating {DataType} schema", dataType);
            return new ExtractionSchema(); // Return empty schema on failure
        }
    }

    private async Task<string> FetchHtmlContentAsync(string url)
    {
        try
        {
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/91.0.4472.124 Safari/537.36");

            var response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Failed to fetch HTML from {Url}: {StatusCode}", url, response.StatusCode);
                return string.Empty;
            }
            return await response.Content.ReadAsStringAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch HTML from {Url}", url);
            return string.Empty;
        }
    }

    private async Task<TestResults> TestExtractionAsync(GeneratedScraperTemplate template, string testUrl)
    {
        try
        {
            // Use Python scraper service to test extraction
            var testData = new Dictionary<string, object>
            {
                ["url"] = testUrl,
                ["extraction_config"] = template.ExtractionConfig,
                ["max_items"] = 10
            };

            var startTime = DateTime.UtcNow;
            var result = await LlmTemplateRetry.ExecuteWithRetryAsync(
                _logger,
                () => _pythonScraperService.ExtractDataAsync(testUrl, testData),
                "Python scraper extraction test",
                maxRetries: 2);
            var extractionTime = (DateTime.UtcNow - startTime).TotalMilliseconds;

            // Parse actual results from Python scraper
            var testResults = LlmTemplateTestAnalyzer.ParseScraperExtractionResults(_logger, result, template.ExtractionConfig, extractionTime);

            return testResults;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing extraction for {TestUrl}", testUrl);
            return new TestResults();
        }
    }
}
