using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Hubs;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Services.Extraction;

public class ExtractionPipelineCaptureService : IExtractionPipelineCaptureService
{
    private readonly IExtractionPipelineCaptureRepository _repository;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<ExtractionPipelineCaptureService> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public ExtractionPipelineCaptureService(
        IExtractionPipelineCaptureRepository repository,
        IHubContext<ScraperHub> hubContext,
        ILogger<ExtractionPipelineCaptureService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ExtractionPipelineCaptureDto?> GetByIdAsync(int id)
    {
        var capture = await _repository.GetByIdWithStepsAsync(id);
        if (capture == null) return null;

        return MapToDto(capture);
    }

    public async Task<PagedResult<ExtractionPipelineCaptureListDto>> GetFilteredAsync(ExtractionCaptureFilterRequest filter)
    {
        var (items, totalCount) = await _repository.GetFilteredAsync(
            filter.ScraperRunId,
            filter.ScraperConfigurationId,
            filter.Domain,
            filter.ExtractionSuccess,
            filter.QualityLevel,
            filter.FromDate,
            filter.ToDate,
            filter.Page,
            filter.PageSize,
            filter.SortBy,
            filter.SortDescending);

        return PagedResult<ExtractionPipelineCaptureListDto>.Create(
            items.Select(MapToListDto).ToList(),
            totalCount,
            filter.Page,
            filter.PageSize);
    }

    public async Task<List<ExtractionPipelineCaptureListDto>> GetByScraperRunIdAsync(int scraperRunId)
    {
        var captures = await _repository.GetByScraperRunIdAsync(scraperRunId);
        return captures.Select(MapToListDto).ToList();
    }

    public async Task<ExtractionPipelineCaptureDto?> CreateFromRequestAsync(CreateExtractionPipelineCaptureRequest request)
    {
        // IDEMPOTENCY: Check for existing capture with same ScraperRunId and SourceUrl
        var existingCapture = await _repository.GetByScraperRunIdAndUrlAsync(
            request.ScraperRunId,
            request.SourceUrl);

        if (existingCapture != null)
        {
            // If new request has steps, update existing capture
            if (request.Steps != null && request.Steps.Any())
            {
                _logger.LogInformation("Found existing capture {CaptureId} for URL {Url} - updating with new steps",
                    existingCapture.Id, request.SourceUrl);
                return await UpdateExistingCaptureAsync(existingCapture, request);
            }

            // If new request has NO steps but existing has steps, just return existing (don't clobber)
            if (existingCapture.Steps.Any())
            {
                _logger.LogInformation("Returning existing capture {CaptureId} for URL {Url} (has {StepCount} steps)",
                    existingCapture.Id, request.SourceUrl, existingCapture.Steps.Count);
                return MapToDto(existingCapture);
            }

            // Both have no steps - just return existing
            _logger.LogInformation("Returning existing capture {CaptureId} for URL {Url} (both have no steps)",
                existingCapture.Id, request.SourceUrl);
            return MapToDto(existingCapture);
        }

        var capture = new ExtractionPipelineCapture
        {
            ScraperRunId = request.ScraperRunId,
            ScraperConfigurationId = request.ScraperConfigurationId,
            CapturedAt = DateTime.UtcNow,
            SourceUrl = request.SourceUrl,
            Domain = ExtractDomain(request.SourceUrl),
            ExtractionSuccess = request.ExtractionSuccess,
            FinalStage = request.FinalStage,
            TotalDurationMs = request.TotalDurationMs,
            OverallError = request.OverallError,
            QualityScore = request.QualityScore,
            QualityLevel = request.QualityLevel,
            ExtractedDataJson = request.ExtractedData != null
                ? JsonSerializer.Serialize(request.ExtractedData, JsonOptions)
                : null,
            AppliedLearningRulesJson = request.AppliedLearningRules != null && request.AppliedLearningRules.Any()
                ? JsonSerializer.Serialize(request.AppliedLearningRules, JsonOptions)
                : null,
            AppliedLearningRulesCount = request.AppliedLearningRules?.Count ?? 0,
            // Frontier metadata — threaded from the Python frontier entry
            FrontierScore = request.FrontierScore,
            FrontierCategory = request.FrontierCategory,
            FrontierScoreTier = request.FrontierScoreTier,
            FrontierTemplateHash = request.FrontierTemplateHash,
        };

        // DEDUPLICATION: Group steps by stage name and keep only the latest per stage
        var uniqueSteps = request.Steps
            .GroupBy(s => s.StageName)
            .Select(g => g.MaxBy(s => s.Timestamp)!)
            .OrderBy(s => s.StepNumber)
            .ToList();

        if (uniqueSteps.Count != request.Steps.Count)
        {
            _logger.LogInformation("Deduplicated steps: {Original} -> {Unique} for URL {Url}",
                request.Steps.Count, uniqueSteps.Count, request.SourceUrl);
        }

        foreach (var stepRequest in uniqueSteps)
        {
            _logger.LogDebug("Step {Num} {Name}: Input={HasInput}, Output={HasOutput}, Duration={Duration}ms",
                stepRequest.StepNumber,
                stepRequest.StageName,
                stepRequest.InputData != null,
                stepRequest.OutputData != null,
                stepRequest.DurationMs);

            var step = new ExtractionPipelineStep
            {
                StepNumber = stepRequest.StepNumber,
                StageName = stepRequest.StageName,
                Timestamp = stepRequest.Timestamp,
                DurationMs = stepRequest.DurationMs,
                Success = stepRequest.Success,
                Error = stepRequest.Error,
                InputJson = stepRequest.InputData != null
                    ? JsonSerializer.Serialize(stepRequest.InputData, JsonOptions)
                    : null,
                OutputJson = stepRequest.OutputData != null
                    ? JsonSerializer.Serialize(stepRequest.OutputData, JsonOptions)
                    : null,
                MetadataJson = stepRequest.Metadata != null
                    ? JsonSerializer.Serialize(stepRequest.Metadata, JsonOptions)
                    : null,
                Decision = stepRequest.Decision,
                FieldCount = stepRequest.FieldCount,
                ErrorCount = stepRequest.ErrorCount,
                WarningCount = stepRequest.WarningCount,
                LlmModel = stepRequest.LlmModel,
                TokenCount = stepRequest.TokenCount,
                RepairMethodUsed = stepRequest.RepairMethodUsed,
                RepairNotesJson = stepRequest.RepairNotes != null
                    ? JsonSerializer.Serialize(stepRequest.RepairNotes, JsonOptions)
                    : null,
                ValidationErrorsJson = stepRequest.ValidationErrors != null
                    ? JsonSerializer.Serialize(stepRequest.ValidationErrors, JsonOptions)
                    : null,
                ValidationWarningsJson = stepRequest.ValidationWarnings != null
                    ? JsonSerializer.Serialize(stepRequest.ValidationWarnings, JsonOptions)
                    : null,
                CompletenessScore = stepRequest.CompletenessScore,
                SemanticRelevanceScore = stepRequest.SemanticRelevanceScore,
                SchemaComplianceScore = stepRequest.SchemaComplianceScore,
                ContentAccuracyScore = stepRequest.ContentAccuracyScore,
                ExtractionConfidenceScore = stepRequest.ExtractionConfidenceScore
            };
            capture.Steps.Add(step);
        }

        var created = await _repository.CreateAsync(capture);
        _logger.LogInformation("Created pipeline capture {CaptureId} for URL {Url}", created.Id, request.SourceUrl);

        // Persistence and realtime fan-out share one source of truth: the
        // service that wrote the capture also tells admins about it.
        try
        {
            await _hubContext.Clients.Group("Admins").SendAsync(
                SignalRMethods.Scraper.ExtractionCaptureCreated,
                new
                {
                    captureId = created.Id,
                    scraperRunId = created.ScraperRunId,
                    sourceUrl = created.SourceUrl,
                    success = created.ExtractionSuccess,
                    qualityScore = created.QualityScore
                });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast ExtractionCaptureCreated for capture {CaptureId}",
                created.Id);
        }

        return MapToDto(created);
    }

