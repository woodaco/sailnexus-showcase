using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.ModelLab;
using SailNexus.Infrastructure;
using SailNexus.Models.ModelLab;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Integration;

namespace SailNexus.Services.ModelLab;

public class ModelLabRunService : IModelLabRunService
{
    private readonly IModelComparisonRunRepository _runRepo;
    private readonly SailboatNexusContext _context;
    private readonly IModelLabSourceService _sources;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IModelLabLiveBroadcaster _broadcaster;
    private readonly ILogger<ModelLabRunService> _logger;

    public ModelLabRunService(
        IModelComparisonRunRepository runRepo,
        SailboatNexusContext context,
        IModelLabSourceService sources,
        IPythonScraperHttpClient pythonClient,
        IModelLabLiveBroadcaster broadcaster,
        ILogger<ModelLabRunService> logger)
    {
        _runRepo = runRepo;
        _context = context;
        _sources = sources;
        _pythonClient = pythonClient;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public async Task<ModelLabRunStartResponseDto> StartRunAsync(
        ModelLabRunRequestDto request,
        string? userId,
        CancellationToken ct = default)
    {
        if (request.Models == null || request.Models.Count == 0)
            throw new ArgumentException("At least one model must be specified");
        if (request.Source == null)
            throw new ArgumentException("Source is required");

        var runGuid = Guid.NewGuid().ToString();

        // Resolve source HTML + hash it so we can detect drift on re-open
        var (html, url, sourceLabel) = await _sources.ResolveSourceAsync(request.Source, ct);
        if (string.IsNullOrEmpty(html))
            throw new InvalidOperationException("Could not load source HTML");

        var sourceHash = CryptoUtility.ComputeSha256(html);
        var groundTruthJson = request.GroundTruth != null
            ? JsonSerializer.Serialize(request.GroundTruth, ModelLabMapping.JsonOpts)
            : null;

        var run = new ModelComparisonRun
        {
            RunGuid = runGuid,
            CreatedByUserId = userId,
            SourceType = request.Source.SourceType,
            DomReplayCaptureId = request.Source.CaptureId,
            FixtureKey = request.Source.FixtureKey,
            TemplateKey = request.Source.TemplateKey,
            SourceHash = sourceHash,
            SourceUrl = url,
            GroundTruthJson = groundTruthJson,
            Notes = request.Notes,
            BatchId = request.BatchId,
            Status = ModelComparisonRunStatus.Running,
        };

        await _runRepo.CreateAsync(run, ct);

        // Broadcast run-started event via the shared live broadcaster
        _ = _broadcaster.RunStartedAsync(
            run.Id, run.RunGuid, request.Source, request.Models.Cast<object>(), ct);

        // Forward to Python service (fire-and-forget — Python streams back via callback)
        _ = ForwardToPythonAsync(runGuid, request, ct);

        return new ModelLabRunStartResponseDto
        {
            RunId = run.Id,
            RunGuid = run.RunGuid,
            Status = ModelLabMapping.ToWireStatus(run.Status),
            Message = $"Model Lab run started: {request.Models.Count} models against {sourceLabel}",
        };
    }

    public async Task<ModelLabRunDto?> GetRunAsync(int id, CancellationToken ct = default)
    {
        var run = await _runRepo.GetByIdWithResultsAsync(id, ct);
        return run == null ? null : ModelLabMapping.MapRun(run);
    }

    public async Task<ModelLabRunDto?> GetRunByGuidAsync(string runGuid, CancellationToken ct = default)
    {
        var run = await _runRepo.GetByGuidWithResultsAsync(runGuid, ct);
        return run == null ? null : ModelLabMapping.MapRun(run);
    }

    public async Task<PagedResult<ModelLabRunListDto>> ListRunsAsync(
        int page,
        int pageSize,
        string? sourceType,
        string? templateKey,
        string? modelId,
        DateTime? createdAfter,
        CancellationToken ct = default)
    {
        var (items, total) = await _runRepo.ListAsync(page, pageSize, sourceType, templateKey, modelId, createdAfter, ct);
        return PagedResult<ModelLabRunListDto>.Create(
            items.Select(ModelLabMapping.MapRunListItem).ToList(),
            total,
            page,
            pageSize);
    }

    public async Task<List<ModelLabLeaderboardRowDto>> GetLeaderboardAsync(
        string? templateKey,
        int minRuns,
        CancellationToken ct = default)
    {
        var rows = await _runRepo.GetLeaderboardAsync(templateKey, minRuns, ct);

        // Join provider names — small lookup
        var providerIds = rows.Where(r => r.ProviderId.HasValue).Select(r => r.ProviderId!.Value).Distinct().ToList();
        var providers = providerIds.Count > 0
            ? await _context.LlmProviders
                .AsNoTracking()
                .Where(p => providerIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, p => p.Name, ct)
            : new Dictionary<int, string>();

        return rows.Select(r => new ModelLabLeaderboardRowDto
        {
            ModelId = r.ModelId,
            ProviderId = r.ProviderId,
            ProviderName = r.ProviderId.HasValue && providers.TryGetValue(r.ProviderId.Value, out var name) ? name : null,
            RunCount = r.RunCount,
            AvgAccuracyPct = Math.Round(r.AvgAccuracy, 2),
            AvgCriticalAccuracyPct = Math.Round(r.AvgCriticalAccuracy, 2),
            AvgCompletenessPct = Math.Round(r.AvgCompleteness, 2),
            AvgLatencyMs = Math.Round(r.AvgLatencyMs, 2),
            AvgCostUsd = Math.Round(r.AvgCostUsd, 6),
            WeightedScore = Math.Round(r.AvgAccuracy, 2),
        }).ToList();
    }

    public async Task<bool> CancelRunAsync(int id, CancellationToken ct = default)
    {
        var run = await _runRepo.GetByIdAsync(id, ct);
        if (run == null || run.Status != ModelComparisonRunStatus.Running) return false;

        await _runRepo.UpdateStatusAsync(id, ModelComparisonRunStatus.Cancelled, ct: ct);

        try
        {
            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(10));
            await client.PostAsync(_pythonClient.BuildUrl("/api/v1/fixtures/cancel"),
                new StringContent("{}", Encoding.UTF8, "application/json"), ct);
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "Failed to forward cancel to Python for run {RunId}", id);
        }

