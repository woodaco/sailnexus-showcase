using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Resolves the narrow Docker services for a specific engine. The default
/// (local-socket) engine shares the process-wide singleton services; remote
/// engines get per-engine cached <see cref="DockerEngineClient"/> instances
/// with TLS credentials loaded from the DockerEngines table.
/// </summary>
public interface IDockerRuntimeFactory
{
    /// <summary>
    /// Setup operations (connectivity, networks, volumes, images) for the
    /// given engine. ``null`` means "default engine".
    /// </summary>
    Task<IDockerSetup> GetSetupAsync(int? engineId, CancellationToken ct = default);

    /// <summary>
    /// Container lifecycle (create/start/stop/restart/remove) for the given
    /// engine. ``null`` means "default engine".
    /// </summary>
    Task<IDockerContainerLifecycle> GetContainerLifecycleAsync(int? engineId, CancellationToken ct = default);

    /// <summary>
    /// Container inventory (list/inspect/stats) for the given engine.
    /// ``null`` means "default engine".
    /// </summary>
    Task<IDockerContainerInventory> GetContainerInventoryAsync(int? engineId, CancellationToken ct = default);

    /// <summary>
    /// Log streaming + one-shot jobs + volume uploads for the given engine.
    /// ``null`` means "default engine".
    /// </summary>
    Task<IDockerLogsAndJobs> GetLogsAndJobsAsync(int? engineId, CancellationToken ct = default);

    /// <summary>Drop cached remote runtimes — used when an engine row is updated
    /// (URI / TLS material changes) so the next Get* call rebuilds the client.</summary>
    void InvalidateCache(int engineId);
}

public sealed class DockerRuntimeFactory : IDockerRuntimeFactory
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDockerSetup _defaultSetup;
    private readonly IDockerContainerLifecycle _defaultLifecycle;
    private readonly IDockerContainerInventory _defaultInventory;
    private readonly IDockerLogsAndJobs _defaultLogsAndJobs;
    private readonly IOptions<ManagedLlmOptions> _options;
    private readonly ILoggerFactory _loggerFactory;

    // Per-engine cached client + narrow services. The whole bundle lives or
    // dies together; InvalidateCache wipes the entry so the next Get* call
    // rebuilds the TLS material.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, RemoteEngineBundle> _remote = new();

    public DockerRuntimeFactory(
        IServiceScopeFactory scopeFactory,
        IDockerSetup defaultSetup,
        IDockerContainerLifecycle defaultLifecycle,
        IDockerContainerInventory defaultInventory,
        IDockerLogsAndJobs defaultLogsAndJobs,
        IOptions<ManagedLlmOptions> options,
        ILoggerFactory loggerFactory)
    {
        _scopeFactory = scopeFactory;
        _defaultSetup = defaultSetup;
        _defaultLifecycle = defaultLifecycle;
        _defaultInventory = defaultInventory;
        _defaultLogsAndJobs = defaultLogsAndJobs;
        _options = options;
        _loggerFactory = loggerFactory;
    }

    public async Task<IDockerSetup> GetSetupAsync(int? engineId, CancellationToken ct = default)
        => (await ResolveAsync(engineId, ct)).Setup;

    public async Task<IDockerContainerLifecycle> GetContainerLifecycleAsync(int? engineId, CancellationToken ct = default)
        => (await ResolveAsync(engineId, ct)).Lifecycle;

    public async Task<IDockerContainerInventory> GetContainerInventoryAsync(int? engineId, CancellationToken ct = default)
        => (await ResolveAsync(engineId, ct)).Inventory;

    public async Task<IDockerLogsAndJobs> GetLogsAndJobsAsync(int? engineId, CancellationToken ct = default)
        => (await ResolveAsync(engineId, ct)).LogsAndJobs;

    private async Task<NarrowSlot> ResolveAsync(int? engineId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        DockerEngine? engine = null;
        if (engineId.HasValue)
        {
            engine = await db.DockerEngines.AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == engineId.Value, ct);
        }
        engine ??= await db.DockerEngines.AsNoTracking()
            .FirstOrDefaultAsync(e => e.IsDefault, ct);

        // No rows configured at all → fall back to the singleton default
        // services (existing appsettings-based local socket path).
        if (engine is null) return DefaultSlot;

        // Default engine → singleton. Keeps the existing in-process state
        // (cached image pulls, etc.) shared.
        if (engine.IsDefault
            && (string.IsNullOrWhiteSpace(engine.Uri)
                || engine.Uri.StartsWith("unix://", StringComparison.OrdinalIgnoreCase)
                || engine.Uri.StartsWith("npipe://", StringComparison.OrdinalIgnoreCase)))
        {
            return DefaultSlot;
        }

        var bundle = _remote.GetOrAdd(engine.Id, _ =>
        {
            var client = new DockerEngineClient(_options, _loggerFactory.CreateLogger<DockerEngineClient>(), engine);
            return new RemoteEngineBundle(client);
        });
        return bundle.Build(_loggerFactory);
    }

    private NarrowSlot DefaultSlot => new(_defaultSetup, _defaultLifecycle, _defaultInventory, _defaultLogsAndJobs);

    public void InvalidateCache(int engineId)
    {
        if (_remote.TryRemove(engineId, out var bundle))
        {
            try { bundle.Dispose(); } catch (Exception) { /* Dispose best-effort */ }
        }
    }

    private sealed record NarrowSlot(
        IDockerSetup Setup,
        IDockerContainerLifecycle Lifecycle,
        IDockerContainerInventory Inventory,
        IDockerLogsAndJobs LogsAndJobs);

    /// <summary>
    /// Owns the per-engine client + lazily-built narrow services for one
    /// remote engine. Disposed together when the engine row changes
    /// (TLS material rotates, URI changes, etc.) via InvalidateCache.
    /// </summary>
    private sealed class RemoteEngineBundle : IDisposable
    {
        private readonly DockerEngineClient _client;
        private readonly object _gate = new();
        private NarrowSlot? _slot;

        public RemoteEngineBundle(DockerEngineClient client) { _client = client; }

        public NarrowSlot Build(ILoggerFactory loggerFactory)
        {
            lock (_gate)
            {
                if (_slot is not null) return _slot;
                var setup = new DockerSetup(_client, loggerFactory.CreateLogger<DockerSetup>());
                var lifecycle = new DockerContainerLifecycle(_client, loggerFactory.CreateLogger<DockerContainerLifecycle>());
                var inventory = new DockerContainerInventory(_client, loggerFactory.CreateLogger<DockerContainerInventory>());
                var logsAndJobs = new DockerLogsAndJobs(_client, setup, loggerFactory.CreateLogger<DockerLogsAndJobs>());
                _slot = new NarrowSlot(setup, lifecycle, inventory, logsAndJobs);
                return _slot;
            }
        }

        public void Dispose() => _client.Dispose();
    }
}