    public async Task<ExtractionCaptureStatsDto> GetStatsAsync(DateTime? fromDate = null)
    {
        var total = await _repository.GetTotalCaptureCountAsync(fromDate);
        var successful = await _repository.GetSuccessfulCaptureCountAsync(fromDate);
        var avgQuality = await _repository.GetAverageQualityScoreAsync(fromDate);
        var avgDuration = await _repository.GetAverageDurationMsAsync(fromDate);
        var byDomain = await _repository.GetCaptureCountByDomainAsync(fromDate);
        var byQuality = await _repository.GetCaptureCountByQualityLevelAsync(fromDate);
        var byFailedStage = await _repository.GetFailureCountByStageAsync(fromDate);
        var repairMethods = await _repository.GetRepairMethodsUsedCountAsync(fromDate);
        var last24Hours = await _repository.GetCaptureCountLast24HoursAsync();
        var lastWeek = await _repository.GetCaptureCountLastWeekAsync();

        return new ExtractionCaptureStatsDto
        {
            TotalCaptures = total,
            SuccessfulCaptures = successful,
            FailedCaptures = total - successful,
            SuccessRate = total > 0 ? (double)successful / total * 100 : 0,
            AverageDurationMs = avgDuration,
            AverageQualityScore = avgQuality,
            CapturesByDomain = byDomain,
            CapturesByQualityLevel = byQuality,
            FailuresByStage = byFailedStage,
            RepairMethodsUsed = repairMethods,
            CapturesLast24Hours = last24Hours,
            CapturesLastWeek = lastWeek
        };
    }

