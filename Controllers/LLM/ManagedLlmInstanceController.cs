using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Configuration;
using SailNexus.Services.Llm.Managed;

namespace SailNexus.Controllers.Llm;

[ApiController]
[Route("api/llm/managed-instances")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ManagedLlmInstanceController : ApiControllerBase
{
    private readonly SailboatNexusContext _db;
    private readonly IManagedLlmInstanceManager _instances;
    private readonly IManagedLlmLifecycle _lifecycle;
    private readonly IManagedLlmKeyManager _keys;
    private readonly IManagedLlmHealthProbe _health;
    private readonly IDockerSetup _dockerSetup;
    private readonly IDockerLogsAndJobs _dockerLogs;
    private readonly IAdminAuditWriter _adminAuditWriter;
    private readonly ILogger<ManagedLlmInstanceController> _logger;
    private readonly ManagedLlmOptions _options;

    public ManagedLlmInstanceController(
        SailboatNexusContext db,
        IManagedLlmInstanceManager instances,
        IManagedLlmLifecycle lifecycle,
        IManagedLlmKeyManager keys,
        IManagedLlmHealthProbe health,
        IDockerSetup dockerSetup,
        IDockerLogsAndJobs dockerLogs,
        IAdminAuditWriter adminAuditWriter,
        IOptions<ManagedLlmOptions> options,
        ILogger<ManagedLlmInstanceController> logger)
    {
        _options = options.Value;
        _db = db;
        _instances = instances;
        _lifecycle = lifecycle;
        _keys = keys;
        _health = health;
        _dockerSetup = dockerSetup;
        _dockerLogs = dockerLogs;
        _adminAuditWriter = adminAuditWriter;
        _logger = logger;
    }

    private async Task AuditAsync(string action, int entityId, string? details = null, bool success = true, string? error = null)
    {
        var userId = GetCurrentUserId() ?? "system";
        var userEmail = User.FindFirst("email")?.Value ?? User.Identity?.Name ?? "unknown";
        await _adminAuditWriter.LogAdminActionAsync(
            userId: userId,
            userEmail: userEmail,
            action: action,
            entityType: "ManagedLlmInstance",
            entityId: entityId,
            details: details,
            ipAddress: GetClientIpAddress(),
            userAgent: Request.Headers.UserAgent.ToString(),
            isSuccessful: success,
            errorMessage: error);
    }

    [HttpGet("runtime-availability")]
    [ProducesResponseType(typeof(ApiResponse<RuntimeAvailabilityDto>), 200)]
    public async Task<ActionResult<ApiResponse<RuntimeAvailabilityDto>>> GetAvailability()
    {
        var available = await _dockerSetup.IsAvailableAsync(HttpContext.RequestAborted);
        return Ok(ApiResponse<RuntimeAvailabilityDto>.Ok(new RuntimeAvailabilityDto(available)));
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ManagedInstanceDto>>), 200)]
    public async Task<ActionResult<ApiResponse<PagedResult<ManagedInstanceDto>>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var instances = await _db.ManagedLlmInstances
            .AsNoTracking()
            .Include(i => i.LlmModelFile)
            .Include(i => i.MmprojModelFile)
            .Include(i => i.LlmServer)
            .OrderBy(i => i.Name)
            .ToListAsync();
        return Ok(ApiResponse<PagedResult<ManagedInstanceDto>>.Ok(instances.Select(ToDto).ToPagedResult(page, pageSize)));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ManagedInstanceDto>), 200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ApiResponse<ManagedInstanceDto>>> Get(int id)
    {
        var instance = await _db.ManagedLlmInstances
            .AsNoTracking()
            .Include(i => i.LlmModelFile)
            .Include(i => i.MmprojModelFile)
            .Include(i => i.LlmServer)
            .FirstOrDefaultAsync(i => i.Id == id);
        return instance is null
            ? NotFound(ApiResponse<ManagedInstanceDto>.NotFound($"Managed instance {id} not found."))
            : Ok(ApiResponse<ManagedInstanceDto>.Ok(ToDto(instance)));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<CreateInstanceResponseDto>), 201)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<ApiResponse<CreateInstanceResponseDto>>> Create([FromBody] CreateInstanceRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(ApiResponse<CreateInstanceResponseDto>.ValidationError("name is required"));
        if (request.HostPortRangeOverride is int p && (p < 1024 || p > 65535))
            return BadRequest(ApiResponse<CreateInstanceResponseDto>.ValidationError("port out of range"));

        var capabilities = ParseCapabilities(request.Capabilities);
        var variant = Enum.TryParse<LlmRuntimeVariant>(request.Variant, ignoreCase: true, out var v)
            ? v : LlmRuntimeVariant.Cpu;

        try
        {
            var instance = await _instances.CreateAsync(new ManagedInstanceCreateRequest(
                Name: request.Name.Trim(),
                ModelFileId: request.ModelFileId,
                Variant: variant,
                ContextSize: request.ContextSize > 0 ? request.ContextSize : 8192,
                Parallel: request.Parallel > 0 ? request.Parallel : 1,
                GpuLayers: request.GpuLayers,
                EmbeddingMode: request.EmbeddingMode,
                RerankerMode: request.RerankerMode,
                MainGpuIndex: request.MainGpuIndex,
                AdditionalArgs: request.AdditionalArgs,
                MemoryLimitBytes: request.MemoryLimitBytes,
                CpuLimit: request.CpuLimit,
                Capabilities: capabilities,
                CacheTypeK: ParseCache(request.CacheTypeK),
                CacheTypeV: ParseCache(request.CacheTypeV),
                FlashAttention: request.FlashAttention,
                Threads: request.Threads,
                ThreadsBatch: request.ThreadsBatch,
                BatchSize: request.BatchSize,
                UBatchSize: request.UBatchSize,
                TensorSplit: request.TensorSplit,
                UseMlock: request.UseMlock,
                NoMmap: request.NoMmap
            ), HttpContext.RequestAborted);

            var full = await _db.ManagedLlmInstances
                .Include(i => i.LlmModelFile)
                .Include(i => i.MmprojModelFile)
                .Include(i => i.LlmServer)
                .FirstAsync(i => i.Id == instance.Id);
            await AuditAsync("CreateManagedInstance", full.Id,
                details: $"name={full.Name}, variant={full.Variant}, model={full.LlmModelFile?.FileName}");
            // One-time plaintext API key reveal — UI shows a modal with copy
            // button and requires an acknowledgement before closing. After
            // this response the key is only retrievable via rotation.
            var response = new CreateInstanceResponseDto(
                Instance: ToDto(full),
                ApiKey: full.LlmServer?.ApiKey ?? string.Empty);
            return CreatedAtAction(nameof(Get), new { id = full.Id }, ApiResponse<CreateInstanceResponseDto>.Ok(response));
        }
        catch (InvalidOperationException exc)
        {
            return BadRequest(ApiResponse<CreateInstanceResponseDto>.ValidationError(exc.Message));
        }
    }

    [HttpPost("{id:int}/rotate-api-key")]
    [ProducesResponseType(typeof(ApiResponse<RotateApiKeyResponseDto>), 200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ApiResponse<RotateApiKeyResponseDto>>> RotateApiKey(int id)
    {
        try
        {
            var key = await _keys.RotateApiKeyAsync(id, HttpContext.RequestAborted);
            await AuditAsync("RotateManagedInstanceApiKey", id,
                details: "api key rotated; container restarted if running");
            return Ok(ApiResponse<RotateApiKeyResponseDto>.Ok(new RotateApiKeyResponseDto(id, key)));
        }
        catch (InvalidOperationException exc) when (exc.Message.Contains("not found"))
        {
            return NotFound(ApiResponse<RotateApiKeyResponseDto>.NotFound(exc.Message));
        }
        catch (InvalidOperationException exc)
        {
            return BadRequest(ApiResponse<RotateApiKeyResponseDto>.ValidationError(exc.Message));
        }
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<ManagedInstanceDto>), 200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ApiResponse<ManagedInstanceDto>>> Update(int id, [FromBody] UpdateInstanceRequest request)
    {
        try
        {
            var capabilities = ParseCapabilities(request.Capabilities);
            await _instances.UpdateAsync(id, new ManagedInstanceUpdateRequest(
                ContextSize: request.ContextSize,
                Parallel: request.Parallel,
                GpuLayers: request.GpuLayers,
                EmbeddingMode: request.EmbeddingMode,
                RerankerMode: request.RerankerMode,
                MainGpuIndex: request.MainGpuIndex,
                AdditionalArgs: request.AdditionalArgs,
                MemoryLimitBytes: request.MemoryLimitBytes,
                CpuLimit: request.CpuLimit,
                Capabilities: capabilities,
                CacheTypeK: ParseCache(request.CacheTypeK),
                CacheTypeV: ParseCache(request.CacheTypeV),
                FlashAttention: request.FlashAttention,
                Threads: request.Threads,
                ThreadsBatch: request.ThreadsBatch,
                BatchSize: request.BatchSize,
                UBatchSize: request.UBatchSize,
                TensorSplit: request.TensorSplit,
                UseMlock: request.UseMlock,
                NoMmap: request.NoMmap
            ), HttpContext.RequestAborted);

            var full = await _db.ManagedLlmInstances
                .Include(i => i.LlmModelFile)
                .Include(i => i.MmprojModelFile)
                .Include(i => i.LlmServer)
                .FirstOrDefaultAsync(i => i.Id == id);
            if (full is null) return NotFound(ApiResponse<ManagedInstanceDto>.NotFound($"Managed instance {id} not found."));
            await AuditAsync("UpdateManagedInstance", full.Id,
                details: $"ctx={full.ContextSize}, parallel={full.Parallel}, gpuLayers={full.GpuLayers}, " +
                         $"batch={full.BatchSize}/{full.UBatchSize}, flashAttn={full.FlashAttention}");
            return Ok(ApiResponse<ManagedInstanceDto>.Ok(ToDto(full)));
        }
        catch (InvalidOperationException exc) when (exc.Message.Contains("not found"))
        {
            return NotFound(ApiResponse<ManagedInstanceDto>.NotFound(exc.Message));
        }
        catch (InvalidOperationException exc)
        {
            return BadRequest(ApiResponse<ManagedInstanceDto>.ValidationError(exc.Message));
        }
    }

    [HttpPost("{id:int}/start")]
    [ProducesResponseType(202)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Start(int id)
    {
        try
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await _lifecycle.StartAsync(id, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Background {Action} of managed instance {Id} failed", "Start", id);
                }
            });
            await AuditAsync("StartManagedInstance", id);
            return Accepted();
        }
        catch (InvalidOperationException exc)
        {
            return NotFound(ApiResponse<object>.NotFound(exc.Message));
        }
    }

    [HttpPost("{id:int}/stop")]
    [ProducesResponseType(202)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Stop(int id)
    {
        try
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await _lifecycle.StopAsync(id, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Background {Action} of managed instance {Id} failed", "Stop", id);
                }
            });
            await AuditAsync("StopManagedInstance", id);
            return Accepted();
        }
        catch (InvalidOperationException exc)
        {
            return NotFound(ApiResponse<object>.NotFound(exc.Message));
        }
    }

    [HttpPost("{id:int}/restart")]
    [ProducesResponseType(202)]
    public async Task<IActionResult> Restart(int id)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await _lifecycle.RestartAsync(id, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Background {Action} of managed instance {Id} failed", "Restart", id);
            }
        });
        await AuditAsync("RestartManagedInstance", id);
        return Accepted();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(500)]
    public async Task<IActionResult> Delete(int id)
    {
        var snapshot = await _db.ManagedLlmInstances.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
        try
        {
            await _lifecycle.DeleteAsync(id, HttpContext.RequestAborted);
            await AuditAsync("DeleteManagedInstance", id, details: $"name={snapshot?.Name ?? "unknown"}");
            return NoContent();
        }
        catch (Exception ex)
        {
            // W4-15: lifecycle.DeleteAsync touches docker.sock, the DB, and
            // the LlmServer routing rows — any of which can fail mid-flight.
            // Surface the failure to the caller (was a 500 with no audit
            // trail before) AND audit-log the failed attempt so operators
            // can see who tried to delete what.
            _logger.LogError(ex,
                "Failed to delete managed LLM instance {Id} (name={Name})",
                id, snapshot?.Name ?? "unknown");
            await AuditAsync(
                action: "DeleteManagedInstance",
                entityId: id,
                details: $"name={snapshot?.Name ?? "unknown"}",
                success: false,
                error: ex.Message);
            return StatusCode(500, ApiResponse<object>.Fail(
                "Failed to delete managed LLM instance. See server logs for details.",
                "DELETE_FAILED"));
        }
    }

    [HttpGet("{id:int}/health")]
    [ProducesResponseType(typeof(ApiResponse<ManagedInstanceHealthDto>), 200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<ApiResponse<ManagedInstanceHealthDto>>> Health(int id, CancellationToken ct)
    {
        var instance = await _db.ManagedLlmInstances
            .AsNoTracking()
            .Include(i => i.LlmServer)
            .FirstOrDefaultAsync(i => i.Id == id, ct);
        if (instance is null) return NotFound(ApiResponse<ManagedInstanceHealthDto>.NotFound($"Managed instance {id} not found."));

        var status = instance.Status.ToString();

        // Only probe when the supervisor thinks the container should be live.
        // For any other state we surface the persisted status without an HTTP
        // round-trip so the badge reflects the orchestrator's view.
        if (instance.Status != ManagedInstanceStatus.Running &&
            instance.Status != ManagedInstanceStatus.Starting)
        {
            return Ok(ApiResponse<ManagedInstanceHealthDto>.Ok(new ManagedInstanceHealthDto(
                Id: id,
                Status: status,
                Healthy: false,
                CheckedAt: DateTime.UtcNow,
                LatencyMs: null,
                Error: instance.LastError)));
        }

        // Derive container name from the auto-created LlmServer routing URL
        // (http://{containerName}:8080). Falls back to the orchestrator's
        // canonical pattern if the URL is missing.
        var containerName = ExtractContainerName(instance.LlmServer?.Url)
                            ?? ManagedLlmHelpers.BuildContainerName(_options, instance.Id, instance.Name);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        bool healthy;
        string? error = null;
        try
        {
            healthy = await _health.ProbeReadyOnceAsync(
                containerName,
                instance.HostPort,
                instance.LlmServer?.ApiKey,
                TimeSpan.FromSeconds(3),
                ct);
        }
        catch (Exception exc)
        {
            healthy = false;
            error = exc.Message;
        }
        sw.Stop();

        return Ok(ApiResponse<ManagedInstanceHealthDto>.Ok(new ManagedInstanceHealthDto(
            Id: id,
            Status: status,
            Healthy: healthy,
            CheckedAt: DateTime.UtcNow,
            LatencyMs: (int)sw.ElapsedMilliseconds,
            Error: error ?? (healthy ? null : (instance.LastError ?? "probe failed")))));
    }

    private static string? ExtractContainerName(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        return string.IsNullOrEmpty(uri.Host) ? null : uri.Host;
    }

    [HttpGet("{id:int}/logs")]
    [ProducesResponseType(typeof(IEnumerable<LogLineDto>), 200)]
    public async Task Logs(int id, CancellationToken ct)
    {
        var instance = await _db.ManagedLlmInstances.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
        if (instance is null || string.IsNullOrEmpty(instance.ContainerId))
        {
            Response.StatusCode = 404;
            return;
        }

        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("X-Accel-Buffering", "no");

        try
        {
            await foreach (var entry in _dockerLogs.StreamLogsAsync(instance.ContainerId!, ct))
            {
                var payload = System.Text.Json.JsonSerializer.Serialize(new { line = entry.Line, stream = entry.Stream });
                await Response.WriteAsync($"data: {payload}\n\n", ct);
                await Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException) { /* client disconnect */ }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "Log stream for {Id} ended with error", id);
        }
    }

    private static LlmModelType ParseCapabilities(string[]? caps)
    {
        var result = LlmModelType.Unknown;
        foreach (var cap in caps ?? Array.Empty<string>())
        {
            if (Enum.TryParse<LlmModelType>(cap, ignoreCase: true, out var parsed)) result |= parsed;
        }
        return result == LlmModelType.Unknown ? LlmModelType.TextGeneration : result;
    }

    private static KvCacheType ParseCache(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return KvCacheType.F16;
        return Enum.TryParse<KvCacheType>(value, ignoreCase: true, out var parsed) ? parsed : KvCacheType.F16;
    }

    private static ManagedInstanceDto ToDto(ManagedLlmInstance i) => new(
        Id: i.Id,
        Name: i.Name,
        Variant: i.Variant.ToString(),
        Status: i.Status.ToString(),
        HostPort: i.HostPort,
        ContainerId: i.ContainerId,
        ContextSize: i.ContextSize,
        Parallel: i.Parallel,
        GpuLayers: i.GpuLayers,
        EmbeddingMode: i.EmbeddingMode,
        RerankerMode: i.RerankerMode,
        MainGpuIndex: i.MainGpuIndex,
        AdditionalArgs: i.AdditionalArgs,
        MemoryLimitBytes: i.MemoryLimitBytes,
        CpuLimit: i.CpuLimit,
        Capabilities: i.Capabilities.ToString(),
        CacheTypeK: i.CacheTypeK.ToString(),
        CacheTypeV: i.CacheTypeV.ToString(),
        FlashAttention: i.FlashAttention,
        Threads: i.Threads,
        ThreadsBatch: i.ThreadsBatch,
        BatchSize: i.BatchSize,
        UBatchSize: i.UBatchSize,
        TensorSplit: i.TensorSplit,
        UseMlock: i.UseMlock,
        NoMmap: i.NoMmap,
        LastStartedAt: i.LastStartedAt,
        LastStoppedAt: i.LastStoppedAt,
        LastError: i.LastError,
        RestartCount: i.RestartCount,
        CreatedAt: i.CreatedAt,
        UpdatedAt: i.UpdatedAt,
        ModelFile: i.LlmModelFile is null ? null : new ManagedInstanceModelDto(
            i.LlmModelFile.Id,
            i.LlmModelFile.DisplayName,
            i.LlmModelFile.FileName,
            i.LlmModelFile.Architecture,
            i.LlmModelFile.Quantization,
            i.LlmModelFile.SizeBytes,
            i.LlmModelFile.RecommendedContextSize),
        MmprojModelFile: i.MmprojModelFile is null ? null : new ManagedInstanceModelDto(
            i.MmprojModelFile.Id,
            i.MmprojModelFile.DisplayName,
            i.MmprojModelFile.FileName,
            i.MmprojModelFile.Architecture,
            i.MmprojModelFile.Quantization,
            i.MmprojModelFile.SizeBytes,
            i.MmprojModelFile.RecommendedContextSize),
        MmprojReady: i.MmprojModelFile?.Status.ToString() ?? "None",
        EngineId: i.EngineId,
        TensorSplitGpuRefs: i.TensorSplitGpuRefs,
        LlmServerId: i.LlmServerId);
}

