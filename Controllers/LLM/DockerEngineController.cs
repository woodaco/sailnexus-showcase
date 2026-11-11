using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Configuration;
using SailNexus.Services.Llm.Managed;

namespace SailNexus.Controllers.Llm;

[ApiController]
[Route("api/llm/docker-engines")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class DockerEngineController : ApiControllerBase
{
    private readonly SailboatNexusContext _db;
    private readonly IDockerRuntimeFactory _factory;
    private readonly IEngineProbeJob _probeJob;
    private readonly ILogger<DockerEngineController> _logger;

    public DockerEngineController(
        SailboatNexusContext db,
        IDockerRuntimeFactory factory,
        IEngineProbeJob probeJob,
        ILogger<DockerEngineController> logger)
    {
        _db = db;
        _factory = factory;
        _probeJob = probeJob;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<DockerEngineDto>>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var engines = await _db.DockerEngines.AsNoTracking().OrderBy(e => e.Name).ToListAsync(cancellationToken);
        return Ok(ApiResponse<PagedResult<DockerEngineDto>>.Ok(engines.Select(ToDto).ToPagedResult(page, pageSize)));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<DockerEngineDto>), 201)]
    public async Task<ActionResult<ApiResponse<DockerEngineDto>>> Create([FromBody] CreateDockerEngineRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Uri))
            return BadRequest(ApiResponse<DockerEngineDto>.ValidationError("name and uri are required"));

        if (await _db.DockerEngines.AnyAsync(e => e.Name == request.Name, cancellationToken))
            return BadRequest(ApiResponse<DockerEngineDto>.ValidationError($"Engine '{request.Name}' already exists"));

        var engine = new DockerEngine
        {
            Name = request.Name.Trim(),
            Uri = request.Uri.Trim(),
            TlsCaCertPem = request.TlsCaCertPem,
            TlsClientCertPem = request.TlsClientCertPem,
            TlsClientKeyPem = request.TlsClientKeyPem,
            IsDefault = request.IsDefault,
        };

        if (request.IsDefault)
        {
            foreach (var other in await _db.DockerEngines.Where(e => e.IsDefault).ToListAsync(cancellationToken))
                other.IsDefault = false;
        }

        _db.DockerEngines.Add(engine);
        await _db.SaveChangesAsync(cancellationToken);
        return Created(string.Empty, ApiResponse<DockerEngineDto>.Ok(ToDto(engine)));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<DockerEngineDto>>> Update(int id, [FromBody] UpdateDockerEngineRequest request, CancellationToken cancellationToken)
    {
        var engine = await _db.DockerEngines.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (engine is null) return NotFound(ApiResponse<DockerEngineDto>.NotFound($"Engine {id} not found."));

        if (request.Name is not null) engine.Name = request.Name.Trim();
        if (request.Uri is not null) engine.Uri = request.Uri.Trim();

        // PEM fields: null = leave alone, "" = clear, non-empty = replace.
        // The UI only sends fields the admin actually touched.
        if (request.TlsCaCertPem is not null)
            engine.TlsCaCertPem = string.IsNullOrWhiteSpace(request.TlsCaCertPem) ? null : request.TlsCaCertPem;
        if (request.TlsClientCertPem is not null)
            engine.TlsClientCertPem = string.IsNullOrWhiteSpace(request.TlsClientCertPem) ? null : request.TlsClientCertPem;
        if (request.TlsClientKeyPem is not null)
            engine.TlsClientKeyPem = string.IsNullOrWhiteSpace(request.TlsClientKeyPem) ? null : request.TlsClientKeyPem;

        engine.UpdatedAt = DateTime.UtcNow;

        if (request.IsDefault == true && !engine.IsDefault)
        {
            foreach (var other in await _db.DockerEngines.Where(e => e.IsDefault && e.Id != id).ToListAsync(cancellationToken))
                other.IsDefault = false;
            engine.IsDefault = true;
        }

        await _db.SaveChangesAsync(cancellationToken);
        _factory.InvalidateCache(id);
        return Ok(ApiResponse<DockerEngineDto>.Ok(ToDto(engine)));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var engine = await _db.DockerEngines.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (engine is null) return NotFound();
        if (engine.IsDefault)
            return BadRequest(ApiResponse<object>.ValidationError("Cannot delete the default engine. Promote another first."));

        var inUse = await _db.ManagedLlmInstances.AnyAsync(i => i.EngineId == id, cancellationToken);
        if (inUse)
            return BadRequest(ApiResponse<object>.ValidationError("Engine is still in use. Move or delete its managed instances first."));

        _db.DockerEngines.Remove(engine);
        await _db.SaveChangesAsync(cancellationToken);
        _factory.InvalidateCache(id);
        return NoContent();
    }

    /// <summary>
    /// Kicks off a non-blocking reachability + GPU probe. The response
    /// carries the probe id; progress lands on SignalR events
    /// <c>EngineProbeStarted</c> / <c>EngineProbeProgress</c> /
    /// <c>EngineProbeCompleted</c>. The engine row itself is also
    /// rewritten when the probe lands, so clients that can't use SignalR
    /// still get the result via a subsequent <c>GET</c>.
    /// </summary>
    [HttpPost("{id:int}/probe")]
    [ProducesResponseType(typeof(ApiResponse<ProbeEnqueuedDto>), 202)]
    public async Task<ActionResult<ApiResponse<ProbeEnqueuedDto>>> Probe(int id, CancellationToken cancellationToken)
    {
        var exists = await _db.DockerEngines.AnyAsync(e => e.Id == id, cancellationToken);
        if (!exists) return NotFound(ApiResponse<ProbeEnqueuedDto>.NotFound($"Engine {id} not found."));

        var probeId = _probeJob.Enqueue(id);
        return Accepted(ApiResponse<ProbeEnqueuedDto>.Ok(new ProbeEnqueuedDto(id, probeId, DateTime.UtcNow)));
    }

    /// <summary>
    /// Capacity snapshot for one engine — every GPU with its total / reserved
    /// / free VRAM and the instance-level breakdown of who owns what. The
    /// Infrastructure tab hits <see cref="GetAllCapacities"/> once on mount
    /// and then this per-engine endpoint on demand.
    /// </summary>
    [HttpGet("{id:int}/capacity")]
    public async Task<ActionResult<ApiResponse<EngineCapacityDto>>> GetCapacity(int id, CancellationToken cancellationToken)
    {
        var engine = await _db.DockerEngines.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (engine is null) return NotFound(ApiResponse<EngineCapacityDto>.NotFound($"Engine {id} not found."));

        return Ok(ApiResponse<EngineCapacityDto>.Ok(await BuildCapacityAsync(engine, cancellationToken)));
    }

    [HttpGet("capacity")]
    public async Task<ActionResult<ApiResponse<PagedResult<EngineCapacityDto>>>> GetAllCapacities(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var engines = await _db.DockerEngines.AsNoTracking()
            .OrderBy(e => e.Name).ToListAsync(cancellationToken);
        var results = new List<EngineCapacityDto>(engines.Count);
        foreach (var engine in engines)
        {
            results.Add(await BuildCapacityAsync(engine, cancellationToken));
        }
        return Ok(ApiResponse<PagedResult<EngineCapacityDto>>.Ok(results.ToPagedResult(page, pageSize)));
    }

    /// <summary>
    /// Dry-run the scheduler. Returns where a prospective instance would
    /// land — or why it can't — without writing anything. Powers the
    /// create/edit instance dialog's live preview panel so admins see the
    /// placement decision before clicking Create.
    /// </summary>
    [HttpPost("plan")]
    public async Task<ActionResult<ApiResponse<PlanInstanceResponse>>> Plan([FromBody] PlanInstanceRequest request, CancellationToken cancellationToken)
    {
        var engineId = request.EngineId ?? await _db.DockerEngines.AsNoTracking()
            .Where(e => e.IsDefault).Select(e => (int?)e.Id).FirstOrDefaultAsync(cancellationToken) ?? 0;
        if (engineId == 0)
        {
            return Ok(ApiResponse<PlanInstanceResponse>.Ok(new PlanInstanceResponse(
                Feasible: false,
                Reason: "No default Docker engine configured.",
                EngineId: 0,
                Slots: new List<PlannedSlotDto>())));
        }

        var engine = await _db.DockerEngines.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == engineId, cancellationToken);
        if (engine is null)
        {
            return Ok(ApiResponse<PlanInstanceResponse>.Ok(new PlanInstanceResponse(
                Feasible: false,
                Reason: $"Engine {engineId} does not exist.",
                EngineId: engineId,
                Slots: new List<PlannedSlotDto>())));
        }

        var gpus = GpuInventory.Parse(engine.GpusJson);
        var used = await _db.ManagedGpuAllocations.AsNoTracking()
            .Where(a => a.EngineId == engineId
                && (request.ExcludeInstanceId == null || a.ManagedInstanceId != request.ExcludeInstanceId))
            .GroupBy(a => a.GpuRef)
            .Select(g => new { GpuRef = g.Key, Sum = g.Sum(a => a.ReservedMemoryMB) })
            .ToDictionaryAsync(x => x.GpuRef, x => x.Sum, cancellationToken);

        var plan = GpuPlanner.Plan(
            new GpuPlanRequest(
                Variant: request.Variant,
                ModelSizeBytes: request.ModelSizeBytes,
                ContextSize: request.ContextSize,
                Parallel: request.Parallel,
                MainGpuIndex: request.MainGpuIndex,
                TensorSplit: request.TensorSplit,
                TensorSplitGpuRefs: request.TensorSplitGpuRefs),
            gpus,
            used);

        return Ok(ApiResponse<PlanInstanceResponse>.Ok(new PlanInstanceResponse(
            Feasible: plan.Feasible,
            Reason: plan.Reason,
            EngineId: engineId,
            Slots: plan.Slots.Select(s => new PlannedSlotDto(
                s.GpuRef, s.GpuName, s.ReservedMemoryMB, s.FreeAfterMB)).ToList())));
    }

    private async Task<EngineCapacityDto> BuildCapacityAsync(DockerEngine engine, CancellationToken cancellationToken)
    {
        var gpus = GpuInventory.Parse(engine.GpusJson);

        var allocRows = await (from a in _db.ManagedGpuAllocations.AsNoTracking()
                               where a.EngineId == engine.Id
                               join i in _db.ManagedLlmInstances.AsNoTracking()
                                   on a.ManagedInstanceId equals i.Id
                               select new
                               {
                                   a.GpuRef,
                                   a.ManagedInstanceId,
                                   InstanceName = i.Name,
                                   a.ReservedMemoryMB,
                                   a.CreatedAt,
                               }).ToListAsync(cancellationToken);

        var byRef = allocRows.GroupBy(r => r.GpuRef)
            .ToDictionary(g => g.Key, g => g.ToList());

        var slots = gpus.Select(g =>
        {
            var rows = byRef.TryGetValue(g.Ref, out var rs) ? rs : new();
            var reserved = rows.Sum(r => r.ReservedMemoryMB);
            return new GpuCapacitySlotDto(
                Ref: g.Ref,
                Name: g.Name,
                TotalMemoryMB: g.TotalMemoryMB,
                ReservedMemoryMB: reserved,
                FreeMemoryMB: Math.Max(0, g.TotalMemoryMB - reserved),
                Allocations: rows.Select(r => new GpuAllocationDto(
                    r.ManagedInstanceId, r.InstanceName, r.ReservedMemoryMB, r.CreatedAt)).ToList());
        }).ToList();

        return new EngineCapacityDto(engine.Id, slots, DateTime.UtcNow);
    }

    private static DockerEngineDto ToDto(DockerEngine e) => new(
        Id: e.Id,
        Name: e.Name,
        Uri: e.Uri,
        IsDefault: e.IsDefault,
        IsReachable: e.IsReachable,
        LastChecked: e.LastChecked,
        LastError: e.LastError,
        GpusJson: e.GpusJson,
        HasTlsCaCert: !string.IsNullOrEmpty(e.TlsCaCertPem),
        HasTlsClientCert: !string.IsNullOrEmpty(e.TlsClientCertPem),
        HasTlsClientKey: !string.IsNullOrEmpty(e.TlsClientKeyPem),
        CreatedAt: e.CreatedAt,
        UpdatedAt: e.UpdatedAt);
}

