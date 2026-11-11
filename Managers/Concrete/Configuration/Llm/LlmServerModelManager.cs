// ILlmServerModelManager implementation extracted from the
// ConfigurationManager god-class as part of T-0688 (Wave F sub-slice 1).
// Body identical to the original ConfigurationManager.LlmModels.cs partial.

using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Concrete.Configuration.Llm;

public sealed class LlmServerModelManager : ILlmServerModelManager
{
    private readonly SailboatNexusContext _context;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<LlmServerModelManager> _logger;

    public LlmServerModelManager(
        SailboatNexusContext context,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<LlmServerModelManager> logger)
    {
        _context = context;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<List<LlmServerModelConfig>> GetServerModelConfigsAsync(int serverId, CancellationToken cancellationToken = default)
    {
        return await _context.LlmServerModelConfigs
            .Where(c => c.ServerId == serverId)
            .OrderBy(c => c.Priority)
            .ThenBy(c => c.ModelName)
            .ToListAsync(cancellationToken);
    }

    public async Task<LlmServerModelConfig> AddServerModelConfigAsync(int serverId, CreateModelConfigRequest request, CancellationToken cancellationToken = default)
    {
        var server = await _context.LlmServers.FindAsync(new object[] { serverId }, cancellationToken);
        if (server == null)
        {
            throw new KeyNotFoundException($"LLM server with ID {serverId} not found");
        }

        // Check for duplicate
        var existing = await _context.LlmServerModelConfigs
            .FirstOrDefaultAsync(c => c.ServerId == serverId && c.ModelName.ToLower() == request.ModelName.ToLower(), cancellationToken);
        if (existing != null)
        {
            throw new InvalidOperationException($"Model '{request.ModelName}' already configured for this server");
        }

        // Parse enums
        var modelType = LlmModelType.Unknown;
        if (!string.IsNullOrEmpty(request.ModelType) && Enum.TryParse<LlmModelType>(request.ModelType, true, out var mt))
        {
            modelType = mt;
        }

        var listMode = LlmModelListMode.None;
        if (!string.IsNullOrEmpty(request.ListMode) && Enum.TryParse<LlmModelListMode>(request.ListMode, true, out var lm))
        {
            listMode = lm;
        }

        var config = new LlmServerModelConfig
        {
            ServerId = serverId,
            ModelName = request.ModelName.Trim(),
            ModelType = modelType,
            ListMode = listMode,
            IsEnabled = request.IsEnabled ?? true,
            Priority = request.Priority ?? 10,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.LlmServerModelConfigs.Add(config);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Added model config '{Model}' to server {ServerId}", request.ModelName, serverId);

        return config;
    }

    public async Task<LlmServerModelConfig> UpdateServerModelConfigAsync(int serverId, int configId, UpdateModelConfigRequest request, CancellationToken cancellationToken = default)
    {
        var config = await _context.LlmServerModelConfigs
            .FirstOrDefaultAsync(c => c.Id == configId && c.ServerId == serverId, cancellationToken);

        if (config == null)
        {
            throw new KeyNotFoundException($"Model config {configId} not found for server {serverId}");
        }

        // Apply partial updates
        if (!string.IsNullOrEmpty(request.ModelName))
        {
            var existing = await _context.LlmServerModelConfigs
                .FirstOrDefaultAsync(c => c.ServerId == serverId && c.Id != configId && c.ModelName.ToLower() == request.ModelName.ToLower(), cancellationToken);
            if (existing != null)
            {
                throw new InvalidOperationException($"Model '{request.ModelName}' already configured for this server");
            }
            config.ModelName = request.ModelName.Trim();
        }

        if (!string.IsNullOrEmpty(request.ModelType) && Enum.TryParse<LlmModelType>(request.ModelType, true, out var mt))
        {
            config.ModelType = mt;
        }

        if (!string.IsNullOrEmpty(request.ListMode) && Enum.TryParse<LlmModelListMode>(request.ListMode, true, out var lm))
        {
            config.ListMode = lm;
        }

        if (request.IsEnabled.HasValue) config.IsEnabled = request.IsEnabled.Value;
        if (request.Priority.HasValue) config.Priority = request.Priority.Value;
        if (request.Notes != null) config.Notes = request.Notes;

        config.UpdatedAt = DateTime.UtcNow;

        var entry = _context.Entry(config);
        if (entry.State == EntityState.Detached)
        {
            _context.LlmServerModelConfigs.Update(config);
        }
        else
        {
            entry.State = EntityState.Modified;
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Updated model config {ConfigId} for server {ServerId}", configId, serverId);

        // Fire-and-forget: Python polls config anyway; don't block the UI response.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    /// <summary>
    /// Update the per-model tuning overrides (context window, sampling, output length)
    /// on a specific <see cref="LlmServerModelConfig"/>. Partial-PATCH semantics:
    ///
    /// - Field <b>present with value</b> → set that override.
    /// - Field <b>present as null with <paramref name="request"/>.ClearOverrides = true</b> → clear that override.
    /// - Field <b>omitted</b> (property left at its default null + ClearOverrides=false) → leave the
    ///  persisted value untouched.
    ///
    /// This is a separate endpoint from <see cref="UpdateServerModelConfigAsync"/> so the admin
    /// UI can have a dedicated Tune drawer that doesn't accidentally touch the model type flags
    /// or list-mode settings.
    /// </summary>
    public async Task<LlmServerModelConfig> UpdateModelConfigTuningAsync(
        int serverId, int configId, UpdateLlmServerModelConfigTuningRequest request, CancellationToken cancellationToken = default)
    {
        var config = await _context.LlmServerModelConfigs
            .FirstOrDefaultAsync(c => c.Id == configId && c.ServerId == serverId, cancellationToken);

        if (config == null)
        {
            throw new KeyNotFoundException($"Model config {configId} not found for server {serverId}");
        }

        // Explicit-value updates
        if (request.ContextWindowOverride.HasValue)
            config.ContextWindowOverride = request.ContextWindowOverride.Value;
        if (request.NumPredictOverride.HasValue)
            config.NumPredictOverride = request.NumPredictOverride.Value;
        if (request.MaxTokensOverride.HasValue)
            config.MaxTokensOverride = request.MaxTokensOverride.Value;
        if (request.TemperatureOverride.HasValue)
            config.TemperatureOverride = request.TemperatureOverride.Value;
        if (request.TopKOverride.HasValue)
            config.TopKOverride = request.TopKOverride.Value;
        if (request.TopPOverride.HasValue)
            config.TopPOverride = request.TopPOverride.Value;

        // Clear-all escape hatch — used by the "Reset all" button in the admin UI
        if (request.ClearOverrides)
        {
            config.ContextWindowOverride = null;
            config.NumPredictOverride = null;
            config.MaxTokensOverride = null;
            config.TemperatureOverride = null;
            config.TopKOverride = null;
            config.TopPOverride = null;
        }

        config.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated tuning for model {ModelName} on server {ServerId} (configId={ConfigId})",
            config.ModelName, serverId, configId);

        // Python reloads server/model config from bootstrap; notify it.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task DeleteServerModelConfigAsync(int serverId, int configId, CancellationToken cancellationToken = default)
    {
        var config = await _context.LlmServerModelConfigs
            .FirstOrDefaultAsync(c => c.Id == configId && c.ServerId == serverId, cancellationToken);

        if (config == null)
        {
            throw new KeyNotFoundException($"Model config {configId} not found for server {serverId}");
        }

        var modelName = config.ModelName;

        var entry = _context.Entry(config);
        if (entry.State == EntityState.Detached)
        {
            _context.LlmServerModelConfigs.Attach(config);
        }

        _context.LlmServerModelConfigs.Remove(config);
        var savedCount = await _context.SaveChangesAsync(cancellationToken);

        if (savedCount == 0 && !_context.Database.IsInMemory())
        {
            _logger.LogWarning("DeleteServerModelConfig: SaveChangesAsync returned 0 - using direct SQL as fallback.");
            await _context.Database.ExecuteSqlRawAsync(
                "DELETE FROM LlmServerModelConfigs WHERE Id = {0} AND ServerId = {1}",
                new object[] { configId, serverId },
                cancellationToken);
        }

        _logger.LogInformation("Deleted model config {ConfigId} ({ModelName}) from server {ServerId}", configId, modelName, serverId);
    }

    public async Task<ModelSyncResult> SyncServerModelsAsync(int serverId, List<string> discoveredModels, CancellationToken cancellationToken = default)
    {
        var server = await _context.LlmServers
            .Include(s => s.ModelConfigs)
            .FirstOrDefaultAsync(s => s.Id == serverId, cancellationToken);

        if (server == null)
        {
            throw new KeyNotFoundException($"LLM server with ID {serverId} not found");
        }

        var existingConfigs = server.ModelConfigs?.ToDictionary(c => c.ModelName.ToLower()) ?? new Dictionary<string, LlmServerModelConfig>();
        int added = 0, updated = 0;

        foreach (var modelName in discoveredModels)
        {
            var modelNameLower = modelName.ToLower();
            if (existingConfigs.TryGetValue(modelNameLower, out var existing))
            {
                bool changed = false;

                if (!existing.IsEnabled)
                {
                    existing.IsEnabled = true;
                    changed = true;
                }

                // Re-classify with current rules. Only upgrade when the user
                // hasn't manually set flags that inference wouldn't produce —
                // i.e. the current type is a subset of the newly-inferred type.
                //  TextGeneration → TextGeneration|Vision ✓ upgrade
                //  Embedding (user-set) → TextGeneration ✗ leave alone
                //  TextGeneration|Vision → TextGeneration ✗ user added Vision
                var inferredType = InferModelType(modelName);
                if (existing.ModelType != inferredType &&
                    (existing.ModelType & inferredType) == existing.ModelType)
                {
                    existing.ModelType = inferredType;
                    changed = true;
                }

                if (changed)
                {
                    existing.UpdatedAt = DateTime.UtcNow;
                    updated++;
                }
            }
            else
            {
                var newConfig = new LlmServerModelConfig
                {
                    ServerId = serverId,
                    ModelName = modelName,
                    ModelType = InferModelType(modelName),
                    ListMode = LlmModelListMode.None,
                    IsEnabled = true,
                    Priority = 10,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _context.LlmServerModelConfigs.Add(newConfig);
                added++;
            }
        }

        // Refresh the server's LoadedModels snapshot so SignalR broadcasts
        // carry the fresh name list. The frontend routing panel treats
        // server.LoadedModels as the primary dropdown source.
        server.LoadedModels = string.Join(",", discoveredModels);
        server.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Synced models for server {ServerId}: {Added} added, {Updated} updated", serverId, added, updated);

        return new ModelSyncResult
        {
            Success = true,
            ModelsAdded = added,
            ModelsUpdated = updated,
            ModelsRemoved = 0
        };
    }

    public async Task<LlmServer> UpdateServerListModeAsync(int serverId, UpdateServerListModeRequest request, CancellationToken cancellationToken = default)
    {
        var server = await _context.LlmServers
            .Include(s => s.ModelConfigs)
            .FirstOrDefaultAsync(s => s.Id == serverId, cancellationToken);

        if (server == null)
        {
            throw new KeyNotFoundException($"LLM server with ID {serverId} not found");
        }

        if (request.UseModelWhitelist.HasValue)
        {
            server.UseModelWhitelist = request.UseModelWhitelist.Value;
        }

        if (request.UseModelBlacklist.HasValue)
        {
            server.UseModelBlacklist = request.UseModelBlacklist.Value;
        }

        server.UpdatedAt = DateTime.UtcNow;

        var entry = _context.Entry(server);
        if (entry.State == EntityState.Detached)
        {
            _context.LlmServers.Update(server);
        }
        else
        {
            entry.State = EntityState.Modified;
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Updated list mode for server {ServerId}: Whitelist={Whitelist}, Blacklist={Blacklist}",
            serverId, server.UseModelWhitelist, server.UseModelBlacklist);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return server;
    }

    private static LlmModelType InferModelType(string modelName)
    {
        var lower = modelName.ToLower();
        var baseName = lower.Contains(':') ? lower.Split(':')[0] : lower;

        if (lower.Contains("embed") || lower.Contains("nomic") || lower.Contains("e5") || lower.Contains("bge"))
        {
            return LlmModelType.Embedding;
        }

        var type = LlmModelType.TextGeneration;

        // Keyword-based vision detection
        if (lower.Contains("llava") || lower.Contains("bakllava") ||
            lower.Contains("moondream") || lower.Contains("ocr") ||
            lower.Contains("vision") || lower.Contains("multimodal"))
        {
            type |= LlmModelType.Vision;
        }

        // Known multimodal model families — matches IsVisionModel() in LlmModelClassifier
        string[] visionFamilies =
        [
            "gemma-4", "gemma4",             // Google Gemma 4
            "gemma-3", "gemma3",             // Google Gemma 3
            "qwen3.5",                       // Alibaba Qwen 3.5 (native early-fusion vision)
            "ministral-3", "ministral3",     // Mistral Ministral 3
            "pixtral",                       // Mistral Pixtral
            "devstral-small-2", "devstral-2",// Mistral Devstral 2
            "phi-3-vision", "phi-4-vision",  // Microsoft Phi vision
            "glm-4.6v", "glm-4.5v",         // Zhipu GLM vision variants
            "internvl", "cogvlm", "molmo",
            "minicpm-v", "minicpm_v",
            "omnicoder",                     // Tesslate OmniCoder (Qwen3.5 base, keeps vision)
        ];
        foreach (var family in visionFamilies)
        {
            if (baseName.StartsWith(family) || baseName.Contains(family))
            {
                type |= LlmModelType.Vision;
                break;
            }
        }

        // Segment check for "vl" (qwen-vl, qwen2-vl)
        var segments = baseName.Split(['-', '_', '/', '.']);
        if (segments.Contains("vl"))
            type |= LlmModelType.Vision;

        // Check against configured vision model
        var configuredVisionBase = LlmDefaults.VisionModelName.ToLower().Split(':')[0];
        if (lower.StartsWith(configuredVisionBase))
        {
            type |= LlmModelType.Vision;
        }

        // Tool-calling capability — family prefixes known to support function/tool calling.
        // Shared with Controllers/Configuration/ToolCallingConfigurationController.cs's
        // DefaultToolCallingPatterns; kept in sync here to avoid a cross-assembly reference.
        if (MatchesToolCallingFamily(baseName))
        {
            type |= LlmModelType.ToolCalling;
        }

        return type;
    }

    /// <summary>
    /// Known tool-capable model family prefixes. A text-generation model whose base name
    /// starts with one of these supports tool/function calling. The list mirrors
    /// <see cref="DefaultToolCallingPatterns"/> on the controller.
    /// </summary>
    internal static readonly string[] ToolCallingFamilyPatterns =
    {
        "llama3", "mistral", "mixtral", "qwen2", "qwen3",
        "command-r", "firefunction", "granite", "hermes", "gpt-oss",
    };

    internal static bool MatchesToolCallingFamily(string baseName)
    {
        foreach (var pattern in ToolCallingFamilyPatterns)
        {
            if (baseName.StartsWith(pattern))
                return true;
        }
        return false;
    }
}
