// ILlmUsageRecordManager implementation extracted from the
// ConfigurationManager god-class as part of T-0688 (Wave F sub-slice 1).
// Body identical to the original ConfigurationManager.LlmLogs.cs partial.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Concrete.Configuration.Llm;

public sealed class LlmUsageRecordManager : ILlmUsageRecordManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<LlmUsageRecordManager> _logger;

    public LlmUsageRecordManager(
        SailboatNexusContext context,
        ILogger<LlmUsageRecordManager> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<LlmUsageRecord> RecordLlmUsageAsync(int providerId, string modelId, string operationType,
        int promptTokens, int completionTokens, long durationMs, bool success, string? errorMessage = null,
        string? requestId = null, int? userId = null, CancellationToken cancellationToken = default)
    {
        var provider = await _context.LlmProviders.FindAsync(providerId, cancellationToken);
        var model = await _context.LlmProviderModels
            .FirstOrDefaultAsync(m => m.ProviderId == providerId && m.ModelId == modelId, cancellationToken);

        // Get cost rates
        var inputCostPer1k = model?.InputCostPer1k ?? provider?.DefaultInputCostPer1k ?? 0m;
        var outputCostPer1k = model?.OutputCostPer1k ?? provider?.DefaultOutputCostPer1k ?? 0m;

        // Calculate costs
        var inputCost = (promptTokens / 1000m) * inputCostPer1k;
        var outputCost = (completionTokens / 1000m) * outputCostPer1k;

        var record = new LlmUsageRecord
        {
            ProviderId = providerId,
            ModelId = modelId,
            OperationType = operationType,
            PromptTokens = promptTokens,
            CompletionTokens = completionTokens,
            TotalTokens = promptTokens + completionTokens,
            InputCost = inputCost,
            OutputCost = outputCost,
            TotalCost = inputCost + outputCost,
            DurationMs = durationMs,
            Success = success,
            ErrorMessage = errorMessage,
            RequestId = requestId,
            UserId = userId,
            InputCostPer1kAtTime = inputCostPer1k,
            OutputCostPer1kAtTime = outputCostPer1k,
            CreatedAt = DateTime.UtcNow
        };

        _context.LlmUsageRecords.Add(record);
        await _context.SaveChangesAsync(cancellationToken);

        return record;
    }

    public async Task<(List<LlmUsageRecord> Records, int TotalCount)> GetLlmUsageRecordsAsync(
        int? providerId = null, string? modelId = null, int? userId = null,
        DateTime? startDate = null, DateTime? endDate = null,
        int skip = 0, int take = 50, CancellationToken cancellationToken = default)
    {
        var query = _context.LlmUsageRecords
            .Include(r => r.Provider)
            .AsQueryable();

        if (providerId.HasValue)
            query = query.Where(r => r.ProviderId == providerId.Value);
        if (!string.IsNullOrEmpty(modelId))
            query = query.Where(r => r.ModelId == modelId);
        if (userId.HasValue)
            query = query.Where(r => r.UserId == userId.Value);
        if (startDate.HasValue)
            query = query.Where(r => r.CreatedAt >= startDate.Value);
        if (endDate.HasValue)
            query = query.Where(r => r.CreatedAt <= endDate.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        var records = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return (records, totalCount);
    }

    public async Task<LlmUsageSummaryDto> GetLlmUsageSummaryAsync(DateTime startDate, DateTime endDate,
        int? providerId = null, int? userId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.LlmUsageRecords
            .Where(r => r.CreatedAt >= startDate && r.CreatedAt <= endDate);

        if (providerId.HasValue)
            query = query.Where(r => r.ProviderId == providerId.Value);
        if (userId.HasValue)
            query = query.Where(r => r.UserId == userId.Value);

        var records = await query.ToListAsync(cancellationToken);
        var providers = await _context.LlmProviders.ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        var summary = new LlmUsageSummaryDto
        {
            StartDate = startDate,
            EndDate = endDate,
            TotalRequests = records.Count,
            SuccessfulRequests = records.Count(r => r.Success),
            FailedRequests = records.Count(r => !r.Success),
            TotalPromptTokens = records.Sum(r => r.PromptTokens),
            TotalCompletionTokens = records.Sum(r => r.CompletionTokens),
            TotalTokens = records.Sum(r => r.TotalTokens),
            TotalInputCost = records.Sum(r => r.InputCost),
            TotalOutputCost = records.Sum(r => r.OutputCost),
            TotalCost = records.Sum(r => r.TotalCost),
            AverageDurationMs = records.Any() ? records.Average(r => r.DurationMs) : 0,
            ByProvider = records
                .GroupBy(r => r.ProviderId)
                .Select(g => new LlmUsageByProviderDto
                {
                    ProviderId = g.Key,
                    ProviderName = providers.GetValueOrDefault(g.Key, "Unknown"),
                    RequestCount = g.Count(),
                    TotalTokens = g.Sum(r => r.TotalTokens),
                    TotalCost = g.Sum(r => r.TotalCost)
                })
                .ToList(),
            ByModel = records
                .GroupBy(r => r.ModelId)
                .Select(g => new LlmUsageByModelDto
                {
                    ModelId = g.Key,
                    RequestCount = g.Count(),
                    TotalTokens = g.Sum(r => r.TotalTokens),
                    TotalCost = g.Sum(r => r.TotalCost)
                })
                .ToList(),
            ByOperation = records
                .GroupBy(r => r.OperationType)
                .Select(g => new LlmUsageByOperationDto
                {
                    OperationType = g.Key,
                    RequestCount = g.Count(),
                    TotalTokens = g.Sum(r => r.TotalTokens),
                    TotalCost = g.Sum(r => r.TotalCost)
                })
                .ToList()
        };

        return summary;
    }

    public async Task<int> CleanupOldLlmUsageRecordsAsync(int retentionDays)
    {
        retentionDays = Math.Max(retentionDays, 1);
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

        var deleted = await _context.LlmUsageRecords
            .Where(r => r.CreatedAt < cutoff)
            .ExecuteDeleteAsync();

        _logger.LogInformation("Deleted {Count} LLM request logs older than {Days} days", deleted, retentionDays);

        return deleted;
    }
}