public record DockerEngineDto(
    int Id,
    string Name,
    string Uri,
    bool IsDefault,
    bool IsReachable,
    DateTime? LastChecked,
    string? LastError,
    string GpusJson,
    bool HasTlsCaCert,
    bool HasTlsClientCert,
    bool HasTlsClientKey,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record CreateDockerEngineRequest(
    string Name,
    string Uri,
    string? TlsCaCertPem,
    string? TlsClientCertPem,
    string? TlsClientKeyPem,
    bool IsDefault);

public record UpdateDockerEngineRequest(
    string? Name,
    string? Uri,
    string? TlsCaCertPem,
    string? TlsClientCertPem,
    string? TlsClientKeyPem,
    bool? IsDefault);

public record ProbeEnqueuedDto(int EngineId, Guid ProbeId, DateTime StartedAt);

public record EngineCapacityDto(
    int EngineId,
    List<GpuCapacitySlotDto> Gpus,
    DateTime SampledAt);

public record GpuCapacitySlotDto(
    string Ref,
    string Name,
    long TotalMemoryMB,
    long ReservedMemoryMB,
    long FreeMemoryMB,
    List<GpuAllocationDto> Allocations);

public record GpuAllocationDto(
    int ManagedInstanceId,
    string InstanceName,
    long ReservedMemoryMB,
    DateTime CreatedAt);

public record PlanInstanceRequest(
    int? EngineId,
    LlmRuntimeVariant Variant,
    long ModelSizeBytes,
    int ContextSize,
    int Parallel,
    int? MainGpuIndex,
    string? TensorSplit,
    string? TensorSplitGpuRefs,
    int? ExcludeInstanceId);

public record PlanInstanceResponse(
    bool Feasible,
    string? Reason,
    int EngineId,
    List<PlannedSlotDto> Slots);

public record PlannedSlotDto(
    string GpuRef,
    string GpuName,
    long ReservedMemoryMB,
    long FreeAfterMB);