    public async Task<ExtractionCaptureComparisonDto?> CompareCaptures(int captureId1, int captureId2)
    {
        var capture1 = await _repository.GetByIdWithStepsAsync(captureId1);
        var capture2 = await _repository.GetByIdWithStepsAsync(captureId2);

        if (capture1 == null || capture2 == null)
            return null;

        var dto1 = MapToDto(capture1);
        var dto2 = MapToDto(capture2);

        var comparison = new ExtractionCaptureComparisonDto
        {
            Original = dto1,
            Comparison = dto2,
            SameSourceUrl = capture1.SourceUrl == capture2.SourceUrl,
            SameExtractionSuccess = capture1.ExtractionSuccess == capture2.ExtractionSuccess,
            QualityDifference = capture2.QualityScore - capture1.QualityScore,
            DurationDifference = capture2.TotalDurationMs - capture1.TotalDurationMs,
            FieldDifferences = CompareFields(dto1.ExtractedData, dto2.ExtractedData),
            StepDifferences = CompareSteps(dto1.Steps, dto2.Steps)
        };

        return comparison;
    }

    public async Task<ExtractionPipelineStepDto?> GetStepDetailAsync(int captureId, int stepNumber)
    {
        var capture = await _repository.GetByIdWithStepsAsync(captureId);
        if (capture == null) return null;

        var step = capture.Steps.FirstOrDefault(s => s.StepNumber == stepNumber);
        if (step == null) return null;

        return MapStepToDto(step);
    }

    public async Task DeleteAsync(int id)
    {
        await _repository.DeleteAsync(id);
        _logger.LogInformation("Deleted pipeline capture {CaptureId}", id);
    }

    public async Task<int> BulkDeleteAsync(ExtractionCaptureFilterRequest filter, int maxCount = 1000)
    {
        filter.Page = 1;  // Always start from first page for bulk operations
        filter.PageSize = Math.Min(maxCount, 1000);
        var result = await GetFilteredAsync(filter);
        var ids = result.Items.Select(c => c.Id).ToList();

        if (!ids.Any()) return 0;

        var deletedCount = await _repository.BulkDeleteByIdsAsync(ids);
        _logger.LogInformation("Bulk deleted {Count} captures", deletedCount);
        return deletedCount;
    }