public record RuntimeAvailabilityDto(bool Available);

public record CreateInstanceRequest(
    string Name,
    int ModelFileId,
    string Variant,
    int ContextSize,
    int Parallel,
    int GpuLayers,
    bool EmbeddingMode,
    bool RerankerMode,
    int? MainGpuIndex,
    string? AdditionalArgs,
    long MemoryLimitBytes,
    double CpuLimit,
    string[]? Capabilities,
    int? HostPortRangeOverride,
    string? CacheTypeK = null,
    string? CacheTypeV = null,
    bool FlashAttention = false,
    int Threads = 0,
    int ThreadsBatch = 0,
    int BatchSize = 0,
    int UBatchSize = 0,
    string? TensorSplit = null,
    bool UseMlock = false,
    bool NoMmap = false);

public record UpdateInstanceRequest(
    int ContextSize,
    int Parallel,
    int GpuLayers,
    bool EmbeddingMode,
    bool RerankerMode,
    int? MainGpuIndex,
    string? AdditionalArgs,
    long MemoryLimitBytes,
    double CpuLimit,
    string[]? Capabilities,
    string? CacheTypeK = null,
    string? CacheTypeV = null,
    bool FlashAttention = false,
    int Threads = 0,
    int ThreadsBatch = 0,
    int BatchSize = 0,
    int UBatchSize = 0,
    string? TensorSplit = null,
    bool UseMlock = false,
    bool NoMmap = false);

