// ILlmModelRouteManager implementation extracted from the
// ConfigurationManager god-class as part of T-0688 (Wave F sub-slice 1).
// Body identical to the original ConfigurationManager.Llm.cs partial.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Concrete.Configuration.Llm;

public sealed class LlmModelRouteManager : ILlmModelRouteManager
{
    private readonly SailboatNexusContext _context;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<LlmModelRouteManager> _logger;

    public LlmModelRouteManager(
        SailboatNexusContext context,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<LlmModelRouteManager> logger)
    {
        _context = context;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<List<ModelTypeRoute>> GetAllModelTypeRoutesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ModelTypeRoutes
            .Include(r => r.Server)
            .Include(r => r.Provider)
            .OrderBy(r => r.ModelType)
            .ThenBy(r => r.Priority)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ModelTypeRoute>> GetModelTypeRoutesAsync(LlmModelType modelType, CancellationToken cancellationToken = default)
    {
        return await _context.ModelTypeRoutes
            .Include(r => r.Server)
            .Include(r => r.Provider)
            .Where(r => r.ModelType == modelType)
            .OrderBy(r => r.Priority)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ModelTypeRoute>> UpdateModelTypeRoutesAsync(LlmModelType modelType, List<ModelTypeRouteEntry> entries, CancellationToken cancellationToken = default)
    {
        // Delete all existing routes for this model type
        var existing = await _context.ModelTypeRoutes
            .Where(r => r.ModelType == modelType)
            .ToListAsync(cancellationToken);
        _context.ModelTypeRoutes.RemoveRange(existing);

        // Insert new routes with priority = index + 1
        var now = DateTime.UtcNow;
        var newRoutes = new List<ModelTypeRoute>();
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var targetType = entry.TargetType?.Equals("CloudProvider", StringComparison.OrdinalIgnoreCase) == true
                ? RouteTargetType.CloudProvider
                : RouteTargetType.LocalServer;

            newRoutes.Add(new ModelTypeRoute
            {
                ModelType = modelType,
                TargetType = targetType,
                ServerId = targetType == RouteTargetType.LocalServer ? entry.ServerId : null,
                ProviderId = targetType == RouteTargetType.CloudProvider ? entry.ProviderId : null,
                ModelId = entry.ModelId,
                Priority = i + 1,
                IsEnabled = entry.IsEnabled,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        _context.ModelTypeRoutes.AddRange(newRoutes);
        await _context.SaveChangesAsync(cancellationToken);

        // Derive the global model name from the first enabled route
        var firstEnabled = newRoutes
            .Where(r => r.IsEnabled && !string.IsNullOrEmpty(r.ModelId))
            .OrderBy(r => r.Priority)
            .FirstOrDefault();

        if (firstEnabled != null)
        {
            var llmConfig = await _context.LlmConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
            if (llmConfig != null)
            {
                switch (modelType)
                {
                    case LlmModelType.TextGeneration:
                        llmConfig.ModelName = firstEnabled.ModelId!;
                        break;
                    case LlmModelType.Embedding:
                        llmConfig.EmbeddingModelName = firstEnabled.ModelId!;
                        break;
                    case LlmModelType.Vision:
                        llmConfig.VisionModelName = firstEnabled.ModelId!;
                        break;
                }
                llmConfig.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        // Return with navigation properties loaded
        return await GetModelTypeRoutesAsync(modelType, cancellationToken);
    }
}