    private ExtractionPipelineCaptureDto MapToDto(ExtractionPipelineCapture capture)
    {
        return new ExtractionPipelineCaptureDto
        {
            Id = capture.Id,
            ScraperRunId = capture.ScraperRunId,
            ScraperConfigurationId = capture.ScraperConfigurationId,
            ScraperName = capture.ScraperConfiguration?.Name ?? "Unknown",
            CapturedAt = capture.CapturedAt,
            SourceUrl = capture.SourceUrl,
            Domain = capture.Domain,
            ExtractionSuccess = capture.ExtractionSuccess,
            FinalStage = capture.FinalStage,
            TotalDurationMs = capture.TotalDurationMs,
            OverallError = capture.OverallError,
            QualityScore = capture.QualityScore,
            QualityLevel = capture.QualityLevel,
            ExtractedData = TryDeserializeJson<Dictionary<string, object>>(capture.ExtractedDataJson),
            LastReplayedAt = capture.LastReplayedAt,
            ReplayResult = TryDeserializeJson<Dictionary<string, object>>(capture.ReplayResultJson),
            ReplayImproved = capture.ReplayImproved,
            ReplayRegressed = capture.ReplayRegressed,
            HasVisualCapture = capture.HasVisualCapture || capture.DomReplayCapture != null,
            Steps = capture.Steps.OrderBy(s => s.StepNumber).Select(MapStepToDto).ToList(),
            AppliedLearningRules = TryDeserializeJson<List<AppliedLearningRuleDto>>(capture.AppliedLearningRulesJson) ?? new List<AppliedLearningRuleDto>(),
            AppliedLearningRulesCount = capture.AppliedLearningRulesCount,
            // Frontier metadata
            FrontierScore = capture.FrontierScore,
            FrontierCategory = capture.FrontierCategory,
            FrontierScoreTier = capture.FrontierScoreTier,
            FrontierTemplateHash = capture.FrontierTemplateHash,
        };
    }

    private ExtractionPipelineCaptureListDto MapToListDto(ExtractionPipelineCapture capture)
    {
        return new ExtractionPipelineCaptureListDto
        {
            Id = capture.Id,
            ScraperRunId = capture.ScraperRunId,
            ScraperConfigurationId = capture.ScraperConfigurationId,
            ScraperName = capture.ScraperConfiguration?.Name ?? "Unknown",
            CapturedAt = capture.CapturedAt,
            SourceUrl = capture.SourceUrl,
            Domain = capture.Domain,
            ExtractionSuccess = capture.ExtractionSuccess,
            FinalStage = capture.FinalStage,
            TotalDurationMs = capture.TotalDurationMs,
            QualityScore = capture.QualityScore,
            QualityLevel = capture.QualityLevel,
            StepCount = capture.Steps?.Count ?? 0,
            FailedStepCount = capture.Steps?.Count(s => !s.Success) ?? 0,
            HasVisualCapture = capture.HasVisualCapture || capture.DomReplayCapture != null,
            AppliedLearningRulesCount = capture.AppliedLearningRulesCount
        };
    }

    private ExtractionPipelineStepDto MapStepToDto(ExtractionPipelineStep step)
    {
        return new ExtractionPipelineStepDto
        {
            Id = step.Id,
            CaptureId = step.CaptureId,
            StepNumber = step.StepNumber,
            StageName = step.StageName,
            Timestamp = step.Timestamp,
            DurationMs = step.DurationMs,
            Success = step.Success,
            Error = step.Error,
            InputData = TryDeserializeJson<object>(step.InputJson),
            OutputData = TryDeserializeJson<object>(step.OutputJson),
            Metadata = TryDeserializeJson<Dictionary<string, object>>(step.MetadataJson),
            Decision = step.Decision,
            FieldCount = step.FieldCount,
            ErrorCount = step.ErrorCount,
            WarningCount = step.WarningCount,
            LlmModel = step.LlmModel,
            TokenCount = step.TokenCount,
            RepairMethodUsed = step.RepairMethodUsed,
            RepairNotes = TryDeserializeJson<List<string>>(step.RepairNotesJson),
            ValidationErrors = TryDeserializeJson<List<string>>(step.ValidationErrorsJson),
            ValidationWarnings = TryDeserializeJson<List<string>>(step.ValidationWarningsJson),
            CompletenessScore = step.CompletenessScore,
            SemanticRelevanceScore = step.SemanticRelevanceScore,
            SchemaComplianceScore = step.SchemaComplianceScore,
            ContentAccuracyScore = step.ContentAccuracyScore,
            ExtractionConfidenceScore = step.ExtractionConfidenceScore
        };
    }

