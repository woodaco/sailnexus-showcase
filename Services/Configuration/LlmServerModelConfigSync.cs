using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

public sealed class LlmServerModelConfigSync : ILlmServerModelConfigSync
{
    private const int DefaultModelConfigPriority = 10;
    private static readonly SemaphoreSlim SyncLock = new(1, 1);

    private readonly SailboatNexusContext _context;
    private readonly ILogger<LlmServerModelConfigSync> _logger;

    public LlmServerModelConfigSync(
        SailboatNexusContext context,
        ILogger<LlmServerModelConfigSync> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<LlmServerModelSyncResult> SyncAsync(
        IReadOnlyList<DiscoveredModel> discoveredModels,
        CancellationToken ct)
    {
        await SyncLock.WaitAsync(ct);
        try
        {
            return await SyncInternalAsync(discoveredModels, ct);
        }
        finally
        {
            SyncLock.Release();
        }
    }

    private async Task<LlmServerModelSyncResult> SyncInternalAsync(
        IReadOnlyList<DiscoveredModel> discoveredModels,
        CancellationToken ct)
    {
        var syncResult = new LlmServerModelSyncResult();
        var byServer = discoveredModels.GroupBy(m => m.ServerId);

        foreach (var serverGroup in byServer)
        {
            var serverId = serverGroup.Key;
            var serverChanges = new LlmServerModelSyncChanges { ServerId = serverId };

            var existingConfigs = await _context.LlmServerModelConfigs
                .Where(c => c.ServerId == serverId)
                .ToListAsync(ct);

            var existingByName = existingConfigs
                .ToDictionary(c => c.ModelName.ToLowerInvariant(), c => c);

            var discoveredNames = new HashSet<string>(
                serverGroup.Select(m => m.Name.ToLowerInvariant()));

            foreach (var model in serverGroup)
            {
                var modelKey = model.Name.ToLowerInvariant();
                var newType = (LlmModelType)(int)model.DetectedType;

                if (existingByName.TryGetValue(modelKey, out var existing))
                {
                    // Re-enable if it was previously disabled by stale cleanup
                    if (!existing.IsEnabled)
                    {
                        existing.IsEnabled = true;
                        existing.UpdatedAt = DateTime.UtcNow;
                        existing.Notes = $"Re-discovered on {DateTime.UtcNow:yyyy-MM-dd}";
                        serverChanges.Updated++;
                    }

                    // Replace detected type if it differs — allows corrections when
                    // auto-detection improves or the model changes on the server.
                    // Manual overrides via the admin UI set ListMode != None, which we respect.
                    if (newType != existing.ModelType && existing.ListMode == LlmModelListMode.None)
                    {
                        _logger.LogInformation(
                            "Updating model capabilities for {Model} on server {ServerId}: {OldType} -> {NewType}",
                            model.Name, serverId, existing.ModelType, newType);
                        existing.ModelType = newType;
                        existing.UpdatedAt = DateTime.UtcNow;
                        serverChanges.Updated++;
                    }

                    continue;
                }

                _context.LlmServerModelConfigs.Add(new LlmServerModelConfig
                {
                    ServerId = serverId,
                    ModelName = model.Name,
                    ModelType = newType,
                    ListMode = LlmModelListMode.None,
                    IsEnabled = true,
                    Priority = DefaultModelConfigPriority,
                    Notes = $"Auto-discovered on {DateTime.UtcNow:yyyy-MM-dd}",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });

                serverChanges.Added++;

                _logger.LogDebug("Created model config: {Model} on server {ServerId} (type: {Type})",
                    model.Name, serverId, model.DetectedType);
            }

            // Disable stale models: previously discovered but no longer on the server
            foreach (var existing in existingConfigs)
            {
                if (existing.IsEnabled && !discoveredNames.Contains(existing.ModelName.ToLowerInvariant()))
                {
                    _logger.LogInformation(
                        "Disabling stale model {Model} on server {ServerId} (no longer discovered)",
                        existing.ModelName, serverId);
                    existing.IsEnabled = false;
                    existing.UpdatedAt = DateTime.UtcNow;
                    existing.Notes = $"Disabled: not found during discovery on {DateTime.UtcNow:yyyy-MM-dd}";
                    serverChanges.Disabled++;
                }
            }

            syncResult.PerServer[serverId] = serverChanges;
        }

        if (syncResult.TotalChanged > 0)
        {
            await _context.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Synced LlmServerModelConfig: {Added} added, {Updated} updated, {Disabled} disabled",
                syncResult.TotalAdded, syncResult.TotalUpdated, syncResult.TotalDisabled);
        }

        return syncResult;
    }
}
