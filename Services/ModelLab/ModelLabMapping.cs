using System.Text.Json;
using SailNexus.DTOs.ModelLab;
using SailNexus.Models.ModelLab;

namespace SailNexus.Services.ModelLab;

/// <summary>
/// Shared mapping + JSON helpers for the Model Lab service family.
/// Lives here so the run / batch / callback services don't need to share
/// a partial-class base just to access the same projection logic.
/// </summary>
internal static class ModelLabMapping
{
    internal static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    /// <summary>
    /// Lowercase enum name — matches the wire format the frontend expects
    /// ("running" / "complete" / "failed" / "cancelled").
    /// </summary>
    internal static string ToWireStatus(ModelComparisonRunStatus s) =>
        s.ToString().ToLowerInvariant();

    internal static ModelLabRunDto MapRun(ModelComparisonRun run)
    {
        return new ModelLabRunDto
        {
            Id = run.Id,
            RunGuid = run.RunGuid,
            CreatedAt = run.CreatedAt,
            CreatedByUserId = run.CreatedByUserId,
            SourceType = run.SourceType,
            DomReplayCaptureId = run.DomReplayCaptureId,
            FixtureKey = run.FixtureKey,
            TemplateKey = run.TemplateKey,
            SourceUrl = run.SourceUrl,
            SourceHash = run.SourceHash,
            GroundTruth = run.GroundTruthJson != null
                ? TryDeserialize<Dictionary<string, object?>>(run.GroundTruthJson)
                : null,
            Status = ToWireStatus(run.Status),
            DurationMs = run.DurationMs,
            Notes = run.Notes,
            Warnings = run.WarningsJson != null
                ? TryDeserialize<List<string>>(run.WarningsJson) ?? new()
                : new(),
            Winners = run.WinnersJson != null
                ? TryDeserialize<Dictionary<string, string>>(run.WinnersJson)
                : null,
            BatchId = run.BatchId,
            Results = run.Results
                .OrderBy(r => r.Ordinal)
                .Select(MapResult)
                .ToList(),
        };
    }

    internal static ModelLabResultDto MapResult(ModelComparisonResult r)
    {
        return new ModelLabResultDto
        {
            Id = r.Id,
            ProviderId = r.LlmProviderId,
            ServerId = r.LlmServerId,
            ModelId = r.ModelId,
            Label = r.Label,
            Ordinal = r.Ordinal,
            StartedAt = r.StartedAt,
            CompletedAt = r.CompletedAt,
            Success = r.Error == null,
            Error = r.Error,
            ErrorKind = r.ErrorKind,
            ExtractedData = r.ExtractedDataJson != null
                ? TryDeserialize<Dictionary<string, object?>>(r.ExtractedDataJson)
                : null,
            FieldScores = r.FieldScoresJson != null
                ? TryDeserialize<List<FieldScoreDto>>(r.FieldScoresJson) ?? new()
                : new(),
            AggregateScore = new ModelLabAggregateScoreDto
            {
                TotalMatchPct = r.OverallAccuracyPct ?? 0m,
                CriticalMatchPct = r.CriticalAccuracyPct ?? 0m,
                CompletenessPct = r.CompletenessPct ?? 0m,
                WeightedAccuracyPct = r.WeightedAccuracyPct ?? 0m,
                JsonValidity = r.JsonValidity,
            },
            Telemetry = new ModelLabTelemetryDto
            {
                // Token + cost come from the linked LlmUsageRecord so there
                // is one authoritative source across Model Lab + cost dashboards.
                PromptTokens = r.LlmUsageRecord?.PromptTokens,
                CompletionTokens = r.LlmUsageRecord?.CompletionTokens,
                LatencyMs = r.DurationMs,
                LlmLatencyMs = r.LlmLatencyMs,
                QueueWaitMs = r.QueueWaitMs,
                EstimatedCostUsd = r.LlmUsageRecord?.TotalCost,
            },
            QualityScore = r.QualityScore,
        };
    }

    internal static ModelLabRunListDto MapRunListItem(ModelComparisonRun run)
    {
        var best = run.Results
            .Where(r => r.Error == null && r.WeightedAccuracyPct.HasValue)
            .OrderByDescending(r => r.WeightedAccuracyPct)
            .FirstOrDefault();
        return new ModelLabRunListDto
        {
            Id = run.Id,
            RunGuid = run.RunGuid,
            CreatedAt = run.CreatedAt,
            SourceType = run.SourceType,
            SourceLabel = run.SourceType == "capture"
                ? $"capture#{run.DomReplayCaptureId}"
                : run.FixtureKey,
            TemplateKey = run.TemplateKey,
            Status = ToWireStatus(run.Status),
            DurationMs = run.DurationMs,
            ModelCount = run.Results.Count,
            BestAccuracyPct = best?.WeightedAccuracyPct,
            BestModelId = best?.ModelId,
        };
    }

    internal static T? TryDeserialize<T>(string json)
    {
        try { return JsonSerializer.Deserialize<T>(json, JsonOpts); }
        catch (JsonException) { return default; }
        catch (NotSupportedException) { return default; }
    }
}
