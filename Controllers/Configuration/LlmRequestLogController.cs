using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Filters;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;
using System.Text.Json;

using SailNexus.Infrastructure;
namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmRequestLogController : ApiControllerBase
{
    private readonly ILlmRequestLogManager _requestLogs;
    private readonly ILlmServerHealthLogManager _serverHealthLogs;
    private readonly ILogger<LlmRequestLogController> _logger;

    public LlmRequestLogController(
        ILlmRequestLogManager requestLogs,
        ILlmServerHealthLogManager serverHealthLogs,
        ILogger<LlmRequestLogController> logger)
    {
        _requestLogs = requestLogs;
        _serverHealthLogs = serverHealthLogs;
        _logger = logger;
    }


    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<LlmRequestLogPagedResponse>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmRequestLogPagedResponse>>> GetLogs([FromQuery] LlmRequestLogQueryParams query, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _requestLogs.GetLlmRequestLogsAsync(query, cancellationToken);
            return Ok(ApiResponse<LlmRequestLogPagedResponse>.Ok(response));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving LLM request logs");
            return StatusCode(500, ApiResponse<LlmRequestLogPagedResponse>.InternalError("Failed to retrieve request logs"));
        }
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(ApiResponse<LlmRequestLogDto>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmRequestLogDto>>> GetLog(long id, CancellationToken cancellationToken = default)
    {
        try
        {
            var log = await _requestLogs.GetLlmRequestLogAsync(id, cancellationToken);

            if (log == null)
            {
                return NotFound(ApiResponse<LlmRequestLogDto>.NotFound($"Request log {id} not found"));
            }

            return Ok(ApiResponse<LlmRequestLogDto>.Ok(MapToDto(log)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving request log {Id}", id);
            return StatusCode(500, ApiResponse<LlmRequestLogDto>.InternalError("Failed to retrieve request log"));
        }
    }

    [HttpGet("recent")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LlmRequestLogSummaryDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<PagedResult<LlmRequestLogSummaryDto>>>> GetRecentLogs(
        [FromQuery] int count = 100,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try
        {
            count = Math.Min(count, 500); // Cap source fetch at 500
            var logs = await _requestLogs.GetRecentLlmRequestLogsAsync(count, cancellationToken);
            var paged = logs.Select(MapToSummaryDto).ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<LlmRequestLogSummaryDto>>.Ok(paged));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving recent request logs");
            return StatusCode(500, ApiResponse<PagedResult<LlmRequestLogSummaryDto>>.InternalError("Failed to retrieve recent logs"));
        }
    }

    [HttpPost("batch")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(500)]
    public async Task<IActionResult> BatchInsertLogs(
        [FromBody] BatchCreateLlmRequestLogsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (request.Logs == null || request.Logs.Count == 0)
            {
                return BadRequest(new { error = "No logs provided" });
            }

            var inserted = await _requestLogs.BatchInsertLlmRequestLogsAsync(request.Logs, cancellationToken);

            _logger.LogDebug("Batch inserted {Count} LLM request logs", inserted);

            // Note: live broadcast removed — the Helm LlmActivityHub fans out per-request
            // lifecycle events from the llm:activity Redis stream in real time, so polling
            // this batch endpoint for fresh activity is no longer needed by the UI.

            return Ok(ApiResponse<BatchInsertResponse>.Ok(new BatchInsertResponse(inserted)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error batch inserting {Count} LLM request logs", request?.Logs?.Count ?? 0);
            return StatusCode(500, new
            {
                error = "Failed to insert request logs",
                detail = "An internal error occurred."
            });
        }
    }

    [HttpDelete("cleanup")]
    [ProducesResponseType(typeof(ApiResponse<CleanupLogsResponse>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<CleanupLogsResponse>>> CleanupOldLogs([FromQuery] int retentionDays = 30, CancellationToken cancellationToken = default)
    {
        try
        {
            retentionDays = Math.Max(retentionDays, 1); // Minimum 1 day
            var deleted = await _requestLogs.CleanupOldLlmRequestLogsAsync(retentionDays, cancellationToken);
            var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

            _logger.LogInformation("Deleted {Count} LLM request logs older than {Days} days", deleted, retentionDays);

            return Ok(ApiResponse<CleanupLogsResponse>.Ok(new CleanupLogsResponse(deleted, retentionDays, cutoff)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up old request logs");
            return StatusCode(500, ApiResponse<CleanupLogsResponse>.InternalError("Failed to cleanup old logs"));
        }
    }

    [HttpDelete("clear-all")]
    [ProducesResponseType(typeof(ApiResponse<ClearLogsResponse>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<ClearLogsResponse>>> ClearAllLogs(CancellationToken cancellationToken = default)
    {
        try
        {
            var deleted = await _requestLogs.ClearAllLlmRequestLogsAsync(cancellationToken);

            if (deleted == 0)
            {
                return Ok(ApiResponse<ClearLogsResponse>.Ok(new ClearLogsResponse(0, "No logs to delete")));
            }

            _logger.LogWarning("Cleared ALL {Count} LLM request logs (admin action)", deleted);

            return Ok(ApiResponse<ClearLogsResponse>.Ok(new ClearLogsResponse(deleted, $"Successfully deleted all {deleted} request logs")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing all request logs");
            return StatusCode(500, ApiResponse<ClearLogsResponse>.InternalError("Failed to clear all logs"));
        }
    }


    [HttpGet("stats")]
    [ProducesResponseType(typeof(ApiResponse<LlmOverallStatsDto>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmOverallStatsDto>>> GetOverallStats(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            startDate ??= DateTime.UtcNow.AddDays(-7);
            endDate ??= DateTime.UtcNow;

            var result = await _requestLogs.GetLlmOverallStatsAsync(startDate.Value, endDate.Value, cancellationToken);
            return Ok(ApiResponse<LlmOverallStatsDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving overall statistics");
            return StatusCode(500, ApiResponse<LlmOverallStatsDto>.InternalError("Failed to retrieve statistics"));
        }
    }

    [HttpGet("stats/{serverId:int}")]
    [ProducesResponseType(typeof(ApiResponse<LlmServerStatsDto>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmServerStatsDto>>> GetServerStats(
        int serverId,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            startDate ??= DateTime.UtcNow.AddDays(-7);
            endDate ??= DateTime.UtcNow;

            var stats = await _requestLogs.GetLlmServerStatsAsync(serverId, startDate.Value, endDate.Value, cancellationToken);

            if (stats == null)
            {
                return NotFound(ApiResponse<LlmServerStatsDto>.NotFound($"Server {serverId} not found"));
            }

            return Ok(ApiResponse<LlmServerStatsDto>.Ok(stats));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving server {ServerId} statistics", serverId);
            return StatusCode(500, ApiResponse<LlmServerStatsDto>.InternalError("Failed to retrieve server statistics"));
        }
    }

    [HttpGet("models")]
    [ProducesResponseType(typeof(ApiResponse<List<string>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<List<string>>>> GetDistinctModels(CancellationToken cancellationToken = default)
    {
        try
        {
            var models = await _requestLogs.GetDistinctLlmModelsAsync(cancellationToken);
            return Ok(ApiResponse<List<string>>.Ok(models));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving distinct models");
            return StatusCode(500, ApiResponse<List<string>>.InternalError("Failed to retrieve models"));
        }
    }

    [HttpGet("operation-types")]
    [ProducesResponseType(typeof(ApiResponse<List<string>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<List<string>>>> GetDistinctOperationTypes(CancellationToken cancellationToken = default)
    {
        try
        {
            var types = await _requestLogs.GetDistinctLlmOperationTypesAsync(cancellationToken);
            return Ok(ApiResponse<List<string>>.Ok(types));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving distinct operation types");
            return StatusCode(500, ApiResponse<List<string>>.InternalError("Failed to retrieve operation types"));
        }
    }

    [HttpGet("error-codes")]
    [ProducesResponseType(typeof(ApiResponse<List<string>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<List<string>>>> GetDistinctErrorCodes(CancellationToken cancellationToken = default)
    {
        try
        {
            var codes = await _requestLogs.GetDistinctLlmErrorCodesAsync(cancellationToken);
            return Ok(ApiResponse<List<string>>.Ok(codes));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving distinct error codes");
            return StatusCode(500, ApiResponse<List<string>>.InternalError("Failed to retrieve error codes"));
        }
    }


    [HttpPost("health-logs/batch")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(500)]
    public async Task<IActionResult> BatchInsertHealthLogs(
        [FromBody] BatchCreateLlmServerHealthLogsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (request.Logs == null || request.Logs.Count == 0)
            {
                return BadRequest(new { error = "No logs provided" });
            }

            var inserted = await _serverHealthLogs.BatchInsertLlmServerHealthLogsAsync(request.Logs, cancellationToken);

            _logger.LogDebug("Batch inserted {Count} LLM server health logs", inserted);

            return Ok(ApiResponse<BatchInsertResponse>.Ok(new BatchInsertResponse(inserted)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error batch inserting LLM server health logs");
            return StatusCode(500, new { error = "Failed to insert health logs" });
        }
    }

    [HttpGet("health-logs/{serverId:int}")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LlmServerHealthLogDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<PagedResult<LlmServerHealthLogDto>>>> GetServerHealthHistory(
        int serverId,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] int limit = 1000,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            startDate ??= DateTime.UtcNow.AddDays(-1);
            endDate ??= DateTime.UtcNow;
            limit = Math.Min(limit, 10000);

            var logs = await _serverHealthLogs.GetServerHealthHistoryAsync(serverId, startDate.Value, endDate.Value, limit, cancellationToken);
            var paged = logs.Select(MapToHealthLogDto).ToPagedResult(page, pageSize);

            return Ok(ApiResponse<PagedResult<LlmServerHealthLogDto>>.Ok(paged));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving health history for server {ServerId}", serverId);
            return StatusCode(500, ApiResponse<PagedResult<LlmServerHealthLogDto>>.InternalError("Failed to retrieve health history"));
        }
    }

    [HttpDelete("health-logs/cleanup")]
    [ProducesResponseType(typeof(ApiResponse<CleanupLogsResponse>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<CleanupLogsResponse>>> CleanupOldHealthLogs([FromQuery] int retentionDays = 90, CancellationToken cancellationToken = default)
    {
        try
        {
            retentionDays = Math.Max(retentionDays, 1);
            var deleted = await _serverHealthLogs.CleanupOldHealthLogsAsync(retentionDays, cancellationToken);
            var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

            _logger.LogInformation("Deleted {Count} LLM server health logs older than {Days} days", deleted, retentionDays);

            return Ok(ApiResponse<CleanupLogsResponse>.Ok(new CleanupLogsResponse(deleted, retentionDays, cutoff)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up old health logs");
            return StatusCode(500, ApiResponse<CleanupLogsResponse>.InternalError("Failed to cleanup old health logs"));
        }
    }


    private static LlmRequestLogDto MapToDto(LlmRequestLog log)
    {
        return new LlmRequestLogDto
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
            FullPrompt = log.FullPrompt,
            SystemPrompt = log.SystemPrompt,
            Temperature = log.Temperature,
            TopK = log.TopK,
            TopP = log.TopP,
            MaxTokens = log.MaxTokens,
            ContextWindowSize = log.ContextWindowSize,
            ResponsePreview = log.ResponsePreview,
            FullResponse = log.FullResponse,
            ResponseTimestamp = log.ResponseTimestamp,
            PromptTokens = log.PromptTokens,
            CompletionTokens = log.CompletionTokens,
            TotalTokens = log.TotalTokens,
            QueueWaitMs = log.QueueWaitMs,
            GenerationMs = log.GenerationMs,
            TotalDurationMs = log.TotalDurationMs,
            Success = log.Success,
            ErrorMessage = log.ErrorMessage,
            ErrorCode = log.ErrorCode,
            RetryAttempt = log.RetryAttempt,
            TriedServers = !string.IsNullOrEmpty(log.TriedServers)
                ? JsonSerializer.Deserialize<List<string>>(log.TriedServers)
                : null,
            // Timeout diagnostics
            TimeoutPhase = log.TimeoutPhase,
            ElapsedBeforeTimeoutMs = log.ElapsedBeforeTimeoutMs,
            ConfiguredTimeoutMs = log.ConfiguredTimeoutMs,
            ModelLoadingStatus = log.ModelLoadingStatus,
            ServerState = log.ServerState,
            PromptSizeChars = log.PromptSizeChars,
            ErrorDetails = log.ErrorDetails
        };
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
            TotalDurationMs = log.TotalDurationMs,
            Success = log.Success,
            ErrorCode = log.ErrorCode,
            RetryAttempt = log.RetryAttempt,
            // Key diagnostic fields for quick error analysis
            TimeoutPhase = log.TimeoutPhase,
            ElapsedBeforeTimeoutMs = log.ElapsedBeforeTimeoutMs,
            ModelLoadingStatus = log.ModelLoadingStatus,
            PromptSizeChars = log.PromptSizeChars,
            ErrorDetails = log.ErrorDetails
        };
    }

    private static LlmServerHealthLogDto MapToHealthLogDto(LlmServerHealthLog log)
    {
        return new LlmServerHealthLogDto
        {
            Id = log.Id,
            ServerId = log.ServerId,
            ServerName = log.Server?.Name,
            Timestamp = log.Timestamp,
            HealthStatus = log.HealthStatus.ToString(),
            CpuPercent = log.CpuPercent,
            MemoryPercent = log.MemoryPercent,
            GpuMemoryPercent = log.GpuMemoryPercent,
            QueueDepth = log.QueueDepth,
            ActiveRequests = log.ActiveRequests,
            LoadScore = log.LoadScore,
            ResponseTimeMs = log.ResponseTimeMs,
            SuccessRate = log.SuccessRate,
            LoadedModels = !string.IsNullOrEmpty(log.LoadedModels)
                ? JsonSerializer.Deserialize<List<string>>(log.LoadedModels)
                : null,
            IsModelLoading = log.IsModelLoading
        };
    }

}

public record BatchInsertResponse(int Inserted);
public record CleanupLogsResponse(int Deleted, int RetentionDays, DateTime CutoffDate);
public record ClearLogsResponse(int Deleted, string Message);
