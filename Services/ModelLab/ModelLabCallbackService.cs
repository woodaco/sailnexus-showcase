using System.Text.Json;
using SailNexus.Data;
using SailNexus.DTOs.ModelLab;
using SailNexus.Models.Configuration;
using SailNexus.Models.ModelLab;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.ModelLab;

public class ModelLabCallbackService : IModelLabCallbackService
{
    private readonly IModelComparisonRunRepository _runRepo;
    private readonly SailboatNexusContext _context;
    private readonly IModelLabLiveBroadcaster _broadcaster;
    private readonly ILogger<ModelLabCallbackService> _logger;

    public ModelLabCallbackService(
        IModelComparisonRunRepository runRepo,
        SailboatNexusContext context,
        IModelLabLiveBroadcaster broadcaster,
        ILogger<ModelLabCallbackService> logger)
    {
        _runRepo = runRepo;
        _context = context;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public async Task ApplyReportCallbackAsync(ModelLabReportCallbackDto report, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(report.RunId))
            throw new ArgumentException("RunId (GUID) is required");

        var run = await _runRepo.GetByGuidAsync(report.RunId, ct);
        if (run == null)
        {
            _logger.LogWarning("ModelLab callback for unknown run_guid={RunGuid}", report.RunId);
            return;
        }

        // Token / cost data for each model run lives authoritatively in
        // LlmUsageRecord. We create one record per result with a token
        // count AND a provider id, then store the FK on the result row.
        // Denormalized copies on ModelComparisonResult were removed in
        var usageRecords = new List<LlmUsageRecord>();
        foreach (var r in report.Results ?? new())
        {
            if (r.ProviderId.HasValue && r.Telemetry != null
                && (r.Telemetry.PromptTokens.HasValue || r.Telemetry.CompletionTokens.HasValue))
            {
                var prompt = r.Telemetry.PromptTokens ?? 0;
                var completion = r.Telemetry.CompletionTokens ?? 0;
                var cost = r.Telemetry.EstimatedCostUsd ?? 0m;
                usageRecords.Add(new LlmUsageRecord
                {
                    ProviderId = r.ProviderId.Value,
                    ModelId = r.ModelId,
                    OperationType = "model_lab_eval",
                    PromptTokens = prompt,
                    CompletionTokens = completion,
                    TotalTokens = prompt + completion,
                    InputCost = 0m,
                    OutputCost = 0m,
                    TotalCost = cost,
                    DurationMs = r.Telemetry.LatencyMs ?? 0,
                    Success = r.Error == null,
                    ErrorMessage = r.Error,
                    CreatedAt = DateTime.UtcNow,
                });
            }
            else
            {
                // Keep the list index-aligned with report.Results so downstream
                // projections can zip them together. The null is filtered out
                // before persistence on the next line.
                usageRecords.Add(null!);
            }
        }

        var usableUsage = usageRecords.Where(u => u != null).ToList();
        if (usableUsage.Count > 0)
        {
            _context.Set<LlmUsageRecord>().AddRange(usableUsage);
            await _context.SaveChangesAsync(ct);
        }

        var results = new List<ModelComparisonResult>();
        int ordinal = 0;
        var reportList = report.Results ?? new();
        for (int i = 0; i < reportList.Count; i++)
        {
            var r = reportList[i];
            var usage = i < usageRecords.Count ? usageRecords[i] : null;
            var now = DateTime.UtcNow;
            results.Add(new ModelComparisonResult
            {
                LlmProviderId = r.ProviderId,
                LlmServerId = r.ServerId,
                ModelId = r.ModelId,
                Label = r.Label,
                Ordinal = ordinal++,
                StartedAt = now.AddMilliseconds(-(r.Telemetry?.LatencyMs ?? 0)),
                CompletedAt = now,
                DurationMs = r.Telemetry?.LatencyMs,
                LlmLatencyMs = r.Telemetry?.LlmLatencyMs,
                QueueWaitMs = r.Telemetry?.QueueWaitMs,
                LlmUsageRecordId = usage?.Id,
                ExtractedDataJson = r.ExtractedData != null ? JsonSerializer.Serialize(r.ExtractedData, ModelLabMapping.JsonOpts) : null,
                FieldScoresJson = r.FieldScores != null && r.FieldScores.Count > 0
                    ? JsonSerializer.Serialize(r.FieldScores, ModelLabMapping.JsonOpts)
                    : null,
                OverallAccuracyPct = r.AggregateScore?.TotalMatchPct,
                CriticalAccuracyPct = r.AggregateScore?.CriticalMatchPct,
                CompletenessPct = r.AggregateScore?.CompletenessPct,
                WeightedAccuracyPct = r.AggregateScore?.WeightedAccuracyPct,
                QualityScore = r.QualityScore,
                JsonValidity = r.AggregateScore?.JsonValidity ?? (r.Error == null),
                Error = r.Error,
                ErrorKind = r.ErrorKind,
                RawLlmResponseJson = r.RawLlmResponse != null ? JsonSerializer.Serialize(r.RawLlmResponse, ModelLabMapping.JsonOpts) : null,
            });
        }

        // If the scoring pipeline attached field_scores inside aggregate_score
        // we also want those persisted. Report format may carry them on the
        // result dict as a flat list; above handles that.
        foreach (var (result, report_row) in results.Zip(report.Results ?? new()))
        {
            if (report_row.AggregateScore != null && string.IsNullOrEmpty(result.FieldScoresJson))
            {
                // When there are no per-field scores but there's an aggregate,
                // persist the aggregate as JSON for UI to render.
                result.FieldScoresJson = JsonSerializer.Serialize(new { aggregate = report_row.AggregateScore }, ModelLabMapping.JsonOpts);
            }
        }

        var warningsJson = report.Warnings is { Count: > 0 } ? JsonSerializer.Serialize(report.Warnings, ModelLabMapping.JsonOpts) : null;
        var winnersJson = report.Winners != null ? JsonSerializer.Serialize(report.Winners, ModelLabMapping.JsonOpts) : null;

        await _runRepo.SaveResultsAsync(run.Id, results, warningsJson, winnersJson, ct);

        _ = _broadcaster.RunCompleteAsync(
            run.Id,
            run.RunGuid,
            ModelLabMapping.ToWireStatus(ModelComparisonRunStatus.Complete),
            report.Winners,
            ct);
    }
}
