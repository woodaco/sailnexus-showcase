using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.ModelLab;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ModelComparisonRunRepository : IModelComparisonRunRepository
{
    private readonly SailboatNexusContext _context;

    public ModelComparisonRunRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<ModelComparisonRun> CreateAsync(ModelComparisonRun run, CancellationToken ct = default)
    {
        _context.ModelComparisonRuns.Add(run);
        await _context.SaveChangesAsync(ct);
        return run;
    }

    public Task<ModelComparisonRun?> GetByIdAsync(int id, CancellationToken ct = default)
        => _context.ModelComparisonRuns.FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<ModelComparisonRun?> GetByGuidAsync(string runGuid, CancellationToken ct = default)
        => _context.ModelComparisonRuns.FirstOrDefaultAsync(r => r.RunGuid == runGuid, ct);

    public Task<ModelComparisonRun?> GetByIdWithResultsAsync(int id, CancellationToken ct = default)
        => _context.ModelComparisonRuns
            .Include(r => r.Results).ThenInclude(x => x.LlmProvider)
            .Include(r => r.Results).ThenInclude(x => x.LlmServer)
            .Include(r => r.Results).ThenInclude(x => x.LlmUsageRecord)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<ModelComparisonRun?> GetByGuidWithResultsAsync(string runGuid, CancellationToken ct = default)
        => _context.ModelComparisonRuns
            .Include(r => r.Results).ThenInclude(x => x.LlmProvider)
            .Include(r => r.Results).ThenInclude(x => x.LlmServer)
            .Include(r => r.Results).ThenInclude(x => x.LlmUsageRecord)
            .FirstOrDefaultAsync(r => r.RunGuid == runGuid, ct);

    public async Task<(List<ModelComparisonRun> Items, int Total)> ListAsync(
        int page,
        int pageSize,
        string? sourceType = null,
        string? templateKey = null,
        string? modelId = null,
        DateTime? createdAfter = null,
        CancellationToken ct = default)
    {
        IQueryable<ModelComparisonRun> q = _context.ModelComparisonRuns.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(sourceType))
            q = q.Where(r => r.SourceType == sourceType);
        if (!string.IsNullOrWhiteSpace(templateKey))
            q = q.Where(r => r.TemplateKey == templateKey);
        if (createdAfter.HasValue)
            q = q.Where(r => r.CreatedAt >= createdAfter.Value);
        if (!string.IsNullOrWhiteSpace(modelId))
            q = q.Where(r => r.Results.Any(res => res.ModelId == modelId));

        int total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(r => r.CreatedAt)
            .Skip(Math.Max(0, (page - 1) * pageSize))
            .Take(Math.Clamp(pageSize, 1, 200))
            .Include(r => r.Results)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task UpdateStatusAsync(int id, ModelComparisonRunStatus status, int? durationMs = null, CancellationToken ct = default)
    {
        var run = await _context.ModelComparisonRuns.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (run == null) return;
        run.Status = status;
        if (durationMs.HasValue) run.DurationMs = durationMs;
        await _context.SaveChangesAsync(ct);
    }

    public async Task SaveResultsAsync(
        int runId,
        IEnumerable<ModelComparisonResult> results,
        string? warningsJson = null,
        string? winnersJson = null,
        CancellationToken ct = default)
    {
        var run = await _context.ModelComparisonRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run == null) throw new InvalidOperationException($"Run {runId} not found");

        var ordinal = 0;
        foreach (var r in results)
        {
            r.RunId = runId;
            r.Ordinal = ordinal++;
            _context.ModelComparisonResults.Add(r);
        }
        if (warningsJson != null) run.WarningsJson = warningsJson;
        if (winnersJson != null) run.WinnersJson = winnersJson;
        run.Status = ModelComparisonRunStatus.Complete;
        await _context.SaveChangesAsync(ct);
    }

    public async Task<List<(string ModelId, int? ProviderId, int RunCount, decimal AvgAccuracy, decimal AvgCriticalAccuracy, decimal AvgCompleteness, decimal AvgLatencyMs, decimal AvgCostUsd)>>
        GetLeaderboardAsync(string? templateKey = null, int minRuns = 1, CancellationToken ct = default)
    {
        // Join through LlmUsageRecord for token + cost averages — those
        // fields are no longer denormalized onto ModelComparisonResult.
        IQueryable<ModelComparisonResult> q = _context.ModelComparisonResults
            .AsNoTracking()
            .Include(r => r.Run)
            .Include(r => r.LlmUsageRecord)
            .Where(r => r.Run.Status == ModelComparisonRunStatus.Complete && r.Error == null);

        if (!string.IsNullOrWhiteSpace(templateKey))
            q = q.Where(r => r.Run.TemplateKey == templateKey);

        var grouped = await q
            .GroupBy(r => new { r.ModelId, r.LlmProviderId })
            .Select(g => new
            {
                ModelId = g.Key.ModelId,
                ProviderId = g.Key.LlmProviderId,
                RunCount = g.Count(),
                AvgAccuracy = g.Average(x => (decimal?)x.WeightedAccuracyPct) ?? 0m,
                AvgCriticalAccuracy = g.Average(x => (decimal?)x.CriticalAccuracyPct) ?? 0m,
                AvgCompleteness = g.Average(x => (decimal?)x.CompletenessPct) ?? 0m,
                AvgLatencyMs = g.Average(x => (decimal?)x.DurationMs) ?? 0m,
                AvgCostUsd = g.Where(x => x.LlmUsageRecord != null)
                              .Average(x => (decimal?)x.LlmUsageRecord!.TotalCost) ?? 0m,
            })
            .Where(x => x.RunCount >= minRuns)
            .OrderByDescending(x => x.AvgAccuracy)
            .ToListAsync(ct);

        return grouped.Select(x => (x.ModelId, x.ProviderId, x.RunCount, x.AvgAccuracy, x.AvgCriticalAccuracy, x.AvgCompleteness, x.AvgLatencyMs, x.AvgCostUsd)).ToList();
    }
}
