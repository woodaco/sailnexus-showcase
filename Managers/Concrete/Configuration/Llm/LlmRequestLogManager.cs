// ILlmRequestLogManager implementation extracted from the
// ConfigurationManager god-class as part of T-0688 (Wave F sub-slice 1).
// Body identical to the original ConfigurationManager.LlmLogs.cs partial.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Configuration.Llm;

public sealed class LlmRequestLogManager : ILlmRequestLogManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<LlmRequestLogManager> _logger;

    public LlmRequestLogManager(
        SailboatNexusContext context,
        ILogger<LlmRequestLogManager> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<LlmRequestLogPagedResponse> GetLlmRequestLogsAsync(LlmRequestLogQueryParams query, CancellationToken cancellationToken = default)
    {
        var logsQuery = _context.LlmRequestLogs
            .Include(l => l.Server)
            .AsQueryable();

        // Apply filters
        if (query.ServerId.HasValue)
            logsQuery = logsQuery.Where(l => l.ServerId == query.ServerId.Value);

        if (!string.IsNullOrEmpty(query.Model))
            logsQuery = logsQuery.Where(l => l.Model == query.Model);

        if (!string.IsNullOrEmpty(query.OperationType))
            logsQuery = logsQuery.Where(l => l.OperationType == query.OperationType);

        if (query.Success.HasValue)
            logsQuery = logsQuery.Where(l => l.Success == query.Success.Value);

        if (!string.IsNullOrEmpty(query.ErrorCode))
            logsQuery = logsQuery.Where(l => l.ErrorCode == query.ErrorCode);

        if (query.StartDate.HasValue)
            logsQuery = logsQuery.Where(l => l.RequestTimestamp >= query.StartDate.Value);

        if (query.EndDate.HasValue)
            logsQuery = logsQuery.Where(l => l.RequestTimestamp <= query.EndDate.Value);

        var totalCount = await logsQuery.CountAsync(cancellationToken);

        // Apply sorting
        logsQuery = query.SortBy?.ToLower() switch
        {
            "model" => query.SortDescending
                ? logsQuery.OrderByDescending(l => l.Model)
                : logsQuery.OrderBy(l => l.Model),
            "server" => query.SortDescending
                ? logsQuery.OrderByDescending(l => l.ServerName)
                : logsQuery.OrderBy(l => l.ServerName),
            "duration" => query.SortDescending
                ? logsQuery.OrderByDescending(l => l.TotalDurationMs)
                : logsQuery.OrderBy(l => l.TotalDurationMs),
            "tokens" => query.SortDescending
                ? logsQuery.OrderByDescending(l => l.TotalTokens)
                : logsQuery.OrderBy(l => l.TotalTokens),
            _ => query.SortDescending
                ? logsQuery.OrderByDescending(l => l.RequestTimestamp)
                : logsQuery.OrderBy(l => l.RequestTimestamp)
        };

        // Apply pagination
        var logs = await logsQuery
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new LlmRequestLogPagedResponse
        {
            Items = logs.Select(MapToSummaryDto).ToList(),
            TotalCount = totalCount,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / query.PageSize)
        };
    }

    public async Task<LlmRequestLog?> GetLlmRequestLogAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _context.LlmRequestLogs
            .Include(l => l.Server)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
    }

    public async Task<List<LlmRequestLog>> GetRecentLlmRequestLogsAsync(int count, CancellationToken cancellationToken = default)
    {
        count = Math.Min(count, 500);

        return await _context.LlmRequestLogs
            .Include(l => l.Server)
            .OrderByDescending(l => l.RequestTimestamp)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> BatchInsertLlmRequestLogsAsync(List<CreateLlmRequestLogRequest> logs, CancellationToken cancellationToken = default)
    {
        if (logs == null || logs.Count == 0)
        {
            return 0;
        }

        // UPSERT semantics: when the Python audit POST arrives after the
        // .NET activity-stream consumer has already created a skeleton
        // row (it carries Caller / CorrelationId / WorkerAttemptCount
        // but NOT FullPrompt / FullResponse / SystemPrompt — those only
        // exist on the Python side), we must MERGE the Python payload
        // into the existing row rather than skip it. The previous
        // skip-on-duplicate path silently dropped the rich audit fields,
        // leaving rows with OperationType="generate" defaults and empty
        // prompt/response columns even though Python had the data.
        var incomingRequestIds = logs
            .Select(l => Guid.TryParse(l.RequestId, out var guid) ? guid : (Guid?)null)
            .Where(g => g.HasValue)
            .Select(g => g!.Value)
            .ToList();

        var existingByRequestId = new Dictionary<Guid, LlmRequestLog>();
        if (incomingRequestIds.Any())
        {
            var existingRows = await _context.LlmRequestLogs
                .Where(l => incomingRequestIds.Contains(l.RequestId))
                .ToListAsync(cancellationToken);
            existingByRequestId = existingRows.ToDictionary(r => r.RequestId);

            if (existingByRequestId.Count > 0)
            {
                _logger.LogDebug(
                    "Found {Count} existing LLM request log rows — merging Python audit payload",
                    existingByRequestId.Count);
            }
        }

        var serverIds = logs
            .Where(l => l.ServerId.HasValue)
            .Select(l => l.ServerId!.Value)
            .Distinct()
            .ToList();

        var serverNames = new Dictionary<int, string>();
        if (serverIds.Any())
        {
            serverNames = await _context.LlmServers
                .Where(s => serverIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);
        }

        var added = 0;
        var merged = 0;

        foreach (var log in logs)
        {
            // Only set ServerId if the server actually exists in the database
            // This prevents FK constraint violations after database resets
            var validServerId = log.ServerId.HasValue && serverNames.ContainsKey(log.ServerId.Value)
                ? log.ServerId
                : null;
            var resolvedServerName = validServerId.HasValue && serverNames.TryGetValue(validServerId.Value, out var name)
                ? name
                : log.ServerName;
            var parsedRequestId = Guid.TryParse(log.RequestId, out var guid) ? guid : Guid.NewGuid();

            if (existingByRequestId.TryGetValue(parsedRequestId, out var existing))
            {
                MergePythonAuditIntoExistingRow(existing, log, validServerId, resolvedServerName);
                merged++;
                continue;
            }

            var entity = new LlmRequestLog
            {
                RequestId = parsedRequestId,
                ServerId = validServerId,
                ServerUrl = log.ServerUrl ?? string.Empty,
                ServerName = resolvedServerName,
                RequestTimestamp = log.Timestamp ?? DateTime.UtcNow,
                Model = log.Model ?? "unknown",
                OperationType = log.OperationType ?? "generate",
                PromptHash = !string.IsNullOrEmpty(log.Prompt) ? CryptoUtility.ComputeSha256(log.Prompt) : null,
                PromptPreview = TruncateString(log.Prompt, 500),
                FullPrompt = log.Prompt,
                SystemPrompt = log.SystemPrompt,
                Temperature = log.Temperature,
                TopK = log.TopK,
                TopP = log.TopP,
                MaxTokens = log.MaxTokens,
                ContextWindowSize = log.ContextWindowSize,
                ResponsePreview = TruncateString(log.Response, 500),
                FullResponse = log.Response,
                ResponseTimestamp = log.Success && !string.IsNullOrEmpty(log.Response) ? DateTime.UtcNow : null,
                PromptTokens = log.PromptTokens,
                CompletionTokens = log.CompletionTokens,
                ThinkingTokens = log.ThinkingTokens,
                OutputTokens = log.OutputTokens,
                TotalTokens = (log.PromptTokens ?? 0) + (log.CompletionTokens ?? 0),
                QueueWaitMs = log.QueueWaitMs,
                GenerationMs = log.GenerationMs,
                TotalDurationMs = log.TotalDurationMs,
                LlmTotalDurationNs = log.LlmTotalDurationNs,
                Success = log.Success,
                ErrorMessage = log.ErrorMessage,
                ErrorCode = log.ErrorCode,
                RetryAttempt = log.RetryAttempt,
                TriedServers = log.TriedServers != null ? JsonSerializer.Serialize(log.TriedServers) : null,
                TimeoutPhase = log.TimeoutPhase,
                ElapsedBeforeTimeoutMs = log.ElapsedBeforeTimeoutMs,
                ConfiguredTimeoutMs = log.ConfiguredTimeoutMs,
                ModelLoadingStatus = log.ModelLoadingStatus,
                ServerState = log.ServerState,
                PromptSizeChars = log.PromptSizeChars,
                ErrorDetails = TruncateString(log.ErrorDetails, 2000)
            };

            _context.LlmRequestLogs.Add(entity);
            added++;
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogDebug(
            "LLM request log batch: {Added} inserted, {Merged} merged into existing rows",
            added, merged);

        return added + merged;
    }

    private static void MergePythonAuditIntoExistingRow(
        LlmRequestLog existing,
        CreateLlmRequestLogRequest log,
        int? validServerId,
        string? resolvedServerName)
    {
        // The .NET activity-stream consumer's CREATE branch fills the
        // row's audit-trail columns (RequestTimestamp, ServerId,
        // OperationType from the terminal-event payload, CorrelationId,
        // Caller, WorkerAttemptCount, plus a best-effort ResponsePreview).
        // Python's POST owns the rich text fields (FullPrompt,
        // FullResponse, SystemPrompt, PromptHash) and the per-request
        // diagnostics (TimeoutPhase, ErrorDetails, …). Merge policy:
        //  * Never overwrite a non-empty Caller / CorrelationId — the
        //    stream consumer's value is authoritative for those.
        //  * Always overwrite OperationType with Python's value when
        //    present, because the stream-consumer default ("generate")
        //    is a fallback when its payload lacked ``op`` — Python has
        //    the canonical caller-supplied label.
        //  * Coalesce nullable scalars: prefer non-null over null.

        if (validServerId.HasValue)
        {
            existing.ServerId = validServerId;
        }
        if (!string.IsNullOrEmpty(resolvedServerName))
        {
            existing.ServerName = resolvedServerName;
        }
        else if (!string.IsNullOrEmpty(log.ServerName) && string.IsNullOrEmpty(existing.ServerName))
        {
            existing.ServerName = log.ServerName;
        }
        if (!string.IsNullOrEmpty(log.ServerUrl) && string.IsNullOrEmpty(existing.ServerUrl))
        {
            existing.ServerUrl = log.ServerUrl;
        }

        if (!string.IsNullOrEmpty(log.OperationType))
        {
            existing.OperationType = log.OperationType;
        }
        if (!string.IsNullOrEmpty(log.Model) && (string.IsNullOrEmpty(existing.Model) || existing.Model == "unknown"))
        {
            existing.Model = log.Model;
        }

        if (!string.IsNullOrEmpty(log.Prompt))
        {
            existing.FullPrompt = log.Prompt;
            existing.PromptPreview = TruncateString(log.Prompt, 500);
            existing.PromptHash = CryptoUtility.ComputeSha256(log.Prompt);
        }
        if (!string.IsNullOrEmpty(log.SystemPrompt))
        {
            existing.SystemPrompt = log.SystemPrompt;
        }
        if (!string.IsNullOrEmpty(log.Response))
        {
            existing.FullResponse = log.Response;
            existing.ResponsePreview = TruncateString(log.Response, 500);
            if (log.Success && existing.ResponseTimestamp is null)
            {
                existing.ResponseTimestamp = DateTime.UtcNow;
            }
        }

        existing.Temperature ??= log.Temperature;
        existing.TopK ??= log.TopK;
        existing.TopP ??= log.TopP;
        existing.MaxTokens ??= log.MaxTokens;
        existing.ContextWindowSize ??= log.ContextWindowSize;
        existing.PromptTokens ??= log.PromptTokens;
        existing.CompletionTokens ??= log.CompletionTokens;
        existing.ThinkingTokens ??= log.ThinkingTokens;
        existing.OutputTokens ??= log.OutputTokens;
        if ((log.PromptTokens ?? 0) + (log.CompletionTokens ?? 0) > 0 && existing.TotalTokens == 0)
        {
            existing.TotalTokens = (log.PromptTokens ?? 0) + (log.CompletionTokens ?? 0);
        }
        existing.QueueWaitMs ??= log.QueueWaitMs;
        existing.GenerationMs ??= log.GenerationMs;
        existing.TotalDurationMs ??= log.TotalDurationMs;
        existing.LlmTotalDurationNs ??= log.LlmTotalDurationNs;

        // Success: if either side reports failure, the row is failed.
        // Otherwise honor the Python value (it has the canonical view
        // of whether the caller's request succeeded end-to-end).
        if (!log.Success)
        {
            existing.Success = false;
        }
        if (!string.IsNullOrEmpty(log.ErrorMessage) && string.IsNullOrEmpty(existing.ErrorMessage))
        {
            existing.ErrorMessage = log.ErrorMessage;
        }
        if (!string.IsNullOrEmpty(log.ErrorCode) && string.IsNullOrEmpty(existing.ErrorCode))
        {
            existing.ErrorCode = log.ErrorCode;
        }
        if (log.RetryAttempt > existing.RetryAttempt)
        {
            existing.RetryAttempt = log.RetryAttempt;
        }
        if (log.TriedServers != null && string.IsNullOrEmpty(existing.TriedServers))
        {
            existing.TriedServers = JsonSerializer.Serialize(log.TriedServers);
        }
        if (!string.IsNullOrEmpty(log.TimeoutPhase) && string.IsNullOrEmpty(existing.TimeoutPhase))
        {
            existing.TimeoutPhase = log.TimeoutPhase;
        }
        existing.ElapsedBeforeTimeoutMs ??= log.ElapsedBeforeTimeoutMs;
        existing.ConfiguredTimeoutMs ??= log.ConfiguredTimeoutMs;
        if (!string.IsNullOrEmpty(log.ModelLoadingStatus) && string.IsNullOrEmpty(existing.ModelLoadingStatus))
        {
            existing.ModelLoadingStatus = log.ModelLoadingStatus;
        }
        if (!string.IsNullOrEmpty(log.ServerState) && string.IsNullOrEmpty(existing.ServerState))
        {
            existing.ServerState = log.ServerState;
        }
        existing.PromptSizeChars ??= log.PromptSizeChars;
        if (!string.IsNullOrEmpty(log.ErrorDetails) && string.IsNullOrEmpty(existing.ErrorDetails))
        {
            existing.ErrorDetails = TruncateString(log.ErrorDetails, 2000);
        }
    }

    public async Task<int> CleanupOldLlmRequestLogsAsync(int retentionDays, CancellationToken cancellationToken = default)
    {
        retentionDays = Math.Max(retentionDays, 1);
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

        var deleted = await _context.LlmRequestLogs
            .Where(l => l.RequestTimestamp < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        _logger.LogInformation("Deleted {Count} LLM request logs older than {Days} days", deleted, retentionDays);

        return deleted;
    }

    public async Task<int> ClearAllLlmRequestLogsAsync(CancellationToken cancellationToken = default)
    {
        var deleted = await _context.LlmRequestLogs.ExecuteDeleteAsync(cancellationToken);

        _logger.LogWarning("Cleared ALL {Count} LLM request logs (admin action)", deleted);

        return deleted;
    }

    public async Task<LlmOverallStatsDto> GetLlmOverallStatsAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        var logsQuery = _context.LlmRequestLogs
            .Where(l => l.RequestTimestamp >= startDate && l.RequestTimestamp <= endDate);

        var totalRequests = await logsQuery.CountAsync(cancellationToken);
        var successfulRequests = await logsQuery.CountAsync(l => l.Success, cancellationToken);
        var failedRequests = totalRequests - successfulRequests;

        var totalPromptTokens = await logsQuery.SumAsync(l => l.PromptTokens ?? 0, cancellationToken);
        var totalCompletionTokens = await logsQuery.SumAsync(l => l.CompletionTokens ?? 0, cancellationToken);
        var avgDurationMs = totalRequests > 0
            ? await logsQuery.AverageAsync(l => (double?)(l.TotalDurationMs ?? 0), cancellationToken) ?? 0
            : 0;

        // Server stats
        var serverStatsRaw = await logsQuery
            .GroupBy(l => new { l.ServerId, l.ServerName, l.ServerUrl })
            .Select(g => new
            {
                g.Key.ServerId,
                g.Key.ServerName,
                g.Key.ServerUrl,
                TotalRequests = g.Count(),
                SuccessfulRequests = g.Count(l => l.Success),
                FailedRequests = g.Count(l => !l.Success),
                TotalPromptTokens = g.Sum(l => l.PromptTokens ?? 0),
                TotalCompletionTokens = g.Sum(l => l.CompletionTokens ?? 0),
                SumDurationMs = g.Sum(l => (double?)(l.TotalDurationMs ?? 0)) ?? 0,
                SumQueueWaitMs = g.Sum(l => (double?)(l.QueueWaitMs ?? 0)) ?? 0,
                SumGenerationMs = g.Sum(l => (double?)(l.GenerationMs ?? 0)) ?? 0,
                MinDurationMs = g.Min(l => (double?)(l.TotalDurationMs ?? 0)) ?? 0,
                MaxDurationMs = g.Max(l => (double?)(l.TotalDurationMs ?? 0)) ?? 0
            })
            .ToListAsync(cancellationToken);

        var serverStats = serverStatsRaw.Select(s => new LlmServerStatsDto
        {
            ServerId = s.ServerId,
            ServerName = s.ServerName,
            ServerUrl = s.ServerUrl,
            TotalRequests = s.TotalRequests,
            SuccessfulRequests = s.SuccessfulRequests,
            FailedRequests = s.FailedRequests,
            TotalPromptTokens = s.TotalPromptTokens,
            TotalCompletionTokens = s.TotalCompletionTokens,
            AvgTotalDurationMs = s.TotalRequests > 0 ? s.SumDurationMs / s.TotalRequests : 0,
            AvgQueueWaitMs = s.TotalRequests > 0 ? s.SumQueueWaitMs / s.TotalRequests : 0,
            AvgGenerationMs = s.TotalRequests > 0 ? s.SumGenerationMs / s.TotalRequests : 0,
            MinDurationMs = s.MinDurationMs,
            MaxDurationMs = s.MaxDurationMs,
            SuccessRate = s.TotalRequests > 0 ? (double)s.SuccessfulRequests / s.TotalRequests * 100 : 0,
            AvgPromptTokens = s.TotalRequests > 0 ? (double)s.TotalPromptTokens / s.TotalRequests : 0,
            AvgCompletionTokens = s.TotalRequests > 0 ? (double)s.TotalCompletionTokens / s.TotalRequests : 0
        }).ToList();

        // Model stats
        var modelStatsRaw = await logsQuery
            .GroupBy(l => l.Model)
            .Select(g => new
            {
                Model = g.Key,
                RequestCount = g.Count(),
                TotalPromptTokens = g.Sum(l => l.PromptTokens ?? 0),
                TotalCompletionTokens = g.Sum(l => l.CompletionTokens ?? 0),
                SumDurationMs = g.Sum(l => (double?)(l.TotalDurationMs ?? 0)) ?? 0,
                SuccessCount = g.Count(l => l.Success)
            })
            .ToListAsync(cancellationToken);

        var modelStats = modelStatsRaw.ToDictionary(
            m => m.Model,
            m => new ModelUsageStats
            {
                Model = m.Model,
                RequestCount = m.RequestCount,
                TotalPromptTokens = m.TotalPromptTokens,
                TotalCompletionTokens = m.TotalCompletionTokens,
                AvgDurationMs = m.RequestCount > 0 ? m.SumDurationMs / m.RequestCount : 0,
                SuccessRate = m.RequestCount > 0 ? (double)m.SuccessCount / m.RequestCount * 100 : 0
            });

        // Error breakdown
        var errorStats = await logsQuery
            .Where(l => !l.Success && l.ErrorCode != null)
            .GroupBy(l => l.ErrorCode!)
            .Select(g => new { ErrorCode = g.Key, Count = g.Count() })
            .ToDictionaryAsync(e => e.ErrorCode, e => e.Count, cancellationToken);

        // Operation type breakdown
        var operationStats = await logsQuery
            .GroupBy(l => l.OperationType)
            .Select(g => new { OperationType = g.Key, Count = g.Count() })
            .ToDictionaryAsync(o => o.OperationType, o => o.Count, cancellationToken);

        return new LlmOverallStatsDto
        {
            TotalRequests = totalRequests,
            TotalSuccessful = successfulRequests,
            TotalFailed = failedRequests,
            OverallSuccessRate = totalRequests > 0 ? (double)successfulRequests / totalRequests * 100 : 0,
            TotalPromptTokens = totalPromptTokens,
            TotalCompletionTokens = totalCompletionTokens,
            AvgDurationMs = avgDurationMs,
            ActiveServers = serverStats.Count(s => s.TotalRequests > 0),
            ServerStats = serverStats,
            ModelStats = modelStats,
            ErrorsByCode = errorStats,
            RequestsByOperationType = operationStats
        };
    }

    public async Task<LlmServerStatsDto?> GetLlmServerStatsAsync(int serverId, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        var server = await _context.LlmServers.FindAsync(new object[] { serverId }, cancellationToken);
        if (server == null)
        {
            return null;
        }

        var logsQuery = _context.LlmRequestLogs
            .Where(l => l.ServerId == serverId)
            .Where(l => l.RequestTimestamp >= startDate && l.RequestTimestamp <= endDate);

        var totalRequests = await logsQuery.CountAsync(cancellationToken);

        if (totalRequests == 0)
        {
            return new LlmServerStatsDto
            {
                ServerId = serverId,
                ServerName = server.Name,
                ServerUrl = server.Url,
                TotalRequests = 0
            };
        }

        var rawStats = await logsQuery
            .GroupBy(l => 1)
            .Select(g => new
            {
                TotalRequests = g.Count(),
                SuccessfulRequests = g.Count(l => l.Success),
                TotalPromptTokens = g.Sum(l => l.PromptTokens ?? 0),
                TotalCompletionTokens = g.Sum(l => l.CompletionTokens ?? 0),
                SumQueueWaitMs = g.Sum(l => (double?)(l.QueueWaitMs ?? 0)) ?? 0,
                SumGenerationMs = g.Sum(l => (double?)(l.GenerationMs ?? 0)) ?? 0,
                SumTotalDurationMs = g.Sum(l => (double?)(l.TotalDurationMs ?? 0)) ?? 0,
                MinDurationMs = g.Min(l => (double?)(l.TotalDurationMs ?? 0)) ?? 0,
                MaxDurationMs = g.Max(l => (double?)(l.TotalDurationMs ?? 0)) ?? 0,
                OldestRequest = g.Min(l => l.RequestTimestamp),
                NewestRequest = g.Max(l => l.RequestTimestamp)
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (rawStats == null)
        {
            return new LlmServerStatsDto
            {
                ServerId = serverId,
                ServerName = server.Name,
                ServerUrl = server.Url,
                TotalRequests = 0
            };
        }

        var stats = new LlmServerStatsDto
        {
            ServerId = serverId,
            ServerName = server.Name,
            ServerUrl = server.Url,
            TotalRequests = rawStats.TotalRequests,
            SuccessfulRequests = rawStats.SuccessfulRequests,
            FailedRequests = rawStats.TotalRequests - rawStats.SuccessfulRequests,
            TotalPromptTokens = rawStats.TotalPromptTokens,
            TotalCompletionTokens = rawStats.TotalCompletionTokens,
            AvgQueueWaitMs = rawStats.TotalRequests > 0 ? rawStats.SumQueueWaitMs / rawStats.TotalRequests : 0,
            AvgGenerationMs = rawStats.TotalRequests > 0 ? rawStats.SumGenerationMs / rawStats.TotalRequests : 0,
            AvgTotalDurationMs = rawStats.TotalRequests > 0 ? rawStats.SumTotalDurationMs / rawStats.TotalRequests : 0,
            MinDurationMs = rawStats.MinDurationMs,
            MaxDurationMs = rawStats.MaxDurationMs,
            OldestRequest = rawStats.OldestRequest,
            NewestRequest = rawStats.NewestRequest,
            SuccessRate = rawStats.TotalRequests > 0 ? (double)rawStats.SuccessfulRequests / rawStats.TotalRequests * 100 : 0,
            AvgPromptTokens = rawStats.TotalRequests > 0 ? (double)rawStats.TotalPromptTokens / rawStats.TotalRequests : 0,
            AvgCompletionTokens = rawStats.TotalRequests > 0 ? (double)rawStats.TotalCompletionTokens / rawStats.TotalRequests : 0
        };

        // Error breakdown
        stats.ErrorsByCode = await logsQuery
            .Where(l => !l.Success && l.ErrorCode != null)
            .GroupBy(l => l.ErrorCode!)
            .Select(g => new { ErrorCode = g.Key, Count = g.Count() })
            .ToDictionaryAsync(e => e.ErrorCode, e => e.Count, cancellationToken);

        // Model breakdown
        var modelStatsRaw = await logsQuery
            .GroupBy(l => l.Model)
            .Select(g => new
            {
                Model = g.Key,
                RequestCount = g.Count(),
                TotalPromptTokens = g.Sum(l => l.PromptTokens ?? 0),
                TotalCompletionTokens = g.Sum(l => l.CompletionTokens ?? 0),
                SumDurationMs = g.Sum(l => (double?)(l.TotalDurationMs ?? 0)) ?? 0,
                SuccessCount = g.Count(l => l.Success)
            })
            .ToListAsync(cancellationToken);

        stats.ModelStats = modelStatsRaw.ToDictionary(
            m => m.Model,
            m => new ModelUsageStats
            {
                Model = m.Model,
                RequestCount = m.RequestCount,
                TotalPromptTokens = m.TotalPromptTokens,
                TotalCompletionTokens = m.TotalCompletionTokens,
                AvgDurationMs = m.RequestCount > 0 ? m.SumDurationMs / m.RequestCount : 0,
                SuccessRate = m.RequestCount > 0 ? (double)m.SuccessCount / m.RequestCount * 100 : 0
            });

        return stats;
    }

    public async Task<List<string>> GetDistinctLlmModelsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.LlmRequestLogs
            .Select(l => l.Model)
            .Distinct()
            .OrderBy(m => m)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<string>> GetDistinctLlmOperationTypesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.LlmRequestLogs
            .Select(l => l.OperationType)
            .Distinct()
            .OrderBy(t => t)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<string>> GetDistinctLlmErrorCodesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.LlmRequestLogs
            .Where(l => !l.Success && l.ErrorCode != null)
            .Select(l => l.ErrorCode!)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync(cancellationToken);
    }

    private static LlmRequestLogSummaryDto MapToSummaryDto(LlmRequestLog log)
    {
        return new LlmRequestLogSummaryDto
        {
            Id = log.Id,
            RequestId = log.RequestId.ToString(),
            ServerId = log.ServerId,
            ServerUrl = log.ServerUrl,
            ServerName = log.ServerName ?? log.Server?.Name,
            RequestTimestamp = log.RequestTimestamp,
            Model = log.Model,
            OperationType = log.OperationType,
            PromptPreview = log.PromptPreview,
            ResponsePreview = log.ResponsePreview,
            PromptTokens = log.PromptTokens,
            CompletionTokens = log.CompletionTokens,
            ThinkingTokens = log.ThinkingTokens,
            OutputTokens = log.OutputTokens,
            TotalDurationMs = log.TotalDurationMs,
            Success = log.Success,
            ErrorCode = log.ErrorCode,
            RetryAttempt = log.RetryAttempt,
            TimeoutPhase = log.TimeoutPhase,
            ElapsedBeforeTimeoutMs = log.ElapsedBeforeTimeoutMs,
            ModelLoadingStatus = log.ModelLoadingStatus,
            PromptSizeChars = log.PromptSizeChars,
            ErrorDetails = log.ErrorDetails
        };
    }

    private static string? TruncateString(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return value.Length <= maxLength
            ? value
            : value.Substring(0, maxLength);
    }
}
