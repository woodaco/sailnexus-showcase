// Narrow interface extracted from the IConfigurationManager god-interface
// as part of T-0688 (Wave F sub-slice 1 — LLM family).
// Owns LlmServerModelConfig — per-server model rows (whitelist/blacklist
// + per-model tuning overrides). UpdateServerListModeAsync mutates the
// list-mode flags on LlmServer itself but stays here because the flags
// are only meaningful in the context of model-config rows.

using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Abstract.Configuration.Llm;

public interface ILlmServerModelManager
{
    Task<List<LlmServerModelConfig>> GetServerModelConfigsAsync(int serverId, CancellationToken cancellationToken = default);

    Task<LlmServerModelConfig> AddServerModelConfigAsync(int serverId, CreateModelConfigRequest request, CancellationToken cancellationToken = default);

    Task<LlmServerModelConfig> UpdateServerModelConfigAsync(int serverId, int configId, UpdateModelConfigRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Update per-model tuning overrides (context window, sampling, output length).
    /// Separate from <see cref="UpdateServerModelConfigAsync"/> so the admin Tune
    /// drawer doesn't touch model type flags or list-mode settings.
    /// </summary>
    Task<LlmServerModelConfig> UpdateModelConfigTuningAsync(int serverId, int configId, UpdateLlmServerModelConfigTuningRequest request, CancellationToken cancellationToken = default);

    Task DeleteServerModelConfigAsync(int serverId, int configId, CancellationToken cancellationToken = default);

    Task<ModelSyncResult> SyncServerModelsAsync(int serverId, List<string> discoveredModels, CancellationToken cancellationToken = default);

    Task<LlmServer> UpdateServerListModeAsync(int serverId, UpdateServerListModeRequest request, CancellationToken cancellationToken = default);
}
