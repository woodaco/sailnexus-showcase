using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.ModelLab;
using SailNexus.Infrastructure;
using SailNexus.Models.ModelLab;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Integration;

namespace SailNexus.Services.ModelLab;

public class ModelLabBatchService : IModelLabBatchService
{
    private readonly IModelComparisonRunRepository _runRepo;
    private readonly SailboatNexusContext _context;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IModelLabLiveBroadcaster _broadcaster;
    private readonly ILogger<ModelLabBatchService> _logger;

    public ModelLabBatchService(
        IModelComparisonRunRepository runRepo,
        SailboatNexusContext context,
        IPythonScraperHttpClient pythonClient,
        IModelLabLiveBroadcaster broadcaster,
        ILogger<ModelLabBatchService> logger)
    {
        _runRepo = runRepo;
        _context = context;
        _pythonClient = pythonClient;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public async Task<ModelLabBatchStartResponseDto> StartBatchAsync(
        ModelLabBatchRequestDto request, string? userId, CancellationToken ct = default)
    {
        if (request.FixtureKeys == null || request.FixtureKeys.Count == 0)
            throw new ArgumentException("At least one fixture key is required");
        if (request.Models == null || request.Models.Count == 0)
            throw new ArgumentException("At least one model is required");

        var maxBatchId = await _context.ModelComparisonRuns
            .Where(r => r.BatchId.HasValue)
            .MaxAsync(r => (int?)r.BatchId, ct) ?? 0;
        var batchId = maxBatchId + 1;

        // Create all DB rows upfront so the frontend can render cells as
        // they complete. Each run gets its own GUID so Python callbacks
        // land on the correct row.
        var childRuns = new List<(int RunId, string RunGuid, string FixtureKey)>();
        foreach (var fixtureKey in request.FixtureKeys)
        {
            var runGuid = Guid.NewGuid().ToString();
            // Fixtures are loaded on the Python side; use a stable
            // key-derived hash so re-runs can detect drift.
            var sourceHash = CryptoUtility.ComputeSha256($"fixture:{fixtureKey}");

            var row = new ModelComparisonRun
            {
                RunGuid = runGuid,
                CreatedByUserId = userId,
                SourceType = "fixture",
                FixtureKey = fixtureKey,
                TemplateKey = request.TemplateKey,
                SourceHash = sourceHash,
                Notes = request.Notes,
                BatchId = batchId,
                Status = ModelComparisonRunStatus.Running,
            };
            await _runRepo.CreateAsync(row, ct);
            childRuns.Add((row.Id, row.RunGuid, fixtureKey));
        }

        // Fire ONE Python subprocess that iterates all fixtures. This
        // respects the pipeline mutex — spawning N subprocesses from
        // here would 409 on child 2+.
        _ = ForwardBatchToPythonAsync(batchId, childRuns, request, ct);

        _ = _broadcaster.BatchStartedAsync(
            batchId, childRuns.Count, request.FixtureKeys, request.Models.Count, ct);

        return new ModelLabBatchStartResponseDto
        {
            BatchId = batchId,
            TotalRuns = childRuns.Count,
            RunIds = childRuns.Select(r => r.RunId).ToList(),
            Message = $"Batch {batchId} started: {childRuns.Count} fixtures × {request.Models.Count} models",
        };
    }

    public async Task<ModelLabBatchDto?> GetBatchAsync(int batchId, CancellationToken ct = default)
    {
        var runs = await _context.ModelComparisonRuns
            .AsNoTracking()
            .Where(r => r.BatchId == batchId)
            .Include(r => r.Results)
                .ThenInclude(res => res.LlmUsageRecord)
            .ToListAsync(ct);

        if (runs.Count == 0) return null;

        var fixtureKeys = runs.Select(r => r.FixtureKey ?? "").Distinct().OrderBy(k => k).ToList();
        var modelIds = runs.SelectMany(r => r.Results).Select(x => x.ModelId).Distinct().OrderBy(m => m).ToList();

        var cells = new List<ModelLabBatchCellDto>();
        foreach (var run in runs)
        {
            foreach (var res in run.Results)
            {
                cells.Add(new ModelLabBatchCellDto
                {
                    FixtureKey = run.FixtureKey ?? "",
                    ModelId = res.ModelId,
                    RunId = run.Id,
                    ResultId = res.Id,
                    Status = res.Error != null ? "failed" : "complete",
                    WeightedAccuracyPct = res.WeightedAccuracyPct,
                    CriticalAccuracyPct = res.CriticalAccuracyPct,
                    CompletenessPct = res.CompletenessPct,
                    LatencyMs = res.DurationMs,
                    CostUsd = res.LlmUsageRecord?.TotalCost,
                });
            }
        }

        return new ModelLabBatchDto
        {
            BatchId = batchId,
            CreatedAt = runs.Min(r => r.CreatedAt),
            TemplateKey = runs.First().TemplateKey,
            FixtureKeys = fixtureKeys,
            ModelIds = modelIds,
            Cells = cells,
            CompletedRuns = runs.Count(r => r.Status == ModelComparisonRunStatus.Complete),
            TotalRuns = runs.Count,
        };
    }

    private async Task ForwardBatchToPythonAsync(
        int batchId,
        List<(int RunId, string RunGuid, string FixtureKey)> runs,
        ModelLabBatchRequestDto request,
        CancellationToken ct)
    {
        try
        {
            var payload = new
            {
                batch_id = batchId,
                runs = runs.Select(r => new
                {
                    run_id = r.RunGuid,
                    fixture_key = r.FixtureKey,
                }).ToList(),
                models = request.Models.Select(m => new
                {
                    provider_id = m.ProviderId,
                    model_id = m.ModelId,
                    server_id = m.ServerId,
                    label = m.Label,
                }).ToList(),
                template_key = request.TemplateKey,
            };

            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(30));
            var body = new StringContent(
                JsonSerializer.Serialize(payload, ModelLabMapping.JsonOpts),
                Encoding.UTF8, "application/json");

            var response = await client.PostAsync(
                _pythonClient.BuildUrl("/api/v1/fixtures/model-lab/batch"),
                body, ct);

            if (!response.IsSuccessStatusCode)
            {
                var errText = await response.Content.ReadAsStringAsync(ct);
                _logger.LogWarning("Python /model-lab/batch returned {Status}: {Body}",
                    response.StatusCode, errText);
            }
        }
        catch (Exception exc)
        {
            _logger.LogError(exc, "Failed to forward Model Lab batch {BatchId} to Python", batchId);
        }
    }
}