public record ManagedInstanceModelDto(
    int Id,
    string DisplayName,
    string FileName,
    string Architecture,
    string Quantization,
    long SizeBytes,
    int? RecommendedContextSize);

public record ManagedInstanceDto(
    int Id,
    string Name,
    string Variant,
    string Status,
    int HostPort,
    string? ContainerId,
    int ContextSize,
    int Parallel,
    int GpuLayers,
    bool EmbeddingMode,
    bool RerankerMode,
    int? MainGpuIndex,
    string? AdditionalArgs,
    long MemoryLimitBytes,
    double CpuLimit,
    string Capabilities,
    string CacheTypeK,
    string CacheTypeV,
    bool FlashAttention,
    int Threads,
    int ThreadsBatch,
    int BatchSize,
    int UBatchSize,
    string? TensorSplit,
    bool UseMlock,
    bool NoMmap,
    DateTime? LastStartedAt,
    DateTime? LastStoppedAt,
    string? LastError,
    int RestartCount,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    ManagedInstanceModelDto? ModelFile,
    ManagedInstanceModelDto? MmprojModelFile,
    string MmprojReady,
    int? EngineId,
    string? TensorSplitGpuRefs,
    int LlmServerId);

public record LogLineDto(string Line, string Stream);

/// <summary>
/// Response from POST /api/llm/managed-instances — exposes the plaintext
/// API key ONCE. Admin UI shows a modal with copy button. After this the
/// key is only retrievable via the rotate endpoint (which replaces it).
/// </summary>
public record CreateInstanceResponseDto(
    ManagedInstanceDto Instance,
    string ApiKey);

public record RotateApiKeyResponseDto(int InstanceId, string ApiKey);

/// <summary>
/// Per-instance liveness snapshot for the admin Runtime tab. Reflects the
/// orchestrator-reported <see cref="ManagedInstanceStatus"/> plus a single-shot
/// HTTP probe of the spawned container's <c>/v1/models</c> endpoint when the
/// status indicates it should be reachable.
/// </summary>
public record ManagedInstanceHealthDto(
    int Id,
    string Status,
    bool Healthy,
    DateTime CheckedAt,
    int? LatencyMs,
    string? Error);
