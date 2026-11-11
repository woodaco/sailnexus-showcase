using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class ManagedLlmInstanceManager : IManagedLlmInstanceManager
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ManagedLlmOptions _options;
    private readonly ManagedLlmOrchestratorShared _shared;
    private readonly ILogger<ManagedLlmInstanceManager> _logger;

    public ManagedLlmInstanceManager(
        IServiceScopeFactory scopeFactory,
        IDockerRuntimeFactory runtimeFactory,
        IOptions<ManagedLlmOptions> options,
        ILogger<ManagedLlmInstanceManager> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
        _shared = new ManagedLlmOrchestratorShared(scopeFactory, runtimeFactory, logger);
    }

    public async Task<ManagedLlmInstance> CreateAsync(ManagedInstanceCreateRequest request, CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        if (await db.ManagedLlmInstances.AnyAsync(i => i.Name == request.Name, ct))
            throw new InvalidOperationException($"Instance name '{request.Name}' is already taken.");

        // Reject disallowed AdditionalArgs flags up front so the error
        // surfaces in the admin UI, not at the next container spawn.
        if (!string.IsNullOrWhiteSpace(request.AdditionalArgs))
        {
            ManagedLlmHelpers.ValidateAdditionalArgs(request.AdditionalArgs);
        }

        var modelFile = await db.LlmModelFiles.FirstOrDefaultAsync(f => f.Id == request.ModelFileId, ct)
            ?? throw new InvalidOperationException($"Model file {request.ModelFileId} not found.");

        if (modelFile.Status != ModelDownloadStatus.Complete)
            throw new InvalidOperationException("Model file is not fully downloaded yet.");

        var usedPorts = await db.ManagedLlmInstances.Select(i => i.HostPort).ToListAsync(ct);
        var usedSet = new HashSet<int>(usedPorts);
        int? assignedPort = null;
        for (var p = _options.HostPortRangeStart; p <= _options.HostPortRangeEnd; p++)
        {
            if (!usedSet.Contains(p)) { assignedPort = p; break; }
        }
        if (assignedPort is null)
            throw new InvalidOperationException(
                $"No free host ports in configured range ({_options.HostPortRangeStart}-{_options.HostPortRangeEnd}).");
        var port = assignedPort.Value;

        // Auto-create a matching LlmServer row so the existing router picks up this instance.
        // Generate a cryptographic API key now — it's passed to llama-server
        // via --api-key on spawn and the router sends it in Authorization: Bearer.
        var server = new LlmServer
        {
            Name = $"managed:{request.Name}",
            // Placeholder URL; the real URL is set when the container first starts
            // (depends on whether backend is in Docker or native).
            Url = $"http://localhost:{port}",
            ServerType = LlmServerType.OpenAICompatible,
            Tags = "managed,local",
            IsEnabled = true,
            Priority = 5,
            Weight = 100,
            HealthStatus = LlmServerHealthStatus.Unknown,
            ApiKey = ManagedLlmHelpers.GenerateApiKey(),
            // Client concurrency cap == llama-server --parallel slot count.
            MaxConcurrentRequests = Math.Max(1, request.Parallel),
            Notes = $"Managed llama-server instance (created {DateTime.UtcNow:u})"
        };
        db.LlmServers.Add(server);
        await db.SaveChangesAsync(ct);

        var instance = new ManagedLlmInstance
        {
            Name = request.Name,
            LlmServerId = server.Id,
            LlmModelFileId = modelFile.Id,
            Variant = request.Variant,
            HostPort = port,
            ContextSize = request.ContextSize,
            Parallel = request.Parallel,
            GpuLayers = request.GpuLayers,
            EmbeddingMode = request.EmbeddingMode,
            RerankerMode = request.RerankerMode,
            MainGpuIndex = request.MainGpuIndex,
            AdditionalArgs = request.AdditionalArgs,
            MemoryLimitBytes = request.MemoryLimitBytes,
            CpuLimit = request.CpuLimit,
            Capabilities = request.Capabilities == LlmModelType.Unknown ? modelFile.SupportedCapabilities : request.Capabilities,
            CacheTypeK = request.CacheTypeK,
            CacheTypeV = request.CacheTypeV,
            FlashAttention = request.FlashAttention,
            Threads = request.Threads,
            ThreadsBatch = request.ThreadsBatch,
            BatchSize = request.BatchSize,
            UBatchSize = request.UBatchSize,
            TensorSplit = request.TensorSplit,
            UseMlock = request.UseMlock,
            NoMmap = request.NoMmap,
            Status = ManagedInstanceStatus.Stopped
        };
        db.ManagedLlmInstances.Add(instance);
        await db.SaveChangesAsync(ct);

        // Seed an LlmServerModelConfig so the router knows which model types this server serves.
        db.LlmServerModelConfigs.Add(new LlmServerModelConfig
        {
            ServerId = server.Id,
            ModelName = modelFile.FileName,
            ModelType = instance.Capabilities,
            ListMode = LlmModelListMode.Whitelist,
            IsEnabled = true,
            Priority = 1,
            ContextWindowOverride = instance.ContextSize
        });
        await db.SaveChangesAsync(ct);

        await _shared.WriteAuditAsync(scope.ServiceProvider,
            action: "ManagedLlm.Create",
            instanceId: instance.Id,
            instanceName: instance.Name,
            modelName: modelFile.FileName,
            extraDetails: $"variant={instance.Variant} port={instance.HostPort}");

        return instance;
    }

    public async Task<ManagedLlmInstance> UpdateAsync(int id, ManagedInstanceUpdateRequest request, CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        if (!string.IsNullOrWhiteSpace(request.AdditionalArgs))
        {
            ManagedLlmHelpers.ValidateAdditionalArgs(request.AdditionalArgs);
        }

        var instance = await db.ManagedLlmInstances.FirstOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new InvalidOperationException($"Instance {id} not found");

        instance.ContextSize = request.ContextSize;
        instance.Parallel = request.Parallel;
        instance.GpuLayers = request.GpuLayers;
        instance.EmbeddingMode = request.EmbeddingMode;
        instance.RerankerMode = request.RerankerMode;
        instance.MainGpuIndex = request.MainGpuIndex;
        instance.AdditionalArgs = request.AdditionalArgs;
        instance.MemoryLimitBytes = request.MemoryLimitBytes;
        instance.CpuLimit = request.CpuLimit;
        instance.Capabilities = request.Capabilities;
        instance.CacheTypeK = request.CacheTypeK;
        instance.CacheTypeV = request.CacheTypeV;
        instance.FlashAttention = request.FlashAttention;
        instance.Threads = request.Threads;
        instance.ThreadsBatch = request.ThreadsBatch;
        instance.BatchSize = request.BatchSize;
        instance.UBatchSize = request.UBatchSize;
        instance.TensorSplit = request.TensorSplit;
        instance.UseMlock = request.UseMlock;
        instance.NoMmap = request.NoMmap;
        instance.UpdatedAt = DateTime.UtcNow;

        // Propagate context change to the sibling LlmServer + LlmServerModelConfig
        // rows so the Token Budget Breakdown reflects the admin's edit without
        // waiting for a 60s Python probe cycle.
        var linkedServer = await db.LlmServers
            .FirstOrDefaultAsync(s => s.Id == instance.LlmServerId, ct);
        if (linkedServer is not null)
        {
            linkedServer.DetectedContextWindow = instance.ContextSize;
            linkedServer.ContextWindowSource = "managed_launch_args";
            // Keep the client concurrency cap == --parallel slot count.
            ManagedLlmHelpers.SyncServerConcurrencyToParallel(linkedServer, instance.Parallel);
            linkedServer.UpdatedAt = DateTime.UtcNow;
        }
        var linkedModelConfig = await db.LlmServerModelConfigs
            .FirstOrDefaultAsync(mc => mc.ServerId == instance.LlmServerId, ct);
        if (linkedModelConfig is not null)
        {
            linkedModelConfig.ContextWindowOverride = instance.ContextSize;
            linkedModelConfig.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);

        // Push the update to Python so its router picks up the new context
        // window / capabilities without waiting for the next poll cycle.
        _shared.FirePythonReloadWebhook($"instance {id} updated");

        await _shared.WriteAuditAsync(scope.ServiceProvider,
            action: "ManagedLlm.Update",
            instanceId: instance.Id,
            instanceName: instance.Name,
            modelName: null,
            extraDetails: $"contextSize={instance.ContextSize} capabilities={instance.Capabilities}");

        return instance;
    }
}
