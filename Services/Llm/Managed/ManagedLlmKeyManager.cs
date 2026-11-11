using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class ManagedLlmKeyManager : IManagedLlmKeyManager
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IManagedLlmLifecycle _lifecycle;
    private readonly ManagedLlmOrchestratorShared _shared;
    private readonly ILogger<ManagedLlmKeyManager> _logger;

    public ManagedLlmKeyManager(
        IServiceScopeFactory scopeFactory,
        IDockerRuntimeFactory runtimeFactory,
        IManagedLlmLifecycle lifecycle,
        ILogger<ManagedLlmKeyManager> logger)
    {
        _scopeFactory = scopeFactory;
        _lifecycle = lifecycle;
        _logger = logger;
        _shared = new ManagedLlmOrchestratorShared(scopeFactory, runtimeFactory, logger);
    }

    public async Task<string> RotateApiKeyAsync(int id, CancellationToken ct = default)
    {
        // Phase 1: persist the new key under the per-instance gate. Drop the
        // gate before calling RestartAsync — Restart grabs the same gate.
        string newKey;
        bool needsRestart;
        var gate = ManagedLlmLocks.GetLock(id);
        await gate.WaitAsync(ct);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var instance = await db.ManagedLlmInstances
                .Include(i => i.LlmModelFile)
                .FirstOrDefaultAsync(i => i.Id == id, ct)
                ?? throw new InvalidOperationException($"Instance {id} not found");

            await _shared.WriteAuditAsync(scope.ServiceProvider,
                action: "ManagedLlm.RotateApiKey",
                instanceId: instance.Id,
                instanceName: instance.Name,
                modelName: instance.LlmModelFile?.FileName);

            var server = await db.LlmServers
                .FirstOrDefaultAsync(s => s.Id == instance.LlmServerId, ct)
                ?? throw new InvalidOperationException($"LlmServer {instance.LlmServerId} missing");

            newKey = ManagedLlmHelpers.GenerateApiKey();
            server.ApiKey = newKey;
            server.UpdatedAt = DateTime.UtcNow;
            instance.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            needsRestart = instance.Status == Models.Configuration.ManagedInstanceStatus.Running
                        || instance.Status == Models.Configuration.ManagedInstanceStatus.Starting;

            _logger.LogInformation(
                "Rotated API key for managed LlmServer {ServerId} (instance {InstanceId}); restart={NeedsRestart}",
                server.Id, id, needsRestart);
        }
        finally
        {
            gate.Release();
        }

        // Phase 2: restart outside the gate so RestartAsync can take it.
        if (needsRestart)
        {
            await _lifecycle.RestartAsync(id, ct);
        }

        _shared.FirePythonReloadWebhook($"api key rotated for instance {id}");
        return newKey;
    }
}
