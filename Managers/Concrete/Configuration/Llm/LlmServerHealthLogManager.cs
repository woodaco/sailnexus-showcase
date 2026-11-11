// ILlmServerHealthLogManager implementation extracted from the
// ConfigurationManager god-class as part of T-0688 (Wave F sub-slice 1).
// Body identical to the original ConfigurationManager.LlmLogs.cs partial.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Configuration.Llm;

public sealed class LlmServerHealthLogManager : ILlmServerHealthLogManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<LlmServerHealthLogManager> _logger;

    public LlmServerHealthLogManager(
        SailboatNexusContext context,
        ILogger<LlmServerHealthLogManager> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<int> BatchInsertLlmServerHealthLogsAsync(List<CreateLlmServerHealthLogRequest> logs, CancellationToken cancellationToken = default)
    {
        if (logs == null || logs.Count == 0)
        {
            return 0;
        }

        // Get valid server IDs from database to prevent FK constraint violations
        // This is critical after database resets when old server IDs no longer exist
        var requestedServerIds = logs.Select(l => l.ServerId).Distinct().ToList();
        var validServerIds = await _context.LlmServers
            .Where(s => requestedServerIds.Contains(s.Id))
            .Select(s => s.Id)
            .ToHashSetAsync(cancellationToken);

        // Filter to only logs with valid server IDs (ServerId is NOT nullable, so we skip invalid ones)
        var validLogs = logs.Where(log => validServerIds.Contains(log.ServerId)).ToList();

        if (validLogs.Count == 0)
        {
            _logger.LogWarning("BatchInsertLlmServerHealthLogs: Skipped all {Count} logs - no valid server IDs found", logs.Count);
            return 0;
        }

        if (validLogs.Count < logs.Count)
        {
            _logger.LogWarning("BatchInsertLlmServerHealthLogs: Skipped {SkippedCount} logs with invalid server IDs",
                logs.Count - validLogs.Count);
        }

        var entities = validLogs.Select(log => new LlmServerHealthLog
        {
            ServerId = log.ServerId,
            Timestamp = DateTime.UtcNow,
            HealthStatus = (LlmServerHealthStatus)log.HealthStatus,
            CpuPercent = log.CpuPercent,
            MemoryPercent = log.MemoryPercent,
            GpuMemoryPercent = log.GpuMemoryPercent,
            QueueDepth = log.QueueDepth,
            ActiveRequests = log.ActiveRequests,
            LoadScore = log.LoadScore,
            ResponseTimeMs = log.ResponseTimeMs,
            SuccessRate = log.SuccessRate,
            LoadedModels = log.LoadedModels != null ? JsonSerializer.Serialize(log.LoadedModels) : null,
            IsModelLoading = log.IsModelLoading
        }).ToList();

        await _context.LlmServerHealthLogs.AddRangeAsync(entities, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogDebug("Batch inserted {Count} LLM server health logs", entities.Count);

        return entities.Count;
    }

    public async Task<List<LlmServerHealthLog>> GetServerHealthHistoryAsync(int serverId, DateTime startDate, DateTime endDate, int limit, CancellationToken cancellationToken = default)
    {
        limit = Math.Min(limit, 10000);

        return await _context.LlmServerHealthLogs
            .Include(l => l.Server)
            .Where(l => l.ServerId == serverId)
            .Where(l => l.Timestamp >= startDate && l.Timestamp <= endDate)
            .OrderByDescending(l => l.Timestamp)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> CleanupOldHealthLogsAsync(int retentionDays, CancellationToken cancellationToken = default)
    {
        retentionDays = Math.Max(retentionDays, 1);
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

        var deleted = await _context.LlmServerHealthLogs
            .Where(l => l.Timestamp < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        _logger.LogInformation("Deleted {Count} LLM server health logs older than {Days} days", deleted, retentionDays);

        return deleted;
    }
}