        _ = _broadcaster.RunCompleteAsync(
            id, run.RunGuid, ModelLabMapping.ToWireStatus(ModelComparisonRunStatus.Cancelled), null, ct);
        return true;
    }

    private async Task ForwardToPythonAsync(
        string runGuid,
        ModelLabRunRequestDto request,
        CancellationToken ct)
    {
        try
        {
            var payload = new
            {
                run_id = runGuid,
                source = new
                {
                    source_type = request.Source.SourceType,
                    capture_id = request.Source.CaptureId,
                    fixture_key = request.Source.FixtureKey,
                    template_key = request.Source.TemplateKey,
                },
                models = request.Models.Select(m => new
                {
                    provider_id = m.ProviderId,
                    model_id = m.ModelId,
                    server_id = m.ServerId,
                    label = m.Label,
                }).ToList(),
                ground_truth = request.GroundTruth,
                notes = request.Notes,
            };

            using var client = _pythonClient.CreateClient(TimeSpan.FromSeconds(30));
            var body = new StringContent(
                JsonSerializer.Serialize(payload, ModelLabMapping.JsonOpts),
                Encoding.UTF8,
                "application/json");

            var response = await client.PostAsync(
                _pythonClient.BuildUrl("/api/v1/fixtures/model-lab/compare"),
                body, ct);

            if (!response.IsSuccessStatusCode)
            {
                var errText = await response.Content.ReadAsStringAsync(ct);
                _logger.LogWarning(
                    "Python /model-lab/compare returned {Status}: {Body}",
                    response.StatusCode, errText);
            }
        }
        catch (Exception exc)
        {
            _logger.LogError(exc, "Failed to forward Model Lab run {RunGuid} to Python", runGuid);
        }
    }
}