    private T? TryDeserializeJson<T>(string? json) where T : class
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to deserialize JSON: {Preview}", json?[..Math.Min(json.Length, 200)]);
            return null;
        }
    }

    private static string ExtractDomain(string url)
    {
        try
        {
            var uri = new Uri(url);
            var host = uri.Host;
            if (System.Text.RegularExpressions.Regex.IsMatch(host, @"^www\d*\."))
            {
                host = System.Text.RegularExpressions.Regex.Replace(host, @"^www\d*\.", "");
            }
            return host;
        }
        catch
        {
            return url;
        }
    }

    private static List<FieldDifferenceDto> CompareFields(
        Dictionary<string, object>? original,
        Dictionary<string, object>? comparison)
    {
        var differences = new List<FieldDifferenceDto>();

        if (original == null && comparison == null) return differences;
        if (original == null)
        {
            foreach (var kvp in comparison!)
            {
                differences.Add(new FieldDifferenceDto
                {
                    FieldName = kvp.Key,
                    OriginalValue = null,
                    ComparisonValue = kvp.Value,
                    DifferenceType = "Added"
                });
            }
            return differences;
        }
        if (comparison == null)
        {
            foreach (var kvp in original)
            {
                differences.Add(new FieldDifferenceDto
                {
                    FieldName = kvp.Key,
                    OriginalValue = kvp.Value,
                    ComparisonValue = null,
                    DifferenceType = "Removed"
                });
            }
            return differences;
        }

        var allKeys = original.Keys.Union(comparison.Keys).Distinct();
        foreach (var key in allKeys)
        {
            var origHas = original.TryGetValue(key, out var origVal);
            var compHas = comparison.TryGetValue(key, out var compVal);

            if (!origHas)
            {
                differences.Add(new FieldDifferenceDto
                {
                    FieldName = key,
                    OriginalValue = null,
                    ComparisonValue = compVal,
                    DifferenceType = "Added"
                });
            }
            else if (!compHas)
            {
                differences.Add(new FieldDifferenceDto
                {
                    FieldName = key,
                    OriginalValue = origVal,
                    ComparisonValue = null,
                    DifferenceType = "Removed"
                });
            }
            else if (!Equals(origVal?.ToString(), compVal?.ToString()))
            {
                differences.Add(new FieldDifferenceDto
                {
                    FieldName = key,
                    OriginalValue = origVal,
                    ComparisonValue = compVal,
                    DifferenceType = "Changed"
                });
            }
        }

        return differences;
    }

    private static List<StepDifferenceDto> CompareSteps(
        List<ExtractionPipelineStepDto> original,
        List<ExtractionPipelineStepDto> comparison)
    {
        var differences = new List<StepDifferenceDto>();

        var maxSteps = Math.Max(original.Count, comparison.Count);
        for (var i = 0; i < maxSteps; i++)
        {
            var origStep = original.ElementAtOrDefault(i);
            var compStep = comparison.ElementAtOrDefault(i);

            if (origStep == null || compStep == null) continue;
            if (origStep.StageName != compStep.StageName) continue;

            if (origStep.Success != compStep.Success ||
                origStep.RepairMethodUsed != compStep.RepairMethodUsed ||
                Math.Abs(origStep.DurationMs - compStep.DurationMs) > 100)
            {
                differences.Add(new StepDifferenceDto
                {
                    StageName = origStep.StageName,
                    OriginalSuccess = origStep.Success,
                    ComparisonSuccess = compStep.Success,
                    DurationDifference = compStep.DurationMs - origStep.DurationMs,
                    OriginalMethod = origStep.RepairMethodUsed,
                    ComparisonMethod = compStep.RepairMethodUsed
                });
            }
        }

        return differences;
    }

    private async Task<ExtractionPipelineCaptureDto> UpdateExistingCaptureAsync(
        ExtractionPipelineCapture existing,
        CreateExtractionPipelineCaptureRequest request)
    {
        existing.ExtractionSuccess = request.ExtractionSuccess;
        existing.FinalStage = request.FinalStage;
        existing.TotalDurationMs = request.TotalDurationMs;
        existing.OverallError = request.OverallError;
        existing.QualityScore = request.QualityScore;
        existing.QualityLevel = request.QualityLevel;
        existing.ExtractedDataJson = request.ExtractedData != null
            ? JsonSerializer.Serialize(request.ExtractedData, JsonOptions)
            : null;
        existing.AppliedLearningRulesJson = request.AppliedLearningRules != null && request.AppliedLearningRules.Any()
            ? JsonSerializer.Serialize(request.AppliedLearningRules, JsonOptions)
            : null;
        existing.AppliedLearningRulesCount = request.AppliedLearningRules?.Count ?? 0;

        // Explicitly remove existing steps through the repository to avoid orphan rows
        if (existing.Steps?.Any() == true)
        {
            await _repository.RemoveStepsAsync(existing.Steps);
            existing.Steps.Clear();
        }

        var uniqueSteps = request.Steps
            .GroupBy(s => s.StageName)
            .Select(g => g.MaxBy(s => s.Timestamp)!)
            .OrderBy(s => s.StepNumber)
            .ToList();

        foreach (var stepRequest in uniqueSteps)
        {
            var step = new ExtractionPipelineStep
            {
                StepNumber = stepRequest.StepNumber,
                StageName = stepRequest.StageName,
                Timestamp = stepRequest.Timestamp,
                DurationMs = stepRequest.DurationMs,
                Success = stepRequest.Success,
                Error = stepRequest.Error,
                InputJson = stepRequest.InputData != null
                    ? JsonSerializer.Serialize(stepRequest.InputData, JsonOptions)
                    : null,
                OutputJson = stepRequest.OutputData != null
                    ? JsonSerializer.Serialize(stepRequest.OutputData, JsonOptions)
                    : null,
                MetadataJson = stepRequest.Metadata != null
                    ? JsonSerializer.Serialize(stepRequest.Metadata, JsonOptions)
                    : null,
                Decision = stepRequest.Decision,
                FieldCount = stepRequest.FieldCount,
                ErrorCount = stepRequest.ErrorCount,
                WarningCount = stepRequest.WarningCount,
                LlmModel = stepRequest.LlmModel,
                TokenCount = stepRequest.TokenCount,
                RepairMethodUsed = stepRequest.RepairMethodUsed,
                RepairNotesJson = stepRequest.RepairNotes != null
                    ? JsonSerializer.Serialize(stepRequest.RepairNotes, JsonOptions)
                    : null,
                ValidationErrorsJson = stepRequest.ValidationErrors != null
                    ? JsonSerializer.Serialize(stepRequest.ValidationErrors, JsonOptions)
                    : null,
                ValidationWarningsJson = stepRequest.ValidationWarnings != null
                    ? JsonSerializer.Serialize(stepRequest.ValidationWarnings, JsonOptions)
                    : null,
                CompletenessScore = stepRequest.CompletenessScore,
                SemanticRelevanceScore = stepRequest.SemanticRelevanceScore,
                SchemaComplianceScore = stepRequest.SchemaComplianceScore,
                ContentAccuracyScore = stepRequest.ContentAccuracyScore,
                ExtractionConfidenceScore = stepRequest.ExtractionConfidenceScore
            };
            existing.Steps.Add(step);
        }

        await _repository.SaveChangesAsync();

        _logger.LogInformation("Updated existing capture {CaptureId} with {StepCount} steps",
            existing.Id, existing.Steps.Count);

        return MapToDto(existing);
    }

    /// <summary>
    /// Cleans up empty captures (those with no steps) from the database.
    /// </summary>
    public async Task<int> CleanupEmptyCapturesAsync()
    {
        var deleted = await _repository.DeleteEmptyCapturesAsync();

        if (deleted > 0)
        {
            _logger.LogInformation("Cleaned up {Count} empty captures", deleted);
        }
        else
        {
            _logger.LogInformation("No empty captures found to clean up");
        }

        return deleted;
    }
}
